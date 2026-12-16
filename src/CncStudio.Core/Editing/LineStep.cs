namespace CncStudio.Core.Editing;

/// <summary>
/// LINHA-SIM-01: qual passo da simulação corresponde à linha do cursor no editor.
/// Cada passo termina num movimento; <c>stepLines[k]</c> é a linha desse último movimento.
/// </summary>
public static class LineStep
{
    /// <summary>
    /// Quantos passos executar para a simulação ficar no fim da linha <paramref name="line"/>:
    /// linha com movimento → último passe dela (ciclos com vários passes vão ao último);
    /// linha sem movimento (comentário, vazia, só M/S/T) → fim da última linha com movimento antes dela;
    /// antes de qualquer movimento → 0 (início). A primeira vez que a linha aparece vale (sub-rotina repetida).
    /// </summary>
    public static int StepsForLine(IReadOnlyList<int> stepLines, int line)
    {
        ArgumentNullException.ThrowIfNull(stepLines);
        int target = -1;
        for (int k = 0; k < stepLines.Count; k++)
        {
            int candidate = stepLines[k];
            if (candidate == line)
            {
                target = line;
                break;
            }

            if (candidate < line && candidate > target)
            {
                target = candidate;
            }
        }

        if (target < 0)
        {
            return 0;
        }

        int first = -1;
        for (int k = 0; k < stepLines.Count; k++)
        {
            if (stepLines[k] == target)
            {
                first = k;
                break;
            }
        }

        int last = first;
        while (last + 1 < stepLines.Count && stepLines[last + 1] == target)
        {
            last++;
        }

        return last + 1;
    }
}
