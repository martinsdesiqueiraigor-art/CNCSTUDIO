using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static CncStudio.App.Account.AccountUi;

namespace CncStudio.App.Account;

/// <summary>
/// LICENCA-DESK-01 S3: Entrar e Criar conta (imagem aprovada pelo Igor em 18/12/2026, telas 1 e 2).
/// A senha só passa pela memória até o servidor responder; nunca é gravada. Fecha com true se entrou.
/// </summary>
public sealed class LoginWindow : Window
{
    public const string TermsUrl = "https://code.casillas.com.br/termos.html";
    public const string PrivacyUrl = "https://code.casillas.com.br/privacidade.html";

    private readonly AccountService _account;
    private readonly StackPanel _host = new();

    // Construtor sem parâmetros exigido pelo Avalonia para janelas
    public LoginWindow()
        : this(AccountService.Current, "")
    {
    }

    public LoginWindow(AccountService account, string reason)
    {
        _account = account;
        Title = "Casillas";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = _host;
        ShowLogin(reason, account.Vault.LastEmail ?? "");
    }

    /// <summary>Mostra a tela de criar conta direto (usado pela foto de conferência).</summary>
    public void StartInSignup() => ShowSignup("", "");

    private void ShowLogin(string reason, string email, string? okMessage = null)
    {
        StackPanel root = Root();
        root.Children.Add(Header("Entrar no Casillas"));
        root.Children.Add(Text(reason.Length > 0 ? reason
            : "Use a mesma conta do site. Conta nova: 30 dias grátis com Code, CAM, Assist, Otimizador e Macro."));
        (StackPanel emailWrap, TextBox emailBox) = Field("E-mail", watermark: "seu@email.com");
        emailBox.Text = email;
        (StackPanel passWrap, TextBox passBox) = Field("Senha", password: true);
        root.Children.Add(emailWrap);
        root.Children.Add(passWrap);
        Border note = Note(BadColor);
        root.Children.Add(note);
        if (okMessage is not null)
        {
            Say(note, okMessage, OkColor);
        }

        var forgot = new Button { Content = "Esqueci a senha", Background = Brushes.Transparent, Foreground = new SolidColorBrush(Color.Parse("#6AA8FF")), Padding = new Avalonia.Thickness(0) };
        Button enter = Button("Entrar", accent: true);
        enter.IsDefault = true;
        var line = new DockPanel { Margin = new Avalonia.Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(enter, Dock.Right);
        line.Children.Add(enter);
        forgot.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(forgot);
        root.Children.Add(line);

        Button create = Button("Criar conta grátis");
        var line2 = new DockPanel { Margin = new Avalonia.Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(create, Dock.Right);
        line2.Children.Add(create);
        line2.Children.Add(new TextBlock { Text = "Ainda não tem conta?", Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        root.Children.Add(line2);

        Button later = Button("Agora não (só ver arquivos)");
        later.HorizontalAlignment = HorizontalAlignment.Left;
        later.Background = Brushes.Transparent;
        later.Foreground = Muted;
        later.Click += (_, _) => Close(false);
        root.Children.Add(later);
        root.Children.Add(Small("A senha não fica guardada no computador. Fica só a sessão, protegida pelo Windows."));

        enter.Click += async (_, _) =>
        {
            string e = (emailBox.Text ?? "").Trim().ToLowerInvariant();
            string p = passBox.Text ?? "";
            if (!ValidEmail(e))
            {
                Say(note, "Digite um e-mail válido.", BadColor);
                return;
            }

            if (p.Length == 0)
            {
                Say(note, "Digite a senha.", BadColor);
                return;
            }

            await Busy(root, async () =>
            {
                try
                {
                    AccountSession s = await _account.Api.SignInAsync(e, p);
                    passBox.Text = "";
                    await _account.SignedInAsync(s);
                    Close(true);
                }
                catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
                {
                    Say(note, AccountApi.Translate(ex), BadColor);
                }
            });
        };
        forgot.Click += async (_, _) =>
        {
            string e = (emailBox.Text ?? "").Trim().ToLowerInvariant();
            if (!ValidEmail(e))
            {
                Say(note, "Digite o seu e-mail acima e toque de novo em \"Esqueci a senha\".", WarnColor);
                return;
            }

            await Busy(root, async () =>
            {
                try
                {
                    await _account.Api.RecoverAsync(e);
                    Say(note, "Se houver conta com " + e + ", enviamos um link. Ele abre o site, onde você cria a senha nova; depois volte e entre aqui.", OkColor);
                }
                catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
                {
                    Say(note, AccountApi.Translate(ex), BadColor);
                }
            });
        };
        create.Click += (_, _) => ShowSignup((emailBox.Text ?? "").Trim(), "");
        Swap(root);
    }

    private void ShowSignup(string email, string name)
    {
        StackPanel root = Root();
        root.Children.Add(Header("Criar conta grátis"));
        (StackPanel nameWrap, TextBox nameBox) = Field("Nome");
        nameBox.Text = name;
        (StackPanel emailWrap, TextBox emailBox) = Field("E-mail", watermark: "seu@email.com");
        emailBox.Text = email;
        (StackPanel passWrap, TextBox passBox) = Field("Senha (mínimo 6)", password: true);
        (StackPanel pass2Wrap, TextBox pass2Box) = Field("Repita a senha", password: true);
        root.Children.Add(nameWrap);
        root.Children.Add(emailWrap);
        root.Children.Add(passWrap);
        root.Children.Add(pass2Wrap);

        var agree = new CheckBox { Margin = new Avalonia.Thickness(0, 6, 0, 0) };
        var agreeText = new WrapPanel();
        agreeText.Children.Add(new TextBlock { Text = "Li e aceito os ", VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
        agreeText.Children.Add(Link("Termos de uso", TermsUrl));
        agreeText.Children.Add(new TextBlock { Text = " e a ", VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
        agreeText.Children.Add(Link("Política de privacidade", PrivacyUrl));
        agree.Content = agreeText;
        root.Children.Add(agree);

        Border note = Note(BadColor);
        root.Children.Add(note);
        Button back = Button("Voltar");
        Button create = Button("Criar conta", accent: true);
        create.IsDefault = true;
        root.Children.Add(Row(back, create));
        back.Click += (_, _) => ShowLogin("", emailBox.Text ?? "");
        create.Click += async (_, _) =>
        {
            string e = (emailBox.Text ?? "").Trim().ToLowerInvariant();
            string p = passBox.Text ?? "";
            string n = (nameBox.Text ?? "").Trim();
            string? problem = !ValidEmail(e) ? "Digite um e-mail válido."
                : p.Length < 6 ? "A senha precisa ter pelo menos 6 caracteres."
                : p != (pass2Box.Text ?? "") ? "As duas senhas não são iguais."
                : agree.IsChecked != true ? "Para criar a conta, marque que aceita os termos e a política de privacidade."
                : null;
            if (problem is not null)
            {
                Say(note, problem, BadColor);
                return;
            }

            await Busy(root, async () =>
            {
                try
                {
                    AccountSession? s = await _account.Api.SignUpAsync(e, p, n);
                    passBox.Text = "";
                    pass2Box.Text = "";
                    _account.Vault.LastEmail = e;
                    if (s is not null)
                    {
                        await _account.SignedInAsync(s);
                        Close(true);
                        return;
                    }

                    ShowSent(e);
                }
                catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
                {
                    Say(note, AccountApi.Translate(ex), BadColor);
                }
            });
        };
        Swap(root);
    }

    private void ShowSent(string email)
    {
        StackPanel root = Root();
        root.Children.Add(Header("Confirme o seu e-mail"));
        Border ok = Note(OkColor);
        Say(ok, "✓ Enviamos um link para " + email + ". Abra o e-mail (veja também o spam) e toque no link. Depois volte aqui e toque em \"Já confirmei, entrar\".", OkColor);
        root.Children.Add(ok);
        (StackPanel passWrap, TextBox passBox) = Field("Senha", password: true);
        root.Children.Add(passWrap);
        Border note = Note(BadColor);
        root.Children.Add(note);
        Button resend = Button("Reenviar e-mail");
        Button enter = Button("Já confirmei, entrar", accent: true);
        enter.IsDefault = true;
        root.Children.Add(Row(resend, enter));
        resend.Click += async (_, _) => await Busy(root, async () =>
        {
            try
            {
                await _account.Api.ResendConfirmationAsync(email);
                Say(note, "E-mail reenviado.", OkColor);
            }
            catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
            {
                Say(note, AccountApi.Translate(ex), BadColor);
            }
        });
        enter.Click += async (_, _) =>
        {
            string p = passBox.Text ?? "";
            if (p.Length == 0)
            {
                Say(note, "Digite a senha que você criou.", BadColor);
                return;
            }

            await Busy(root, async () =>
            {
                try
                {
                    AccountSession s = await _account.Api.SignInAsync(email, p);
                    passBox.Text = "";
                    await _account.SignedInAsync(s);
                    Close(true);
                }
                catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
                {
                    Say(note, AccountApi.Translate(ex), BadColor);
                }
            });
        };
        Swap(root);
    }

    private static Button Link(string text, string url)
    {
        var b = new Button
        {
            Content = text, Background = Brushes.Transparent, Padding = new Avalonia.Thickness(0), FontSize = 13,
            Foreground = new SolidColorBrush(Color.Parse("#6AA8FF")), VerticalAlignment = VerticalAlignment.Center,
        };
        b.Click += (_, _) => OpenUrl(url);
        return b;
    }

    private static bool ValidEmail(string e) =>
        System.Text.RegularExpressions.Regex.IsMatch(e, @"^\S+@\S+\.\S+$");

    private void Swap(Control root)
    {
        _host.Children.Clear();
        _host.Children.Add(root);
    }

    private static async Task Busy(Panel root, Func<Task> work)
    {
        root.IsEnabled = false;
        try
        {
            await work();
        }
        finally
        {
            root.IsEnabled = true;
        }
    }
}
