using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using Avalonia.Browser;
using Avalonia.Controls;
using Avalonia.Platform;
using CncStudio.Core.Geometry;
using CncStudio.Core.Rendering;
using CncStudio.Core.Scene;

namespace CncStudio.Web;

/// <summary>Funções do wwwroot/scene3d.js (motor 3D com three.js).</summary>
internal static partial class Scene3DInterop
{
    private const string Module = "scene3d";
    private static Task? _loading;

    /// <summary>Carrega o motor 3D só na primeira vez que a vista 3D é aberta (download menor no início).</summary>
    public static Task LoadAsync() => _loading ??= JSHost.ImportAsync(Module, "../scene3d.js");

    [JSImport("create", Module)]
    public static partial JSObject Create();

    [JSImport("setMesh", Module)]
    public static partial void SetMesh(JSObject host, string id, string role,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> positions,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> normals,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> colors,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> indices);

    [JSImport("setEdges", Module)]
    public static partial void SetEdges(JSObject host, string id, [JSMarshalAs<JSType.MemoryView>] Span<byte> positions, int color);

    [JSImport("placeMesh", Module)]
    public static partial void PlaceMesh(JSObject host, string id, double x, double y, double z, bool visible);

    [JSImport("setPartMatrix", Module)]
    public static partial void SetPartMatrix(JSObject host, [JSMarshalAs<JSType.MemoryView>] Span<byte> matrix);

    [JSImport("removeMesh", Module)]
    public static partial void RemoveMesh(JSObject host, string id);

    [JSImport("setLines", Module)]
    public static partial void SetLines(JSObject host, string role,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> positions, int color, bool visible, bool onTop);

    [JSImport("setCamera", Module)]
    public static partial void SetCamera(JSObject host, double tx, double ty, double tz, double distance, double azimuth, double elevation, double fov, bool ortho);

    [JSImport("getCamera", Module)]
    public static partial string GetCamera(JSObject host);

    [JSImport("setBackground", Module)]
    public static partial void SetBackground(JSObject host, int top, int bottom);

    [JSImport("setMaterialOpacity", Module)]
    public static partial void SetMaterialOpacity(JSObject host, double opacity);

    [JSImport("info", Module)]
    public static partial string Info(JSObject host);

    [JSImport("dispose", Module)]
    public static partial void Dispose(JSObject host);

    [JSImport("onSimBar", Module)]
    public static partial void OnSimBar(JSObject host,
        [JSMarshalAs<JSType.Function<JSType.String, JSType.Number>>] Action<string, double> handler);

    [JSImport("setSimBar", Module)]
    public static partial void SetSimBar(JSObject host, bool playing, int value, int max, string speedText, string countText);

    [JSImport("setSeekBalloon", Module)]
    public static partial void SetSeekBalloon(JSObject host, string title, string code);

    [JSImport("setDimensions", Module)]
    public static partial void SetDimensions(JSObject host, string json);

    [JSImport("setSimBarInfo", Module)]
    public static partial void SetSimBarInfo(JSObject host, string json);

    [JSImport("setSimBarVisible", Module)]
    public static partial void SetSimBarVisible(JSObject host, bool visible);

    [JSImport("setGraphTools", Module)]
    public static partial void SetGraphTools(JSObject host, string json);
}

/// <summary>
/// Vista 3D da simulação na web: um div do navegador (com o three.js) encaixado no layout do
/// Avalonia. Recebe uma <see cref="SimulationScene"/> e envia à placa de vídeo só o que mudou.
/// Por ser um elemento do navegador, nada do Avalonia pode ser desenhado por cima dele.
/// </summary>
internal sealed class Scene3DView : NativeControlHost
{
    private JSObject? _host;
    private SimulationScene? _scene;
    private readonly Dictionary<string, (int Version, SceneObject Object)> _sent = [];
    private readonly Dictionary<string, (Point3 Offset, bool Visible)> _placed = [];
    private readonly Dictionary<SceneRole, (float[] Positions, bool Visible)> _sentLines = [];
    private bool _light;
    private bool _lightBackground;
    private bool _showRapids = true;
    private bool _showPath;   // a trajetória inteira fica escondida por padrão: só o trecho atual aparece
    private bool _fitPending = true;
    private float _sentOpacity = 1f;
    private float[]? _sentPart;

    // Barra da simulação flutuante (HTML dentro do div do 3D): comandos que voltam e último estado enviado
    private Action<string, double>? _barHandler;
    private (bool Playing, int Value, int Max, string Speed, string Count) _barState = (false, 0, 1, "10×", "");
    private bool _barVisible;
    private string _dimensions = "";
    private string _graphTools = "";

    /// <summary>WEB-GRAFICO-02: botões soltos no canto do 3D (Setup, Ajustar, vistas), em JSON; vazio esconde.</summary>
    public string GraphTools
    {
        get => _graphTools;
        set
        {
            if (value == _graphTools)
            {
                return;
            }

            _graphTools = value ?? "";
            if (_host is { } host)
            {
                Scene3DInterop.SetGraphTools(host, _graphTools);
            }
        }
    }

    /// <summary>Largura (px) que o Ajustar deixa livre de cada lado, para a peça não ficar sob os botões soltos.</summary>
    public double FitReserve { get; set; }

    /// <summary>WEB-FERR-DESENHO-01: cotas do bruto (JSON de <see cref="StockDimensions"/>); aparecem junto com a cena.</summary>
    public string Dimensions
    {
        get => _dimensions;
        set
        {
            _dimensions = value ?? "";
            PushDimensions();
        }
    }

    private void PushDimensions()
    {
        if (_host is { } host)
        {
            Scene3DInterop.SetDimensions(host, _scene is null ? "" : _dimensions);
        }
    }

    /// <summary>Recebe os comandos da barra flutuante: start, back, play, step, end, seek (valor = passo), slower, faster.</summary>
    public Action<string, double>? SimBarCommand
    {
        get => _barHandler;
        set
        {
            _barHandler = value;
            PushBar();
        }
    }

    /// <summary>Mostra a barra flutuante (só quando o 3D ocupa a área toda).</summary>
    public bool SimBarVisible
    {
        get => _barVisible;
        set
        {
            _barVisible = value;
            PushBar();
        }
    }

    private string _barInfo = "";

    /// <summary>WEB-SIM-BARRA-01: textos e marcas da barra (JSON montado pelo MainView).</summary>
    public string SimBarInfo
    {
        get => _barInfo;
        set
        {
            if (value == _barInfo)
            {
                return;
            }

            _barInfo = value ?? "";
            if (_host is { } host)
            {
                Scene3DInterop.SetSimBarInfo(host, _barInfo);
            }
        }
    }

    /// <summary>
    /// Atualiza o estado da barra: reproduzindo, posição e total (SIM-FLUIDO-01: em ms de máquina), velocidade
    /// e o texto ao lado da linha do tempo ("tempo / total"). Só vai ao navegador quando muda.
    /// </summary>
    public void UpdateSimBar(bool playing, int value, int max, string speed, string count)
    {
        var state = (playing, value, max, speed, count);
        if (state == _barState)
        {
            return;
        }

        _barState = state;
        if (_host is { } host)
        {
            Scene3DInterop.SetSimBar(host, playing, value, max, speed, count);
        }
    }

    /// <summary>SIM-FLUIDO-01: balão acima do dedo ao arrastar a barra (título vazio esconde).</summary>
    public void SetSeekBalloon(string title, string code)
    {
        if (_host is { } host)
        {
            Scene3DInterop.SetSeekBalloon(host, title, code);
        }
    }

    private void PushBar()
    {
        if (_host is not { } host)
        {
            return;
        }

        if (_barHandler is { } handler)
        {
            Scene3DInterop.OnSimBar(host, handler);
        }

        Scene3DInterop.SetSimBar(host, _barState.Playing, _barState.Value, _barState.Max, _barState.Speed, _barState.Count);
        Scene3DInterop.SetSimBarInfo(host, _barInfo);
        Scene3DInterop.SetSimBarVisible(host, _barVisible);
    }

    /// <summary>True depois que o div do three.js foi criado (o motor já foi carregado).</summary>
    public bool IsReady => _host is not null;

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        _host = Scene3DInterop.Create();
        _sentOpacity = 1f;
        _sentPart = null;
        PushBackground(_host);
        _sent.Clear();
        _placed.Clear();
        _sentLines.Clear();
        Sync();
        PushBar();
        PushDimensions();
        Scene3DInterop.SetGraphTools(_host, _graphTools);
        return new JSObjectControlHandle(_host);
    }

    protected override void DestroyNativeControlCore(IPlatformHandle control)
    {
        if (_host is { } host)
        {
            Scene3DInterop.Dispose(host);
        }

        _host = null;
        _sent.Clear();
        _placed.Clear();
        _sentLines.Clear();
        base.DestroyNativeControlCore(control);
    }

    /// <summary>Cena a desenhar (null limpa). Uma cena nova é enquadrada inteira.</summary>
    public void SetScene(SimulationScene? scene)
    {
        if (_host is { } host)
        {
            foreach (string id in _sent.Keys)
            {
                Scene3DInterop.RemoveMesh(host, id);
            }
        }

        _sent.Clear();
        _placed.Clear();
        _sentLines.Clear();
        _scene = scene;
        _fitPending = true;
        Sync();
        SyncLines();
        PushDimensions();
    }

    public bool LightTheme
    {
        get => _light;
        set
        {
            _light = value;
            ApplyBackground();
        }
    }

    /// <summary>Fundo claro só no 3D (opção do menu), independente do tema do app.</summary>
    public bool LightBackground
    {
        get => _lightBackground;
        set
        {
            _lightBackground = value;
            ApplyBackground();
        }
    }

    private void ApplyBackground()
    {
        if (_host is { } host)
        {
            PushBackground(host);
        }
    }

    // Degradê do Core (as mesmas cores do desktop)
    private void PushBackground(JSObject host)
    {
        bool light = _light || _lightBackground;
        Scene3DInterop.SetBackground(host, (int)SceneBackground.Top(light), (int)SceneBackground.Bottom(light));
    }

    public bool ShowRapids
    {
        get => _showRapids;
        set
        {
            _showRapids = value;
            SyncLines();
        }
    }

    public bool ShowPath
    {
        get => _showPath;
        set
        {
            _showPath = value;
            SyncLines();
        }
    }

    /// <summary>Enquadra a cena na vista pronta dada (botões Iso, Topo, Frente, Lado e "Ajustar").</summary>
    public void Fit(SceneView view)
    {
        if (_scene is null)
        {
            return;
        }

        double aspect = Bounds.Height > 1 ? Math.Max(1, Bounds.Width - 2 * FitReserve) / Bounds.Height : 1;
        _scene.Fit(view, aspect);
        // VISTA-ORTO-01: só a ISO fica em perspectiva e gira; Topo, Frente e Lado são ortográficas (sem girar)
        _ortho = view != SceneView.Isometric;
        PushCamera();
    }

    /// <summary>
    /// Envia o que mudou na cena: malhas trocadas (pela versão), posição da ferramenta e visibilidade.
    /// Chamado a cada quadro pela tela; quando nada mudou, não faz nada.
    /// </summary>
    /// <summary>SIM-FLUIDO-01 S0: bytes de malha e de linhas enviados ao navegador (para a medida).</summary>
    public long BytesSent { get; private set; }

    public void Sync()
    {
        if (_host is not { } host || _scene is not { } scene)
        {
            return;
        }

        foreach (SceneObject o in scene.Objects)
        {
            if (!_sent.TryGetValue(o.Id, out var sent) || sent.Version != o.Version || !ReferenceEquals(sent.Object, o))
            {
                SolidMesh mesh = o.Mesh;
                ReadOnlySpan<float> edges = mesh.Edges;
                BytesSent += (long)mesh.Positions.Length * 3 * 4 + mesh.Indices.Length * 4L + edges.Length * 4L;
                Scene3DInterop.SetMesh(host, o.Id, o.Role.ToString(),
                    Writable(MemoryMarshal.AsBytes(mesh.Positions)),
                    Writable(MemoryMarshal.AsBytes(mesh.Normals)),
                    Writable(MemoryMarshal.AsBytes(mesh.Colors)),
                    Writable(MemoryMarshal.AsBytes(mesh.Indices)));
                Scene3DInterop.SetEdges(host, o.Id, Writable(MemoryMarshal.AsBytes(edges)), (int)scene.Palette.Edge);
                _sent[o.Id] = (o.Version, o);
                _placed.Remove(o.Id);
            }

            bool visible = o.Visible && o.Mesh.VertexCount > 0;
            if (!_placed.TryGetValue(o.Id, out var placed) || placed.Offset != o.Offset || placed.Visible != visible)
            {
                Scene3DInterop.PlaceMesh(host, o.Id, o.Offset.X, o.Offset.Y, o.Offset.Z, visible);
                _placed[o.Id] = (o.Offset, visible);
            }
        }

        // Posição da mesa (4º eixo): só vai ao navegador quando muda
        if (_sentPart is null || !_sentPart.AsSpan().SequenceEqual(scene.PartMatrix))
        {
            _sentPart = [.. scene.PartMatrix];
            Scene3DInterop.SetPartMatrix(host, MemoryMarshal.AsBytes(_sentPart.AsSpan()).ToArray());
        }

        // Material transparente (opção "Ver"): só vai ao navegador quando muda
        float opacity = scene.TransparentMaterial ? SimulationScene.TransparentOpacity : 1f;
        if (opacity != _sentOpacity)
        {
            _sentOpacity = opacity;
            Scene3DInterop.SetMaterialOpacity(host, opacity);
        }

        if (_fitPending && Bounds.Width > 1)
        {
            _fitPending = false;
            Fit(SceneView.Isometric);
        }
    }

    /// <summary>
    /// Reenvia as linhas da trajetória (mudam quando aparece um rápido no material e a cada novo
    /// trecho em execução). Só vai ao navegador o que mudou desde o último envio.
    /// </summary>
    /// <summary>
    /// S5: o interop pede Span (gravável), mas o navegador só copia (slice) — passar a própria memória evita uma
    /// cópia inteira da malha a cada envio.
    /// </summary>
    private static Span<byte> Writable(ReadOnlySpan<byte> span) =>
        MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(span), span.Length);

    public void SyncLines()
    {
        if (_host is not { } host || _scene is not { } scene)
        {
            return;
        }

        foreach (SceneLines lines in scene.Lines)
        {
            float[] positions = lines.PositionArray;
            bool visible = lines.Role switch
            {
                SceneRole.FeedPath => _showPath,
                SceneRole.RapidPath => _showPath && _showRapids,
                _ => true, // rápido no material e trecho atual: sempre à vista
            };
            if (_sentLines.TryGetValue(lines.Role, out var sent) && ReferenceEquals(sent.Positions, positions) && sent.Visible == visible)
            {
                continue;
            }

            _sentLines[lines.Role] = (positions, visible);
            BytesSent += positions.Length * 4L;
            Scene3DInterop.SetLines(host, lines.Role.ToString(), MemoryMarshal.AsBytes(positions.AsSpan()).ToArray(),
                (int)scene.Palette.Of(lines.Role), visible, lines.Role is SceneRole.RapidInMaterial or SceneRole.CurrentPath);
        }
    }

    /// <summary>Placa de vídeo e triângulos desenhados (para o rodapé de diagnóstico).</summary>
    public string Info() => _host is { } host ? Scene3DInterop.Info(host) : "";

    private void PushCamera()
    {
        if (_host is not { } host || _scene is null)
        {
            return;
        }

        SceneCamera c = _scene.Camera;
        Scene3DInterop.SetCamera(host, c.Target.X, c.Target.Y, c.Target.Z, c.Distance, c.Azimuth, c.Elevation, c.FieldOfView, _ortho);
    }

    /// <summary>VISTA-ORTO-01: vista plana (Topo, Frente, Lado) desenhada sem perspectiva.</summary>
    private bool _ortho;
}
