using System.Globalization;

namespace CncStudio.Core.Cam;

/// <summary>
/// CAM-DESCIDAS-01: o furo da Furação serve de entrada para a fresa? Ela desce reto, então o furo precisa ser do Ø dela para cima e ter esse
/// Ø aberto até o fundo do bolsão. A ponta cônica da broca não conta: ali sobra material.
/// </summary>
public static class PreDrillHole
{
    /// <summary>Folga da conferência (mm).</summary>
    private const double Tolerance = 0.01;

    private static string N(double v) => Math.Round(v, 2).ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"));

    /// <summary>A furação abre ou alarga um furo liso: o macho deixa rosca e não serve de entrada.</summary>
    public static bool Opens(CamOperationSpec s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Kind == JobOpKind.Drilling && s.Drill is { Cycle: not DrillCycleKind.Tap };
    }

    /// <summary>
    /// Por que a fresa <paramref name="mill"/> não pode descer até <paramref name="bottomZ"/> no furo desta furação; null = pode.
    /// <paramref name="number"/>: número da operação de furação no trabalho.
    /// </summary>
    public static string? Problem(CamOperationSpec drill, int number, CamTool mill, double bottomZ)
    {
        ArgumentNullException.ThrowIfNull(drill);
        ArgumentNullException.ThrowIfNull(mill);
        DrillSpec d = drill.Drill!;
        double hole = drill.Tool.Diameter;
        const string otherwise = "ou escolha a entrada em hélice.";
        if (hole < mill.Diameter - Tolerance)
        {
            return $"Pré-furo: o furo Ø{N(hole)} da operação {number} é menor que a fresa Ø{N(mill.Diameter)}, que desceria no material cheio. Fure com Ø{N(mill.Diameter)} ou maior, {otherwise}";
        }

        // mandrilhar não tem ponta de broca: o Ø vai inteiro até o fundo
        bool pointed = d.Cycle is not (DrillCycleKind.BoreFeed or DrillCycleKind.BoreStop);
        if (pointed && !(d.TipAngle > 0 && d.TipAngle < 180))
        {
            return $"Pré-furo: falta o ângulo da ponta da broca na operação {number}, então não dá para saber até onde o furo abre espaço para a fresa. Escolha a broca do armário com o ângulo ou ligue \"Ponta passa\" e digite, {otherwise}";
        }

        double tipZ = drill.Levels.BottomZ - d.BelowBottom(hole);
        double cone = pointed ? d.TipLength(mill.Diameter) : 0; // na altura em que o cone já tem o Ø da fresa
        double open = tipZ + cone;
        return open <= bottomZ + Tolerance ? null
            : $"Pré-furo: o furo Ø{N(hole)} da operação {number} abre espaço para a fresa Ø{N(mill.Diameter)} só até Z{N(open)}{(cone > 0 ? $" (a ponta chega a Z{N(tipZ)} e deixa um cone)" : "")}, e ela desce até Z{N(bottomZ)}. {(cone > 0 ? "A ponta precisa" : "O furo precisa")} chegar a Z{N(bottomZ - cone)}, {otherwise}";
    }
}
