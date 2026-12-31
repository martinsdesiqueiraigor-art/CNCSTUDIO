using CncStudio.Core;
using CncStudio.Core.Cam;
using CncStudio.Core.Geometry;
using CncStudio.Core.Cam3D;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-AVISOS-01: a lista única de avisos da fresa. O Core classifica (<see cref="CamWarnings.List"/>); console, árvore, rodapé, barra e
/// Validar mostram esta mesma lista. CONFERIDOR-01: o que não traz dado do percurso sai como "não conferido".
/// </summary>
public partial class JobView
{
    private IReadOnlyList<CamWarning> _warnings = [];

    /// <summary>De que programa, bruto, banco, máquina, peça e fixação é a conferência; mudou um deles, ela roda de novo.</summary>
    private sealed record ChecksKey(string Program, CamDialect Dialect, CamStockTimeline? Timeline, ToolBank? Bank, DataStamp Machine, TriangleMesh? Part, string? Fixture, IReadOnlyList<Contour> Contours)
    {
        public bool Same(ChecksKey? other) => other is not null && Program == other.Program && Dialect == other.Dialect
            && ReferenceEquals(Timeline, other.Timeline) && ReferenceEquals(Bank, other.Bank) && ReferenceEquals(Part, other.Part) && Fixture == other.Fixture
            && DataStamp.StaleMessage(other.Machine, Machine) is null && Contours.SequenceEqual(other.Contours);
    }

    /// <summary>Última conferência pronta (CONFERIDOR-01); sem resultado = não deu para conferir.</summary>
    private (ChecksKey Key, PathReport? Path)? _checks;
    private ChecksKey? _checksRunning;
    private Task _checksTask = Task.CompletedTask;

    /// <summary>Refaz a lista e mostra em todo lugar.</summary>
    private void ShowWarnings()
    {
        StartChecks();
        _warnings = ListWarnings();
        if (ManyFixtures)
        {
            _warnings = [.. _warnings.Concat(OtherWarnings(_warnings)).OrderBy(w => w.Level)];
        }

        AvisosBox.Select(SelectedOp());
        AvisosBox.ShowList(_warnings, w => LeftoverOf(w) is { } region ? () => ShowLeftover(region, end: true) : null, Calculating);
        ShowOpNotes();
        ShowBar();
    }

    private bool Calculating => _stockBusy || ProgramPending || _checksRunning is not null;

    private IReadOnlyList<CamWarning> ListWarnings()
    {
        CamStockTimeline? timeline = FreshTimeline;
        return CamWarnings.List(new CamWarningInput(_job, _build)
        {
            Machine = MachineSource?.Invoke(),
            Bank = ActiveBank,
            Compare = _compareOn && timeline is not null ? _compareSummary : null,
            Path = _checks is { } done && done.Key.Same(ChecksNow()) ? done.Path : null,
            Leftover = LeftoverCheck(),
            States = timeline?.States,
            Reminders = [.. ScreenReminders()],
            Calculating = Calculating,
            StockPending = _stockBusy || _startPending,
            StlPrecision = true,
        });
    }

    /// <summary>Lembretes que só a tela sabe.</summary>
    private IEnumerable<string> ScreenReminders()
    {
        if (_job.PartStep is { } p && CamJobPart.IsStl(p.Path))
        {
            yield return CamJobPart.StlUnitNote;
        }

        if (_partFoundBeside is { } found && _job.PartStep?.Path == found)
        {
            yield return $"Peça achada ao lado do trabalho: {found}. Salve o trabalho para guardar o caminho novo.";
        }

        if (_stockOn && _job.Operations.Count > 0)
        {
            yield return UsesStockStart
                ? "Bruto por operação: simulação é verificação, nunca garantia (resolução da grade). Operações em \"começar no material\" e o desbaste de resto usam este bruto no G-code."
                : "Bruto por operação: simulação é verificação, nunca garantia (resolução da grade). Nada vai para o arquivo nem para o G-code.";
        }
    }

    /// <summary>Região de sobra da linha, para "Ver no 3D".</summary>
    private LeftoverRegion? LeftoverOf(CamWarning w) =>
        w.Target == CamJobValidation.LeftoverTarget ? _leftover?.End?.Operations.FirstOrDefault(o => o.Operation == w.Operation) : null;

    /// <summary>Bruto por operação do trabalho como está agora (null = calculando, desligado ou com erro).</summary>
    private CamStockTimeline? FreshTimeline => !_stockBusy && _stockTimeline is { } t && t.States.Count == _job.Operations.Count ? t : null;

    private ChecksKey ChecksNow() => new(_build.Ok ? _build.Program : "", _job.Dialect, FreshTimeline, ActiveBank, DataStamp.OfMachine(MachineSource?.Invoke()),
        PlacedPart, _job.Fixture?.Kind, [.. _job.Contours]);

    /// <summary>
    /// CONFERIDOR-01: confere o percurso inteiro (<see cref="PathCheck.Run"/>) fora da tela, uma vez por mudança, e refaz a lista quando termina. Enquanto o bruto por operação calcula, espera: o programa ainda pode mudar com ele.
    /// </summary>
    private void StartChecks()
    {
        ChecksKey now = ChecksNow();
        if (_stockBusy || ProgramPending || (now.Program.Length == 0 && now.Timeline is null) || (_checks is { } done && done.Key.Same(now)))
        {
            _checksRunning = null;
        }
        else if (!now.Same(_checksRunning))
        {
            _checksRunning = now;
            _checksTask = RunChecks(now);
        }
    }

    private async Task RunChecks(ChecksKey key)
    {
        if (key.Timeline is null)
        {
            await Task.Delay(250); // sem o bruto por operação, a digitação seguida chega aqui: espera parar
            if (!ReferenceEquals(_checksRunning, key))
            {
                return;
            }
        }

        PathReport? report = null; // não conferiu: a lista diz "não conferido"
        try
        {
            CamJob copy = CopyJob(); // feita aqui, na tela: o cálculo roda em outra thread
            JobBuild build = _build;
            MachineProfile? machine = MachineSource?.Invoke();
            report = await Task.Run(() => PathCheck.Run(copy, build, machine, key.Bank, key.Timeline, key.Part));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
        }

        if (!ReferenceEquals(_checksRunning, key))
        {
            return; // o trabalho mudou enquanto conferia
        }

        _checksRunning = null;
        _checks = (key, report);
        ShowWarnings();
        if (_validarOpen)
        {
            BuildProps();
        }
    }

    // ---------------------------------------------------------------- barra de baixo (CONFERIDOR-01)

    /// <summary>O programa está pronto, mas o percurso dele ainda não foi conferido.</summary>
    private bool Checking => Out.Ok && Out.Program.Length > 0 && Calculating;

    /// <summary>A barra acompanha a lista. Com mudança à espera do OK ou programa desatualizado, quem manda nela é outro aviso.</summary>
    private void ShowBar()
    {
        if (Pending || DataStamp.StaleMessage(_builtWith, DataStamp.OfMachine(MachineSource?.Invoke())) is not null)
        {
            return;
        }

        bool gcode = !ProgramPending && !DepthBlocked && CabinetErrors().Count == 0 && Out.Ok && Out.Program.Length > 0;
        int ready = ReadyCount;
        Bar.GenerateText = GenerateLabel;
        Bar.SendAlone = CanSendAlone;
        CamGate? gate = gcode ? CamGate.Of(_warnings, Checking, Released(), ready) : null;
        if (gate is { CanGenerate: true, NeedsRelease: false } && CamJobSides.ProgramText(_job) is { } zeros)
        {
            gate = gate with { Title = gate.Title + " · " + zeros }; // CAM-ZEROS-01
        }

        Bar.Update(BarItems(), ready, gcode && ready > 0, gcode, busy: ProgramPending, gate: gate);
        if (gcode)
        {
            // o programa aparece na aba Código NC antes do Gerar: o aviso grave vai no título dela
            bool grave = gate is { Kind: "bad" };
            CodeTitle.Text = _codeTitle + (gate is { NeedsRelease: true } ? " · " + (CamWarnings.Count(_warnings, CamWarningLevel.Grave) is > 1 and var n ? $"{n} avisos graves não liberados" : "1 aviso grave não liberado") : grave ? " · " + _release!.SheetNote["G-code ".Length..] : "");
            CodeTitle.ClearValue(Avalonia.Controls.TextBlock.ForegroundProperty);
            if (grave)
            {
                CodeTitle.Foreground = UiKit.Status("bad").Fg;
            }
        }
    }
}
