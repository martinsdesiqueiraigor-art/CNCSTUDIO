using Avalonia.Media;
using Avalonia.Threading;
using CncStudio.App.Account;
using CncStudio.Core.Account;

namespace CncStudio.App;

/// <summary>
/// LICENCA-DESK-01: conta e licença no .exe. Ao abrir confere a conta (sem sessão: Entrar); de novo a cada 6 h; selo no rodapé;
/// clique no selo abre Conta. Sem licença o app fica só leitura (<see cref="LicenseGate"/>).
/// </summary>
public partial class MainWindow
{
    private readonly DispatcherTimer _accountTimer = new() { Interval = AccountService.CheckInterval };
    private bool _accountDialogOpen;

    /// <summary>Desliga a conferência ao abrir (fotos de conferência sem rede).</summary>
    public static bool SkipAccountOnOpen { get; set; }

    private void InitAccount()
    {
        AccountService account = AccountService.Current;
        account.Changed += _ => Dispatcher.UIThread.Post(ShowLicense);
        LicenseGate.ShowBlocked = action => Dispatcher.UIThread.Post(async () => await ShowBlockedAsync(action));
        LicenseBadge.Click += async (_, _) => await OpenAccountAsync();
        _accountTimer.Tick += async (_, _) => await account.CheckAsync();
        ShowLicense();
        Opened += async (_, _) =>
        {
            await ShowSettingsProblemAsync(); // um aviso de cada vez: este vem antes da conta
            if (!SkipAccountOnOpen)
            {
                await StartAccountAsync();
            }
        };
    }

    /// <summary>Lote A (D2): config.json ilegível não vira padrão em silêncio.</summary>
    private async Task ShowSettingsProblemAsync()
    {
        if (_settings.LoadProblem is { } problem)
        {
            await new Dialogs.ConfirmDialog(problem, ["Entendi"], defaultButton: 0, cancelButton: 0).AskAsync(this);
        }
    }

    /// <summary>Ao abrir: confere; sem conta pede Entrar; sem licença explica uma vez.</summary>
    private async Task StartAccountAsync()
    {
        LicenseStatus s = await AccountService.Current.CheckAsync();
        _accountTimer.Start();
        if (s.Kind == LicenseKind.SignedOut)
        {
            await AskLoginAsync("");
        }
        else if (!s.FullAccess)
        {
            await ShowBlockedAsync("");
        }
    }

    private async Task AskLoginAsync(string reason)
    {
        if (_accountDialogOpen)
        {
            return;
        }

        _accountDialogOpen = true;
        try
        {
            bool ok = await new LoginWindow(AccountService.Current, reason).ShowDialog<bool>(this);
            if (ok && !AccountService.Current.Status.FullAccess)
            {
                _accountDialogOpen = false;
                await ShowBlockedAsync("");
            }
        }
        finally
        {
            _accountDialogOpen = false;
        }
    }

    private async Task ShowBlockedAsync(string action)
    {
        LicenseStatus s = AccountService.Current.Status;
        if (s.Kind == LicenseKind.SignedOut)
        {
            await AskLoginAsync(action.Length > 0
                ? "Para " + action + ", entre na sua conta. Conta nova: 30 dias grátis com tudo liberado."
                : "");
            return;
        }

        if (_accountDialogOpen)
        {
            return;
        }

        _accountDialogOpen = true;
        AccountAction result;
        try
        {
            var w = new BlockedWindow(s, action, AccountService.Current.LastConfirmed);
            await w.ShowDialog(this);
            result = w.Result;
        }
        finally
        {
            _accountDialogOpen = false;
        }

        switch (result)
        {
            case AccountAction.Retry:
                LicenseStatus again = await AccountService.Current.CheckAsync();
                if (!again.FullAccess)
                {
                    await ShowBlockedAsync(action);
                }

                break;
            case AccountAction.Account:
                await OpenAccountAsync();
                break;
        }
    }

    private async Task OpenAccountAsync()
    {
        if (!AccountService.Current.SignedIn)
        {
            await AskLoginAsync("");
            return;
        }

        if (_accountDialogOpen)
        {
            return;
        }

        _accountDialogOpen = true;
        AccountAction result;
        try
        {
            await AccountService.Current.CheckAsync();
            var w = new AccountWindow(AccountService.Current);
            await w.ShowDialog(this);
            result = w.Result;
        }
        finally
        {
            _accountDialogOpen = false;
        }

        if (result == AccountAction.SignedOut)
        {
            await AskLoginAsync("Você saiu da conta. Entre de novo ou com outra conta.");
        }
    }

    /// <summary>Selo do rodapé: "teste: N dias", "licença vitalícia", "teste encerrado · só leitura"... e o aviso de sem internet.</summary>
    private void ShowLicense()
    {
        AccountService account = AccountService.Current;
        LicenseStatus s = account.Status;
        LicenseGate.Observe();
        CheckPathWhenUnlocked();
        string note = account.OfflineNote;
        bool offlineOk = note.Length > 0 && s.FullAccess;
        LicenseBadgeText.Text = offlineOk ? account.Summary + " · " + note : account.Summary;
        Color c = offlineOk ? AccountUi.InfoColor : LicenseEvaluator.Tone(s) switch
        {
            LicenseTone.Ok => AccountUi.OkColor,
            LicenseTone.Warn => AccountUi.WarnColor,
            LicenseTone.Info => AccountUi.InfoColor,
            _ => AccountUi.BadColor,
        };
        LicenseBadgeText.Foreground = new SolidColorBrush(c);
        LicenseBadge.Background = new SolidColorBrush(c, 0.12);
        LicenseBadge.BorderBrush = new SolidColorBrush(c, 0.5);
        Avalonia.Controls.ToolTip.SetTip(LicenseBadge, account.SignedIn ? "Conta: " + account.Email + " (clique para ver)" : "Entrar na conta");
        // DESK-TEMA-01: topo com a versão e a situação, e o círculo da conta com as iniciais do e-mail
        TopVersionText.Text = "v" + Diagnostics.ErrorHandling.Version.Number + " · " + LicenseBadgeText.Text;
        AccountChipText.Text = account.SignedIn ? Initials(account.Email) : "?";
        Avalonia.Controls.ToolTip.SetTip(AccountChip, account.SignedIn ? "Conta: " + account.Email : "Entrar na conta");
    }

    /// <summary>Duas letras do e-mail para o círculo da conta ("igor.martins@..." = "IM"; "igor@..." = "IG").</summary>
    internal static string Initials(string? email)
    {
        string user = (email ?? "").Split('@')[0];
        string[] parts = user.Split(['.', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
        string letters = parts.Length >= 2 ? $"{parts[0][0]}{parts[1][0]}" : user.Length >= 2 ? user[..2] : user.Length == 1 ? user : "?";
        return letters.ToUpperInvariant();
    }
}
