using CncStudio.Core.Cam;
using CncStudio.Core.Cam3D;
using CncStudio.Core.Geometry;

namespace CncStudio.Core.Tests.PecasTeste;

/// <summary>
/// TESTE-F1-01: peça-teste de fresa CASILLAS-F1 (bloco de alumínio 120 × 90 × 40, bruto 124 × 94 × 42, topo em Z0, centro em X0 Y0).
/// Monta o banco e os dois trabalhos de referência pela mesma rota da tela: bolsões pela face do 3D (<see cref="CamJobFromGeometry"/>),
/// furação pelo <see cref="HoleRecognizer"/>, o resto em código. Os arquivos ficam em <c>tests/pecas-teste/F1/</c>; só são regravados
/// com a variável de ambiente <c>F1_REGRAVAR=1</c> (depois de uma mudança intencional, conferida à mão).
/// </summary>
/// <remarks>
/// Dois trabalhos porque a face girada passa o bruto por operação inteiro para voxel, e no voxel o desbaste de resto e o "começar no
/// material" não valem (achado da TESTE-F1-01). <c>F1</c>: as operações de 3 eixos. <c>F1-lateral</c>: os 2 furos Ø6 da face X+ (3+2)
/// e o chanfro de cima, que volta o eixo a 0°.
/// </remarks>
internal static class F1Part
{
    public const string MainName = "F1";

    public const string SideName = "F1-lateral";

    public static string Folder
    {
        get
        {
            string? dir = AppContext.BaseDirectory;
            while (dir is not null && !Directory.Exists(Path.Combine(dir, "tests", "pecas-teste", "F1")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return Path.Combine(dir ?? throw new DirectoryNotFoundException("tests/pecas-teste/F1 não encontrado"), "tests", "pecas-teste", "F1");
        }
    }

    public static string PathOf(string file) => Path.Combine(Folder, file);

    public static string Read(string file) => File.ReadAllText(PathOf(file)).Replace("\r\n", "\n");

    public static bool Rewrite => Environment.GetEnvironmentVariable("F1_REGRAVAR") == "1";

    private static TriangleMesh? _mesh;

    /// <summary>Malha da peça (STL gerado pelo SolidCraft junto com o STEP; o Core não lê STEP).</summary>
    public static TriangleMesh Mesh => _mesh ??= StlReader.Read(File.ReadAllBytes(PathOf("F1.stl"))).Mesh!;

    // ---- banco da peça (F1.casillas-ferramentas)

    public static ToolBank Bank() => new("f1-banco", "F1 aluminio", ToolBankMachine.Mill)
    {
        Tools =
        [
            new BankTool(1) { Name = "Topo D16", Type = BankToolType.EndMill, Diameter = 16, Flutes = 3, CuttingLength = 45, OverallLength = 100, Rpm = 8000, FeedXY = 2400, FeedZ = 600 },
            new BankTool(2) { Name = "Topo D6", Type = BankToolType.EndMill, Diameter = 6, Flutes = 3, CuttingLength = 18, OverallLength = 60, Rpm = 12000, FeedXY = 1500, FeedZ = 400 },
            new BankTool(3) { Name = "Broca D9", Type = BankToolType.Drill, Diameter = 9, TipAngle = 118, CuttingLength = 60, OverallLength = 125, Rpm = 3500, FeedXY = 350, FeedZ = 350 },
            new BankTool(4) { Name = "Broca D6.8", Type = BankToolType.Drill, Diameter = 6.8, TipAngle = 118, CuttingLength = 40, OverallLength = 90, Rpm = 4500, FeedXY = 400, FeedZ = 400 },
            new BankTool(5) { Name = "Centro D6 90", Type = BankToolType.CenterDrill, Diameter = 6, TipAngle = 90, CuttingLength = 12, Rpm = 6000, FeedXY = 600, FeedZ = 300 },
            new BankTool(6) { Name = "Esferica D6", Type = BankToolType.BallEndMill, Diameter = 6, CuttingLength = 12, OverallLength = 60, Rpm = 12000, FeedXY = 2000, FeedZ = 500 },
            new BankTool(7) { Name = "Broca D6", Type = BankToolType.Drill, Diameter = 6, TipAngle = 118, CuttingLength = 30, OverallLength = 80, Rpm = 5000, FeedXY = 400, FeedZ = 400 },
        ],
    };

    private static BankTool Tool(int t) => Bank().Tools.Single(x => x.Number == t);

    /// <summary>Máquina do trabalho lateral: 4º eixo B na mesa, eixo na altura dos furos laterais (Z−25), em X0 Y0.</summary>
    public static MachineProfile SideMachine() => new()
    {
        Name = "F1: 4o eixo B na mesa",
        Axes = [new RotaryAxisConfig { Letter = "B", Carrier = RotaryCarrier.Table, MinAngle = -360, MaxAngle = 360, PivotX = 0, PivotY = 0, PivotZ = -25 }],
    };

    // ---- geometria (medidas do script F1.solidcraft.json)

    /// <summary>Retângulo de cantos arredondados (anti-horário), como o <c>sketch.rectangle.rounded</c> do SolidCraft.</summary>
    public static Contour Rounded(double x0, double y0, double x1, double y1, double r)
    {
        Point2 P(double x, double y) => new(x, y);
        return new Contour(
        [
            Segment2.Line(P(x0 + r, y0), P(x1 - r, y0)),
            Segment2.Arc(P(x1 - r, y0), P(x1, y0 + r), P(x1 - r, y0 + r), true),
            Segment2.Line(P(x1, y0 + r), P(x1, y1 - r)),
            Segment2.Arc(P(x1, y1 - r), P(x1 - r, y1), P(x1 - r, y1 - r), true),
            Segment2.Line(P(x1 - r, y1), P(x0 + r, y1)),
            Segment2.Arc(P(x0 + r, y1), P(x0, y1 - r), P(x0 + r, y1 - r), true),
            Segment2.Line(P(x0, y1 - r), P(x0, y0 + r)),
            Segment2.Arc(P(x0, y0 + r), P(x0 + r, y0), P(x0 + r, y0 + r), true),
        ]);
    }

    private static CamLevels Levels(double top, double bottom, double step, double safe = 25) => new(safe, top + 2, top, bottom, step);

    /// <summary>Operação pronta: ferramenta do banco (T, Ø, nome, rotação, avanços, forma) e nenhum campo vazio.</summary>
    private static CamOperationSpec Ready(CamOperationSpec s, int t, CamLevels levels, string label)
    {
        s = ToolBankPick.Apply(s, Tool(t));
        return s with { Levels = levels, Label = label, MissingFields = [], InvalidFields = [] };
    }

    private static int Add(CamJob job, Contour c)
    {
        job.Contours.Add(c);
        return job.Contours.Count - 1;
    }

    private static CamJob NewJob(string name, int number)
    {
        var job = new CamJob
        {
            Name = name, ProgramNumber = number, WorkOffset = 54, Zero = new JobZero(ZeroPoint.Drawing, ZeroLevel.Top), Coolant = true,
            PartHeight = 40, PartStep = CamJobPart.Import("F1.stl", Mesh, [], topAtZero: false), PartMesh = Mesh,
            Fixture = new JobFixture("morsa", "Morsa, peça 2 mm acima do mordente"),
        };
        return job;
    }

    private static MeshFace FloorAt(MeshFeatures f, double z, double x, double y) =>
        f.Faces.Single(p => p.Kind == FaceKind.Plane && p.Normal.Z > 0.99 && Math.Abs(p.Center.Z - z) < 0.01
            && Math.Abs(p.Center.X - x) < 0.5 && Math.Abs(p.Center.Y - y) < 0.5);

    /// <summary>Furação pela rota da "Furação reconhecida…": um grupo do reconhecedor vira uma operação (sem ferramenta), depois o banco.</summary>
    private static CamOperationSpec Drilling(CamJob job, HoleGroup group, int t, DrillSpec drill, string label)
    {
        (int index, string? error) = CamJobPart.AddDrilling(job, group.Faces);
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        CamOperationSpec s = job.Operations[index];
        job.Operations.RemoveAt(index);
        s = s with { Drill = drill };
        s = ToolBankPick.Apply(s, Tool(t));
        return s with { Levels = Levels(group.TopZ, Math.Round(group.BottomZ, 3), group.TopZ - group.BottomZ), Label = label, MissingFields = [], InvalidFields = [] };
    }

    /// <summary>Bolsão pela face do fundo no 3D (laços Automático: ilha onde sobe, furo ignorado), com os campos do adaptativo.</summary>
    private static CamOperationSpec FacePocket(CamJob job, MeshFeatures f, MeshFace floor)
    {
        (IReadOnlyList<int> made, string? error) = CamJobFromGeometry.Add(job, JobOpKind.Pocket, f, [floor], [], 0, ContourSide.Inside, LoopFilter.Auto);
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        CamOperationSpec s = job.Operations[made[0]];
        job.Operations.RemoveAt(made[0]);
        return s;
    }

    /// <summary>Trabalho F1: todas as operações de 3 eixos, na ordem de máquina.</summary>
    public static CamJob MainJob()
    {
        CamJob job = NewJob("CASILLAS F1", 1001);
        job.SetStock(null, new JobStockShape(StockShapeKind.Margins)
        {
            XMinus = 2, XPlus = 2, YMinus = 2, YPlus = 2, ZTop = 2, ZBottom = 0, OffsetX = 0, OffsetY = 0, OffsetZ = 0,
        });
        MeshFeatures f = MeshFeatures.Analyze(Mesh);
        HoleReport holes = HoleRecognizer.Recognize(f, Mesh);

        int stock = Add(job, Contour.Rectangle(-62, -47, 124, 94));
        int top = Add(job, Rounded(-55, -40, 55, 40, 5));
        int bottom = Add(job, Rounded(-60, -45, 60, 45, 5));
        int slot = Add(job, Rounded(5, -34, 40, -26, 3.99));
        int hole20 = Add(job, Contour.Circle(new Point2(-12, 0), 10));
        // CAM-LIMITE3D-01: rebaixo Ø40 da calota (X27 Y6), limite do acabamento 3D
        int calota = Add(job, Contour.Circle(new Point2(27, 6), 20));

        var ops = new List<CamOperationSpec>();

        // 1. faceamento do topo (2 mm de sobremetal), topo a partir do material
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Facing, ContourSide.Outside, stock), 1, Levels(2, 0, 2), "FACEAR TOPO")
            with { FacingStepOverPercent = 60, TopFromStock = true });

        // 2 e 3. contorno por fora em dois níveis (ressalto de 10 mm e base)
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Contour, ContourSide.Outside, top), 1, Levels(0, -10, 5), "CONTORNO RESSALTO")
            with { ContourParams = new ContourParams(ContourSide.Outside, true, false, 0, 3) });
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Contour, ContourSide.Outside, bottom), 1, Levels(-10, -40, 6), "CONTORNO BASE")
            with { ContourParams = new ContourParams(ContourSide.Outside, true, false, 0, 3) });

        // 4. bolsão 50 × 40 × 12 com ilha Ø16, pela face do fundo (Z−12): adaptativo T1, hélice
        CamOperationSpec pocket = FacePocket(job, f, FloorAt(f, -12, -27.07, 0));
        ops.Add(Ready(pocket, 1, Levels(0, -12, 6), "BOLSAO ADAPTATIVO") with
        {
            PocketParams = pocket.PocketParams! with
            {
                Strategy = PocketStrategy.Adaptive, OptimalLoad = 3, Entry = PocketEntry.Helix, HelixDiameter = 20, HelixPitch = 1.5, FinishAllowance = 0, FloorAllowance = 0,
            },
        });

        // 5. furo Ø20 passante (não há broca Ø20 no banco): bolsão com hélice T1 desde o fundo do bolsão
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Pocket, ContourSide.Inside, hole20), 1, Levels(-12, -40.5, 28.5), "FURO D20 HELICE") with
        {
            PocketParams = new PocketParams(60, 0, 1) { Entry = PocketEntry.Helix, HelixDiameter = 18, HelixPitch = 1.5 },
        });

        // 6. bolsão aberto 20 × 15 saindo pela borda Y+ (cantos R4: T2), pela face do fundo (Z−8) com o filtro Automático: borda
        // parcialmente aberta (CAM-ABERTO-01; antes "limite misto" e um contorno desenhado até Y50)
        MeshFace openFloor = f.Faces.Where(p => p.Kind == FaceKind.Plane && p.Normal.Z > 0.99 && Math.Abs(p.Center.Z + 8) < 0.01)
            .OrderBy(p => Math.Abs(p.Center.X - 5) + Math.Abs(p.Center.Y - 32.5)).First();
        CamOperationSpec openPocket = FacePocket(job, f, openFloor);
        ops.Add(Ready(openPocket, 2, Levels(0, -8, 4), "BOLSAO ABERTO") with
        {
            PocketParams = openPocket.PocketParams! with { StepOverPercent = 60, FinishAllowance = 0, LeadRadius = 1, Entry = PocketEntry.Ramp, RampAngle = 3 },
        });

        // 7. desbaste 3D da calota com fresa de topo (topo no bruto, Z2: com topo 0 o Core recusa, a malha tem Z máx. 2,8e−14; achado).
        // CAM-DESBASTE-ENTRADAS-01: T2 Ø6 só no rebaixo Ø40, em voltas com rampa de 3°. A Ø16 de antes não cabia entre a calota e a parede
        // (3,75 mm), e o acabamento descia no bruto cheio
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Rough3D, ContourSide.Outside, -1), 2, Levels(2, -10, 2.5), "DESBASTE 3D CALOTA") with
        {
            ContourIndex = calota,
            Surface3D = new Surface3DParams(3, 0, 0.3, 0.3) { ToolType = "topo", ContourLoops = true, Entry = RoughEntryKind.Ramp, LoopRampAngle = 3 },
        });

        // 8. resto nos cantos R3 e em volta da ilha com T2 Ø6 (mesma face do bolsão)
        CamOperationSpec rest = FacePocket(job, f, FloorAt(f, -12, -27.07, 0));
        ops.Add(Ready(rest, 2, Levels(0, -12, 4), "RESTO BOLSAO") with
        {
            PocketParams = rest.PocketParams! with
            {
                Strategy = PocketStrategy.Adaptive, OptimalLoad = 1, Rest = true, RestThin = 0.2, Entry = PocketEntry.Helix, HelixDiameter = 8, HelixPitch = 1,
            },
        });

        // 9. canal fechado de 8 mm: contorno por dentro com T2 Ø6, entrada em rampa de 3° pelo percurso (CAM-RAMPA-CONT-01)
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Contour, ContourSide.Inside, slot), 2, Levels(0, -6, 2), "CANAL 8")
            with { ContourParams = new ContourParams(ContourSide.Inside, true, false, 0, 0.5) { RampAngle = 3 } });

        // 10. acabamento 3D com esférica Ø6, só dentro do rebaixo Ø40 (ferramenta inteira dentro). CAM-DESBASTE-ENTRADAS-01: em nível Z, de
        // cima para baixo, porque a Ø6 do desbaste não chega ao fundo entre a calota e a parede
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Finish3D, ContourSide.Outside, -1), 6, Levels(0, -10, 10), "ACABAMENTO 3D CALOTA") with
        {
            ContourIndex = calota,
            Surface3D = new Surface3DParams(1.5, 0.02, 0, 0) { ToolType = "esferica", ZLevels = true, ZLevelStep = 0.5, ZLevelStepOver = 0.5 },
        });

        // 11. chanfro 1 × 45° na borda do furo Ø20 (no fundo do bolsão, Z−12). A borda fica a 2 mm da parede do bolsão: ponta 3 mm
        // abaixo para o corpo da ferramenta não encostar na parede (com Ø10 e ponta a 2 mm, a peça × bruto acusou gouge na parede X0)
        ops.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Chamfer, ContourSide.Inside, hole20), 5, Levels(-12, -15, 3), "CHANFRO D20")
            with { Chamfer = new ChamferParams(ContourSide.Inside, 90, 1, 3, 1) });

        // 12 e 13. furos pelo reconhecimento: 4 × Ø9 passantes (ponta passa) e 2 × Ø6,8 cegos de 15 (M8), G83
        HoleGroup nine = holes.Groups.Single(g => Math.Abs(g.Diameter - 9) < 0.01);
        HoleGroup tap = holes.Groups.Single(g => Math.Abs(g.Diameter - 6.8) < 0.01);
        ops.Add(Drilling(job, nine, 3, new DrillSpec(DrillCycleKind.Peck, 9, 0) { TipThrough = true, Exit = 1, TipAngle = 118 }, "FUROS D9 PASSANTES"));
        ops.Add(Drilling(job, tap, 4, new DrillSpec(DrillCycleKind.Peck, 3, 0) { TipAngle = 118 }, "FUROS D6.8 M8"));

        job.Operations.AddRange(ops);
        return job;
    }

    public const string UnicoName = "F1-unico";

    /// <summary>
    /// CAM-VOXEL-01: a F1 num trabalho só (as 13 operações do F1, os 2 furos laterais em B−90 e o chanfro de cima, que volta o B a 0°),
    /// com a máquina do lateral. Com a face girada o bruto é voxel; resto e "começar no material" usam a vista de cima dele.
    /// </summary>
    public static CamJob UnicoJob()
    {
        CamJob job = MainJob();
        job.Name = "CASILLAS F1 UNICO";
        job.ProgramNumber = 1003;
        CamJob side = SideJob();
        int offset = job.Contours.Count;
        job.Contours.AddRange(side.Contours);
        foreach (CamOperationSpec s in side.Operations)
        {
            job.Operations.Add(s with
            {
                ContourIndex = s.ContourIndex >= 0 ? s.ContourIndex + offset : s.ContourIndex,
                ContourIndices = s.ContourIndices is { } list ? [.. list.Select(i => i + offset)] : null,
            });
        }

        return job;
    }

    /// <summary>Trabalho F1-lateral: 2 furos Ø6 na face X+ (B−90, 3+2) e depois o chanfro de cima (o eixo volta a 0°).</summary>
    public static CamJob SideJob()
    {
        CamJob job = NewJob("CASILLAS F1 LATERAL", 1002);
        // bruto = a peça já contornada (sem sobra): este programa roda depois do F1
        job.SetStock(null, new JobStockShape(StockShapeKind.Margins)
        {
            XMinus = 0, XPlus = 0, YMinus = 0, YPlus = 0, ZTop = 0, ZBottom = 0, OffsetX = 0, OffsetY = 0, OffsetZ = 0,
        });
        int top = Add(job, Rounded(-55, -40, 55, 40, 5));
        // furos da face X+ desenhados "de cima" na face girada (eixo B em Z−25: os furos ficam sobre o eixo, em Y ±20)
        int h1 = Add(job, Contour.Circle(new Point2(0, 20), 3));
        int h2 = Add(job, Contour.Circle(new Point2(0, -20), 3));

        CamOperationSpec side = Ready(CamJobInfo.NewOperation(JobOpKind.Drilling, ContourSide.Outside, -1), 7, Levels(0, -12, 12), "FUROS LATERAIS D6") with
        {
            ContourIndices = [h1, h2],
            Drill = new DrillSpec(DrillCycleKind.Peck, 3, 0) { TipAngle = 118 },
            Face = new RotaryFaceSpec("B", -90, 60), // B na mesa: −90° deixa a face X+ para cima (TESTE-F1-02)
        };
        job.Operations.Add(side);
        job.Operations.Add(Ready(CamJobInfo.NewOperation(JobOpKind.Chamfer, ContourSide.Outside, top), 5, Levels(0, -2, 2), "CHANFRO RESSALTO")
            with { Chamfer = new ChamferParams(ContourSide.Outside, 90, 1, 2, 3) });
        return job;
    }
}
