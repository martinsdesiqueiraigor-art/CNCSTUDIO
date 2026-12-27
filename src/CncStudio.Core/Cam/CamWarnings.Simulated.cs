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

        Rapids(input, list, NotChecked);
        bool compared = input.Compare?.Any(c => c.Verdict is not (CamStockVerdict.NoState or CamStockVerdict.Disabled)) == true;
        bool together = !compared && incomplete.Length == 0 && input.Leftover is { End: null }; // sem peça 3D: uma linha só para os dois
        if (compared)
        {
            Gouge(input.Compare!, list, NotChecked);
        }
        else if (!together)
        {
            NotChecked("Peça × bruto: não conferido");
        }

        Holder(input, list, NotChecked);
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

    private static void Rapids(CamWarningInput input, List<CamWarning> list, Action<string> notChecked)
    {
        CamStockState[] hits = [.. (input.States ?? []).Where(s => s.RapidHits > 0)];
        foreach (CamStockState s in hits)
        {
            string where = s.RapidPoint is { } p ? $"X{N(Math.Round(p.X, 3))} Y{N(Math.Round(p.Y, 3))} Z{N(Math.Round(p.Z, 3))}" : "";
            list.Add(Op(CamWarningLevel.Grave, s.Index, $"{(s.RapidHits == 1 ? "G00 entra" : $"{s.RapidHits} G00 entram")} no material: confira a ordem das operações ou as alturas",
                detail: where.Length > 0 ? "ex.: " + where : null));
        }

        if (input.RapidsInStock is not { } lines)
        {
            notChecked("G00 no material: não conferido");
        }
        else if (lines.Count > 0 && hits.Length == 0)
        {
            // só a simulação do programa inteiro acusou (ex.: entre uma operação e outra)
            list.Add(new CamWarning(CamWarningLevel.Grave,
                $"G00 no material: {lines.Count} (linha{(lines.Count > 1 ? "s" : "")} {string.Join(", ", lines.Take(5))}{(lines.Count > 5 ? "…" : "")})") { Place = PlaceProgram });
        }
        else if (lines.Count == 0 && hits.Length == 0)
        {
            list.Add(new CamWarning(CamWarningLevel.Ok, "G00 no material: nenhum (programa simulado)"));
        }
    }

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

    private static void Gouge(IReadOnlyList<CamStockCompareSummary> compare, List<CamWarning> list, Action<string> notChecked)
    {
        IReadOnlyDictionary<int, double> cut = GougeByOperation(compare);
        foreach ((int index, double volume) in cut)
        {
            list.Add(Op(CamWarningLevel.Grave, index, $"Cortou {CutVolume(volume)} além da peça", detail: "indicativo: confira na simulação"));
        }

        foreach ((int index, double volume) in GougeByOperation(compare, small: true))
        {
            list.Add(Op(CamWarningLevel.Reminder, index, $"Corte além da peça desprezível ({CutVolume(volume)}): diferença de malha ou de grade"));
        }

        int blind = compare.Count(c => c.Verdict == CamStockVerdict.NoState);
        if (blind > 0)
        {
            notChecked($"Peça × bruto: não conferido em {blind} {(blind == 1 ? "operação" : "operações")}");
        }
        else if (cut.Count == 0)
        {
            list.Add(new CamWarning(CamWarningLevel.Ok, "Peça × bruto: sem corte além da peça (indicativo)"));
        }
    }

    private static string CutVolume(double mm3) => mm3 >= 1000 ? (mm3 / 1000).ToString("0.0", Br) + " cm³" : mm3.ToString(mm3 >= 10 ? "0" : "0.##", Br) + " mm³";

    /// <summary>CAM-SUPORTE-01: o porta contra o material (<see cref="CamStockTimeline.CheckHolder"/>); sem dado nunca vira ✓.</summary>
    private static void Holder(CamWarningInput input, List<CamWarning> list, Action<string> notChecked)
    {
        if (input.Holder is not { Count: > 0 } results)
        {
            if (input.Holder is null)
            {
                notChecked("Porta-ferramenta não conferido");
            }

            return;
        }

        CamHolderResult[] hit = [.. results.Where(r => r.State == CamHolderState.Hit)];
        list.AddRange(hit.Select(r => Op(CamWarningLevel.Grave, r.Index, "Porta-ferramenta encosta no material")));
        // uma linha só para o que falta, com os F (a lista por operação encheria o painel)
        CamHolderResult[] unknown = [.. results.Where(r => r.State == CamHolderState.NoData && r.Missing!.StartsWith('F'))];
        if (unknown.Length > 0)
        {
            var groups = unknown.Select(r => r.Missing!.Split(": ")).GroupBy(m => m[1])
                .Select(g => $"{g.Key} ({Range([.. g.Select(m => m[0]).Distinct()])})");
            list.Add(new CamWarning(CamWarningLevel.Check, $"Porta não conferido: falta {string.Join("; ", groups)}") { Place = PlaceCabinet });
        }

        int[] blind = [.. results.Where(r => r.State == CamHolderState.NoState).Select(r => r.Index + 1)];
        if (blind.Length > 0)
        {
            notChecked($"Porta não conferido (sem material simulado): op. {string.Join(", ", blind)}");
        }

        if (hit.Length == 0 && blind.Length == 0 && results.All(r => r.State == CamHolderState.Clear))
        {
            list.Add(new CamWarning(CamWarningLevel.Ok, "Porta-ferramenta não encosta no material (simulação)"));
        }
    }

    /// <summary>"F1 a F6" quando seguidos (três ou mais); senão "F1, F3 e F6".</summary>
    private static string Range(string[] names)
    {
        int[] n = [.. names.Select(x => int.TryParse(x.AsSpan(1), out int v) ? v : -1).Order()];
        string letter = names[0][..1];
        return n.Length == 1 ? letter + n[0]
            : n.Length > 2 && n[^1] - n[0] == n.Length - 1 ? $"{letter}{n[0]} a {letter}{n[^1]}"
            : string.Join(", ", n.SkipLast(1).Select(v => letter + v)) + $" e {letter}{n[^1]}";
    }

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
