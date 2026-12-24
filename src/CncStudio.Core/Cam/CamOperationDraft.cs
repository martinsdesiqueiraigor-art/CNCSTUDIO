namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-OK-01: rascunho de uma operação. As mudanças do painel ficam aqui, numa cópia do trabalho, até o OK: nada é recalculado e nada
/// entra no trabalho (nem o contorno que uma aresta da peça cria). Cancelar é jogar o rascunho fora.
/// </summary>
public sealed class CamOperationDraft
{
    private CamJob _copy;

    public CamOperationDraft(CamJob job, int index)
    {
        Index = index;
        From = job.Operations[index];
        _copy = job.Copy();
    }

    /// <summary>Posição da operação no trabalho.</summary>
    public int Index { get; }

    /// <summary>A operação de antes das mudanças.</summary>
    public CamOperationSpec From { get; }

    /// <summary>O trabalho como o painel o mostra: igual ao de verdade, com esta operação (e os contornos dela) mudada.</summary>
    public CamJob Job => _copy;

    public CamOperationSpec Now => _copy.Operations[Index];

    public void Edit(Func<CamOperationSpec, CamOperationSpec> change) => _copy.Operations[Index] = change(Now);

    /// <summary>
    /// Mudança que mexe nos contornos do trabalho (limite pela aresta, geometria do 3D). Parte sempre dos contornos de antes: escolher
    /// duas vezes não deixa sobra. Devolve o motivo se <paramref name="change"/> recusou; nada muda nesse caso.
    /// </summary>
    public string? EditGeometry(CamJob job, Func<CamJob, string?> change)
    {
        CamJob next = job.Copy();
        next.Operations[Index] = Now with { Geometry = From.Geometry, ContourIndex = From.ContourIndex, ContourIndices = From.ContourIndices };
        if (change(next) is { } why)
        {
            return why;
        }

        _copy = next;
        return null;
    }

    /// <summary>
    /// OK: põe a operação no trabalho, uma vez só. Caixa do programa, grupo e cor são os do trabalho (mudam na hora, na árvore). O contorno
    /// criado no rascunho só entra se a operação ainda o usa.
    /// </summary>
    public void Apply(CamJob job)
    {
        CamOperationSpec tree = job.Operations[Index];
        int before = job.Contours.Count;
        bool usesNew = Enumerable.Range(before, Math.Max(0, _copy.Contours.Count - before)).Any(c => CamJobFromGeometry.UsesContour(Now, c));
        bool sameGeometry = Equals(Now.Geometry, From.Geometry) && Now.ContourIndex == From.ContourIndex;
        if (usesNew || !sameGeometry)
        {
            List<Contour> contours = [.. _copy.Contours.Take(usesNew ? _copy.Contours.Count : before)];
            job.Contours.Clear();
            job.Contours.AddRange(contours);
        }

        CamOperationSpec next = OpOrigin.Track(From, Now) with { Enabled = tree.Enabled, Group = tree.Group, Color = tree.Color };
        if (sameGeometry)
        {
            // a peça pode ter sido lida enquanto o rascunho estava aberto: vale o que a leitura disse
            next = CamJobInfo.SetMissing(next, CamJobFromGeometry.ReselectField, tree.MissingFields.Contains(CamJobFromGeometry.ReselectField));
        }

        job.Operations[Index] = next;
        if (next.Tool.Number == From.Tool.Number && next.Tool.F == From.Tool.F && (next.Tool.Diameter != From.Tool.Diameter || next.Tool.Name != From.Tool.Name))
        {
            // Geometria vale para a mesma ferramenta (mesmo F; sem F, mesmo T); rotação e avanços ficam em cada operação
            job.ApplyToolGeometry(next.Tool);
        }
    }
}
