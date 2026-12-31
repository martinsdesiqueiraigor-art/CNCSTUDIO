using Avalonia;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;

namespace CncStudio.App.Graphics;

/// <summary>
/// Simulação 3D no desktop pela placa de vídeo (OpenGL do próprio Avalonia): desenha a foto da
/// <see cref="SimulationScene"/> que a fila de segundo plano manda e envia à placa só as malhas
/// que mudaram. Giro com o botão esquerdo, deslocamento com o direito ou o do meio, roda aproxima.
/// Se o OpenGL não abrir, avisa por <see cref="Failed"/> e a tela volta ao desenho por CPU.
/// </summary>
public sealed class GlSceneView : OpenGlControlBase, ICustomHitTest
{
    // Constantes do OpenGL usadas aqui
    private const int ArrayBuffer = 0x8892, ElementArrayBuffer = 0x8893, StaticDraw = 0x88E4, Float = 0x1406;
    private const int Lines = 1, Triangles = 4, UnsignedInt = 0x1405, DepthTest = 0x0B71, ColorBit = 0x4000, DepthBit = 0x100;
    private const int VertexShader = 0x8B31, FragmentShader = 0x8B30, LessOrEqual = 0x0203;
    private const int Blend = 0x0BE2, SrcAlpha = 0x0302, OneMinusSrcAlpha = 0x0303;

    private sealed class GpuMesh
    {
        public int Vao, Positions, Normals, Colors, Indices, IndexCount, Version;
        public int EdgeVao, EdgeBuffer, EdgeCount;
        public object? Source;
    }

    private sealed class GpuLines
    {
        public int Vao, Buffer, Count;
        public float[]? Source;
    }

    private readonly Dictionary<string, GpuMesh> _meshes = [];
    private readonly Dictionary<SceneRole, GpuLines> _lines = [];
    private SceneSnapshot? _snapshot;
    private int _meshProgram, _lineProgram, _bgProgram, _bgVao;
    private int _uMvp, _uModel, _uEyeX, _uEyeY, _uEyeZ, _uOpacity, _uSunX, _uSunY, _uSunZ, _uMetal, _uRough, _uLineA;
    private int _uBgTopR, _uBgTopG, _uBgTopB, _uBgBottomR, _uBgBottomG, _uBgBottomB;
    private unsafe delegate* unmanaged<int, int, void> _blendFunc; // o GlInterface do Avalonia não traz glBlendFunc
    private int _uLineModel, _uLineMvp, _uLineR, _uLineG, _uLineB, _uLineLift, _uLineOffX, _uLineOffY, _uLineOffZ;
    private bool _ready;
    private Point? _drag;
    private Point _pressedAt;
    private bool _moved;
    private bool _panning;

    /// <summary>Câmera atual (vistas prontas, ajustar e o mouse mudam).</summary>
    public SceneCamera Camera
    {
        get => _camera;
        set
        {
            _camera = value;
            CameraChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private SceneCamera _camera = new(Point3.Origin, 200, 35, 30);

    /// <summary>DESK-3D-01 S5: a câmera mudou (as cotas por cima do 3D acompanham).</summary>
    public event EventHandler? CameraChanged;

    /// <summary>
    /// DESK-3D-01 S5: ponto da cena na tela (coordenadas desta vista), com a mesma câmera do desenho;
    /// null quando fica atrás do olho.
    /// </summary>
    public Point? ToScreen(Point3 p)
    {
        double width = Math.Max(1, Bounds.Width), height = Math.Max(1, Bounds.Height);
        float[] m = Orthographic ? Camera.OrthographicViewProjection(width / height, _fitReach) : Camera.ViewProjection(width / height);
        double x = m[0] * p.X + m[4] * p.Y + m[8] * p.Z + m[12];
        double y = m[1] * p.X + m[5] * p.Y + m[9] * p.Z + m[13];
        double w = m[3] * p.X + m[7] * p.Y + m[11] * p.Z + m[15];
        if (w <= 1e-9)
        {
            return null;
        }

        return new Point((x / w + 1) / 2 * width, (1 - y / w) / 2 * height);
    }

    /// <summary>
    /// DESK-3D-01: vista sem perspectiva (Frente, Topo e Lado), como no web; a Isométrica segue em
    /// perspectiva. Sem perspectiva, arrastar com o botão esquerdo desloca em vez de girar (igual ao web).
    /// </summary>
    public bool Orthographic { get; set; }

    /// <summary>
    /// DESK-3D-01: liga as vistas do Code (Frente, Topo e Lado sem perspectiva; "ajustar" só na peça).
    /// O CAM, que também usa esta vista, fica como estava.
    /// </summary>
    public bool CodeViews { get; set; }

    /// <summary>Distância do último "ajustar": o recorte da vista sem perspectiva não corta a peça com muito zoom.</summary>
    private double _fitReach;

    /// <summary>Olho usado na luz e no clique: o da perspectiva ou o da vista sem perspectiva.</summary>
    private Point3 EyePoint => Orthographic ? Camera.OrthographicEye(_fitReach) : Camera.Eye;

    public bool LightTheme { get; set; }

    /// <summary>Clique simples (sem arrastar) com o botão esquerdo: raio do olho pelo ponto clicado.</summary>
    public event EventHandler<SceneClickEventArgs>? SceneClicked;

    /// <summary>CAM-GEOM-01: botão direito solto sem arrastar (arrastando, ele move a vista).</summary>
    public event EventHandler? MenuRequested;

    /// <summary>CAM-GEOM-01: o mouse parado ou passando na vista, sem arrastar (null = saiu ou começou a arrastar). No máximo um a cada 40 ms.</summary>
    public event EventHandler<SceneClickEventArgs?>? SceneHovered;

    private Avalonia.Threading.DispatcherTimer? _hoverTimer;
    private Point _hoverAt;

    private void Hover(Point? at)
    {
        if (SceneHovered is null)
        {
            return;
        }

        if (at is not { } p)
        {
            _hoverTimer?.Stop();
            SceneHovered.Invoke(this, null);
            return;
        }

        _hoverAt = p;
        if (_hoverTimer is null)
        {
            _hoverTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            _hoverTimer.Tick += (_, _) =>
            {
                _hoverTimer.Stop();
                (Point3 origin, Point3 direction, double tolerance) = RayAt(_hoverAt.X, _hoverAt.Y);
                SceneHovered?.Invoke(this, new SceneClickEventArgs(origin, direction, tolerance, false, _hoverAt));
            };
        }

        _hoverTimer.Start();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hover(null);
    }

    /// <summary>Trajetória inteira por cima da peça (padrão desligado: só o trecho atual aparece).</summary>
    public bool ShowPath { get; set; }

    public bool ShowRapids { get; set; } = true;

    /// <summary>SIM-FLUIDA-01: trajetória só até onde a simulação chegou (false = inteira).</summary>
    public bool PathFollowsTool { get; set; }

    /// <summary>Mostrar o material (opção "Sólido").</summary>
    public bool ShowSolid { get; set; } = true;

    /// <summary>Mostrar ferramenta e porta-ferramenta.</summary>
    public bool ShowTool { get; set; } = true;

    /// <summary>O OpenGL não abriu (placa sem suporte): a tela deve voltar ao desenho por CPU.</summary>
    public event EventHandler<string>? Failed;

    /// <summary>True depois que o OpenGL iniciou (sem placa de vídeo ele nunca inicia).</summary>
    public bool GlReady => _ready;

    /// <summary>Texto da placa de vídeo, depois de iniciar.</summary>
    public string Renderer { get; private set; } = "";

    /// <summary>Nova foto da cena (vem da fila de segundo plano pela thread da tela).</summary>
    public void Show(SceneSnapshot snapshot)
    {
        _snapshot = snapshot;
        RequestNextFrameRendering();
    }

    /// <summary>Enquadra a cena inteira na vista pronta.</summary>
    public void Fit(SceneView view) => FitTo(null, view);

    /// <summary>Enquadra só esta caixa ("Ver no 3D" da sobra, CAM-SOBRA-01).</summary>
    public void Fit(Bounds3 box, SceneView view) => FitTo(box, view);

    /// <summary>Enquadra a caixa sem girar a vista.</summary>
    public void Frame(Bounds3 box)
    {
        (double azimuth, double elevation, bool flat) = (Camera.Azimuth, Camera.Elevation, Orthographic);
        FitTo(box, SceneView.Isometric);
        Camera = Camera with { Azimuth = azimuth, Elevation = elevation };
        Orthographic = flat;
    }

    private void FitTo(Bounds3? only, SceneView view)
    {
        if (_snapshot is null)
        {
            return;
        }

        double aspect = Bounds.Height > 1 ? Bounds.Width / Bounds.Height : 1;
        // DESK-3D-01: o "ajustar" enquadra a peça, não a placa nem a morsa (sem peça, a cena toda)
        Bounds3 part = CodeViews ? SceneCamera.PartBounds(_snapshot.Objects) : Bounds3.Empty;
        if (_snapshot.Pose is { } pose)
        {
            part = pose.FromFirst(part); // CODE-FIXACOES-01: a peça como está presa nesta fixação
        }

        Camera = SceneCamera.Fit(only ?? (part.IsEmpty ? _snapshot.Bounds : part), view, aspect, Camera.FieldOfView, _snapshot.IsLathe);
        Orthographic = CodeViews && view != SceneView.Isometric;
        _fitReach = Camera.Distance;
        RequestNextFrameRendering();
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try
        {
            bool es = GlVersion.Type == GlProfileType.OpenGLES;
            string header = es ? "#version 300 es\nprecision highp float;\n" : "#version 330 core\n";
            _meshProgram = Link(gl, header, MeshVertex, MeshFragment);
            _uMvp = gl.GetUniformLocationString(_meshProgram, "uMvp");
            _uModel = gl.GetUniformLocationString(_meshProgram, "uModel");
            _uEyeX = gl.GetUniformLocationString(_meshProgram, "uEyeX");
            _uEyeY = gl.GetUniformLocationString(_meshProgram, "uEyeY");
            _uEyeZ = gl.GetUniformLocationString(_meshProgram, "uEyeZ");
            _uOpacity = gl.GetUniformLocationString(_meshProgram, "uOpacity");
            _uSunX = gl.GetUniformLocationString(_meshProgram, "uSunX");
            _uSunY = gl.GetUniformLocationString(_meshProgram, "uSunY");
            _uSunZ = gl.GetUniformLocationString(_meshProgram, "uSunZ");
            _uMetal = gl.GetUniformLocationString(_meshProgram, "uMetal");
            _uRough = gl.GetUniformLocationString(_meshProgram, "uRough");

            // Fundo em degradê: um triângulo que cobre a tela, sem malha
            _bgProgram = Link(gl, header, BackgroundVertex, BackgroundFragment);
            _uBgTopR = gl.GetUniformLocationString(_bgProgram, "uTopR");
            _uBgTopG = gl.GetUniformLocationString(_bgProgram, "uTopG");
            _uBgTopB = gl.GetUniformLocationString(_bgProgram, "uTopB");
            _uBgBottomR = gl.GetUniformLocationString(_bgProgram, "uBottomR");
            _uBgBottomG = gl.GetUniformLocationString(_bgProgram, "uBottomG");
            _uBgBottomB = gl.GetUniformLocationString(_bgProgram, "uBottomB");
            _bgVao = gl.GenVertexArray();
            unsafe
            {
                _blendFunc = (delegate* unmanaged<int, int, void>)gl.GetProcAddress("glBlendFunc");
            }

            _lineProgram = Link(gl, header, LineVertex, LineFragment);
            _uLineMvp = gl.GetUniformLocationString(_lineProgram, "uMvp");
            _uLineModel = gl.GetUniformLocationString(_lineProgram, "uModel");
            _uLineR = gl.GetUniformLocationString(_lineProgram, "uR");
            _uLineG = gl.GetUniformLocationString(_lineProgram, "uG");
            _uLineB = gl.GetUniformLocationString(_lineProgram, "uB");
            _uLineLift = gl.GetUniformLocationString(_lineProgram, "uLift");
            _uLineOffX = gl.GetUniformLocationString(_lineProgram, "uOffX");
            _uLineOffY = gl.GetUniformLocationString(_lineProgram, "uOffY");
            _uLineOffZ = gl.GetUniformLocationString(_lineProgram, "uOffZ");
            _uLineA = gl.GetUniformLocationString(_lineProgram, "uA");
            Renderer = $"{GlVersion.Type} {GlVersion.Major}.{GlVersion.Minor} · {gl.Renderer}";
            _ready = true;
        }
        catch (Exception ex)
        {
            _ready = false;
            Failed?.Invoke(this, ex.Message);
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        ReleaseSmooth();
        foreach (GpuMesh m in _meshes.Values)
        {
            Release(gl, m);
        }

        foreach (GpuLines l in _lines.Values)
        {
            gl.DeleteBuffer(l.Buffer);
            gl.DeleteVertexArray(l.Vao);
        }

        _meshes.Clear();
        _lines.Clear();
        if (_meshProgram != 0) gl.DeleteProgram(_meshProgram);
        if (_lineProgram != 0) gl.DeleteProgram(_lineProgram);
        if (_bgProgram != 0) gl.DeleteProgram(_bgProgram);
        if (_bgVao != 0) gl.DeleteVertexArray(_bgVao);
        _ready = false;
    }

    // ---- DESK-3D-01 S2: antialias (MSAA) ----
    private const int GlFramebuffer = 0x8D40, GlReadFramebuffer = 0x8CA8, GlDrawFramebuffer = 0x8CA9, GlRenderbuffer = 0x8D41;
    private const int GlColorAttachment0 = 0x8CE0, GlDepthStencilAttachment = 0x821A, GlRgba8 = 0x8058, GlDepth24Stencil8 = 0x88F0;
    private const int GlFramebufferComplete = 0x8CD5, GlMaxSamples = 0x8D57, GlNearest = 0x2600, GlNoError = 0;

    /// <summary>Amostras por pixel pedidas (o web usa o antialias do navegador, em geral 4).</summary>
    private const int SmoothSamples = 4;

    private int _smoothFb, _smoothColor, _smoothDepth, _smoothWidth, _smoothHeight, _smoothSamples;
    private bool _smoothBroken;
    private GlInterface? _smoothGl;

    /// <summary>True quando o antialias está em uso (para a Volta e o diagnóstico).</summary>
    public bool Smooth => _smoothFb != 0 && !_smoothBroken;

    private unsafe bool BeginSmooth(GlInterface gl, int width, int height)
    {
        if (_smoothBroken)
        {
            return false;
        }

        try
        {
            if (_smoothFb == 0 || width != _smoothWidth || height != _smoothHeight)
            {
                if (!CreateSmooth(gl, width, height))
                {
                    ReleaseSmooth();
                    _smoothBroken = true;
                    return false;
                }
            }

            ((delegate* unmanaged<int, int, void>)gl.GetProcAddress("glBindFramebuffer"))(GlFramebuffer, _smoothFb);
            return true;
        }
        catch
        {
            _smoothBroken = true;
            return false;
        }
    }

    private unsafe bool CreateSmooth(GlInterface gl, int width, int height)
    {
        ReleaseSmooth();
        IntPtr genFb = gl.GetProcAddress("glGenFramebuffers"), bindFb = gl.GetProcAddress("glBindFramebuffer");
        IntPtr genRb = gl.GetProcAddress("glGenRenderbuffers"), bindRb = gl.GetProcAddress("glBindRenderbuffer");
        IntPtr storage = gl.GetProcAddress("glRenderbufferStorageMultisample"), attach = gl.GetProcAddress("glFramebufferRenderbuffer");
        IntPtr status = gl.GetProcAddress("glCheckFramebufferStatus"), blit = gl.GetProcAddress("glBlitFramebuffer");
        IntPtr getInt = gl.GetProcAddress("glGetIntegerv"), getError = gl.GetProcAddress("glGetError");
        if (genFb == 0 || bindFb == 0 || genRb == 0 || bindRb == 0 || storage == 0 || attach == 0 || status == 0 || blit == 0 || getInt == 0 || getError == 0)
        {
            return false;
        }

        int max = 0;
        ((delegate* unmanaged<int, int*, void>)getInt)(GlMaxSamples, &max);
        int samples = Math.Min(SmoothSamples, max);
        if (samples < 2)
        {
            return false;
        }

        _smoothGl = gl;
        for (int i = 0; i < 16 && ((delegate* unmanaged<int>)getError)() != GlNoError; i++)
        {
            // limpa erros antigos, para o teste abaixo medir só a criação
        }

        int id = 0;
        ((delegate* unmanaged<int, int*, void>)genFb)(1, &id);
        _smoothFb = id;
        ((delegate* unmanaged<int, int*, void>)genRb)(1, &id);
        _smoothColor = id;
        ((delegate* unmanaged<int, int*, void>)genRb)(1, &id);
        _smoothDepth = id;

        var bindRenderbuffer = (delegate* unmanaged<int, int, void>)bindRb;
        var store = (delegate* unmanaged<int, int, int, int, int, void>)storage;
        var attachRenderbuffer = (delegate* unmanaged<int, int, int, int, void>)attach;
        bindRenderbuffer(GlRenderbuffer, _smoothColor);
        store(GlRenderbuffer, samples, GlRgba8, width, height);
        bindRenderbuffer(GlRenderbuffer, _smoothDepth);
        store(GlRenderbuffer, samples, GlDepth24Stencil8, width, height);
        bindRenderbuffer(GlRenderbuffer, 0);

        ((delegate* unmanaged<int, int, void>)bindFb)(GlFramebuffer, _smoothFb);
        attachRenderbuffer(GlFramebuffer, GlColorAttachment0, GlRenderbuffer, _smoothColor);
        attachRenderbuffer(GlFramebuffer, GlDepthStencilAttachment, GlRenderbuffer, _smoothDepth);
        bool complete = ((delegate* unmanaged<int, int>)status)(GlFramebuffer) == GlFramebufferComplete;
        bool clean = ((delegate* unmanaged<int>)getError)() == GlNoError;
        _smoothWidth = width;
        _smoothHeight = height;
        _smoothSamples = samples;
        return complete && clean;
    }

    private unsafe void EndSmooth(GlInterface gl, int fb, int width, int height)
    {
        var bind = (delegate* unmanaged<int, int, void>)gl.GetProcAddress("glBindFramebuffer");
        var getError = (delegate* unmanaged<int>)gl.GetProcAddress("glGetError");
        for (int i = 0; i < 16 && getError() != GlNoError; i++)
        {
            // erros do desenho não contam como falha da cópia
        }

        bind(GlReadFramebuffer, _smoothFb);
        bind(GlDrawFramebuffer, fb);
        ((delegate* unmanaged<int, int, int, int, int, int, int, int, int, int, void>)gl.GetProcAddress("glBlitFramebuffer"))(
            0, 0, width, height, 0, 0, width, height, ColorBit, GlNearest);
        bind(GlFramebuffer, fb);
        if (getError() != GlNoError)
        {
            // A cópia falhou (formato do quadro do Avalonia diferente, driver antigo): volta ao desenho
            // direto já no próximo quadro e redesenha este, para não ficar tela vazia.
            ReleaseSmooth();
            _smoothBroken = true;
            RenderScene(gl, width, height);
        }
    }

    private unsafe void ReleaseSmooth()
    {
        if (_smoothGl is { } gl && _smoothFb != 0)
        {
            int fbo = _smoothFb, color = _smoothColor, depth = _smoothDepth;
            IntPtr delFb = gl.GetProcAddress("glDeleteFramebuffers"), delRb = gl.GetProcAddress("glDeleteRenderbuffers");
            if (delFb != 0)
            {
                ((delegate* unmanaged<int, int*, void>)delFb)(1, &fbo);
            }

            if (delRb != 0)
            {
                ((delegate* unmanaged<int, int*, void>)delRb)(1, &color);
                ((delegate* unmanaged<int, int*, void>)delRb)(1, &depth);
            }
        }

        _smoothFb = _smoothColor = _smoothDepth = 0;
    }

    protected override void OnOpenGlLost()
    {
        _smoothFb = _smoothColor = _smoothDepth = 0;
        _smoothBroken = false;
        _meshes.Clear();
        _lines.Clear();
        _ready = false;
    }

    protected override unsafe void OnOpenGlRender(GlInterface gl, int fb)
    {
        double scaling = VisualRoot?.RenderScaling ?? 1;
        int width = Math.Max(1, (int)(Bounds.Width * scaling));
        int height = Math.Max(1, (int)(Bounds.Height * scaling));

        // DESK-3D-01 S2: desenha num quadro com várias amostras por pixel (bordas lisas) e copia para o
        // quadro do Avalonia. Se a placa recusar, desenha direto, como antes.
        bool smooth = _ready && BeginSmooth(gl, width, height);
        RenderScene(gl, width, height);
        if (smooth)
        {
            EndSmooth(gl, fb, width, height);
        }
    }

    private unsafe void RenderScene(GlInterface gl, int width, int height)
    {
        gl.Viewport(0, 0, width, height);
        gl.ClearColor(0.051f, 0.067f, 0.09f, 1);
        gl.ClearDepth(1);
        gl.Enable(DepthTest);
        gl.DepthFunc(LessOrEqual);
        gl.Clear(ColorBit | DepthBit);
        if (_ready)
        {
            DrawBackground(gl);
        }

        if (!_ready || _snapshot is not { } snapshot)
        {
            return;
        }

        SyncMeshes(gl, snapshot);
        float[] mvp = Orthographic
            ? Camera.OrthographicViewProjection(width / (double)height, _fitReach)
            : Camera.ViewProjection(width / (double)height);
        Point3 eye = EyePoint;

        gl.UseProgram(_meshProgram);
        fixed (float* m = mvp)
        {
            gl.UniformMatrix4fv(_uMvp, 1, false, m);
        }

        gl.Uniform1f(_uEyeX, (float)eye.X);
        gl.Uniform1f(_uEyeY, (float)eye.Y);
        gl.Uniform1f(_uEyeZ, (float)eye.Z);
        // Sol por trás do ombro de quem olha, como no web: (dx·0,6 − dy·0,5, dy·0,6 + dx·0,5, 1)
        Point3 toEye = Camera.ToEye;
        gl.Uniform1f(_uSunX, (float)(toEye.X * 0.6 - toEye.Y * 0.5));
        gl.Uniform1f(_uSunY, (float)(toEye.Y * 0.6 + toEye.X * 0.5));
        gl.Uniform1f(_uSunZ, 1f);
        float* model = stackalloc float[16];
        bool blending = false, clearedForPaint = false;
        // Opacos primeiro; depois o material transparente, misturado e sem escrever a profundidade; as faces pintadas por último, por
        // cima do véu dos transparentes (os opacos na frente continuam tapando)
        foreach (SceneObjectState o in snapshot.Objects.OrderBy(o => o.Role is SceneRole.PaintedFace or SceneRole.RemovedVolume ? 2 : snapshot.OpacityOf(o.Role) < 1f ? 1 : 0))
        {
            bool hidden = (o.Role == SceneRole.Material && !ShowSolid) || (o.Role is SceneRole.Tool or SceneRole.Holder && !ShowTool);
            if (!o.Visible || hidden || !_meshes.TryGetValue(o.Id, out GpuMesh? gpu) || gpu.IndexCount == 0)
            {
                continue;
            }

            float opacity = snapshot.OpacityOf(o.Role);
            if (opacity < 1f && !blending && _blendFunc != null)
            {
                gl.Enable(Blend);
                _blendFunc(SrcAlpha, OneMinusSrcAlpha);
                gl.DepthMask(0);
                blending = true;
            }

            if (opacity >= 1f && blending)
            {
                gl.Disable(Blend);
                gl.DepthMask(1);
                blending = false;
            }

            // Peça ou bruto transparente: a face pintada e o volume tirado aparecem inteiros, mesmo com sobra de material ou outra face na frente
            if (o.Role is SceneRole.PaintedFace or SceneRole.RemovedVolume && !clearedForPaint && (snapshot.PartOpacity < 1f || snapshot.MaterialOpacity < 1f))
            {
                gl.DepthMask(1); // com a escrita desligada o Clear não vale
                gl.Clear(DepthBit);
                gl.DepthMask(blending ? 0 : 1);
                clearedForPaint = true;
            }

            gl.Uniform1f(_uOpacity, blending ? opacity : 1f);
            // Material do web: peça e corte foscos; ferramenta com brilho metálico; o resto meio fosco
            (float metal, float rough) = o.Role switch
            {
                SceneRole.Material or SceneRole.Section => (0f, 0.88f),
                SceneRole.Tool => (0.45f, 0.38f),
                _ => (0.1f, 0.7f),
            };
            gl.Uniform1f(_uMetal, metal);
            gl.Uniform1f(_uRough, rough);
            for (int i = 0; i < 16; i++)
            {
                model[i] = i % 5 == 0 ? 1 : 0;
            }

            if (SceneSnapshot.RotatesWithTable(o.Role))
            {
                for (int i = 0; i < 16; i++)
                {
                    model[i] = snapshot.PartMatrix[i];
                }
            }

            model[12] += (float)o.Offset.X;
            model[13] += (float)o.Offset.Y;
            model[14] += (float)o.Offset.Z;
            gl.UniformMatrix4fv(_uModel, 1, false, model);
            gl.BindVertexArray(gpu.Vao);
            gl.DrawElements(Triangles, gpu.IndexCount, UnsignedInt, IntPtr.Zero);
        }

        if (blending)
        {
            gl.Disable(Blend);
            gl.DepthMask(1);
        }

        // Arestas marcadas: traço fino nas quinas (paredes e fundos dos cortes, fixações, ferramenta)
        gl.UseProgram(_lineProgram);
        fixed (float* m = mvp)
        {
            gl.UniformMatrix4fv(_uLineMvp, 1, false, m);
        }

        uint edge = snapshot.Palette.Edge;
        gl.Uniform1f(_uLineR, ((edge >> 16) & 0xFF) / 255f);
        gl.Uniform1f(_uLineG, ((edge >> 8) & 0xFF) / 255f);
        gl.Uniform1f(_uLineB, (edge & 0xFF) / 255f);
        gl.Uniform1f(_uLineLift, 0.0004f);
        // DESK-3D-01 S3: arestas finas e translúcidas (opacidade 0,55), como no web
        gl.Uniform1f(_uLineA, 0.55f);
        if (_blendFunc != null)
        {
            gl.Enable(Blend);
            _blendFunc(SrcAlpha, OneMinusSrcAlpha);
        }

        foreach (SceneObjectState o in snapshot.Objects)
        {
            bool hidden = (o.Role == SceneRole.Material && !ShowSolid) || (o.Role is SceneRole.Tool or SceneRole.Holder && !ShowTool);
            if (!o.Visible || hidden || !_meshes.TryGetValue(o.Id, out GpuMesh? gpu) || gpu.EdgeCount == 0)
            {
                continue;
            }

            gl.Uniform1f(_uLineOffX, (float)o.Offset.X);
            gl.Uniform1f(_uLineOffY, (float)o.Offset.Y);
            gl.Uniform1f(_uLineOffZ, (float)o.Offset.Z);
            LineModel(gl, SceneSnapshot.RotatesWithTable(o.Role) ? snapshot.PartMatrix : SimulationScene.IdentityMatrix);
            gl.BindVertexArray(gpu.EdgeVao);
            gl.DrawArrays(Lines, 0, gpu.EdgeCount);
        }

        gl.Uniform1f(_uLineOffX, 0);
        gl.Uniform1f(_uLineOffY, 0);
        gl.Uniform1f(_uLineOffZ, 0);
        LineModel(gl, SimulationScene.IdentityMatrix);
        gl.Disable(Blend);
        gl.Uniform1f(_uLineA, 1f); // trajetória e eixos seguem opacos

        // Trajetória; o rápido que encostou no material vai por último, por cima de tudo
        foreach (SceneLinesState lines in snapshot.Lines.OrderBy(l => l.Role is SceneRole.RapidInMaterial or SceneRole.CurrentPath or SceneRole.Axis or SceneRole.Highlight))
        {
            bool visible = lines.Role switch
            {
                SceneRole.FeedPath or SceneRole.EntryPath => ShowPath,
                SceneRole.RapidPath => ShowPath && ShowRapids,
                _ => true,
            };
            if (!visible || lines.Positions.Length == 0)
            {
                continue;
            }

            GpuLines gpu = UploadLines(gl, lines);
            LineModel(gl, SceneSnapshot.RotatesWithTable(lines.Role) ? snapshot.PartMatrix : SimulationScene.IdentityMatrix);
            // as setas do zero também: elas saem do canto do desenho e ficariam sob o contorno da peça
            bool onTop = lines.Role is SceneRole.RapidInMaterial or SceneRole.CurrentPath or SceneRole.Axis or SceneRole.Highlight;
            if (onTop)
            {
                gl.Disable(DepthTest);
            }

            gl.Uniform1f(_uLineR, ((lines.Color >> 16) & 0xFF) / 255f);
            gl.Uniform1f(_uLineG, ((lines.Color >> 8) & 0xFF) / 255f);
            gl.Uniform1f(_uLineB, (lines.Color & 0xFF) / 255f);
            // a entrada fica por cima do rápido que volta pela mesma linha (furação)
            gl.Uniform1f(_uLineLift, lines.Role == SceneRole.EntryPath ? 0.0012f : 0.0006f);
            gl.BindVertexArray(gpu.Vao);
            bool follows = PathFollowsTool && snapshot.ExecutedMoves >= 0 && lines.Role is SceneRole.FeedPath or SceneRole.RapidPath;
            gl.DrawArrays(Lines, 0, follows ? lines.SegmentsBefore(snapshot.ExecutedMoves) * 2 : gpu.Count);
            if (onTop)
            {
                gl.Enable(DepthTest);
            }
        }

        gl.BindVertexArray(0);
    }

    // Matriz do modelo do programa de linhas (gira a peça com a mesa; identidade para o resto)
    private unsafe void LineModel(GlInterface gl, float[] matrix)
    {
        fixed (float* m = matrix)
        {
            gl.UniformMatrix4fv(_uLineModel, 1, false, m);
        }
    }

    // Degradê vertical (cores do Core, um só lugar para o desktop e a web)
    private void DrawBackground(GlInterface gl)
    {
        uint top = SceneBackground.Top(LightTheme);
        uint bottom = SceneBackground.Bottom(LightTheme);
        gl.Disable(DepthTest);
        gl.UseProgram(_bgProgram);
        gl.Uniform1f(_uBgTopR, ((top >> 16) & 0xFF) / 255f);
        gl.Uniform1f(_uBgTopG, ((top >> 8) & 0xFF) / 255f);
        gl.Uniform1f(_uBgTopB, (top & 0xFF) / 255f);
        gl.Uniform1f(_uBgBottomR, ((bottom >> 16) & 0xFF) / 255f);
        gl.Uniform1f(_uBgBottomG, ((bottom >> 8) & 0xFF) / 255f);
        gl.Uniform1f(_uBgBottomB, (bottom & 0xFF) / 255f);
        gl.BindVertexArray(_bgVao);
        gl.DrawArrays(Triangles, 0, 3);
        gl.BindVertexArray(0);
        gl.Enable(DepthTest);
    }

    // Envia as malhas novas ou trocadas e apaga as que saíram da cena
    private unsafe void SyncMeshes(GlInterface gl, SceneSnapshot snapshot)
    {
        var alive = new HashSet<string>();
        foreach (SceneObjectState o in snapshot.Objects)
        {
            alive.Add(o.Id);
            if (_meshes.TryGetValue(o.Id, out GpuMesh? gpu) && gpu.Version == o.Version && ReferenceEquals(gpu.Source, o.Mesh))
            {
                continue;
            }

            if (gpu is null)
            {
                gpu = new GpuMesh
                {
                    Vao = gl.GenVertexArray(),
                    Positions = gl.GenBuffer(),
                    Normals = gl.GenBuffer(),
                    Colors = gl.GenBuffer(),
                    Indices = gl.GenBuffer(),
                    EdgeVao = gl.GenVertexArray(),
                    EdgeBuffer = gl.GenBuffer(),
                };
                _meshes[o.Id] = gpu;
            }

            gl.BindVertexArray(gpu.Vao);
            Upload(gl, gpu.Positions, 0, o.Mesh.Positions);
            Upload(gl, gpu.Normals, 1, o.Mesh.Normals);
            Upload(gl, gpu.Colors, 2, o.Mesh.Colors);
            gl.BindBuffer(ElementArrayBuffer, gpu.Indices);
            fixed (int* p = o.Mesh.Indices)
            {
                gl.BufferData(ElementArrayBuffer, (IntPtr)(o.Mesh.IndexCount * 4), (IntPtr)p, StaticDraw);
            }

            ReadOnlySpan<float> edges = o.Mesh.Edges;
            gl.BindVertexArray(gpu.EdgeVao);
            Upload(gl, gpu.EdgeBuffer, 0, edges);
            gpu.EdgeCount = edges.Length / 3;
            gpu.IndexCount = o.Mesh.IndexCount;
            gpu.Version = o.Version;
            gpu.Source = o.Mesh;
        }

        foreach (string id in _meshes.Keys.Where(id => !alive.Contains(id)).ToList())
        {
            Release(gl, _meshes[id]);
            _meshes.Remove(id);
        }
    }

    private unsafe GpuLines UploadLines(GlInterface gl, SceneLinesState lines)
    {
        if (!_lines.TryGetValue(lines.Role, out GpuLines? gpu))
        {
            gpu = new GpuLines { Vao = gl.GenVertexArray(), Buffer = gl.GenBuffer() };
            _lines[lines.Role] = gpu;
        }

        if (!ReferenceEquals(gpu.Source, lines.Positions))
        {
            gl.BindVertexArray(gpu.Vao);
            Upload(gl, gpu.Buffer, 0, lines.Positions);
            gpu.Count = lines.Positions.Length / 3;
            gpu.Source = lines.Positions;
        }

        return gpu;
    }

    private static unsafe void Upload(GlInterface gl, int buffer, int attribute, ReadOnlySpan<float> data)
    {
        gl.BindBuffer(ArrayBuffer, buffer);
        fixed (float* p = data)
        {
            gl.BufferData(ArrayBuffer, (IntPtr)(data.Length * 4), (IntPtr)p, StaticDraw);
        }

        gl.VertexAttribPointer(attribute, 3, Float, 0, 12, IntPtr.Zero);
        gl.EnableVertexAttribArray(attribute);
    }

    private static void Release(GlInterface gl, GpuMesh m)
    {
        gl.DeleteBuffer(m.Positions);
        gl.DeleteBuffer(m.Normals);
        gl.DeleteBuffer(m.Colors);
        gl.DeleteBuffer(m.Indices);
        gl.DeleteVertexArray(m.Vao);
        gl.DeleteBuffer(m.EdgeBuffer);
        gl.DeleteVertexArray(m.EdgeVao);
    }

    private static int Link(GlInterface gl, string header, string vertex, string fragment)
    {
        int vs = gl.CreateShader(VertexShader);
        string? error = gl.CompileShaderAndGetError(vs, header + vertex);
        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException("vertex: " + error);
        int fs = gl.CreateShader(FragmentShader);
        error = gl.CompileShaderAndGetError(fs, header + fragment);
        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException("fragment: " + error);
        int program = gl.CreateProgram();
        gl.AttachShader(program, vs);
        gl.AttachShader(program, fs);
        error = gl.LinkProgramAndGetError(program);
        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException("link: " + error);
        return program;
    }

    // Luz: céu claro em cima e chão escuro embaixo (hemisfério), luz principal de cima por trás do
    // ombro de quem olha e um brilho suave (metal)
    private const string MeshVertex = """
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec3 aNormal;
        layout(location = 2) in vec3 aColor;
        uniform mat4 uMvp;
        uniform mat4 uModel;
        out vec3 vNormal;
        out vec3 vColor;
        out vec3 vWorld;
        void main() {
            vec4 world = uModel * vec4(aPos, 1.0);
            gl_Position = uMvp * world;
            vNormal = mat3(uModel) * aNormal;
            vColor = aColor;
            vWorld = world.xyz;
        }
        """;

    // DESK-3D-01 S3: a mesma receita do web (three.js r169, MeshStandardMaterial): luz de céu (hemisfério,
    // céu branco e chão 0x6a7482, força 1,05, vindo de +Y como o padrão do three) e sol (0,95) por trás do
    // ombro de quem olha; cor do vértice tratada como linear e saída convertida para sRGB, como o web.
    private const string MeshFragment = """
        in vec3 vNormal;
        in vec3 vColor;
        in vec3 vWorld;
        uniform float uEyeX;
        uniform float uEyeY;
        uniform float uEyeZ;
        uniform float uSunX;
        uniform float uSunY;
        uniform float uSunZ;
        uniform float uMetal;
        uniform float uRough;
        uniform float uOpacity;
        out vec4 fragColor;
        const float PI = 3.14159265;
        vec3 toSrgb(vec3 c) {
            c = clamp(c, 0.0, 1.0);
            return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c));
        }
        void main() {
            vec3 n = normalize(vNormal);
            vec3 v = normalize(vec3(uEyeX, uEyeY, uEyeZ) - vWorld);
            if (dot(n, v) < 0.0) n = -n; // face de trás (corte em seção): acende como a da frente
            vec3 l = normalize(vec3(uSunX, uSunY, uSunZ));
            vec3 diffuse = vColor * (1.0 - uMetal);
            vec3 ground = vec3(0.1441, 0.1779, 0.2232); // 0x6a7482 em linear
            vec3 sky = mix(ground, vec3(1.0), 0.5 * n.y + 0.5) * 1.05;
            float nl = max(dot(n, l), 0.0);
            // 1,6: medido no PC do Igor (PROGRAMAT1, Frente, cores fortes): sem ele o .exe saía ~20% mais
            // escuro que o web na mesma vista (azul 102 contra 125 a 150 em sRGB)
            vec3 color = diffuse * (0.95 * nl + sky) / PI * 1.6;
            // brilho do sol (GGX simplificado, Schlick): fraco no fosco, mais nítido na ferramenta
            vec3 h = normalize(l + v);
            float a = uRough * uRough;
            float nh = max(dot(n, h), 0.0);
            float d = a * a / (PI * pow(nh * nh * (a * a - 1.0) + 1.0, 2.0));
            vec3 f0 = mix(vec3(0.04), vColor, uMetal);
            vec3 f = f0 + (1.0 - f0) * pow(1.0 - max(dot(h, v), 0.0), 5.0);
            color += f * d * 0.25 * 0.95 * nl;
            fragColor = vec4(toSrgb(color), uOpacity);
        }
        """;

    private const string BackgroundVertex = """
        out float vT;
        void main() {
            vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
            vT = p.y;
            gl_Position = vec4(p * 2.0 - 1.0, 1.0, 1.0);
        }
        """;

    private const string BackgroundFragment = """
        in float vT;
        uniform float uTopR;
        uniform float uTopG;
        uniform float uTopB;
        uniform float uBottomR;
        uniform float uBottomG;
        uniform float uBottomB;
        out vec4 fragColor;
        void main() {
            fragColor = vec4(mix(vec3(uBottomR, uBottomG, uBottomB), vec3(uTopR, uTopG, uTopB), clamp(vT, 0.0, 1.0)), 1.0);
        }
        """;

    private const string LineVertex = """
        layout(location = 0) in vec3 aPos;
        uniform mat4 uMvp;
        uniform float uLift;
        uniform float uOffX;
        uniform float uOffY;
        uniform float uOffZ;
        uniform mat4 uModel;
        void main() {
            gl_Position = uMvp * (uModel * vec4(aPos + vec3(uOffX, uOffY, uOffZ), 1.0));
            gl_Position.z -= uLift * gl_Position.w; // um pouco à frente da superfície (não some no corte)
        }
        """;

    private const string LineFragment = """
        uniform float uR;
        uniform float uG;
        uniform float uB;
        uniform float uA;
        out vec4 fragColor;
        void main() { fragColor = vec4(uR, uG, uB, uA); }
        """;

    // ── Mouse ──

    /// <summary>
    /// A imagem vem toda da placa de vídeo e o Avalonia só entrega o mouse a quem desenha algo
    /// próprio: sem isto, clique, arraste e roda passam direto pelo 3D numa placa de vídeo real.
    /// </summary>
    public bool HitTest(Point point) => IsVisible && new Rect(Bounds.Size).Contains(point);


    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerPointProperties props = e.GetCurrentPoint(this).Properties;
        _panning = props.IsRightButtonPressed || props.IsMiddleButtonPressed;
        _drag = e.GetPosition(this);
        _pressedAt = _drag.Value;
        _moved = false;
        Hover(null);
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag is not { } from)
        {
            if (_hoverTimer?.IsEnabled != true)
            {
                Hover(e.GetPosition(this));
            }

            _hoverAt = e.GetPosition(this);
            return;
        }

        Point to = e.GetPosition(this);
        if (Math.Abs(to.X - _pressedAt.X) + Math.Abs(to.Y - _pressedAt.Y) > 4)
        {
            _moved = true;
        }

        double dx = to.X - from.X, dy = to.Y - from.Y;
        if (_panning || Orthographic)
        {
            double mmPerPixel = 2 * Camera.Distance * Math.Tan(Camera.FieldOfView * Math.PI / 360) / Math.Max(1, Bounds.Height);
            Camera = Camera.Pan(-dx * mmPerPixel, dy * mmPerPixel);
        }
        else
        {
            Camera = Camera.Orbit(-dx * 0.4, dy * 0.4);
        }

        _drag = to;
        RequestNextFrameRendering();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        bool click = _drag is not null && !_moved && !_panning;
        bool menu = _drag is not null && !_moved && e.InitialPressMouseButton == MouseButton.Right;
        _drag = null;
        e.Pointer.Capture(null);
        if (click)
        {
            Point at = e.GetPosition(this);
            (Point3 origin, Point3 direction, double tolerance) = RayAt(at.X, at.Y);
            SceneClicked?.Invoke(this, new SceneClickEventArgs(origin, direction, tolerance, e.KeyModifiers.HasFlag(KeyModifiers.Control), at) { Shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift) });
        }
        else if (menu)
        {
            MenuRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Raio do olho pelo ponto da tela e tolerância angular de ~6 pixels (radianos).</summary>
    public (Point3 Origin, Point3 Direction, double Tolerance) RayAt(double x, double y)
    {
        double width = Math.Max(1, Bounds.Width), height = Math.Max(1, Bounds.Height);
        double tan = Math.Tan(Camera.FieldOfView * Math.PI / 360);
        double nx = ((x / width) * 2) - 1, ny = 1 - ((y / height) * 2);
        (Point3 right, Point3 up, Point3 back) = Camera.Axes();
        double kx = nx * tan * (width / height), ky = ny * tan;
        if (Orthographic)
        {
            // Sem perspectiva: raios paralelos, saindo do ponto da tela no plano do olho
            double half = Camera.OrthographicHalfHeight;
            Point3 e = EyePoint;
            double ox = nx * half * (width / height), oy = ny * half;
            var origin = new Point3(e.X + right.X * ox + up.X * oy, e.Y + right.Y * ox + up.Y * oy, e.Z + right.Z * ox + up.Z * oy);
            // tolerância: os mesmos ~6 pixels, vistos do olho recuado (o clique mede ângulo a partir da origem)
            double reach = Math.Max(1e-6, Math.Sqrt(Math.Pow(e.X - Camera.Target.X, 2) + Math.Pow(e.Y - Camera.Target.Y, 2) + Math.Pow(e.Z - Camera.Target.Z, 2)));
            return (origin, new Point3(-back.X, -back.Y, -back.Z), 6 * 2 * half / height / reach);
        }

        double dx = (right.X * kx) + (up.X * ky) - back.X;
        double dy = (right.Y * kx) + (up.Y * ky) - back.Y;
        double dz = (right.Z * kx) + (up.Z * ky) - back.Z;
        double len = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        return (Camera.Eye, new Point3(dx / len, dy / len, dz / len), 6 * 2 * tan / height);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Camera = Camera.Zoom(Math.Pow(1.15, -e.Delta.Y));
        RequestNextFrameRendering();
        e.Handled = true;
    }
}

/// <summary>Clique na tela 3D: raio (origem e direção unitária), tolerância angular, se Ctrl estava apertado e o ponto na vista.</summary>
public sealed class SceneClickEventArgs(Point3 origin, Point3 direction, double tolerance, bool additive, Point screen = default) : EventArgs
{
    /// <summary>Ponto do clique em coordenadas da vista 3D (para abrir o menu da face perto dele).</summary>
    public Point Screen { get; } = screen;

    public Point3 Origin { get; } = origin;

    public Point3 Direction { get; } = direction;

    public double Tolerance { get; } = tolerance;

    public bool Additive { get; } = additive;

    /// <summary>Shift apertado: no Inspecionar, mede a distância até a geometria de antes.</summary>
    public bool Shift { get; init; }
}
