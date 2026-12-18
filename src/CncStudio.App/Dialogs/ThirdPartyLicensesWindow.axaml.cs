using Avalonia.Controls;

namespace CncStudio.App.Dialogs;

/// <summary>Janela "Sobre e licenças": versão do programa e o texto do aviso embutido, só leitura, com rolagem.</summary>
public partial class ThirdPartyLicensesWindow : Window
{
    public ThirdPartyLicensesWindow()
    {
        InitializeComponent();
        VersionText.Text = "Casillas Code " + Diagnostics.ErrorHandling.Version.Full; // DESK-ERROS-01: a mesma versão do rodapé
        // URLs como texto simples: o azul padrão do link fica ilegível no tema escuro
        NoticesText.Options.EnableHyperlinks = false;
        NoticesText.Options.EnableEmailHyperlinks = false;
        NoticesText.Text = ThirdPartyNotices.Load();
        CloseButton.Click += (_, _) => Close();
    }
}
