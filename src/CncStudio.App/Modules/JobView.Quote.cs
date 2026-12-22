using CncStudio.Core;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;

namespace CncStudio.App.Modules;

/// <summary>
/// ASSIST-ORCAR-01: o que o orçamento do Assist precisa do Trabalho fresa. <see cref="Program"/> null = não gerou; o motivo está em
/// <see cref="Reasons"/>. <see cref="Calculating"/>: o material ainda está sendo calculado e o programa sai em seguida.
/// <see cref="JobId"/> muda quando outro trabalho entra na tela (novo ou aberto).
/// </summary>
public sealed record MillJobProgram(string? Program, string Name, Dialect Dialect, IReadOnlyList<string> Reasons, bool Calculating, int JobId);

public sealed partial class JobView
{
    private int _jobId;

    /// <summary>O programa do Trabalho foi refeito (ou deixou de sair).</summary>
    public event Action? ProgramChanged;

    /// <summary>O programa que "Enviar ao Code" mandaria agora, ou o que falta para ele sair (os mesmos bloqueios da barra).</summary>
    public MillJobProgram ProgramForQuote()
    {
        bool blocked = CheckFresh();
        List<string> reasons =
        [
            .. AdaptiveDepths().Select(d => d.Error).OfType<string>(),
            .. CabinetErrors().Select(e => e.Error),
            .. CamJobInfo.Pending(_job, _build, MachineSource?.Invoke()?.MaxSpindleRpm).Where(CamJobInfo.Blocks),
        ];
        if (DataStamp.StaleMessage(_builtWith, DataStamp.OfMachine(MachineSource?.Invoke())) is { } stale)
        {
            reasons.Add(stale + " Refaça o programa no CAM");
        }

        bool ready = !blocked && reasons.Count == 0 && _build.Ok && _build.Program.Length > 0;
        if (!ready && reasons.Count == 0 && !_startPending)
        {
            reasons.AddRange(_build.Errors.DefaultIfEmpty("O CAM não gerou o programa"));
        }

        Dialect dialect = _job.Dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc;
        return new MillJobProgram(ready ? _build.Program : null, _job.Name.Trim(), dialect, reasons, _startPending && reasons.Count == 0, _jobId);
    }
}
