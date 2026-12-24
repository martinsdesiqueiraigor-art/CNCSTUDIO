using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-SOBRA-01: a sobra de material na tela. O Core (<see cref="CamLeftover"/>) calcula fora da tela, junto com o bruto por operação;
/// aqui ficam a vista "Ver sobra" do 3D, as linhas do Validar com o mínimo e a aba Verificação. Só mostra: nada vai para o G-code.
/// </summary>
public partial class JobView
{
    /// <summary>Selo de sobra na árvore; no meio do programa ela é esperada e não conta como aviso da operação.</summary>
    internal const string LeftoverBadge = "sobra";

    /// <summary>Sobra do trabalho: o cálculo, o fim do programa e o resumo depois de cada operação (null sem estado do bruto).</summary>
    private sealed record LeftoverOfJob(CamLeftover Source, CamLeftoverResult? End, IReadOnlyList<(double Volume, double Height)?> After, bool TopOnly)
    {
        /// <summary>Roda fora da tela, com o material reservado (lock), como o resumo da comparação.</summary>
        public static LeftoverOfJob Create(CamStockTimeline timeline, CamJob job, CamStockCompare compare)
        {
            CamLeftover source = CamLeftover.Create(timeline, job, compare);
            var after = new (double, double)?[timeline.States.Count];
            CamLeftoverResult? end = null;
            for (int i = 0; i < after.Length; i++)
            {
                if (timeline.States[i].Status == CamStockStatus.Ready && source.After(i) is { } result)
                {
                    after[i] = (result.Volume, result.Height);
                    end = result;
                }
            }

            return new LeftoverOfJob(source, end, after, timeline.UsesVoxels);
        }
    }

    private LeftoverOfJob? _leftover;
    private CamLeftoverResult? _leftoverShown;
    private bool _leftoverOn;

    /// <summary>"Ver no 3D" mostra o fim do programa; aqui fica o que a aba Verificação mostrava antes, para voltar.</summary>
    private CompareView? _leftoverJump;

    private void SetLeftoverView(bool on)
    {
        if (on == _leftoverOn)
        {
            return;
        }

        _leftoverOn = on;
        if (!on)
        {
            ForgetLeftoverJump();
        }

        Scene3D.LeftoverMode = on;
        SyncCompareToggle();
        UpdateStockScene();
    }

    private void ForgetLeftoverJump()
    {
        if (_leftoverJump is { } before)
        {
            _compareView = before;
            _leftoverJump = null;
        }
    }

    /// <summary>Liga "Ver sobra" e leva a câmera até a sobra. <paramref name="end"/>: no fim do programa, qualquer que seja a operação escolhida.</summary>
    private void ShowLeftover(LeftoverRegion region, bool end)
    {
        View3DButton.IsChecked = true;
        if (end)
        {
            Scene3D.ChooseStep(StockStep.After);
            _leftoverJump ??= _compareView;
            _compareView = CompareView.Final;
        }

        SetLeftoverView(true);
        UpdateStockScene();
        Point3 zero = CamJobZero.Position(_job) ?? default;
        double x = ((region.MinX + region.MaxX) / 2) + zero.X, y = ((region.MinY + region.MaxY) / 2) + zero.Y, z = ((region.MinZ + region.MaxZ) / 2) + zero.Z;
        // folga em volta, para dar para ver onde fica na peça
        double half = Math.Max(5, 0.8 * Math.Max(region.MaxX - region.MinX, region.MaxY - region.MinY));
        Scene3D.LookAt(new Bounds3(new Point3(x - half, y - half, z - (half / 4)), new Point3(x + half, y + half, z + (half / 4))));
    }

    /// <summary>
    /// Cores e resultado para o 3D, calculados fora da tela. O material é montado primeiro, com o instantâneo de <paramref name="index"/>;
    /// a sobra usa o mesmo. Fora de "Ver sobra" (<paramref name="view"/>), só o corte além da peça é pintado. Um cálculo de cada vez por bruto.
    /// </summary>
    private static (IReadOnlyList<SceneObjectState>? Material, CamLeftoverScene? Overlay, CamLeftoverResult? Result) MaterialAndLeftover(
        CamStockTimeline timeline, CamLeftover? leftover, int index, bool view)
    {
        lock (timeline)
        {
            IReadOnlyList<SceneObjectState>? material = MaterialAfter(timeline, index);
            CamLeftoverResult? result = material is null ? null : leftover?.After(index);
            return (material, result is null ? null : CamLeftoverScene.Build(result, MillJobSceneView.Linear(CamColors.Leftover),
                MillJobSceneView.Linear(CamColors.ProgrammedStock), MillJobSceneView.Linear(GougeColor), onlyGouge: !view), result);
        }
    }

    // ---------------------------------------------------------------- Validar

    private CamLeftoverCheck LeftoverCheck() => CompareUnavailable() is { } why
        ? new CamLeftoverCheck(null, why)
        : !_stockBusy && _stockProblem is { } problem
            ? new CamLeftoverCheck(null, "Bruto por operação não calculado: " + problem)
        : FreshTimeline is null || _leftover is null
            ? new CamLeftoverCheck(null, "O bruto por operação ainda não terminou de calcular")
            : new CamLeftoverCheck(_leftover.End, null, _leftover.TopOnly);

    /// <summary>" · 1 é de sobra de material" no resumo do Validar.</summary>
    private static string LeftoverSummary(IReadOnlyList<LatheCheckItem> items) =>
        items.Count(i => i.Target == CamJobValidation.LeftoverTarget && i.State == LatheCheckState.Warning) switch
        {
            0 => "",
            1 => " · 1 é de sobra de material",
            int n => $" · {n} são de sobra de material",
        };

    private static TextBlock CheckTitle(string text) => new()
    {
        Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = CamColors.MutedBrush, Margin = new Thickness(0, 6, 0, 0),
    };

    private void AddLeftoverRows(IReadOnlyList<LatheCheckItem> items)
    {
        PropsPanel.Children.Add(CheckTitle("SOBRA DE MATERIAL · FIM DO PROGRAMA"));
        TextBox min = LeftoverMinBox(out Control row);
        PropsPanel.Children.Add(row);
        foreach (LatheCheckItem item in items.Where(CamJobValidation.IsLeftover))
        {
            LeftoverRegion? region = item.Target == CamJobValidation.LeftoverTarget ? _leftover?.End?.Operations.FirstOrDefault(o => o.Operation == item.Operation) : null;
            PropsPanel.Children.Add(region is not null
                ? CamShell.CheckRow(item, () => ShowLeftover(region, end: true), "Ver no 3D")
                : CamShell.CheckRow(item, item.Target == CamJobValidation.LeftoverMinTarget ? () => min.Focus(NavigationMethod.Tab) : null));
        }
    }

    /// <summary>"Avisar sobra acima de [ ] mm": vazio não avisa e nenhum valor é sugerido.</summary>
    private TextBox LeftoverMinBox(out Control row)
    {
        var box = new TextBox { Text = _job.LeftoverMin is { } v0 ? Fmt(v0) : "", Width = 80, MinHeight = 26, Padding = new Thickness(6, 3), Watermark = "digite", FontSize = 12 };
        var error = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = UiKit.Status("bad").Fg, IsVisible = false };
        void Commit()
        {
            string typed = (box.Text ?? "").Trim();
            double? v = CamJobStock.ParseTyped(typed);
            if (typed.Length > 0 && v is not > 0)
            {
                error.Text = $"\"{typed}\" não vale: digite uma altura em mm maior que zero, ou deixe vazio.";
                error.IsVisible = true;
                return;
            }

            error.IsVisible = false;
            if (v != _job.LeftoverMin)
            {
                _job.LeftoverMin = v;
                // refeito depois do evento: o painel some com o campo que ainda está perdendo o foco
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    ShowWarnings(); // muda o que é para conferir em todo lugar
                    if (_validarOpen)
                    {
                        BuildProps();
                    }
                });
            }
        }

        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
            }
        };
        ToolTip.SetTip(box, "Altura de sobra, em mm, a partir da qual o Validar avisa. Fica salva no trabalho e não muda o G-code.");
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 6 };
        line.Children.Add(new TextBlock { Text = "Avisar sobra acima de", FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(box, 1);
        line.Children.Add(box);
        var unit = new TextBlock { Text = "mm", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(unit, 2);
        line.Children.Add(unit);
        row = new StackPanel { Spacing = 2, Children = { line, error } };
        return box;
    }

    // ---------------------------------------------------------------- aba Verificação

    /// <summary>Números da sobra depois da operação <paramref name="index"/> (ou no fim do programa) e as regiões, com "Ver no 3D".</summary>
    private void FillLeftoverTab(int index, StackPanel panel)
    {
        if (_leftoverShown is not { } r)
        {
            panel.Children.Add(new TextBlock
            {
                Text = _job.Operations.ElementAtOrDefault(index)?.Enabled == false
                    ? "Operação desligada: o bruto passa igual."
                    : "Esta operação não tem bruto calculado: veja o estado dela na árvore.",
                FontSize = 12, Opacity = 0.8, TextWrapping = TextWrapping.Wrap,
            });
            panel.Children.Add(UiKit.StatusNote(CamStockCompare.Disclaimer, "neutral"));
            return;
        }

        // CAM-VOXEL-01: com voxel a comparação é a vista de cima
        if (_stockTimeline?.UsesVoxels == true)
        {
            panel.Children.Add(UiKit.StatusNote(CamStockCompare.VoxelTopOnly, "pending"));
        }

        panel.Children.Add(Line("Sobra", Volume(r.Volume)));
        panel.Children.Add(Line("Maior altura", r.Height.ToString("0.0", Br) + " mm"));
        panel.Children.Add(Line("Corte além da peça", Volume(r.GougeVolume)));
        panel.Children.Add(Line("Fora das operações", Volume(r.OutsideVolume)));

        void Region(string text, string color, bool focused, Action pick)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 2, 0, 0) };
            row.Children.Add(new TextBlock { Text = text, FontSize = 12, Foreground = Brush.Parse(color), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            var show = new Button { Content = focused ? "Esconder" : "Ver no 3D", Padding = new Thickness(8, 2), FontSize = 11, Margin = new Thickness(6, 0, 0, 0) };
            show.Click += (_, _) => pick();
            Grid.SetColumn(show, 1);
            row.Children.Add(show);
            panel.Children.Add(row);
        }

        foreach (LeftoverRegion region in r.Operations)
        {
            Region($"Sobra da op. {region.Operation + 1} · {Volume(region.Volume)} · X {region.MinX:0}…{region.MaxX:0}, Y {region.MinY:0}…{region.MaxY:0}", "#FF8CF0", false,
                () => ShowLeftover(region, end: false));
        }

        CompareRegion[] gouges = [.. r.Compared.Regions.Where(g => g.Kind == CompareCell.Gouge)];
        foreach (CompareRegion region in gouges.Take(6))
        {
            Region($"Além da peça · {Volume(region.Volume)} · X {region.MinX:0}…{region.MaxX:0}, Y {region.MinY:0}…{region.MaxY:0}", "#F5A5A5", _compareFocus == region, () =>
            {
                _compareFocus = _compareFocus == region ? null : region;
                if (_compareFocus is not null)
                {
                    View3DButton.IsChecked = true;
                }

                ShowPartInScene();
                FillCompareTab();
            });
        }

        if (gouges.Length > 6)
        {
            panel.Children.Add(new TextBlock { Text = $"+ {gouges.Length - 6} regiões menores.", FontSize = 11, Opacity = 0.7 });
        }

        if (_compareView == CompareView.Operation && r.Operations.Count > 0)
        {
            panel.Children.Add(UiKit.StatusNote("No meio do programa a sobra é normal: a próxima operação pode tirar. O aviso só vale no fim do programa.", "neutral"));
        }

        panel.Children.Add(UiKit.StatusNote($"Mede a partir de {r.CellSize.ToString("0.00", Br)} mm. " + CamStockCompare.Disclaimer + " Só mostra: nada vai para o arquivo nem para o G-code.", "neutral"));
    }

    private static string Volume(double mm3) => mm3 >= 1000 ? Cm3(mm3) : mm3.ToString("0", Br) + " mm³";
}
