using System.Globalization;
using System.Text;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Trajectory;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CRITICOS-01, defeito 1: arco menor que a casa do programa não vira volta inteira; volta inteira de verdade continua.</summary>
public class CamCriticos01ArcoTests
{
    private static readonly CamTool D10 = new(1, 10, 3000, 600, 200, "TOPO D10");

    private const double FullTurn = 6.2;

    // Retângulo 83,7 × 47,3 com cantos R7,35, girado, num DXF com as casas dadas
    private static Contour RoundedRectangle(int decimals, double degrees)
    {
        string N(double v) => Math.Round(v, decimals).ToString("0.###############", CultureInfo.InvariantCulture);
        double a = degrees * Math.PI / 180;
        (double X, double Y) R(double x, double y) => ((x * Math.Cos(a)) - (y * Math.Sin(a)), (x * Math.Sin(a)) + (y * Math.Cos(a)));
        var sb = new StringBuilder("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
        void L(double x0, double y0, double x1, double y1)
        {
            (double X, double Y) p = R(x0, y0), q = R(x1, y1);
            sb.Append($"0\nLINE\n8\n0\n10\n{N(p.X)}\n20\n{N(p.Y)}\n11\n{N(q.X)}\n21\n{N(q.Y)}\n");
        }

        void A(double cx, double cy, double r, double s0, double s1)
        {
            (double X, double Y) p = R(cx, cy);
            sb.Append($"0\nARC\n8\n0\n10\n{N(p.X)}\n20\n{N(p.Y)}\n40\n{N(r)}\n50\n{N((s0 + degrees) % 360)}\n51\n{N((s1 + degrees) % 360)}\n");
        }

        const double w = 83.7, h = 47.3, c = 7.35;
        L(c, 0, w - c, 0);
        A(w - c, c, c, 270, 360);
        L(w, c, w, h - c);
        A(w - c, h - c, c, 0, 90);
        L(w - c, h, c, h);
        A(c, h - c, c, 90, 180);
        L(0, h - c, 0, c);
        A(c, c, c, 180, 270);
        sb.Append("0\nENDSEC\n0\nEOF\n");
        return Assert.Single(DxfImporter.ParseInMillimeters(sb.ToString()).Contours);
    }

    private static CamJob Job(Contour contour, JobOpKind kind, ContourSide side, CamDialect dialect)
    {
        var job = new CamJob { Name = "P", ProgramNumber = 1, WorkOffset = 54, Zero = JobZero.Legacy, Dialect = dialect, Stock = new JobStock(-60, -20, 200, 150, 20) };
        job.Contours.Add(contour);
        job.Operations.Add(new CamOperationSpec(kind, D10, new CamLevels(20, 2, 0, -5, 5))
        {
            ContourIndex = 0, ContourParams = new ContourParams(side), PocketParams = new PocketParams(60, 0.3, 2),
        });
        return job;
    }

    public static TheoryData<int, double, JobOpKind, ContourSide, CamDialect> Cases()
    {
        var data = new TheoryData<int, double, JobOpKind, ContourSide, CamDialect>();
        foreach (int decimals in new[] { 4, 6 })
        {
            foreach (double degrees in new[] { 17.0, 30.0 })
            {
                foreach (CamDialect dialect in new[] { CamDialect.Fanuc, CamDialect.Siemens })
                {
                    data.Add(decimals, degrees, JobOpKind.Contour, ContourSide.Inside, dialect);
                    data.Add(decimals, degrees, JobOpKind.Contour, ContourSide.Outside, dialect);
                    data.Add(decimals, degrees, JobOpKind.Pocket, ContourSide.Inside, dialect);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void CantosRedondosGiradosNaoViramVoltaInteiraNemPassamDaParede(int decimals, double degrees, JobOpKind kind, ContourSide side, CamDialect dialect)
    {
        Contour wall = RoundedRectangle(decimals, degrees);
        JobBuild build = CamJobBuilder.Build(Job(wall, kind, side, dialect), null);

        Assert.True(build.Ok, string.Join("; ", build.Errors));
        ToolPath path = ProgramAnalyzer.Analyze(build.Program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc).ToolPath;
        Assert.DoesNotContain(path.Moves, m => m.IsArc && Math.Abs(m.Sweep) > FullTurn);

        // o centro da fresa Ø10 nunca chega a menos de 5 mm da parede
        foreach (Move m in path.Moves.Where(m => m.End.Z < -0.01 && m.Start.Z < -0.01))
        {
            for (int k = 0; k <= 8; k++)
            {
                Geometry.Point3 q = m.PointAt(k / 8.0);
                var p = new Point2(q.X, q.Y);
                Assert.True(wall.ClosestPoint(p).Point.DistanceTo(p) > 4.99, $"linha {m.LineNumber}: X{q.X:0.###} Y{q.Y:0.###}");
            }
        }
    }

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void VoltaInteiraDeVerdadeContinuaSaindo(CamDialect dialect)
    {
        // raio e centro quebrados: o início e o fim arredondam na mesma casa e continuam sendo a volta toda
        JobBuild build = CamJobBuilder.Build(Job(Contour.Circle(new Point2(20.12345, 30.98765), 17.33335), JobOpKind.Contour, ContourSide.Inside, dialect), null);

        Assert.True(build.Ok, string.Join("; ", build.Errors));
        ToolPath path = ProgramAnalyzer.Analyze(build.Program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc).ToolPath;
        double turned = path.Moves.Where(m => m.IsArc && m.End.Z < -4.99 && Math.Abs(m.StartRadius - 12.33335) < 0.01).Sum(m => Math.Abs(m.Sweep));
        Assert.True(turned > FullTurn, $"girou só {turned:0.##} rad");
    }

    [Fact]
    public void ArcoConferidoComoOComandoLe()
    {
        var center = new Point2(0, 5);
        Segment2 tiny = Segment2.Arc(new Point2(0, 0), new Point2(0.0003, 0), center, ccw: true);
        Segment2 circle = Segment2.Arc(new Point2(0, 0), new Point2(0, 0), center, ccw: true);
        Segment2 half = Segment2.Arc(new Point2(0, 0), new Point2(0, 10), center, ccw: true);

        Assert.Equal(PostedArc.Shape.Tiny, PostedArc.Check(tiny, circle));
        Assert.Equal(PostedArc.Shape.Same, PostedArc.Check(circle, circle));
        Assert.Equal(PostedArc.Shape.Same, PostedArc.Check(half, half));
        // volta inteira com ruído de conta: arredondou em casas diferentes e viraria um arco de 0,001
        Segment2 noisy = circle with { End = new Point2(1e-12, 0) };
        Assert.Equal(PostedArc.Shape.Full, PostedArc.Check(noisy, circle with { End = new Point2(0.001, 0) }));
    }

    [Theory]
    [InlineData(CamDialect.Fanuc)]
    [InlineData(CamDialect.Siemens)]
    public void PosNaoEscreveOArcoMinusculoQueCheguePorOutroCaminho(CamDialect dialect)
    {
        // G1 até X10, arco de 0,0004 mm em volta de X10 Y5, G1 até X20
        ToolMove[] moves =
        [
            new(MoveKind.Rapid, 0, 0, 5), new(MoveKind.Feed, 0, 0, -1, Feed: 100), new(MoveKind.Feed, 10, 0, -1, Feed: 300),
            new(MoveKind.ArcCcw, 10.0004, 0, -1, new Point2(10, 5), 300), new(MoveKind.Feed, 20, 0, -1, Feed: 300),
            new(MoveKind.ArcCcw, 20, 0, -1, new Point2(20, 5), 300),
        ];
        string program = CamPost.Generate([new CamOperation("P", D10, moves, null, [])], new PostOptions(dialect, "P", 1, 54, false, null));

        ToolPath path = ProgramAnalyzer.Analyze(program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc).ToolPath;
        Move circle = Assert.Single(path.Moves, m => m.IsArc); // só a volta inteira de verdade
        Assert.Equal(2 * Math.PI, circle.Sweep, 6);
        Assert.Contains(path.Moves, m => !m.IsRapid && !m.IsArc && Math.Abs(m.End.X - 20) < 1e-9);
    }

    [Theory]
    [InlineData(0.02, CamDialect.Fanuc)]
    [InlineData(0.002, CamDialect.Fanuc)]
    [InlineData(0.0005, CamDialect.Fanuc)]
    [InlineData(0.02, CamDialect.Siemens)]
    [InlineData(0.002, CamDialect.Siemens)]
    [InlineData(0.0005, CamDialect.Siemens)]
    public void TornoCompensacaoDaPontaNaoCriaVoltaInteira(double drop, CamDialect dialect)
    {
        Point2[] points = [new(0, 10), new(-20, 10), new(-40, 10 - drop), new(-40, 15), new(-60, 15)];
        LatheProfile profile = LatheProfile.From([.. Enumerable.Range(1, points.Length - 1).Select(i => Segment2.Line(points[i - 1], points[i]))], out _)!;
        var job = new LatheJob { Name = "N", Profile = profile, Dialect = dialect };
        var op = LatheJobInfo.NewOperation(LatheOpKind.Turning, false,
            new LatheTool(1, "CNMG", 200, 3000, 0) { NoseRadius = 0.8, Reference = LatheToolReference.TheoreticalTip });
        job.Operations.Add(op with { Turning = op.Turning! with { Compensation = NoseCompensation.Computer } });

        var build = LatheJobBuilder.Build(job);

        Assert.True(build.Program.Length > 0, string.Join("; ", build.Errors));
        ToolPath path = ProgramAnalyzer.Analyze(build.Program, dialect == CamDialect.Siemens ? Dialect.Siemens : Dialect.Fanuc,
            new MachineSettings { Machine = MachineKind.Lathe }).ToolPath;
        Assert.DoesNotContain(path.Moves, m => m.IsArc && Math.Abs(m.Sweep) > FullTurn);
    }
}
