using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-T1-01: peça-teste de torno CASILLAS-T1 (eixo de alumínio; bruto barra Ø50 × 90 com a face em Z+1; zero na face pronta).
/// Monta o banco de torno e o trabalho de referência em código, como a tela monta. Os arquivos ficam em <c>tests/pecas-teste/T1/</c>;
/// só são regravados com a variável de ambiente <c>T1_REGRAVAR=1</c> (depois de uma mudança intencional, conferida à mão).
/// </summary>
/// <remarks>
/// TORNO-PERFIL-01: o trabalho tem contorno de fora, furo e face; o torneamento interno Ø18 usa os trechos 1 a 3 do furo.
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
            new BankTool(5) { Name = "Broca de centro D6", Type = BankToolType.Drill, Diameter = 6, TipAngle = 90, CuttingLength = 12 },
            new BankTool(6) { Name = "Broca D12", Type = BankToolType.Drill, Diameter = 12, TipAngle = 118, CuttingLength = 120 },
            new BankTool(7) { Name = "Barra interna R0.4", Type = BankToolType.TurnInternal, NoseRadius = 0.4, IsoCode = "CCMT 060204", Hand = LatheToolHand.Right, Reference = LatheToolReference.TheoreticalTip, HolderCode = "S08H-SCLCR06" }, // CODE-TORNO-01: barra Ø8 (cabe no pré-furo Ø12)
            new BankTool(8) { Name = "Bedame de face 3", Type = BankToolType.PartFace, InsertWidth = 3, Hand = LatheToolHand.Right, Reference = LatheToolReference.FrontEdge, HolderCode = "MGEHR 2525-3" },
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
    /// TORNO-PERFIL-01: furo da peça em (Z, raio), da face rumo ao fundo: chanfro 0,5 × 45°, Ø18 × 15, ombro, Ø12 da broca e a ponta
    /// de 118° (como o <c>gera_T1_stl.py</c>).
    /// </summary>
    public static LatheProfile BoreProfile()
    {
        static Point2 R(double z, double r) => new(z, r);
        return new LatheProfile(
        [
            Segment2.Line(R(0, 9.5), R(-0.5, 9)),
            Segment2.Line(R(-0.5, 9), R(-15, 9)),
            Segment2.Line(R(-15, 9), R(-15, 6)),
            Segment2.Line(R(-15, 6), R(-30, 6)),
            Segment2.Line(R(-30, 6), R(-33.605, 0)),
        ]);
    }

    /// <summary>TORNO-PERFIL-01: face da frente, do contorno de fora (Ø28) para o furo (Ø19), com o canal de face Ø21 a Ø27 × 3.</summary>
    public static LatheProfile FaceProfile()
    {
        static Point2 R(double z, double r) => new(z, r);
        return new LatheProfile(
        [
            Segment2.Line(R(0, 14), R(0, 13.5)),
            Segment2.Line(R(0, 13.5), R(-3, 13.5)),
            Segment2.Line(R(-3, 13.5), R(-3, 10.5)),
            Segment2.Line(R(-3, 10.5), R(0, 10.5)),
            Segment2.Line(R(0, 10.5), R(0, 9.5)),
        ]);
    }

    /// <summary>
    /// O perfil como DXF de meio perfil (X = Z, Y = raio, mm), como a tela do torno lê ("Abrir DXF" sem "Y em diâmetro"): LINE e ARC.
    /// </summary>
    public static string Dxf()
    {
        static string N(double v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
        // TORNO-PERFIL-01: camadas FORA, FURO e FACE
        foreach ((string layer, Segment2 g) in Profile().Segments.Select(x => ("FORA", x)).Concat(BoreProfile().Segments.Select(x => ("FURO", x))).Concat(FaceProfile().Segments.Select(x => ("FACE", x))))
        {
            if (!g.IsArc)
            {
                sb.Append($"0\nLINE\n8\n{layer}\n10\n{N(g.Start.X)}\n20\n{N(g.Start.Y)}\n30\n0\n11\n{N(g.End.X)}\n21\n{N(g.End.Y)}\n31\n0\n");
                continue;
            }

            // ARC do DXF é sempre anti-horário: o arco horário vai do fim ao início
            (Point2 from, Point2 to) = g.Ccw ? (g.Start, g.End) : (g.End, g.Start);
            double a0 = Math.Atan2(from.Y - g.Center.Y, from.X - g.Center.X) * 180 / Math.PI, a1 = Math.Atan2(to.Y - g.Center.Y, to.X - g.Center.X) * 180 / Math.PI;
            sb.Append($"0\nARC\n8\n{layer}\n10\n{N(g.Center.X)}\n20\n{N(g.Center.Y)}\n30\n0\n40\n{N(g.Radius)}\n50\n{N((a0 + 360) % 360)}\n51\n{N((a1 + 360) % 360)}\n");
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
            Stock = new LatheJobStock(50, 90, 1), ZeroFace = LatheZeroFace.Finished, Profile = Profile(), Bore = BoreProfile(), FaceProfile = FaceProfile(),
            // TORNO-PERFIL-02: castanhas na barra Ø50, 13 mm presos (Z-76 a Z-89), balanço 77 (Z1 a Z-76), folga mínima 2 mm
            Fixation = new LatheFixation(LatheFixationKind.Jaws, 50, 13, 77) { ChuckFrontZ = -76, MinClearance = 2 },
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

        // 8. torneamento interno Ø18 × 15 com o chanfro 0,5: trechos 1 a 3 do furo (o furo inteiro desce até a ponta da broca), pré-furo
        // Ø12, barra interna T7 R0,4, desbaste e acabamento com a compensação no computador (TORNO-PERFIL-01)
        job.Operations.Add(Op(LatheOpKind.Turning, 7, "INTERNO D18", 200) with
        {
            Turning = new TurningParams(12, true, Rough: true, Finish: true, Clearance: 2, DepthOfCut: 1, Retract: 0.5, AllowanceR: 0.2, AllowanceZ: 0.1, RoughFeed: 0.15, FinishFeed: 0.08)
            { Compensation = NoseCompensation.Computer, Region = new LatheRegion(1, 3) },
        });

        // 9. canal de face na face Z0: anel Ø21 a Ø27, 3 mm de profundidade (bedame de face 3 mm, faixa Ø20 a Ø40)
        job.Operations.Add(Op(LatheOpKind.FaceGrooving, 8, "CANAL DE FACE", 120) with
        {
            FaceGroove = new FaceGroovingParams(27, 21, 0, -3, 3, 1, 0.5, 0.05, 0.05, 21, 0, 20, 40),
        });

        // 10. sangramento em Z−70 (aresta de maior Z do bedame: a peça fica com 70), do Ø50 ao centro, avanço reduzido do Ø10 para dentro
        job.Operations.Add(Op(LatheOpKind.Parting, 9, "SANGRAR", 120) with
        {
            Parting = new PartingParams(-70, 50, 0, 3, 0.08, 0.04, 10, 5, 0.5),
        });

        return job;
    }
}
