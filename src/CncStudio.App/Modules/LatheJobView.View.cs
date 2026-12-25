using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-TORNO-PADRAO-01: o que cada operação cortou e a trajetória dela, no Perfil e no 3D, com as mesmas cores e a mesma regra da fresa.
/// A conta é do Core (<see cref="LatheStockTimeline"/>), fora da tela.
/// </summary>
public partial class LatheJobView
{
    // operações com o olho aceso (posição na lista). Só tela: não vai para o arquivo nem para o programa.
    private HashSet<int> _pinnedPaths = [];
    private LatheStockTimeline? _timeline;
    private bool _timelineBusy;
    private CancellationTokenSource? _timelineCancel;

    /// <summary>Botões do Perfil e do 3D guardados no config do app.</summary>
    public string ViewOptions
    {
        set
        {
            ViewBar.Options = LatheViewOptions.Parse(value);
            ShowOperations();
        }
    }

    /// <summary>Guarda as escolhas dos botões nas preferências do app.</summary>
    public Action<string>? SaveViewOptions { get; set; }

    private void InitView() => ViewBar.OptionsChanged += (_, o) =>
    {
        SaveViewOptions?.Invoke(o.ToText());
        ShowOperations();
    };

    /// <summary>Cor da operação na árvore, no Perfil e no 3D: é dela e não muda quando troca de lugar.</summary>
    private uint OpColor(int index) => CamColors.OperationColor(index < _job.Operations.Count ? _job.Operations[index].Color ?? index : index);

    /// <summary>Operações com a trajetória na tela: a escolhida e as de olho aceso.</summary>
    private HashSet<int> ShownPaths() => SelectedOp() is { } s ? [.. _pinnedPaths, s] : [.. _pinnedPaths];

    /// <summary>Refaz a conta por operação para o programa atual, em segundo plano; a chamada nova cancela a velha.</summary>
    private async void StartTimeline()
    {
        _timelineCancel?.Cancel();
        _timeline = null;
        _timelineBusy = false;
        if (!_build.Ok || _build.Program.Length == 0)
        {
            return;
        }

        _timelineBusy = true;
        CancellationTokenSource source = _timelineCancel = new CancellationTokenSource();
        CancellationToken cancel = source.Token;
        LatheBuild build = _build;
        LatheJob copy = LatheJobJson.FromJson(LatheJobJson.ToJson(_job)).Job!; // a tela pode mudar o trabalho durante a conta
        try
        {
            LatheStockTimeline? timeline = await Task.Run(() => LatheStockTimeline.Compute(copy, build, cancel), cancel);
            if (!cancel.IsCancellationRequested)
            {
                _timeline = timeline;
                _timelineBusy = false;
                ShowOperations();
            }
        }
        catch (OperationCanceledException)
        {
            // chegou uma versão mais nova
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (!cancel.IsCancellationRequested)
            {
                _timelineBusy = false;
                ShowOperations();
                Errors.Text = "• Trajetória por operação indisponível: " + e.Message;
            }
        }
    }

    /// <summary>Pinta a operação escolhida e mostra a trajetória dela na vista que está aberta.</summary>
    private void ShowOperations()
    {
        foreach ((int index, Avalonia.Controls.Button eye) in _pathEyes)
        {
            CamShell.StylePathEye(eye, _pinnedPaths.Contains(index), SelectedOp() == index);
        }

        ShowOperationsInProfile();
        ShowOperationsIn3D();
    }

    private void ShowOperationsIn3D()
    {
        if (View3DButton.IsChecked != true)
        {
            return;
        }

        // sem operação para mostrar (ou com ela ainda sem programa), o 3D é a peça, para escolher as geometrias
        bool simulated = _timeline is not null && _chosen.Count == 0 && (SelectedOp() is not null || _pinnedPaths.Count > 0 || ViewBar.Options.PaintAll);
        if (!simulated && !(_timelineBusy && SelectedOp() is not null) && _geo.Items.Count > 0)
        {
            ShowPartIn3D();
            return;
        }

        if (_timeline is not { } t)
        {
            bool busy = _timelineBusy;
            Scene3D.ShowStatus(busy ? "Calculando…" : "Abra a peça (STEP, STL ou DXF) no botão do topo para ver o 3D.", keep: busy);
            return;
        }

        LatheViewOptions options = ViewBar.Options;
        HashSet<int> shown = ShownPaths();
        uint[] colors = [.. Enumerable.Range(0, _job.Operations.Count).Select(i => MillJobSceneView.Linear(OpColor(i)))];
        uint part = MillJobSceneView.Linear(CamColors.PartBase);
        string? hint = !options.Path ? "" : shown.Count == 0 ? "Escolha uma operação para ver a trajetória dela."
            : t.Paths.Any(p => shown.Contains(p.Operation)) ? null : "Sem trajetória: operação fora do programa ou que não gerou.";
        Scene3D.Show(t.Scene(SelectedOp(), shown, options, colors, part, MillJobSceneView.Linear(CamColors.PartSection)), hint);
    }

    private void ShowOperationsInProfile()
    {
        if (View3DButton.IsChecked == true)
        {
            return;
        }

        int? selected = SelectedOp();
        uint? color = selected is { } s ? OpColor(s) : null;
        if (_timeline is not { } t)
        {
            Preview.SetOperations(LatheProfileOperations.None, color);
            return;
        }

        LatheViewOptions options = ViewBar.Options;
        HashSet<int> shown = ShownPaths();
        CamOperationPathLines lines = new(t.ZShift);
        foreach (Core.Scene.CamOperationPath p in t.Paths)
        {
            lines.Add(p, options.Path && shown.Contains(p.Operation), options.Rapids);
        }

        var paint = new List<LathePaint>();
        if (options.PaintAll || selected is not null)
        {
            int? which = options.PaintAll ? null : selected;
            paint.AddRange(options.RemovedVolume
                ? t.Areas(which).Select(a => new LathePaint(a.Points, OpColor(a.Operation), true))
                : t.Surfaces(which).Select(x => new LathePaint([x.A, x.B], OpColor(x.Operation), false)));
        }

        Preview.SetOperations(new LatheProfileOperations(paint, lines.Cut, lines.Entry, lines.Rapid, lines.Extent), color);
    }

    /// <summary>Trajetórias do programa (X = raio, Z) como linhas do desenho do perfil, emendando os pedaços seguidos.</summary>
    private sealed class CamOperationPathLines(double zShift)
    {
        public List<IReadOnlyList<Point2>> Cut { get; } = [];

        public List<IReadOnlyList<Point2>> Entry { get; } = [];

        public List<IReadOnlyList<Point2>> Rapid { get; } = [];

        public List<Point2> Extent { get; } = [];

        public void Add(Core.Scene.CamOperationPath path, bool show, bool rapids)
        {
            List<List<Point2>> cut = Lines(path.Cut), entry = Lines(path.Entry);
            Extent.AddRange(cut.Concat(entry).SelectMany(l => l));
            if (show)
            {
                Cut.AddRange(cut);
                Entry.AddRange(entry);
                Rapid.AddRange(rapids ? Lines(path.Rapid) : []);
            }
        }

        private List<List<Point2>> Lines(float[] p)
        {
            var lines = new List<List<Point2>>();
            for (int i = 0; i + 5 < p.Length; i += 6)
            {
                Point2 a = new(p[i + 2] - zShift, p[i]), b = new(p[i + 5] - zShift, p[i + 3]);
                if (lines.Count > 0 && lines[^1][^1].DistanceTo(a) < 1e-6)
                {
                    lines[^1].Add(b);
                }
                else
                {
                    lines.Add([a, b]);
                }
            }

            return lines;
        }
    }
}
