using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using CncStudio.App.Modules;
using CncStudio.Core.Cam;
using CncStudio.Core.Execution;

namespace CncStudio.App;

/// <summary>
/// CAM-13 PR 2: o Code usa o pacote do CAM. As regras ("quem vale" e os avisos) estão no Core (<see cref="CamHandoffCode"/>); aqui só a
/// ligação com a aba, o salvar e a barra de avisos. O texto do G-code nunca muda e a tabela geral (ferramentas e zeros) não é alterada.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// Liga o pacote à aba: o que veio do "Enviar ao Code" (memória) ou o arquivo ao lado do programa aberto do disco. Com pacote, o
    /// dialeto vem dele e o bruto do CAM preenche o setup só se não há bruto informado (setup salvo ou comentário (BRUTO ...)). Sem pacote, nada muda.
    /// </summary>
    private static void AttachCamPackage(OpenProgram document, string? path, CamHandoff? package)
    {
        HandoffReadResult read = package is not null ? new HandoffReadResult(package, null)
            : path is not null ? CamHandoffFile.Read(path)
            : new HandoffReadResult(null, null);
        // CODE-CAM-01: sem o pacote ao lado (programa copiado, levado sozinho), o bruto e as ferramentas vêm dos comentários do CAM
        bool fromText = false;
        if (read.Package is null && read.Warning is null && CamHandoffProgram.Read(document.Text.Text) is { } own)
        {
            read = new HandoffReadResult(own, null);
            fromText = true;
        }

        document.CamPackageFromText = fromText;
        document.CamPackage = read.Package;
        document.CamReadWarning = read.Warning;
        if (read.Package is { } p)
        {
            document.Dialect = CamHandoffCode.DialectOf(p);
            if (package is not null)
            {
                // DESK-01: envio novo do CAM ("Enviar ao Code"): o bruto e a fixação do torno do CAM valem por cima do setup salvo com o
                // mesmo nome (ex.: TORNO.nc de outro trabalho); as ferramentas do setup ficam
                document.Setup = CamHandoffCode.FreshFromCam(document.Setup, p);
            }

            CamHandoffCode.FillStock(document.Setup, p, document.Text.Text);
            // DESK-01: placa, comprimento preso e contraponto do CAM (torno)
            CamHandoffCode.FillLatheFixture(document.Setup, p);
        }
    }

    /// <summary>
    /// CODE-CAM-01: programa sem pacote (ou com o pacote montado do próprio texto): refaz o pacote pelos comentários do CAM quando o texto
    /// muda (programa colado numa aba nova, ou editado). O bruto do CAM só preenche o setup vazio, como no pacote do arquivo.
    /// </summary>
    private void RefreshCamPackageFromText(string text)
    {
        if (_active.CamReadWarning is not null || (_active.CamPackage is not null && !_active.CamPackageFromText))
        {
            return;
        }

        CamHandoff? own = CamHandoffProgram.Read(text);
        if (own?.ProgramHash == _active.CamPackage?.ProgramHash)
        {
            return;
        }

        _active.CamPackage = own;
        _active.CamPackageFromText = own is not null;
        if (own is not null)
        {
            CamHandoffCode.FillStock(_active.Setup, own, text);
        }
    }

    /// <summary>Grava o pacote da aba ao lado do programa salvo (nome inteiro + .casillas-cam). Sem pacote: nada.</summary>
    private void SaveCamPackage(string programPath)
    {
        if (_active.CamPackage is not { } p)
        {
            return;
        }

        try
        {
            CamHandoffFile.Write(programPath, p);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AnalysisStatus.Text = $"Programa salvo, mas os dados do CAM não foram gravados ao lado: {ex.Message}";
        }
    }

    /// <summary>
    /// Configuração da análise: tabela geral com o Ø do CAM na frente (só para este programa). O setup entra depois, por cima.
    /// DESK-INICIO-01: como na web, a ferramenta começa no primeiro ponto do programa, não no zero da peça (no torno, o centro da face).
    /// </summary>
    private MachineSettings MachineForProgram(string? folder) =>
        CamHandoffCode.ApplyDiameters(_settings.ToMachineSettings(folder), _active.CamPackage) with { StartUnknown = true };

    /// <summary>T cujo Ø neste programa veio do CAM (etiqueta "do CAM" nas estatísticas): o setup do programa não o redefine.</summary>
    private bool ToolFromCam(int tool) =>
        CamHandoffCode.Diameters(_active.CamPackage).ContainsKey(tool) && _active.Setup.ToolOf(tool) is null;

    /// <summary>Perfis do pacote da aba, refeitos só quando o pacote muda (o simulador pede o perfil muitas vezes).</summary>
    private sealed record PackageProfilesCache(CamHandoff? For, Func<int, double, Core.Simulation.ToolProfile?>? Profiles);

    private PackageProfilesCache _packageProfiles = new(null, null);

    /// <summary>Perfil de corte que veio no pacote do CAM (tipo, raio de canto, ângulo da ponta; UX-04h C2). Sem pacote: null.</summary>
    private Func<int, double, Core.Simulation.ToolProfile?>? CamPackageProfiles()
    {
        PackageProfilesCache cache = _packageProfiles;
        if (!ReferenceEquals(cache.For, _active.CamPackage))
        {
            cache = new PackageProfilesCache(_active.CamPackage, CamHandoffCode.PackageProfiles(_active.CamPackage));
            _packageProfiles = cache;
        }

        return cache.Profiles;
    }

    private IReadOnlyList<HandoffNotice> CamNotices()
    {
        MachineSettings table = _settings.ToMachineSettings(null);
        // aviso 3 (UX-04h C): o Ø do CAM contra o banco ativo da fresa (o mesmo do Trabalho); o banco não é alterado
        Func<int, double> bankOf = CamHandoffCode.BankDiameterOf(ToolBankPick.ActiveMillBank(_settings.Banks, _settings.ActiveMillBankId), _active.CamPackage);
        return CamHandoffCode.Notices(_active.CamPackage, _active.CamReadWarning, _active.Setup, Editor.Text, bankOf, table.WorkOffsets);
    }

    /// <summary>Texto dos avisos de certos tipos (para o diálogo do bruto); null se nenhum vale agora.</summary>
    private string? CamNoteFor(params HandoffNoticeKind[] kinds)
    {
        string[] texts = CamNotices().Where(n => kinds.Contains(n.Kind)).Select(n => n.Text).ToArray();
        return texts.Length == 0 ? null : string.Join("\n", texts);
    }

    /// <summary>Barra de avisos do CAM acima do gráfico: refeita a cada análise (texto, setup e tabelas). Aviso fixo, sem fechar.</summary>
    private void RefreshCamNotes()
    {
        CamNotes.Children.Clear();
        foreach (HandoffNotice n in CamNotices())
        {
            Border note = UiKit.StatusNote(n.Text, "pending");
            note.Padding = new Thickness(8, 4);
            if (n.Kind == HandoffNoticeKind.StockDiffers)
            {
                var use = new Button { Content = "Usar o do CAM", Padding = new Thickness(10, 3), VerticalAlignment = VerticalAlignment.Center };
                use.Click += (_, _) => UseCamStock();
                var row = new DockPanel();
                DockPanel.SetDock(use, Dock.Right);
                use.Margin = new Thickness(8, 0, 0, 0);
                TextBlock text = (TextBlock)note.Child!;
                note.Child = row;
                row.Children.Add(use);
                row.Children.Add(text);
            }

            else if (n.Kind == HandoffNoticeKind.ToolDiameter)
            {
                // BANCO-01: resolver o conflito do Ø com um clique (o banco ativo da fresa passa a ter o Ø do CAM, "a conferir")
                var update = new Button { Content = "Atualizar o banco", Padding = new Thickness(10, 3), VerticalAlignment = VerticalAlignment.Center };
                ToolTip.SetTip(update, "O banco ativo da fresa passa a ter o Ø que o CAM usou neste T, marcado \"a conferir\".");
                update.Click += (_, _) => UpdateBankFromCam();
                var row = new DockPanel();
                DockPanel.SetDock(update, Dock.Right);
                update.Margin = new Thickness(8, 0, 0, 0);
                TextBlock text = (TextBlock)note.Child!;
                note.Child = row;
                row.Children.Add(update);
                row.Children.Add(text);
            }

            CamNotes.Children.Add(note);
        }

        // SIM-TORNO-01: Setup salvo com ferramenta diferente da do cabeçalho: o salvo manda, e o botão troca sem abrir o Setup
        if (Core.Setup.ProgramTools.Differences(_active.Setup, Editor.Text) is { Count: > 0 } different)
        {
            Border note = UiKit.StatusNote(Core.Setup.ProgramTools.Notice(different), "pending");
            note.Padding = new Thickness(8, 4);
            var use = new Button { Content = "Usar ferramentas do programa", Padding = new Thickness(10, 3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            ToolTip.SetTip(use, "Troca no Setup salvo só as ferramentas diferentes das do cabeçalho do programa. Bruto e fixação não mudam.");
            use.Click += (_, _) => UseProgramTools();
            var row = new DockPanel();
            DockPanel.SetDock(use, Dock.Right);
            TextBlock text = (TextBlock)note.Child!;
            text.VerticalAlignment = VerticalAlignment.Center;
            note.Child = row;
            row.Children.Add(use);
            row.Children.Add(text);
            CamNotes.Children.Add(note);
        }

        // BANCO-T-01: T sem Ø nenhum (a simulação usa o padrão); o Setup resolve, pelo armário ou digitando
        if (CurrentAnalysis?.ToolsWithoutDiameter is { Count: > 0 } unknown)
        {
            Border note = UiKit.StatusNote($"Sem Ø no programa nem no Setup: {string.Join(", ", unknown.Select(t => "T" + t))}. "
                + $"A simulação usa o Ø padrão de {_settings.DefaultToolDiameter.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))} mm.", "pending");
            note.Padding = new Thickness(8, 4);
            var open = new Button { Content = "Abrir Setup", Padding = new Thickness(10, 3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            open.Click += (_, _) => OpenSetupAt(Setup.SetupPanel.StepTools);
            var row = new DockPanel();
            DockPanel.SetDock(open, Dock.Right);
            TextBlock text = (TextBlock)note.Child!;
            note.Child = row;
            row.Children.Add(open);
            row.Children.Add(text);
            CamNotes.Children.Add(note);
        }

        CamNotes.IsVisible = CamNotes.Children.Count > 0;
    }

    /// <summary>BANCO-01: "Atualizar o banco": grava no banco ativo da fresa o Ø que o CAM usou (só os T que já estão no banco).</summary>
    private void UpdateBankFromCam()
    {
        ToolBank? bank = ToolBankPick.ActiveMillBank(_settings.Banks, _settings.ActiveMillBankId);
        if (CamHandoffCode.BankWithCamDiameters(bank, _active.CamPackage) is not { } changed)
        {
            return;
        }

        if (Cam.ToolBanks.SaveFromJob(changed) is { } error)
        {
            AnalysisStatus.Text = "Não foi possível atualizar o banco: " + error;
            return;
        }

        StartAnalysis();
    }

    /// <summary>SIM-TORNO-01: "Usar ferramentas do programa": as do cabeçalho entram no Setup salvo no lugar das diferentes.</summary>
    private void UseProgramTools()
    {
        Core.Setup.MachiningSetup setup = Core.Setup.ProgramTools.WithProgram(_active.Setup, Editor.Text, autoFilled: true);
        _active.Setup = setup;
        _settings.SetSetup(SetupKey, setup);
        _settings.Save();
        StartAnalysis();
    }

    /// <summary>"Usar o do CAM": troca o bruto informado pelo do CAM (só quando o usuário pede).</summary>
    private void UseCamStock()
    {
        if (CamHandoffCode.ToSetupStock(_active.CamPackage?.Stock) is not { } cam)
        {
            return;
        }

        Core.Setup.MachiningSetup setup = _active.Setup.Clone();
        setup.Stock = cam;
        _active.Setup = setup;
        _settings.SetSetup(SetupKey, setup);
        _settings.Save();
        StartAnalysis();
    }
}
