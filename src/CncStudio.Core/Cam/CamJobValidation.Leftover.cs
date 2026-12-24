namespace CncStudio.Core.Cam;

/// <summary>Sobra no fim do programa para a lista de avisos: o resultado, ou por que não deu para conferir (<paramref name="Problem"/>).
/// <paramref name="TopOnly"/>: eixo rotativo, só a vista de cima foi comparada.</summary>
public sealed record CamLeftoverCheck(CamLeftoverResult? End, string? Problem = null, bool TopOnly = false);
