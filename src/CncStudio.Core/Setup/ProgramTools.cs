using CncStudio.Core.Cam;
using CncStudio.Core.Execution;
using CncStudio.Core.Geometry;
using CncStudio.Core.Scene;

namespace CncStudio.Core.Setup;

/// <summary>
/// SIM-TORNO-01: as ferramentas escritas no cabeçalho do programa (FERRAMENTA T4 BROCA D8...) contra as que já estavam com o mesmo T.
/// O T é só a posição na torre daquele programa, então o programa vale por cima do que foi preenchido sozinho ("minhas ferramentas" na
/// web, banco no .exe). O setup que a pessoa salvou para o programa continua mandando; <see cref="Differences"/> diz onde ele diverge.
/// </summary>
public static class ProgramTools
{
    /// <summary>
    /// Setup que a simulação usa, no .exe e na web: ferramentas do programa (<see cref="WithProgram"/>), depois bruto e códigos do
    /// programa (<see cref="SetupBinding.ProgramFirst"/>). Cópia; o original não muda.
    /// </summary>
    public static MachiningSetup ForSimulation(MachiningSetup? setup, MachineKind machine, string programText, Bounds3 cutting, bool autoFilled = false) =>
        SetupBinding.ProgramFirst(WithProgram(setup, programText, autoFilled), machine, programText, cutting);

    /// <summary>
    /// Cópia do setup com as ferramentas do cabeçalho. T que o setup não tem entra (no torno, com a broca e o Ø dela). T que já existe só é
    /// trocado com <paramref name="autoFilled"/> (lista preenchida sozinha, não salva pela pessoa) e se for diferente do programa.
    /// </summary>
    public static MachiningSetup WithProgram(MachiningSetup? setup, string programText, bool autoFilled)
    {
        MachiningSetup copy = setup?.Clone() ?? MachiningSetup.CreateDefault("");
        if (CamHandoffProgram.Read(programText ?? "") is not { } program)
        {
            return copy;
        }

        bool lathe = IsLathe(program);
        foreach (HandoffTool h in program.Tools)
        {
            int at = copy.Tools.FindIndex(t => t.Number == h.Number);
            if (at >= 0 && !(autoFilled && Differs(copy.Tools[at], h)))
            {
                continue;
            }

            if (Usable(h) is not { } tool)
            {
                continue;
            }

            if (at >= 0)
            {
                copy.Tools[at] = tool;
            }
            else if (lathe && copy.Tools.Count < MachiningSetup.MaxTools)
            {
                copy.Tools.Add(tool);
            }
        }

        return copy;
    }

    /// <summary>T do setup diferentes do que o cabeçalho do programa de torno diz, em ordem. Vazio = iguais, sem cabeçalho ou fresa.</summary>
    public static IReadOnlyList<int> Differences(MachiningSetup? setup, string programText)
    {
        if (setup is null || setup.Tools.Count == 0 || CamHandoffProgram.Read(programText ?? "") is not { } program || !IsLathe(program))
        {
            return [];
        }

        return [.. program.Tools.Where(h => setup.ToolOf(h.Number) is { } own && Usable(h) is not null && Differs(own, h)).Select(h => h.Number).Order()];
    }

    /// <summary>Texto do aviso do Setup salvo diferente do programa (o mesmo no .exe e na web).</summary>
    public static string Notice(IReadOnlyList<int> different) =>
        $"{string.Join(", ", different.Select(t => "T" + t))}: o Setup salvo é diferente do programa. A simulação usa o Setup.";

    /// <summary>T que o cabeçalho do programa descreve: o banco do .exe não preenche esses pelo mesmo número.</summary>
    public static IReadOnlySet<int> Declared(string programText) =>
        CamHandoffProgram.Read(programText ?? "") is { } program
            ? program.Tools.Where(h => ProgramSetupHeader.FromHeader(h) is not null).Select(h => h.Number).ToHashSet()
            : new HashSet<int>();

    private static bool IsLathe(CamHandoff program) =>
        program.Machine == CamHandoff.Lathe || program.Tools.Any(h => ProgramSetupHeader.FromHeader(h) is { IsLathe: true });

    // Ferramenta do cabeçalho que dá para simular: tipo conhecido e, fora das de tornear, com o Ø escrito (nada suposto)
    private static SetupTool? Usable(HandoffTool h) =>
        h.Number is >= 1 and <= 9999 && ProgramSetupHeader.FromHeader(h) is { } t && (t.IsLathe || h.Diameter > 0) && t.Validate() is null ? t : null;

    // Só compara o que o cabeçalho escreveu e que muda o corte: tipo, Ø, ponta da broca, raio, largura do bedame e forma da pastilha
    private static bool Differs(SetupTool own, HandoffTool h)
    {
        if (ProgramSetupHeader.FromHeader(h) is not { } program)
        {
            return false;
        }

        static bool Other(double a, double? b) => b is > 0 and var v && Math.Abs(a - v) > 0.001;
        if (own.Kind != program.Kind)
        {
            return true;
        }

        if (!own.IsLathe)
        {
            return Other(own.Diameter, h.Diameter)
                || (own.Kind == ToolKind.Drill && Other(own.TipAngle, h.TipAngle))
                || (own.Kind == ToolKind.BullNoseEndMill && Other(own.CornerRadius, h.CornerRadius));
        }

        if (own.Kind is ToolKind.ThreadExternal or ToolKind.ThreadInternal)
        {
            return false;
        }

        if (own.Kind is ToolKind.PartExternal or ToolKind.PartInternal or ToolKind.PartFace)
        {
            return Other(own.InsertWidth, h.InsertWidth) || Other(own.CornerRadius, h.NoseRadius);
        }

        return (own.CornerRadius > 0 && Other(own.CornerRadius, h.NoseRadius))
            || (InsertIso.Parse(own.IsoCode) is { } a && InsertIso.Parse(h.IsoCode) is { } b && (a.Shape != b.Shape || Math.Abs(a.Size - b.Size) > 0.001));
    }
}
