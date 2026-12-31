namespace CncStudio.Core.Cam;

/// <summary>CAM-AVISOS-01: o que sai do material simulado (G00, porta, corte além da peça e sobra).</summary>
public static partial class CamWarnings
{
    /// <summary>
    /// <paramref name="incomplete"/>: operações que faltam completar. Com elas a simulação para no meio: o que não deu para conferir vira
    /// uma linha só, como também quando o programa não sai por outra falta.
    /// </summary>
    private static List<CamWarning> Simulated(CamWarningInput input, int[] incomplete)
    {
        var list = new List<CamWarning>();
        bool skipped = false;
        void NotChecked(string text)
        {
            if (!input.Build.Ok)
            {
                skipped = true;
            }
            else if (!input.Calculating)
            {
                list.Add(new CamWarning(CamWarningLevel.Check, text) { Place = PlaceProgram });
            }
        }

        void Answer(PathAnswer answer)
        {
            list.AddRange(answer.Findings.Select(f => new CamWarning(f.Grave ? CamWarningLevel.Grave : CamWarningLevel.Check, f.Text, f.Operation is null ? null : "op")
            {
                Operations = f.Operation is { } op ? [op] : [], Place = f.Operation is null ? PlaceProgram : "Trabalho", Detail = f.Detail, Question = answer.Question, Line = f.Line, Point = f.Point,
            }));
            if (answer.Unchecked is { } why)
            {
                // o que falta no armário não espera o cálculo nem as outras operações
                if (answer.ToolData || (input.Build.Ok && !input.Calculating))
                {
                    list.Add(new CamWarning(CamWarningLevel.NotChecked, why, answer.ToolData ? CabinetTarget : null) { Place = answer.ToolData ? PlaceCabinet : PlaceProgram, Question = answer.Question });
                }

                skipped |= !input.Build.Ok;
            }
            else if (answer.State == PathState.Clear)
            {
                list.Add(new CamWarning(CamWarningLevel.Ok, ClearText(answer.Question)) { Question = answer.Question });
            }
        }

        PathReport? path = input.Path;
        Answer(path?[PathQuestion.Rapid] ?? PathCheck.Rapid(input.States, input.RapidsInStock));
        bool compared = input.Compare?.Any(c => c.Verdict is not (CamStockVerdict.NoState or CamStockVerdict.Disabled)) == true;
        PathAnswer? cut = path?[PathQuestion.Cut];
        bool together = cut is null && !compared && incomplete.Length == 0 && input.Leftover is { End: null }; // sem peça 3D: uma linha só para os dois
        if (cut is not null)
        {
            Answer(cut);
        }

        if (compared)
        {
            Gouge(input.Compare!, cut, list, NotChecked);
        }
        else if (!together && cut is null)
        {
            NotChecked("Peça × bruto: não conferido");
        }

        foreach (PathAnswer answer in path?.Answers.Where(a => a.Question is PathQuestion.Program or PathQuestion.Plunge) ?? [])
        {
            Answer(answer);
        }

        if (path is not null || input.Holder is not { Count: 0 }) // lista vazia = nenhuma operação para conferir
        {
            Answer(path?[PathQuestion.Holder] ?? PathCheck.Holder(input.Holder, input.Build.Ok));
        }

        foreach (PathAnswer answer in path?.Answers.Where(a => a.Question is PathQuestion.Fixture or PathQuestion.Rotary) ?? [])
        {
            Answer(answer);
        }

        if (incomplete.Length > 0)
        {
            skipped = true;
        }
        else if (input.Leftover is { } leftover)
        {
            Leftover(input.Job, leftover, list, NotChecked, together);
        }

        if (skipped && input.Job.Operations.Any(o => o.Enabled) && !input.Calculating)
        {
            string what = incomplete.Length == 0 ? "o que falta"
                : incomplete.Length == 1 ? $"a op. {incomplete[0] + 1}" : $"as op. {string.Join(", ", incomplete.SkipLast(1).Select(i => i + 1))} e {incomplete[^1] + 1}";
            list.Add(new CamWarning(CamWarningLevel.Check, $"Complete {what} para conferir sobra, G00 e corte além da peça até o fim") { Place = PlaceProgram });
        }

        return list;
    }

    /// <summary>O que a lista de conferidos diz de cada pergunta sem problema.</summary>
    private static string ClearText(PathQuestion question) => question switch
    {
        PathQuestion.Rapid => "G00 no material: nenhum (programa simulado)",
        PathQuestion.Cut => "Corte na peça pronta: nenhum",
        PathQuestion.Program => "Programa igual à trajetória",
        PathQuestion.Plunge => "Descida a prumo em material cheio: nenhuma",
        PathQuestion.Holder => "Porta-ferramenta não encosta no material (simulação)",
        PathQuestion.Fixture => "Fixação conferida",
        _ => "Giro do 4º eixo conferido",
    };

    /// <summary>
    /// Volume que cada operação cortou além da peça (mm³). O comparativo soma desde o começo do programa; aqui a operação só leva o que
    /// ela acrescentou. <paramref name="small"/>: abaixo de <see cref="CamStockCompare.SmallGougeVolume"/> ou raso demais (diferença de malha).
    /// </summary>
    public static IReadOnlyDictionary<int, double> GougeByOperation(IReadOnlyList<CamStockCompareSummary>? compare, bool small = false)
    {
        var found = new Dictionary<int, double>();
        double before = 0;
        bool started = false;
        foreach (CamStockCompareSummary s in compare ?? [])
        {
            if (s.Verdict is CamStockVerdict.NoState or CamStockVerdict.Disabled)
            {
                continue;
            }

            double added = s.GougeVolume - before;
            bool gouge = s.Verdict == CamStockVerdict.Gouge;
            if (small ? s.Verdict == CamStockVerdict.SmallGouge && added > 1e-6 : gouge && (!started || added >= CamStockCompare.SmallGougeVolume))
            {
                found[s.Index] = added;
                before = s.GougeVolume; // o que ficou abaixo do limite continua na conta da próxima
            }

            started |= gouge;
        }

        return found;
    }

    /// <summary>
    /// Volume cortado além da peça pela altura do material. Com a resposta do conferidor (<paramref name="cut"/>), só acrescenta a operação
    /// que ele não acusou.
    /// </summary>
    private static void Gouge(IReadOnlyList<CamStockCompareSummary> compare, PathAnswer? cut, List<CamWarning> list, Action<string> notChecked)
    {
        IReadOnlyDictionary<int, double> volumes = GougeByOperation(compare);
        HashSet<int> known = [.. (cut?.Findings ?? []).Select(f => f.Operation).OfType<int>()];
        foreach ((int index, double volume) in volumes.Where(v => !known.Contains(v.Key)))
        {
            list.Add(Op(CamWarningLevel.Grave, index, $"Cortou {CutVolume(volume)} além da peça", detail: "indicativo: confira na simulação") with { Question = PathQuestion.Cut });
        }

        foreach ((int index, double volume) in GougeByOperation(compare, small: true))
        {
            list.Add(Op(CamWarningLevel.Reminder, index, $"Corte além da peça desprezível ({CutVolume(volume)}): diferença de malha ou de grade"));
        }

        int blind = compare.Count(c => c.Verdict == CamStockVerdict.NoState);
        if (cut is not null)
        {
            return;
        }

        if (blind > 0)
        {
            notChecked($"Peça × bruto: não conferido em {blind} {(blind == 1 ? "operação" : "operações")}");
        }
        else if (volumes.Count == 0)
        {
            list.Add(new CamWarning(CamWarningLevel.Ok, "Peça × bruto: sem corte além da peça (indicativo)"));
        }
    }

    private static string CutVolume(double mm3) => mm3 >= 1000 ? (mm3 / 1000).ToString("0.0", Br) + " cm³" : mm3.ToString(mm3 >= 10 ? "0" : "0.##", Br) + " mm³";

    // ---------------------------------------------------------------- sobra (CAM-SOBRA-01)

    private static void Leftover(CamJob job, CamLeftoverCheck check, List<CamWarning> list, Action<string> notChecked, bool withGouge)
    {
        void Add(CamWarningLevel level, string text, string target = CamJobValidation.LeftoverNote) => list.Add(new CamWarning(level, text, target));
        if (check.End is not { } end)
        {
            notChecked($"{(withGouge ? "Sobra e corte além da peça: não conferidos" : "Sobra: não conferida")}{(check.Problem is { Length: > 0 } why ? $" ({CamWarning.LowerFirst(why).TrimEnd('.')})" : "")}");
            return;
        }

        double? min = job.LeftoverMin;
        if (min is null && end.Operations.Count > 0)
        {
            Add(CamWarningLevel.Check, "Sobra: digite a altura mínima para avisar", CamJobValidation.LeftoverMinTarget);
        }
        else if (min < end.CellSize)
        {
            Add(CamWarningLevel.Check, $"Sobra: a simulação mede a partir de {end.CellSize.ToString("0.00", Br)} mm; mais fina que isso não aparece", CamJobValidation.LeftoverMinTarget);
        }

        foreach (LeftoverRegion o in end.Operations)
        {
            list.Add(Op(min is { } m && o.Height > m ? CamWarningLevel.Check : CamWarningLevel.Reminder, o.Operation,
                $"{(o.Volume < 1.5 ? "Sobra" : "Sobram")} {Volume(o.Volume)}, até {Mm(o.Height)} mm de altura", CamJobValidation.LeftoverTarget,
                $"X {Mm(o.MinX)} a {Mm(o.MaxX)} · Y {Mm(o.MinY)} a {Mm(o.MaxY)}"));
        }

        // CAM-DESBASTE-ENTRADAS-01: medido logo depois do desbaste; a operação seguinte encontra esse material
        list.AddRange(end.Unreached.Select(o => Op(CamWarningLevel.Check, o.Operation, $"O desbaste não alcançou {Volume(o.Volume)} por falta de espaço, até {Mm(o.Height)} mm de altura",
            detail: "faça outro desbaste com fresa menor antes do acabamento, ou confira o acabamento")));

        if (end.Clean.Count > 0)
        {
            string which = end.Clean.Count == 1
                ? $"{end.Clean[0] + 1} · {Name(job.Operations[end.Clean[0]])}"
                : string.Join(", ", end.Clean.SkipLast(1).Select(i => i + 1)) + $" e {end.Clean[^1] + 1}";
            Add(CamWarningLevel.Ok, $"Op. {which}: sem sobra medida");
        }

        if (check.TopOnly)
        {
            Add(CamWarningLevel.Check, "Eixo rotativo: a sobra foi conferida só na vista de cima");
        }

        if (end.OutsideVolume >= 1)
        {
            Add(CamWarningLevel.Reminder, $"{Volume(end.OutsideVolume)} acima da peça 3D ficam fora das operações deste trabalho. Só informação.");
        }
    }

    private static string Name(CamOperationSpec s) => s.Label.Length > 0 ? s.Label : CamJobInfo.KindName(s);

    private static string Mm(double v) => Math.Round(v, 1).ToString("0.#", Br);

    private static string Volume(double mm3) => mm3 >= 1000 ? (mm3 / 1000).ToString("0.0", Br) + " cm³" : mm3.ToString("0", Br) + " mm³";
}
