using CncStudio.Core.Cam;

namespace CncStudio.Core.Tests;

/// <summary>CAM-CRITICOS-01, defeito 4: a operação seguinte da mesma ferramenta recebe a Vc e o limite de rotação dela.</summary>
public class CamCriticos01RotacaoTests
{
    private static string[] SpindleLines(CamDialect dialect, LatheTool first, LatheTool second)
    {
        Point2[] points = [new(0, 8), new(-2, 10), new(-25, 10), new(-25, 14), new(-45, 14)];
        var job = new LatheJob
        {
            Name = "V", Dialect = dialect,
            Profile = LatheProfile.From([.. Enumerable.Range(1, points.Length - 1).Select(i => Segment2.Line(points[i - 1], points[i]))], out _)!,
        };
        job.Operations.Add(LatheJobInfo.NewOperation(LatheOpKind.Facing, false, first));
        job.Operations.Add(LatheJobInfo.NewOperation(LatheOpKind.Turning, false, second));
        var build = LatheJobBuilder.Build(job);
        Assert.True(build.Program.Length > 0, string.Join("; ", build.Errors));
        return [.. build.Program.Split('\n').Where(l => l.StartsWith("G50", StringComparison.Ordinal) || l.StartsWith("G96", StringComparison.Ordinal))];
    }

    private static LatheTool Tool(double speed, double limit) => new(1, "CNMG", speed, limit, 0);

    [Fact]
    public void FanucEmiteAVcEOLimiteNovos() =>
        Assert.Equal(["G50 S3000", "G96 S250 M3", "G50 S1200", "G96 S90 M3"], SpindleLines(CamDialect.Fanuc, Tool(250, 3000), Tool(90, 1200)));

    [Fact]
    public void SiemensEmiteAVcEOLimiteNovos() =>
        Assert.Equal(["G96 S250 M3 LIMS=3000", "G96 S90 M3 LIMS=1200"], SpindleLines(CamDialect.Siemens, Tool(250, 3000), Tool(90, 1200)));

    [Fact]
    public void MudarSoOLimiteTambemEmite() =>
        Assert.Equal(["G50 S3000", "G96 S250 M3", "G50 S1200", "G96 S250 M3"], SpindleLines(CamDialect.Fanuc, Tool(250, 3000), Tool(250, 1200)));

    [Fact]
    public void ValoresIguaisNaoRepetem() =>
        Assert.Equal(["G50 S3000", "G96 S250 M3"], SpindleLines(CamDialect.Fanuc, Tool(250, 3000), Tool(250, 3000)));
}
