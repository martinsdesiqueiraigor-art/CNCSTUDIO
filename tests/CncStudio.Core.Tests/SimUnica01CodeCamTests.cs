using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core.Simulation;
using CncStudio.Core.Tests.PecasTeste;

namespace CncStudio.Core.Tests;

/// <summary>SIM-UNICA-01, fatia 5: Code e CAM do Windows acham as mesmas linhas de G00 e deixam o mesmo material.</summary>
public class SimUnica01CodeCamTests
{
    private static string Read(string name) => name.StartsWith("F1", StringComparison.Ordinal) ? F1Part.Read(name + ".nc")
        : File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "trabalhos-referencia", name + ".nc")).Replace("\r\n", "\n");

    /// <param name="name">Programa de referência.</param>
    /// <param name="from">Trecho trocado de propósito por <paramref name="to"/> ("" = programa certo).</param>
    /// <param name="hit">Linha que tem de ser acusada (null = nenhuma).</param>
    [Theory]
    [InlineData("F1", "", "", null)]
    [InlineData("F1-unico", "", "", null)]
    [InlineData("F1-lateral", "", "", null)]
    [InlineData("fresa-3mais2", "", "", null)]
    [InlineData("fresa-texto-cilindro", "", "", null)]
    [InlineData("F1-unico", "G0 B-90.\nG0 X0. Y20.\nG43 H7 Z60.\nM8", "G0 X0. Y20.\nG43 H7 Z20.\nM8\nG0 B-90.", "G0 B-90.")] // gira com a broca dentro da peça
    [InlineData("F1-unico", "Z23. R37. F400.", "Z15. R20. F400.", "G98 G83 Q3. X0. Y20. Z15. R20. F400.")] // aproximação dentro da peça
    [InlineData("F1-lateral", "Z23. R37. F400.", "Z15. R20. F400.", "X0. Y-20.")]
    public void Mesmas_linhas_de_G00_e_mesmo_material(string name, string from, string to, string? hit)
    {
        string program = Read(name);
        if (from.Length > 0)
        {
            Assert.Contains(from, program, StringComparison.Ordinal);
            program = program.Replace(from, to, StringComparison.Ordinal);
        }

        Dialect dialect = name == "fresa-texto-cilindro" ? Dialect.Siemens : Dialect.Fanuc;
        (ProgramAnalysis analysis, PathReport report, MaterialSimulationParts code) = SimUnica01ConferenciaTests.Code(program, null, dialect);
        MaterialSimulationParts cam = CamJobValidation.Simulate(program, ProgramAnalyzer.AnalyzeTurned(program, dialect,
            MachineSettings.Default with { Machine = MachineKind.Mill, StartUnknown = true }, null))!;
        cam.Simulation.RunToEnd();

        int[] lines = [.. report[PathQuestion.Rapid]!.Findings.Select(f => f.Line!.Value)];
        Assert.Equal(lines, CamJobValidation.RapidLines(cam.Simulation).Order());
        Assert.Null(report[PathQuestion.Rapid]!.Unchecked);
        Assert.Equal(analysis.ToolPath.Modals.Any(m => m.Rotary.IsRotated), code.Voxels is not null);
        if (code.Voxels is { } a)
        {
            Assert.Equal(a.TakeSnapshot(), cam.Voxels!.TakeSnapshot());
        }
        else
        {
            HeightMap one = code.Map!, two = cam.Map!;
            Assert.Equal((one.Columns, one.Rows, one.CellSize), (two.Columns, two.Rows, two.CellSize));
            Assert.True(Enumerable.Range(0, one.Rows).All(r => Enumerable.Range(0, one.Columns).All(c => one[c, r] == two[c, r])));
        }

        if (hit is null)
        {
            Assert.Empty(lines);
        }
        else
        {
            Assert.Contains(hit, lines.Select(l => program.Split('\n')[l - 1]));
        }
    }
}
