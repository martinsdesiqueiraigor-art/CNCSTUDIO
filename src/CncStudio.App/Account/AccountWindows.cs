using Avalonia.Controls;
using Avalonia.Media;
using CncStudio.Core.Account;
using static CncStudio.App.Account.AccountUi;

namespace CncStudio.App.Account;

/// <summary>O que a pessoa escolheu nos avisos da conta.</summary>
public enum AccountAction
{
    None,
    Login,
    Retry,
    Account,
    SignedOut,
}

/// <summary>
/// LICENCA-DESK-01 S4: janela Conta (imagem aprovada, tela 3): situação, aparelhos, última confirmação, código de licença e Sair da conta.
/// </summary>
public sealed class AccountWindow : Window
{
    private readonly AccountService _account;

    public AccountWindow()
        : this(AccountService.Current)
    {
    }

    public AccountWindow(AccountService account)
    {
        _account = account;
        Title = "Conta";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Build();
    }

    public AccountAction Result { get; private set; }

    private void Build()
    {
        LicenseStatus s = _account.Status;
        StackPanel root = Root();
        root.Children.Add(Header("Conta"));
        root.Children.Add(KeyValue("E-mail", _account.Email));
        root.Children.Add(KeyValue("Situação", Situation(s)));
        if (s.DevicesLimit is { } limit)
        {
            root.Children.Add(KeyValue("Aparelhos em uso", (s.DevicesUsed ?? 0) + " de " + limit));
        }

        root.Children.Add(KeyValue("Última confirmação", _account.LastConfirmed is { } c
            ? c.ToLocalTime().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)
            : "nenhuma"));
        if (s.Offline)
        {
            root.Children.Add(KeyValue("Conexão", "sem internet (vale a última confirmação por 7 dias)"));
        }

        (StackPanel codeWrap, TextBox codeBox) = Field("Tem um código de licença?", watermark: "XXXX-XXXX-XXXX-XXXX");
        root.Children.Add(codeWrap);
        Border note = Note(BadColor);
        root.Children.Add(note);
        Button activate = Button("Ativar código");
        activate.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
        root.Children.Add(activate);
        activate.Click += async (_, _) =>
        {
            string code = (codeBox.Text ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                Say(note, "Digite o código recebido na compra.", BadColor);
                return;
            }

            root.IsEnabled = false;
            try
            {
                string problem = await _account.ActivateAsync(code);
                if (problem.Length == 0)
                {
                    Say(note, "Código ativado!", OkColor);
                    Build();
                    return;
                }

                Say(note, problem, BadColor);
            }
            catch (Exception ex) when (ex is AccountApiException or AccountOfflineException)
            {
                Say(note, AccountApi.Translate(ex), BadColor);
            }
            finally
            {
                root.IsEnabled = true;
            }
        };

        root.Children.Add(Small(s.Kind switch
        {
            LicenseKind.DeviceLimit => "Esta conta já está no número máximo de aparelhos. Em um deles, use \"Sair da conta\" para liberar a vaga.",
            LicenseKind.DeviceRevoked => "Este computador foi bloqueado para esta conta. Fale com o suporte: casillas.usinagem.br@gmail.com",
            _ => "Sair da conta libera a vaga deste computador para usar em outro.",
        }));
        Button signOut = Button("Sair da conta (libera este PC)", danger: true);
        Button close = Button("Fechar");
        close.IsCancel = true;
        root.Children.Add(Row(signOut, close));
        signOut.Click += async (_, _) =>
        {
            root.IsEnabled = false;
            await _account.SignOutAsync();
            Result = AccountAction.SignedOut;
            Close();
        };
        close.Click += (_, _) => Close();
        Content = root;
    }

    private string Situation(LicenseStatus s) => s.Kind switch
    {
        LicenseKind.Trial when s.ValidUntil is { } u => "teste grátis até " + LicenseEvaluator.LocalDate(u, TimeZoneInfo.Local),
        LicenseKind.Licensed when s.ValidUntil is { } u && !s.Perpetual => "assinatura até " + LicenseEvaluator.LocalDate(u, TimeZoneInfo.Local),
        _ => _account.Summary,
    };
}

/// <summary>
/// LICENCA-DESK-01 S5: aviso de só leitura (imagem aprovada, telas 4, 5 e 6): teste encerrado, sem internet há mais de 7 dias,
/// relógio voltado, limite de aparelhos, aparelho bloqueado.
/// </summary>
public sealed class BlockedWindow : Window
{
    public const string BuyUrl = "https://wa.me/5519996816755?text=Ol%C3%A1!%20Quero%20comprar%20a%20licen%C3%A7a%20do%20Casillas.";

    public BlockedWindow()
        : this(AccountService.Current.Status, "", AccountService.Current.LastConfirmed)
    {
    }

    public BlockedWindow(LicenseStatus s, string action, DateTimeOffset? lastConfirmed)
    {
        Title = "Casillas";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        StackPanel root = Root();
        Button keep = Button("Continuar só vendo");
        keep.IsCancel = true;
        keep.Click += (_, _) => Close();

        switch (s.Kind)
        {
            case LicenseKind.OfflineTooLong:
            case LicenseKind.ClockBack:
            case LicenseKind.NeverConfirmed:
            {
                BorderBrush = new SolidColorBrush(WarnColor);
                root.Children.Add(Header("Conecte para confirmar a licença", "📶"));
                root.Children.Add(Text(s.Kind switch
                {
                    LicenseKind.ClockBack => "O relógio do Windows está antes da última vez que o Casillas foi usado. Acerte a data ou conecte à internet; até lá o Casillas fica só leitura.",
                    LicenseKind.NeverConfirmed => "Conecte à internet uma vez para confirmar a conta neste computador; até lá o Casillas fica só leitura.",
                    _ => "Este computador está sem internet há mais de 7 dias. Conecte uma vez para continuar usando tudo; até lá o Casillas fica só leitura.",
                }));
                if (lastConfirmed is { } c)
                {
                    Border n = Note(WarnColor);
                    Say(n, "Última confirmação: " + c.ToLocalTime().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture), WarnColor);
                    root.Children.Add(n);
                }

                root.Children.Add(Row(keep, Retry()));
                break;
            }

            case LicenseKind.DeviceLimit:
                root.Children.Add(Header("Conta já em uso em " + (s.DevicesLimit ?? 2) + " aparelhos", "🖥"));
                root.Children.Add(Text("Esta conta já está no número máximo de aparelhos. Em um deles, abra Conta › Sair da conta para liberar a vaga, ou fale com o suporte: casillas.usinagem.br@gmail.com"));
                root.Children.Add(Row(ActionButton("Usar outra conta", AccountAction.Account), Retry()));
                break;

            case LicenseKind.DeviceRevoked:
                root.Children.Add(Header("Computador bloqueado", "⛔"));
                root.Children.Add(Text("Este computador foi bloqueado para esta conta. Fale com o suporte: casillas.usinagem.br@gmail.com"));
                root.Children.Add(Row(keep, ActionButton("Usar outra conta", AccountAction.Account)));
                break;

            default:
            {
                root.Children.Add(Header("Seu teste grátis terminou", "🔒"));
                root.Children.Add(Text("Seus arquivos continuam seus. O Casillas abre e mostra programas e trabalhos, mas simular, salvar, gerar e exportar precisam de licença."));
                var mods = new WrapPanel { Margin = new Avalonia.Thickness(0, 4, 0, 0) };
                foreach (string m in new[] { "Code: só ver", "CAM: só ver", "Assist 🔒", "Otimizador 🔒", "Macro 🔒" })
                {
                    mods.Children.Add(new Border
                    {
                        BorderBrush = new SolidColorBrush(Color.Parse("#333B46")), BorderThickness = new Avalonia.Thickness(1), CornerRadius = new Avalonia.CornerRadius(6),
                        Padding = new Avalonia.Thickness(8, 3), Margin = new Avalonia.Thickness(0, 0, 6, 6),
                        Child = new TextBlock { Text = m, FontSize = 12, Foreground = Muted },
                    });
                }

                root.Children.Add(mods);
                Button buy = Button("Comprar licença", accent: true);
                buy.Click += (_, _) => OpenUrl(BuyUrl);
                root.Children.Add(Row(keep, ActionButton("Já tenho um código", AccountAction.Account), buy));
                break;
            }
        }

        Content = root;
    }

    public AccountAction Result { get; private set; }

    private Button Retry()
    {
        Button b = Button("Tentar de novo", accent: true);
        b.Click += (_, _) =>
        {
            Result = AccountAction.Retry;
            Close();
        };
        return b;
    }

    private Button ActionButton(string text, AccountAction action)
    {
        Button b = Button(text);
        b.Click += (_, _) =>
        {
            Result = action;
            Close();
        };
        return b;
    }
}
