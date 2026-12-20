using Avalonia.Controls;
using CncStudio.Core.Dialects;
using CncStudio.Core.Editing;

namespace CncStudio.App.Dialogs;

/// <summary>Janela de opções da renumeração. Fecha com as opções escolhidas ou null (cancelado).</summary>
public partial class RenumberDialog : Window
{
    private readonly string _text = "";
    private readonly Dialect _dialect;

    public RenumberDialog() : this("", default) { }

    /// <summary>DESK-DIALOGOS-01: com o texto do programa, mostra o "antes → depois" das primeiras linhas e a contagem de blocos.</summary>
    public RenumberDialog(string text, Dialect dialect)
    {
        _text = text;
        _dialect = dialect;
        InitializeComponent();
        foreach (Control c in new Control[] { StartInput, IncrementInput, AllBlocksOption, ExistingOption, RemoveOption })
        {
            if (c is NumericUpDown n) n.ValueChanged += (_, _) => UpdatePreview();
            else if (c is RadioButton r) r.IsCheckedChanged += (_, _) => UpdatePreview();
        }

        UpdatePreview();

        RemoveOption.IsCheckedChanged += (_, _) =>
        {
            // Começo/incremento não fazem sentido ao remover
            bool enabled = RemoveOption.IsChecked != true;
            StartInput.IsEnabled = enabled;
            IncrementInput.IsEnabled = enabled;
        };

        OkButton.Click += (_, _) => Close(BuildOptions());
        CancelButton.Click += (_, _) => Close(null);
    }

    private void UpdatePreview()
    {
        if (PreviewText is null || CountText is null)
        {
            return;
        }

        string[] lines = _text.Replace("\r\n", "\n").Split('\n');
        var picked = lines.Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('(') && !l.TrimStart().StartsWith(';') && !l.TrimStart().StartsWith('%')).Take(3).ToArray();
        if (picked.Length == 0)
        {
            PreviewText.Text = "(sem blocos)";
            CountText.Text = "";
            return;
        }

        RenumberOptions o = BuildOptions();
        string after = NcTextTools.RenumberBlocks(string.Join('\n', picked), _dialect, o);
        string[] outs = after.Replace("\r\n", "\n").Split('\n');
        PreviewText.Text = string.Join('\n', picked.Select((l, i) => $"{l.Trim()}  →  {(i < outs.Length ? outs[i].Trim() : "")}"));
        int blocks = lines.Count(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('(') && !l.TrimStart().StartsWith(';') && !l.TrimStart().StartsWith('%'));
        CountText.Text = $"{blocks:N0} blocos · dá para desfazer com Ctrl+Z";
    }

    private RenumberOptions BuildOptions()
    {
        RenumberMode mode = RemoveOption.IsChecked == true ? RenumberMode.Remove
            : ExistingOption.IsChecked == true ? RenumberMode.ExistingOnly
            : RenumberMode.AllBlocks;

        return new RenumberOptions(
            (int)(StartInput.Value ?? 10),
            Math.Max(1, (int)(IncrementInput.Value ?? 10)),
            mode);
    }
}
