using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CAM-RAMPA-CONT-01: entrada em rampa pelo próprio percurso no contorno (por dentro, por fora), espiral e arquivo.</summary>
public class CamRampaCont01Tests
{
    private static readonly CamTool Tool6 = new(2, 6, 12000, 1500, 400);

    // canal 35 × 8 de cantos R3,99 (o da F1), 3 passes de 2 mm
    private static readonly Contour Canal = Contour.FromPoints([new(5, -34), new(40, -34), new(40, -26), new(5, -26)]);

    private static readonly CamLevels Passes = new(25, 2, 0, -6, 2);

    private static CamOperation Run(Contour c, ContourParams p, CamLevels? levels = null)
    {
        OperationResult r = CamOperations.Contour(c, Tool6, levels ?? Passes, p);
        Assert.True(r.Ok, r.Error);
        return r.Operation!;
    }

    // comprimento em XY de um movimento (arco: pelo raio e pelo ângulo)
    private static double XyLength(ToolMove from, ToolMove to)
    {
        if (to.Kind is MoveKind.ArcCcw or MoveKind.ArcCw && to.Center is { } c)
        {
            double a0 = Math.Atan2(from.Y - c.Y, from.X - c.X), a1 = Math.Atan2(to.Y - c.Y, to.X - c.X);
            double sweep = Math.Abs(a1 - a0);
            sweep = Math.Min(sweep, (2 * Math.PI) - sweep);
            return sweep * Math.Sqrt(((from.X - c.X) * (from.X - c.X)) + ((from.Y - c.Y) * (from.Y - c.Y)));
        }

        return Math.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Y - from.Y) * (to.Y - from.Y)));
    }

    [Fact]
    public void Rampa_desce_inclinada_sem_mergulho_abaixo_do_passe_anterior()
    {
        CamOperation op = Run(Canal, new ContourParams(ContourSide.Inside, true, false, 0, 1) { RampAngle = 3 });
        IReadOnlyList<ToolMove> m = op.Moves;
        double slope = Math.Tan(3 * Math.PI / 180);
        double reached = 0; // fundo já cortado (topo das Alturas = 0)
        for (int i = 1; i < m.Count; i++)
        {
            if (m[i].Kind == MoveKind.Rapid)
            {
                continue;
            }

            double dz = m[i - 1].Z - m[i].Z;
            double xy = XyLength(m[i - 1], m[i]);
            if (dz > 1e-6)
            {
                // descida só em Z (sem XY) só até o fundo já cortado; abaixo dele, inclinada no máximo no ângulo
                if (xy < 1e-6)
                {
                    Assert.True(m[i].Z >= reached - 1e-6, $"mergulho vertical até Z{m[i].Z} abaixo do passe anterior Z{reached} (movimento {i})");
                }
                else
                {
                    Assert.True(dz <= (xy * slope) + 1e-6, $"rampa mais inclinada que 3° no movimento {i}");
                }
            }

            reached = Math.Min(reached, m[i].Z);
        }

        Assert.Equal(-6, m.Where(q => q.Kind != MoveKind.Rapid).Min(q => q.Z), 6);
        Assert.Contains(op.Warnings, w => w.StartsWith("Entrada em rampa de 3°", StringComparison.Ordinal));
        Assert.DoesNotContain(op.Warnings, w => w.Contains("desce na vertical", StringComparison.Ordinal));
    }

    [Fact]
    public void Percurso_curto_desce_em_espiral()
    {
        // percurso do canal com Ø6: ≈ 2 × (29 + 2) = 62 mm; 2 mm a 1° pedem ≈ 115 mm: mais de uma volta
        CamOperation op = Run(Canal, new ContourParams(ContourSide.Inside, true, false, 0, 1) { RampAngle = 1 }, new CamLevels(25, 2, 0, -2, 2));
        IReadOnlyList<ToolMove> m = op.Moves;
        int firstCut = m.ToList().FindIndex(q => q.Kind != MoveKind.Rapid && q.Z < -1e-6);
        int bottom = m.ToList().FindIndex(q => q.Kind != MoveKind.Rapid && Math.Abs(q.Z + 2) < 1e-6);
        double ramp = 0;
        for (int i = firstCut; i <= bottom; i++)
        {
            ramp += XyLength(m[i - 1], m[i]);
        }

        Assert.InRange(ramp, (2 / Math.Tan(Math.PI / 180)) - 0.01, (2 / Math.Tan(Math.PI / 180)) + 0.01);
        Assert.True(ramp > 62);
    }

    [Fact]
    public void Vertical_gera_o_programa_de_antes()
    {
        var p = new ContourParams(ContourSide.Inside, true, false, 0, 1);
        CamOperation vertical = Run(Canal, p);
        CamOperation zero = Run(Canal, p with { RampAngle = 0 });
        Assert.Equal(vertical.Moves, zero.Moves);
        Assert.Contains(vertical.Warnings, w => w.Contains("desce na vertical", StringComparison.Ordinal));
    }

    [Fact]
    public void Por_fora_tambem_desce_em_rampa()
    {
        Contour box = Contour.Rectangle(0, 0, 40, 30);
        CamOperation op = Run(box, new ContourParams(ContourSide.Outside) { RampAngle = 5 });
        Assert.Equal(-6, op.Moves.Where(q => q.Kind != MoveKind.Rapid).Min(q => q.Z), 6);
        Assert.DoesNotContain(op.Warnings, w => w.Contains("desce na vertical", StringComparison.Ordinal));
    }

    [Fact]
    public void Rampa_com_G41_ou_angulo_fora_nao_gera()
    {
        Assert.Contains("G41/G42", CamOperations.Contour(Canal, Tool6, Passes, new ContourParams(ContourSide.Outside, true, true, 0, 5) { RampAngle = 3 }).Error);
        Assert.Contains("ângulo da rampa", CamOperations.Contour(Canal, Tool6, Passes, new ContourParams(ContourSide.Inside, true, false, 0, 1) { RampAngle = 60 }).Error);
    }

    [Fact]
    public void Arquivo_guarda_a_rampa_so_quando_existe()
    {
        CamJob job = CamJobJson.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia", "fresa-bloco-siemens.casillas-job")).Replace("\r\n", "\n")).Job!;
        int i = job.Operations.FindIndex(o => o.ContourParams is not null);
        Assert.True(i >= 0);
        Assert.DoesNotContain("\"rampa\"", CamJobJson.ToJson(job), StringComparison.Ordinal);

        job.Operations[i] = job.Operations[i] with { ContourParams = job.Operations[i].ContourParams! with { RampAngle = 3 } };
        CamJob again = CamJobJson.FromJson(CamJobJson.ToJson(job)).Job!;
        Assert.Equal(3, again.Operations[i].ContourParams!.RampAngle);
    }

    [Fact]
    public void Rampa_escolhida_sem_angulo_fica_pendente()
    {
        CamOperationSpec s = CamJobInfo.NewOperation(JobOpKind.Contour, ContourSide.Inside, 0);
        Assert.False(CamJobInfo.ContourRamped(s));
        s = CamJobInfo.SetMissing(s, CamJobInfo.ContourRampField, true);
        Assert.True(CamJobInfo.ContourRamped(s));
        Assert.Contains(CamJobInfo.ContourRampField, CamJobInfo.MissingError(s));
    }
}
