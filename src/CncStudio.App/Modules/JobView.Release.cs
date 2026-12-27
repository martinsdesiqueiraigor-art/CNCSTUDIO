using Avalonia.Controls;
using CncStudio.App.Dialogs;
using CncStudio.Core.Cam;

namespace CncStudio.App.Modules;

/// <summary>
/// CONFERIDOR-01, fatia 5: aviso grave trava o Gerar até a pessoa liberar. Enviar ao Code e salvar continuam livres: simular é o jeito de
/// entender o aviso.
/// </summary>
public partial class JobView
{
    /// <summary>O programa que a pessoa liberou com aviso grave (null = nenhum). Só na memória, nunca no trabalho.</summary>
    private CamRelease? _release;

    /// <summary>A liberação ainda vale? Qualquer mudança no trabalho, no programa ou nos avisos graves a esquece de vez.</summary>
    private bool Released()
    {
        if (_release is { } release && !release.Holds(_build.Ok ? _build.Program : "", CamJobJson.ToJson(_job), _warnings, Calculating))
        {
            _release = null;
        }

        return _release is not null;
    }

    /// <summary>
    /// Botão da barra. O programa já está pronto e conferido (a barra só liga o botão assim), então ele não é refeito aqui: refazer
    /// mandaria conferir tudo de novo.
    /// </summary>
    private async Task GenerateAsync()
    {
        if (CheckFresh() || !_build.Ok || _build.Program.Length == 0 || Checking)
        {
            return;
        }

        CamWarning[] graves = [.. _warnings.Where(w => w.Level == CamWarningLevel.Grave)];
        if (graves.Length > 0 && !Released())
        {
            if (TopLevel.GetTopLevel(this) is not Window owner)
            {
                return;
            }

            CamRelease asked = CamRelease.Of(_build.Program, CamJobJson.ToJson(_job), _warnings);
            bool yes = await new ReleaseDialog([.. graves.Select(w => (Place(w), w.Text))]).ShowDialog<bool>(owner);
            await WindowGuard.SettleAsync(owner);
            // o trabalho não muda com a pergunta aberta; se mudou, a resposta era de outro programa
            if (!yes || Checking || !asked.Holds(_build.Program, CamJobJson.ToJson(_job), _warnings, false))
            {
                return;
            }

            _release = asked;
            ShowBar();
        }

        SetTab(2);
        Output.CaretIndex = 0;
        Output.Focus();

        string Place(CamWarning w) => w.Operations is [var op] && op < _job.Operations.Count && _job.Operations[op].Label is { Length: > 0 } label ? $"{w.Tag} · {label}" : w.Tag;
    }
}
