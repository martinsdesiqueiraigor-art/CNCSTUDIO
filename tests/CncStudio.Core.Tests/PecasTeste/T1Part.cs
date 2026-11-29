using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-T1-01: peça-teste de torno CASILLAS-T1 (eixo de alumínio; bruto barra Ø50 × 90 com a face em Z+1; zero na face pronta).
/// Monta o banco de torno e o trabalho de referência em código, como a tela monta. Os arquivos ficam em <c>tests/pecas-teste/T1/</c>;
/// só são regravados com a variável de ambiente <c>T1_REGRAVAR=1</c> (depois de uma mudança intencional, conferida à mão).
/// </summary>
/// <remarks>
/// O torno tem um perfil só por trabalho, e o torneamento usa ele inteiro (achado: não há perfil interno nem escolha de trecho por
/// operação, TORNO-PERFIL-01). Por isso o torneamento interno Ø12 → Ø18 fica fora do trabalho e vira achado na Volta.
/// </remarks>
internal static class T1Part
{
    public const string Name = "T1";

    public static string Folder
    {
        get
        {
            string? dir = AppContext.BaseDirectory;
            while (dir is not null && !Directory.Exists(Path.Combine(dir, "tests", "pecas-teste", "T1")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return Path.Combine(dir ?? throw new DirectoryNotFoundException("tests/pecas-teste/T1 não encontrado"), "tests", "pecas-teste", "T1");
        }
    }

    public static string PathOf(string file) => Path.Combine(Folder, file);

    public static string Read(string file) => File.ReadAllText(PathOf(file)).Replace("\r\n", "\n");

    public static bool Rewrite => Environment.GetEnvironmentVariable("T1_REGRAVAR") == "1";

    // ---- banco da peça (T1.casillas-ferramentas, torno). TORNO-FERR-01: lado, referência e suporte nas ferramentas de pastilha e
    // nos bedames; as brocas ficam sem (não se aplicam); o corretor fica vazio em todas (igual ao T)

    public static ToolBank Bank() => new("t1-banco", "T1 aluminio", ToolBankMachine.Lathe)
    {
        Tools =
        [
            new BankTool(1) { Name = "Desbaste ext. R0.8", Type = BankToolType.TurnExternal, NoseRadius = 0.8, IsoCode = "DCMT 11T308", Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip, HolderCode = "SDJCR 2525M11" },
            new BankTool(2) { Name = "Acabamento ext. R0.4", Type = BankToolType.TurnExternal, NoseRadius = 0.4, IsoCode = "VCMT 160404", Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip, HolderCode = "SVJCR 2525M16" },
            new BankTool(3) { Name = "Bedame canal 3", Type = BankToolType.PartExternal, InsertWidth = 3, Hand = LatheToolHand.Right, Reference = LatheToolReference.FrontEdge, HolderCode = "MGEHR 2525-3" },
            new BankTool(4) { Name = "Rosca ext. 60", Type = BankToolType.ThreadExternal, TipAngle = 60, Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip, HolderCode = "SER 2525M16" },
            new BankTool(5) { Name = "Broca de centro D6", Type = BankToolType.Drill, Diameter = 6, TipAngle = 90 },
            new BankTool(6) { Name = "Broca D12", Type = BankToolType.Drill, Diameter = 12, TipAngle = 118 },
            new BankTool(7) { Name = "Barra interna R0.4", Type = BankToolType.TurnInternal, NoseRadius = 0.4, Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip, HolderCode = "S16Q-SCLCR09" },
            new BankTool(8) { Name = "Bedame de face 3", Type = BankToolType.PartExternal, InsertWidth = 3, Hand = LatheToolHand.Right, Reference = LatheToolReference.FrontEdge, HolderCode = "MGEHR 2525-3" },
            new BankTool(9) { Name = "Bedame sangrar 3", Type = BankToolType.PartExternal, InsertWidth = 3, Hand = LatheToolHand.Right, Reference = LatheToolReference.FrontEdge, HolderCode = "MGEHR 2525-3" },
        ],
    };

    // ---- perfil externo, em (Z, raio), da face para a placa

    public static LatheProfile Profile()
    {
        static Point2 P(double z, double d) => new(z, d / 2);
        List<Segment2> chain =
        [
            Segment2.Line(P(0, 28), P(-1, 30)),                                   // chanfro 1 × 45° na ponta
            Segment2.Line(P(-1, 30), P(-23, 30)),                                 // Ø30 (rosca)
            Segment2.Arc(P(-23, 30), P(-25, 34), new Point2(-23, 17), false),     // raio R2 no ombro (côncavo)
            Segment2.Line(P(-25, 34), P(-25, 40)),                                // face do ombro
            Segment2.Line(P(-25, 40), P(-45, 40)),                                // Ø40 × 20
            Segment2.Line(P(-45, 40), P(-55, 46)),                                // cone Ø40 → Ø46
            Segment2.Line(P(-55, 46), P(-70, 46)),                                // Ø46
        ];
        return LatheProfile.From(chain, out string? error) ?? throw new InvalidOperationException(error);
    }

    /// <summary>
    /// O perfil como DXF de meio perfil (X = Z, Y = raio, mm), como a tela do torno lê ("Abrir DXF" sem "Y em diâmetro"): LINE e ARC.
    /// </summary>
    public static string Dxf()
    {
        static string N(double v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
        foreach (Segment2 g in Profile().Segments)
        {
            if (!g.IsArc)
            {
                sb.Append($"0\nLINE\n8\nPERFIL\n10\n{N(g.Start.X)}\n20\n{N(g.Start.Y)}\n30\n0\n11\n{N(g.End.X)}\n21\n{N(g.End.Y)}\n31\n0\n");
                continue;
            }

            // ARC do DXF é sempre anti-horário: o arco horário vai do fim ao início
            (Point2 from, Point2 to) = g.Ccw ? (g.Start, g.End) : (g.End, g.Start);
            double a0 = Math.Atan2(from.Y - g.Center.Y, from.X - g.Center.X) * 180 / Math.PI, a1 = Math.Atan2(to.Y - g.Center.Y, to.X - g.Center.X) * 180 / Math.PI;
            sb.Append($"0\nARC\n8\nPERFIL\n10\n{N(g.Center.X)}\n20\n{N(g.Center.Y)}\n30\n0\n40\n{N(g.Radius)}\n50\n{N((a0 + 360) % 360)}\n51\n{N((a1 + 360) % 360)}\n");
        }

        return sb.Append("0\nENDSEC\n0\nEOF\n").ToString();
    }

    private static LatheOperationSpec Op(LatheOpKind kind, int t, string label, double surfaceSpeed = 250, double rpm = 0) =>
        ToolBankPick.ApplyLathe(new LatheOperationSpec(kind, new LatheTool(t, "", surfaceSpeed, 3000, rpm)), Bank().Tools.Single(x => x.Number == t))
            with { Label = label, SafeZ = 50, SafeDiameter = 80, Clearance = 2 };

    /// <summary>Trabalho T1: as operações de torno, na ordem de máquina.</summary>
    public static LatheJob Job()
    {
        var job = new LatheJob
        {
            Name = "CASILLAS T1", ProgramNumber = 2001, WorkOffset = 54, Coolant = true, Dialect = CamDialect.Fanuc,
            Stock = new LatheJobStock(50, 90, 1), ZeroFace = LatheZeroFace.Finished, Profile = Profile(),
        };

        // 1. faceamento: Z+1 → Z0
        job.Operations.Add(Op(LatheOpKind.Facing, 1, "FACEAR") with { Facing = new FacingSpec(50, 0, 1, 0, 1, 0.15) });

        // 2 e 3. perfil externo: desbaste com T1 e acabamento com T2, com a compensação do raio da ponta no computador (TORNO-TNR-01)
        job.Operations.Add(Op(LatheOpKind.Turning, 1, "DESBASTE EXTERNO") with
        {
            Turning = new TurningParams(50, false, Rough: true, Finish: false, Clearance: 2, DepthOfCut: 2, Retract: 0.5, AllowanceR: 0.2, AllowanceZ: 0.1, RoughFeed: 0.25, FinishFeed: 0.1)
            { Compensation = NoseCompensation.Computer },
        });
        job.Operations.Add(Op(LatheOpKind.Turning, 2, "ACABAMENTO EXTERNO", 300) with
        {
            Turning = new TurningParams(50, false, Rough: false, Finish: true, Clearance: 2, DepthOfCut: 2, Retract: 0.5, AllowanceR: 0.2, AllowanceZ: 0.1, RoughFeed: 0.25, FinishFeed: 0.1)
            { Compensation = NoseCompensation.Computer },
        });

        // 4. canal de alívio da rosca: Ø30 → Ø27, Z−21 a Z−25 (bedame 3 mm)
        job.Operations.Add(Op(LatheOpKind.Grooving, 3, "CANAL ALIVIO", 150) with
        {
            Groove = new GroovingParams(false, 30, 27, -21, 4, 3, Peck: 2, Feed: 0.06, Retract: 0.5, Allowance: 0.1, Finish: true, Clearance: 2),
        });

        // 5. rosca M30 × 1,5 de Z+2 a Z−20
        job.Operations.Add(Op(LatheOpKind.Threading, 4, "ROSCA M30X1.5", 0, 800) with
        {
            Thread = new ThreadingParams(false, 30, 1.5, 2, -20, 800),
        });

        // 6 e 7. furo de centro e furação Ø12 até Z−30 (bicada)
        job.Operations.Add(Op(LatheOpKind.Drilling, 5, "FURO DE CENTRO", 0, 1500) with { Drill = new LatheDrillSpec(0, -3, 3, 0.08) });
        job.Operations.Add(Op(LatheOpKind.Drilling, 6, "FURO D12", 0, 1200) with { Drill = new LatheDrillSpec(0, -30, 6, 0.12) });

        // 8. canal de face na face Z0: anel Ø21 a Ø27, 3 mm de profundidade (bedame de face 3 mm, faixa Ø20 a Ø40)
        job.Operations.Add(Op(LatheOpKind.FaceGrooving, 8, "CANAL DE FACE", 120) with
        {
            FaceGroove = new FaceGroovingParams(27, 21, 0, -3, 3, 1, 0.5, 0.05, 0.05, 21, 0, 20, 40),
        });

        // 9. sangramento em Z−70 (aresta de maior Z do bedame: a peça fica com 70), do Ø50 ao centro, avanço reduzido do Ø10 para dentro
        job.Operations.Add(Op(LatheOpKind.Parting, 9, "SANGRAR", 120) with
        {
            Parting = new PartingParams(-70, 50, 0, 3, 0.08, 0.04, 10, 5, 0.5),
        });

        return job;
    }
}
