using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CAM-AVISOS-01: a lista única de avisos da fresa. O Core classifica (<see cref="CamWarnings.List"/>); console, árvore, rodapé, barra e
/// Validar mostram esta mesma lista. Só informa: o que trava Gerar continua o de antes.
/// </summary>
public partial class JobView
{
    private IReadOnlyList<CamWarning> _warnings = [];

    /// <summary>De que programa, bruto e banco é a conferência; mudou um deles, ela roda de novo.</summary>
    private sealed record ChecksKey(string Program, CamDialect Dialect, CamStockTimeline? Timeline, ToolBank? Bank)
    {
        public bool Same(ChecksKey? other) => other is not null && Program == other.Program && Dialect == other.Dialect
            && ReferenceEquals(Timeline, other.Timeline) && ReferenceEquals(Bank, other.Bank);
    }

    /// <summary>Última conferência pronta: linhas dos G00 no material e o porta (null = não deu para conferir).</summary>
    private (ChecksKey Key, IReadOnlyList<int>? Rapids, IReadOnlyList<CamHolderResult>? Holder)? _checks;
    private ChecksKey? _checksRunning;
    private Task _checksTask = Task.CompletedTask;

    /// <summary>Refaz a lista e mostra em todo lugar.</summary>
    private void ShowWarnings()
    {
        StartChecks();
        _warnings = ListWarnings();
        AvisosBox.Select(SelectedOp());
        AvisosBox.ShowList(_warnings, w => LeftoverOf(w) is { } region ? () => ShowLeftover(region, end: true) : null, Calculating);
        ShowOpNotes();
    }

    private bool Calculating => _stockBusy || _startPending || _checksRunning is not null;

    private IReadOnlyList<CamWarning> ListWarnings()
    {
        CamStockTimeline? timeline = FreshTimeline;
        (ChecksKey Key, IReadOnlyList<int>? Rapids, IReadOnlyList<CamHolderResult>? Holder)? checks = _checks is { } done && done.Key.Same(ChecksNow()) ? done : null;
        return CamWarnings.List(new CamWarningInput(_job, _build)
        {
            Machine = MachineSource?.Invoke(),
            Bank = ActiveBank,
            Compare = _compareOn && timeline is not null ? _compareSummary : null,
            RapidsInStock = checks?.Rapids,
            Holder = checks?.Holder,
            Leftover = LeftoverCheck(),
            States = timeline?.States,
            Reminders = [.. ScreenReminders()],
            Calculating = Calculating,
            StockPending = _stockBusy || _startPending,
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

    private ChecksKey ChecksNow() => new(_build.Ok ? _build.Program : "", _job.Dialect, FreshTimeline, ActiveBank);

    /// <summary>
    /// CAM-RAPIDO-01 e CAM-SUPORTE-01: simula o programa inteiro (G00 no material) e confere o porta fora da tela, uma vez por mudança, e
    /// refaz a lista quando termina. Enquanto o bruto por operação calcula, espera: o programa ainda pode mudar com ele.
    /// </summary>
    private void StartChecks()
    {
        ChecksKey now = ChecksNow();
        if (_stockBusy || _startPending || (now.Program.Length == 0 && now.Timeline is null) || (_checks is { } done && done.Key.Same(now)))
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
        // cópia das operações feita aqui, na tela: o cálculo roda em outra thread
        var copy = new CamJob();
        copy.Operations.AddRange(_job.Operations);
        if (key.Timeline is null)
        {
            await Task.Delay(250); // sem o bruto por operação, a digitação seguida chega aqui: espera parar
            if (!ReferenceEquals(_checksRunning, key))
            {
                return;
            }
        }

        Task<IReadOnlyList<int>?> rapids = Task.Run(() => key.Program.Length == 0 ? null : CamJobValidation.RapidsInStock(key.Program, key.Dialect));
        Task<IReadOnlyList<CamHolderResult>?> holder = Task.Run<IReadOnlyList<CamHolderResult>?>(() =>
        {
            if (key.Timeline is not { } timeline)
            {
                return null;
            }

            lock (timeline) // a cena do 3D usa o mesmo material
            {
                return timeline.CheckHolder(copy, key.Bank);
            }
        });
        IReadOnlyList<int>? lines = await Quiet(rapids);
        IReadOnlyList<CamHolderResult>? results = await Quiet(holder);
        if (!ReferenceEquals(_checksRunning, key))
        {
            return; // o trabalho mudou enquanto conferia
        }

        _checksRunning = null;
        _checks = (key, lines, results);
        ShowWarnings();
        if (_validarOpen)
        {
            BuildProps();
        }

        // não conferiu: a lista diz "não conferido"
        static async Task<T?> Quiet<T>(Task<T?> task) where T : class
        {
            try
            {
                return await task;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                return null;
            }
        }
    }
}
