using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CncStudio.Core.Assist;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// ASSIST-FIXAR-01: quadro Morsa da tela Revisar. Os três campos começam vazios; sem nenhum, a fixação segue como antes (só a nota do
/// Trabalho). A conferência avisa e não trava o Aplicar (Igor, 22/12).
/// </summary>
public sealed partial class AssistView
{
    private readonly ComboBox _viseBox = new() { MinWidth = 200, PlaceholderText = "Escolha a morsa…" };
    private readonly ComboBox _viseAxisBox = new() { MinWidth = 90, PlaceholderText = "X ou Y", ItemsSource = new[] { "X", "Y" } };
    private readonly TextBox _viseGripBox = new() { Width = 80 };
    private readonly StackPanel _viseResult = new() { Spacing = 3 };
    private StackPanel? _visePanel;
    private bool _fillingVises;

    /// <summary>Bruto do Trabalho fresa já resolvido; null = não definido ou incompleto.</summary>
    public Func<StockSolid?>? PlanStock { get; set; }

    /// <summary>Escreve a fixação no Trabalho fresa (só chamado quando ela está vazia).</summary>
    public Action<JobFixture>? SetPlanFixture { get; set; }

    /// <summary>ASSIST-FRESA-02: passa ao Trabalho fresa o material e a espessura do bruto informados aqui.</summary>
    public Action<string?, double>? SetPlanStock { get; set; }

    /// <summary>Bloco do bruto do Trabalho, com o topo em Z0, para testar o degrau; null = não definido.</summary>
    private JobStock? PlanStockBox => PlanStock?.Invoke() is { } s && s.MinZ < 0
        ? new JobStock(s.MinX, s.MinY, s.MaxX - s.MinX, s.MaxY - s.MinY, -s.MinZ) : null;

    private ViseEntry? ChosenVise => _viseBox.SelectedItem is string name ? _lib.Vises.FirstOrDefault(v => v.Name == name) : null;

    private ViseAxis? ChosenAxis => _viseAxisBox.SelectedIndex switch { 0 => ViseAxis.X, 1 => ViseAxis.Y, _ => null };

    private double? ViseGrip => double.TryParse((_viseGripBox.Text ?? "").Trim().Replace('.', ','), NumberStyles.Float, Br, out double v) && double.IsFinite(v) && v > 0 ? v : null;

    /// <summary>Fixação a escrever no Trabalho: só com os três campos e a fixação de lá vazia.</summary>
    private JobFixture? ViseFixture() =>
        PlanFixture?.Invoke() is null && ChosenVise is { } vise && ChosenAxis is { } axis && ViseGrip is { } grip ? ViseCheck.Fixture(vise, axis, grip) : null;

    private StackPanel VisePanel()
    {
        if (_visePanel is not null)
        {
            return _visePanel;
        }

        _visePanel = new StackPanel { Spacing = 4 };
        _visePanel.Children.Add(new TextBlock { Text = "Morsa (opcional)", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        _visePanel.Children.Add(Muted("Confere só medidas, com a morsa centrada no bruto e os mordentes encostados nele. Não confere força, calço, corpo da morsa nem suporte da ferramenta. Com grampos, vácuo ou dispositivo, deixe vazio."));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        void Field(string label, Control field)
        {
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
            row.Children.Add(field);
        }

        Field("Morsa", _viseBox);
        Field("Aperto em", _viseAxisBox);
        Field("Pega (mm)", _viseGripBox);
        var clear = new Button { Content = "Limpar", Padding = new Thickness(10, 4) };
        clear.Click += (_, _) => ClearVise();
        row.Children.Add(clear);
        _visePanel.Children.Add(row);
        _visePanel.Children.Add(_viseResult);
        _viseBox.SelectionChanged += (_, _) => RefreshVise();
        _viseAxisBox.SelectionChanged += (_, _) => RefreshVise();
        _viseGripBox.TextChanged += (_, _) => RefreshVise();
        return _visePanel;
    }

    private void ClearVise()
    {
        _viseBox.SelectedIndex = _viseAxisBox.SelectedIndex = -1;
        _viseGripBox.Text = "";
        RefreshVise();
    }

    /// <summary>Relê as morsas da biblioteca (podem ter mudado em Bibliotecas), sem perder a escolhida.</summary>
    private void FillVises()
    {
        var chosen = _viseBox.SelectedItem as string;
        _fillingVises = true;
        _viseBox.ItemsSource = _lib.Vises.Select(v => v.Name).ToList();
        _viseBox.SelectedItem = _lib.Vises.Any(v => v.Name == chosen) ? chosen : null;
        _fillingVises = false;
        RefreshVise();
    }

    private ViseReport? CheckVise()
    {
        bool empty = _viseBox.SelectedIndex < 0 && _viseAxisBox.SelectedIndex < 0 && string.IsNullOrWhiteSpace(_viseGripBox.Text);
        return empty || _plan is not { Ok: true } plan || BuildPlanInput().Input is not { } input ? null
            : ViseCheck.Run(ChosenVise, ChosenAxis, ViseGrip, PlanStock?.Invoke(), plan, input.Contours, _reviewedDepths, _release, _zValues[2]);
    }

    private void RefreshVise()
    {
        if (_fillingVises)
        {
            return;
        }

        _viseResult.Children.Clear();
        if (CheckVise() is not { } report)
        {
            return;
        }

        void Line(string text, string kind) =>
            _viseResult.Children.Add(new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = UiKit.Status(kind).Fg });
        if (report.Missing.Count > 0)
        {
            Line("Para conferir a morsa, falta: " + string.Join("; ", report.Missing) + ".", "pending");
            return;
        }

        foreach (ViseLine line in report.Lines)
        {
            Line((line.Kind switch { "ok" => "✓ ", "bad" => "✕ ", _ => "⚠ " }) + line.Text, line.Kind);
        }

        if (ChosenVise is { Draft: true })
        {
            Line("As medidas desta morsa são rascunho: confira em Bibliotecas.", "pending");
        }

        if (ViseFixture() is not null)
        {
            _viseResult.Children.Add(Muted("Ao aplicar, esta morsa entra na Fixação do Trabalho fresa, que está vazia."));
        }
    }

    /// <summary>Avisos da morsa que acompanham o plano aplicado.</summary>
    private IEnumerable<string> ViseNotes() =>
        CheckVise() is { } report ? report.Lines.Where(l => l.Kind != "ok").Select(l => "Morsa: " + l.Text) : [];
}
