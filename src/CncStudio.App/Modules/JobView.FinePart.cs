using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Step;

namespace CncStudio.App.Modules;

/// <summary>
/// STEP-PRECISAO-01: o acabamento 3D de peça STEP usa uma leitura mais fina do mesmo arquivo (<see cref="CamFinePart"/>). A leitura e o
/// percurso são feitos fora da tela; até terminarem, o programa não sai, como já acontece com o bruto por operação.
/// </summary>
public partial class JobView
{
    private const string FinePendingTitle = "Código CNC: lendo a peça na precisão do acabamento 3D…";

    /// <summary>O arquivo STEP da peça aberta, como foi lido: as leituras finas saem dele, mesmo que o arquivo mude no disco. Null em STL.</summary>
    private byte[]? _partStepFile;

    private int _fineVersion;

    /// <summary>Algum acabamento 3D espera a leitura fina.</summary>
    private bool FinePending => _build.Items.Any(CamJobBuilder.WaitsFine);

    /// <summary>O programa ainda depende de um cálculo fora da tela: Gerar, Enviar e Copiar esperam.</summary>
    private bool ProgramPending => _startPending || FinePending || _chainPending;

    private string PendingTitle => FinePending ? FinePendingTitle : _startPending ? StartPendingTitle : ChainPendingTitle;

    private void ForgetFinePart()
    {
        _partStepFile = null;
        _job.FinePart = null;
        _fineVersion++;
    }

    /// <summary>Peça nova, ou girada de novo: as leituras finas de antes não valem.</summary>
    private void StartFinePart(byte[]? stepFile)
    {
        ForgetFinePart();
        _partStepFile = stepFile;
        _job.FinePart = stepFile is null ? null : CamFinePart.Empty.WithDeferred(true);
    }

    /// <summary>Lê o que falta e calcula os acabamentos que esperam, fora da tela; no fim refaz o programa.</summary>
    private async void ReadFinePart()
    {
        int version = ++_fineVersion;
        if (!FinePending || _partStepFile is not { } file || _partMesh is not { } part || _job.PartStep is not { } step || _job.FinePart is not { } start)
        {
            return;
        }

        CamJob copy = _job.Copy(); // feita aqui, na tela: o cálculo roda em outra thread
        CamOperationSpec[] waiting = [.. _build.Items.Where(CamJobBuilder.WaitsFine).Select(x => _job.Operations[x.Index])];
        await Task.Delay(250); // mudanças seguidas: espera parar
        if (version != _fineVersion)
        {
            return;
        }

        IReadOnlyList<double> used = CamFinePart.Used(copy);
        CamFinePart fine;
        try
        {
            fine = await Task.Run(() =>
            {
                CamFinePart read = start;
                foreach (double deflection in used.Where(d => !read.Knows(d)))
                {
                    read = read.With(deflection, ReadFine(file, part.Raw, step, deflection), used);
                }

                copy.FinePart = read.WithDeferred(false);
                foreach (CamOperationSpec s in waiting)
                {
                    CamSurface3D.Build(copy, s); // fica guardado: o Refresh da tela só busca
                }

                return read;
            });
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            fine = used.Aggregate(start, (all, d) => all.With(d, null, used)); // a operação usa a malha de sempre e avisa
        }

        if (version != _fineVersion)
        {
            return;
        }

        _job.FinePart = fine;
        ShowFine();
        if (FinePending)
        {
            // não ficou guardado: calcula na tela, em vez de esperar para sempre
            _job.FinePart = fine.WithDeferred(false);
            ShowFine();
        }
    }

    /// <summary>A peça neste desvio, no lugar da malha de sempre; null = não foi lida (a operação avisa).</summary>
    private static TriangleMesh? ReadFine(byte[] file, TriangleMesh usual, JobPartStep step, double deflection)
    {
        try
        {
            return StepMeshReader.Read(file, deflection, CamFinePart.AngularDeflection).Mesh is { } raw
                ? CamJobPart.PlaceLike(raw, usual, step.Turns, step.TopAtZero) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null; // sem espaço ou permissão na pasta temporária
        }
    }

    /// <summary>Refaz o programa sem mexer no que está aberto ou sendo digitado.</summary>
    private void ShowFine()
    {
        string message = Errors.Text ?? "";
        Refresh(keep: true, props: false);
        Errors.Text = message;
    }
}
