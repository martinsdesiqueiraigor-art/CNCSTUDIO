using CncStudio.Core.Scene;

namespace CncStudio.Core.Cam;

/// <summary>TORNO-RESTO-01: linhas do Validar de alcance da pastilha, rosca sem alívio e balanço da barra interna.</summary>
public static partial class LatheJobValidation
{
    /// <summary>Balanço máximo da barra de aço (× Ø), pelos catálogos (Sandvik, Iscar).</summary>
    public const double SteelBarRatio = 4;

    /// <summary>Alcance da pastilha nos rebaixos, por operação de torneamento. Nada fora do alcance = uma linha ✓.</summary>
    public static IEnumerable<LatheCheckItem> Reach(LatheJob job, IReadOnlyList<LatheOpResult> items)
    {
        var lines = new List<LatheCheckItem>();
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (s is not { Enabled: true, Kind: LatheOpKind.Turning, Turning: { } t } || i >= items.Count || !items[i].Ok || job.ContourFor(s) is not { } contour)
            {
                continue;
            }

            LatheRestPlan? plan = t.RestOnly ? LatheRest.Of(job, i, contour) : null;
            LatheRegion? region = plan?.Region ?? t.Region;
            (double zf, double zb) = Range(contour, region, s.IsInternal);
            if (LatheReach.MaxAngle(s.Tool) is not { } angle)
            {
                if (LatheReach.Within(LatheReach.Envelope(contour, 0, s.IsInternal).Rest, zf, zb).Count > 0)
                {
                    lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: alcance da pastilha no rebaixo não conferido (falta o código da pastilha ou do suporte)", "op", i));
                }

                continue;
            }

            IReadOnlyList<LatheRestArea> rest = LatheReach.Within(LatheReach.Envelope(contour, angle.Degrees, s.IsInternal).Rest, zf, zb);
            if (rest.Count == 0)
            {
                continue;
            }

            string deg = LatheReach.N(angle.Degrees) + "°";
            if (t.Undercut == LatheUndercut.Plunge)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: rebaixo mais íngreme que a pastilha ({deg}) em {LatheReach.Describe(rest)}: a aresta de trás corta a peça", "op", i));
            }
            else if (t.RestOnly)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1} (só o resto): a pastilha ({deg}) ainda deixa resto em {LatheReach.Describe(rest)}", "op", i));
            }
            else if (RestCutter(job, items, i) is { } j)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Ok, $"Alcance: op. {j + 1} corta o resto da op. {i + 1} ({LatheReach.Describe(rest)})", "op", j));
            }
            else
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: fica resto em {LatheReach.Describe(rest)} sem operação \"Só o resto\" depois", "op", i));
            }
        }

        return lines.Count > 0 ? lines : [new LatheCheckItem(LatheCheckState.Ok, "Alcance da pastilha: nenhum rebaixo fora do alcance")];
    }

    /// <summary>Operação "Só o resto" ligada depois de <paramref name="i"/> que gera e conta com ela.</summary>
    private static int? RestCutter(LatheJob job, IReadOnlyList<LatheOpResult> items, int i)
    {
        for (int j = i + 1; j < job.Operations.Count; j++)
        {
            LatheOperationSpec o = job.Operations[j];
            if (o is { Enabled: true, Kind: LatheOpKind.Turning, Turning.RestOnly: true } && o.IsInternal == job.Operations[i].IsInternal && j < items.Count && items[j].Ok)
            {
                return j;
            }
        }

        return null;
    }

    private static (double ZFront, double ZBack) Range(LatheProfile contour, LatheRegion? region, bool isInternal)
    {
        if (region is { IsFull: false } r && LatheRegions.Cut(contour, r, isInternal, out _) is { } piece)
        {
            return (piece.Piece.Start.X, piece.Piece.End.X);
        }

        return (contour.Start.X, contour.End.X);
    }

    /// <summary>
    /// Rosca sem alívio: o fim do passe (fim da rosca − recuo − meio passo da pastilha) não pode encontrar material acima da crista
    /// (externa) ou abaixo dela (interna). O material é o perfil, rebaixado pelos canais ligados antes da rosca.
    /// </summary>
    public static IEnumerable<LatheCheckItem> ThreadRelief(LatheJob job, IReadOnlyList<LatheOpResult> items)
    {
        var lines = new List<LatheCheckItem>();
        int count = 0;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (s is not { Enabled: true, Kind: LatheOpKind.Threading } || i >= items.Count || items[i].Result?.Operation?.Thread is not { } th)
            {
                continue;
            }

            count++;
            LatheProfile? contour = th.Internal ? job.Bore : job.Profile;
            if (contour is null)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: alívio da rosca não conferido (sem o {(th.Internal ? "furo" : "perfil")} da peça)", "op", i));
                continue;
            }

            double zRun = th.EndZ - th.Overrun - (th.Pitch / 2);
            double sign = th.Internal ? -1 : 1;
            (double Z, double R)? hit = null;
            foreach (Point2 q in contour.Segments.SelectMany(g => g.Sample(0.01)))
            {
                if (q.X > th.EndZ + 1e-6 || q.X < zRun - 1e-6)
                {
                    continue;
                }

                double r = Material(job, i, q.X, q.Y, th.Internal);
                if (sign * (r - th.CrestRadius) > 0.01 && (hit is null || q.X > hit.Value.Z))
                {
                    hit = (q.X, r);
                }
            }

            if (hit is { } h)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning,
                    $"Op. {i + 1}: rosca sem alívio: o fim do passe (Z{LatheReach.Z(zRun)}) bate no ressalto Ø{N(h.R * 2)} em Z{LatheReach.Z(h.Z)}. Faça um canal de alívio ou encurte a rosca", "op", i));
            }
        }

        if (count == 0)
        {
            return [new LatheCheckItem(LatheCheckState.Ok, "Rosca: nenhuma neste trabalho")];
        }

        return lines.Count > 0 ? lines : [new LatheCheckItem(LatheCheckState.Ok, count == 1 ? "Rosca com alívio: o fim do passe não bate em ressalto" : $"Roscas com alívio ({count}): o fim do passe não bate em ressalto")];
    }

    /// <summary>Raio do material em <paramref name="z"/>: o perfil, rebaixado pelos canais ligados antes da operação <paramref name="before"/>.</summary>
    private static double Material(LatheJob job, int before, double z, double profileR, bool isInternal)
    {
        double r = profileR;
        for (int k = 0; k < before; k++)
        {
            if (job.Operations[k] is { Enabled: true, Kind: LatheOpKind.Grooving, Groove: { } g } && g.Internal == isInternal
                && z <= g.ZStart + 1e-6 && z >= g.ZStart - g.Width - 1e-6)
            {
                double bottom = g.BottomDiameter / 2;
                r = isInternal ? Math.Max(r, bottom) : Math.Min(r, bottom);
            }
        }

        return r;
    }

    /// <summary>Balanço da barra interna: fundo do corte ÷ Ø da barra (pelo código do suporte). Barra de aço até 4×Ø.</summary>
    public static IEnumerable<LatheCheckItem> BoringBar(LatheJob job, IReadOnlyList<LatheOpResult> items)
    {
        var lines = new List<LatheCheckItem>();
        double worst = 0;
        int count = 0;
        double face = job.Bore?.Start.X ?? job.Profile?.Start.X ?? 0;
        for (int i = 0; i < job.Operations.Count; i++)
        {
            LatheOperationSpec s = job.Operations[i];
            if (!s.Enabled || !s.IsInternal || i >= items.Count || items[i].Result?.Operation is not { } op || LowestCutZ(s, op) is not { } low)
            {
                continue;
            }

            count++;
            string code = (s.Tool.HolderCode ?? "").Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
            if (InsertIso.BoringBarDiameter(code) is not { } bar)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: balanço da barra não conferido (Ø da barra fora do código do suporte)", "op", i));
                continue;
            }

            if (code[0] is not ('S' or 'A'))
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning, $"Op. {i + 1}: balanço da barra não conferido (barra de metal duro ou antivibração)", "op", i));
                continue;
            }

            double ratio = (face - low) / bar;
            worst = Math.Max(worst, ratio);
            if (ratio > SteelBarRatio + 1e-9)
            {
                lines.Add(new LatheCheckItem(LatheCheckState.Warning,
                    $"Op. {i + 1}: balanço da barra {LatheReach.N(ratio)}×Ø ({code.Split('-')[0]}, até Z{LatheReach.Z(low)}); barra de aço até {N(SteelBarRatio)}×Ø", "op", i));
            }
        }

        if (count == 0)
        {
            return [new LatheCheckItem(LatheCheckState.Ok, "Balanço da barra interna: nenhuma operação interna")];
        }

        return lines.Count > 0 ? lines : [new LatheCheckItem(LatheCheckState.Ok, $"Balanço da barra interna: até {LatheReach.N(worst)}×Ø (aço até {N(SteelBarRatio)}×Ø)")];
    }
}
