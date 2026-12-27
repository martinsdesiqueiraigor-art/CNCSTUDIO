using CncStudio.Core; using CncStudio.Core.Execution; using CncStudio.Core.Dialects; using CncStudio.Core.Simulation;
foreach (string a in new[]{"", "A90."}) {
string p = $"%\nO1\n(BRUTO 100 X 60 X 40)\nG21 G90 G54 G17\nT1 M6 (FRESA D10)\nS3000 M3\nG0 X0 Y0 Z50.\nG0 {a}\nG0 Z-10.\nG1 X40. F200.\nG0 Z50.\nM30\n%\n";
var an = ProgramAnalyzer.Analyze(p, Dialect.Fanuc, MachineSettings.Default); // como o desktop sem perfil: PartFrame null
var parts = SimulationFactory.Create(an, null, p); parts.Simulation.RunToEnd();
var map = parts.Map!; double before = 0; float top = map.Heights.ToArray().Max(); foreach (float h in map.Heights) before += (top - h);
var sim=(MaterialSimulator)parts.Simulation;
Console.WriteLine($"[{a}] voxels={parts.Voxels is not null} removido(soma de alturas)={before:0} rapidos no material={sim.RapidCollisions.Count}");
foreach (var d in an.Diagnostics) Console.WriteLine($"   {d.Severity} L{d.LineNumber}: {d.Message}");
}
