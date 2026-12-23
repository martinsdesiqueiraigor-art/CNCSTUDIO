using Avalonia.Controls;

namespace CncStudio.App.Dialogs;

/// <summary>Pergunta simples com botões. Fecha com o índice do botão escolhido (null = fechou a janela).</summary>
public partial class ConfirmDialog : Window
{
    // Construtor sem parâmetros exigido pelo carregador de XAML
    public ConfirmDialog()
        : this("", ["OK"])
    {
    }

    public ConfirmDialog(string message, IReadOnlyList<string> buttons, int defaultButton = 0, int? cancelButton = null)
    {
        InitializeComponent();
        MessageText.Text = message;
        for (int i = 0; i < buttons.Count; i++)
        {
            int index = i;
            var button = new Button
            {
                Content = buttons[i],
                IsDefault = i == defaultButton,
                IsCancel = i == cancelButton,
                MinWidth = 90,
            };
            button.Click += (_, _) => Close((int?)index);
            ButtonsPanel.Children.Add(button);
        }
    }

    /// <summary>
    /// CAM-DEFEITOS-693: mostra a pergunta e só devolve a resposta depois que ela fechou de vez. O Avalonia entrega a resposta com a
    /// janela da pergunta ainda sendo destruída e a principal desativada; um seletor de arquivo aberto nesse instante, no Windows,
    /// pode deixar a principal desativada para sempre.
    /// </summary>
    public async Task<int?> AskAsync(Window owner)
    {
        int? answer = await ShowDialog<int?>(owner);
        await WindowGuard.SettleAsync(owner);
        return answer;
    }
}
