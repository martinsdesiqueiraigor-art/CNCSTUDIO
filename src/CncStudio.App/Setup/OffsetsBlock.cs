using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using CncStudio.App.Settings;

namespace CncStudio.App.Setup;

/// <summary>
/// DESK-CODE-01: zeros de peça G54–G59 no passo 03 Posição (antes na Configuração da máquina). Edita uma cópia: Cancelar não
/// muda nada. No Siemens, os G505–G599 que o programa chama ganham linha também. Valem para todos os programas (ficam no config.json).
/// </summary>
public sealed class OffsetsBlock
{
    private readonly List<WorkOffsetEntry> _offsets;
    private bool _edited;

    public OffsetsBlock(IReadOnlyList<WorkOffsetEntry> offsets, IReadOnlyList<int> called)
    {
        _offsets = [.. offsets.Select(o => new WorkOffsetEntry { Code = o.Code, X = o.X, Y = o.Y, Z = o.Z })];
        _offsets.AddRange(called.Where(c => !_offsets.Exists(o => o.Code == c)).Select(c => new WorkOffsetEntry { Code = c }));
        _offsets.Sort((a, b) => a.Code.CompareTo(b.Code));

        var view = new StackPanel { Spacing = 4 };
        view.Children.Add(StockStep.Heading(_offsets.Exists(o => o.Code > 59) ? "ZEROS DE PEÇA G54–G59 E G505–G599" : "ZEROS DE PEÇA G54–G59", top: 6));
        view.Children.Add(new TextBlock
        {
            Text = "Deslocamento de cada zero em relação ao desenho. Vale para todos os programas.",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            FontSize = 12,
            Opacity = 0.75,
        });

        Grid Row() => new() { ColumnDefinitions = new ColumnDefinitions("42,*,*,*") };
        Grid head = Row();
        for (int i = 0; i < 3; i++)
        {
            var name = new TextBlock { Text = "XYZ"[i].ToString(), Opacity = 0.7 };
            Grid.SetColumn(name, i + 1);
            head.Children.Add(name);
        }

        view.Children.Add(head);
        foreach (WorkOffsetEntry offset in _offsets)
        {
            Grid row = Row();
            row.Children.Add(new TextBlock { Text = $"G{offset.Code}", VerticalAlignment = VerticalAlignment.Center });
            Axis(row, 1, offset.X, v => offset.X = v);
            Axis(row, 2, offset.Y, v => offset.Y = v);
            Axis(row, 3, offset.Z, v => offset.Z = v);
            view.Children.Add(row);
        }

        View = view;
    }

    public Control View { get; }

    /// <summary>Os zeros editados; null = ninguém mexeu.</summary>
    public List<WorkOffsetEntry>? Result() => _edited ? _offsets : null;

    private void Axis(Grid row, int column, double value, Action<double> set)
    {
        var input = new NumericUpDown
        {
            Value = (decimal)value,
            Minimum = -100000,
            Maximum = 100000,
            Increment = 1,
            FormatString = "0.###",
            ShowButtonSpinner = false,
            MinWidth = 0,
            Margin = new Thickness(0, 0, 4, 0),
        };
        input.ValueChanged += (_, _) =>
        {
            set((double)(input.Value ?? 0));
            _edited = true;
        };
        Grid.SetColumn(input, column);
        row.Children.Add(input);
    }
}
