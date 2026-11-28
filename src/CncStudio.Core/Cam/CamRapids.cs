namespace CncStudio.Core.Cam;

/// <summary>CAM-RAPIDO-02: rápido nunca sobe nem desce andando em X/Y (sobe reto, anda, desce reto), como nos CAMs de mercado.</summary>
public static class CamRapids
{
    public static IReadOnlyList<ToolMove> Straighten(IReadOnlyList<ToolMove> moves)
    {
        var result = new List<ToolMove>(moves.Count + 8);
        foreach (ToolMove m in moves)
        {
            if (m.Kind == MoveKind.Rapid && m.RotaryLetter is null && result.Count > 0 && result[^1].RotaryLetter is null)
            {
                ToolMove last = result[^1];
                bool travels = Math.Abs(last.X - m.X) > 1e-9 || Math.Abs(last.Y - m.Y) > 1e-9;
                if (travels && last.Z < m.Z - 1e-9)
                {
                    result.Add(new ToolMove(MoveKind.Rapid, last.X, last.Y, m.Z)); // sobe reto antes de andar
                }
                else if (travels && last.Z > m.Z + 1e-9)
                {
                    result.Add(new ToolMove(MoveKind.Rapid, m.X, m.Y, last.Z)); // anda na altura em que está, depois desce reto
                }
            }

            result.Add(m);
        }

        return result;
    }
}
