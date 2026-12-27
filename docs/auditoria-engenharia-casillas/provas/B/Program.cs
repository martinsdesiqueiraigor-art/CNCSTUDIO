using System.Diagnostics;
using System.Globalization;
using CncStudio.Core.Cam;
using CncStudio.Core.Dialects;
using CncStudio.Core.Execution;
using CncStudio.Core;
using CncStudio.Core.Geometry;
using CncStudio.Core.Simulation;
using CncStudio.Core.Trajectory;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var S = MachineSettings.Default with { StartUnknown = true };
string P(Point3 p) => $"({p.X:0.###},{p.Y:0.###},{p.Z:0.###})";
void Run(string name, string text, Dialect d = Dialect.Fanuc, MachineSettings? s = null, bool sim = true)
{
    Console.WriteLine($"\n=== {name}");
    var a = ProgramAnalyzer.Analyze(text, d, s ?? S);
    Console.WriteLine($"maquina={a.ToolPath.Machine} movimentos={a.ToolPath.Moves.Count}");
    int k = 0;
    foreach (var m in a.ToolPath.Moves.Take(14)) Console.WriteLine($"  [{k++}] L{m.LineNumber} {(m.IsRapid ? "G00" : "corte")} {P(m.Start)} -> {P(m.End)}{(m.IsArc ? " ARCO" : "")}");
    foreach (var x in a.Diagnostics) Console.WriteLine($"  {x.Severity} L{x.LineNumber}: {x.Message}");
    if (!sim || a.ToolPath.Moves.Count == 0) return;
    var r = SimulationFactory.Create(a, null, text);
    r.Simulation.RunToEnd();
    Console.WriteLine($"  sim={r.Simulation.GetType().Name} G00 no material (indices)=[{string.Join(",", r.Simulation.RapidCollisions)}]");
    if (r.Map is { } h) { double v = 0; foreach (float z in h.Heights) v += (h.TopZ - z) * h.CellSize * h.CellSize; Console.WriteLine($"  removido={v:0.0} mm3 celula={h.CellSize:0.###}"); }
}
string F(string body) => "O1\n(BRUTO 100 X 80 X 20)\n(T1 FRESA D10)\nG90 G21 G17 G54\nT1 M6\nS3000 M3\n" + body + "\nM30\n";
string part = args.Length > 0 ? args[0] : "nc";
if (part == "nc")
{
Run("P1a mergulho G0 apos G28 (Z some)", F("G91 G28 Z0\nG90\nG0 X50 Y40\nG43 H1 Z-5.\nG1 X80 F500\nG0 Z50"));
Run("P1b mesmo sem G28", F("G0 X50 Y40 Z50\nG0 Z-5.\nG1 X80 F500\nG0 Z50"));
Run("P2 1o movimento G00 (indice 0) dentro do bruto, StartUnknown=false", F("G0 X50 Y40 Z-5\nG1 X80 F500\nG0 Z50"), s: MachineSettings.Default);
Run("P2b idem StartUnknown=true (como o app)", F("G0 X50 Y40 Z-5\nG1 X80 F500\nG0 Z50"));
Run("P3 voxel: G0 atravessando com A girado", F("G0 X-20 Y40 Z50\nG0 A90.\nG0 Z-5\nG0 X120\nG0 Z50"), s: S);
Run("P3b idem sem A", F("G0 X-20 Y40 Z50\nG0 Z-5\nG0 X120\nG0 Z50"));
Run("P4 SUPA Siemens", "; BRUTO 100 X 80 X 20\nG90 G71 G17 G54\nT1\nM6\nG0 X50 Y40 Z50\nG1 Z-5 F300\nG0 SUPA Z0\nG0 X90\nM30\n", Dialect.Siemens);
Run("P6 A incremental", F("G0 X10 Y10 Z50\nG91 G0 A90.\nG91 A90.\nG90 G1 Z-1 F200\nX20"), sim: false);
Run("P7 I=AC", "G90 G17 G71\nG0 X50 Y0 Z5\nG1 Z-1 F200\nG3 X0 Y50 I=AC(0) J=AC(0)\nM30\n", Dialect.Siemens, sim: false);
Run("P8 R com IJ", F("G0 X50 Y0 Z5\nG1 Z-1 F200\nG3 X0 Y50 I-50 J0 R80"), sim: false);
Run("P9 G76 fresa", F("G0 X50 Y40 Z50\nG98 G76 X20 Y20 Z-15 R2 Q0.2 F100\nG80\nG0 Z50"));
Run("P9b G76 depois de G1", F("G0 X50 Y40 Z50\nG1 Z2 F500\nG98 G76 X20 Y20 Z-15 R2 Q0.2 F100\nG80\nG0 Z50"));
Run("P9c G31 e codigo desconhecido", F("G0 X50 Y40 Z50\nG12.1\nG31 Z-5 F100\nM77\nQWERTY\nW5\nG0 Z50"));
Run("P10 G41 torno", "O1\n(BRUTO D50 X 80)\nG21 G99\nT0101\nG96 S200 M3\nG0 X52 Z2\nG42 G0 X20\nG1 Z0 F0.2\nX30 Z-10\nZ-20\nG40 G0 X60\nM30\n", sim: false);
Run("P11a G41 com degrau 2 mm e raio 5", F("G0 X-10 Y-20 Z5\nG1 Z-2 F300\nG42 D1 X0 Y0\nX30\nY2\nX32\nY0\nX60\nG40 Y-20\nG0 Z50"), sim: false);
Run("P11b G41 -> G42 sem G40", F("G0 X0 Y-20 Z5\nG1 Z-2 F300\nG41 D1 X0 Y0\nY50\nG42 X60\nY0\nG40 Y-20\nG0 Z50"), sim: false);
Run("P12 opcional e G54 P1", F("G0 X0 Y0 Z50\n/G0 X100\nG54 P1 X10\nG54.1 P2 X20\nG68 X0 Y0 R45.\nG1 X50 F100\nG52 X100.\nG0 X0 Y0"), sim: false);
Run("P13 G71 1 bloco D", "O1\n(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG0 X52 Z2\nG71 P10 Q20 U0.4 W0.1 D3000 F0.2\nN10 G0 X40\nN20 G1 Z-20\nG70 P10 Q20\nM30\n", sim: false);
Run("P14 IC em A", "G90 G17 G71\nG0 X50 Y0 Z5\nG0 A=IC(90)\nG0 A=IC(90)\nG0 A=DC(10)\nG1 X10 F100\nM30\n", Dialect.Siemens, sim: false);
Run("P15 numero sem ponto", F("G0 X10 Y10 Z50\nG1 Z-1 F100\nX50000"), sim: false);
Run("P16 polegada milesimos", F("G20\nG0 X10000 Y0 Z1.\n"), s: S with { FanucIntegers = FanucIntegerMode.Thousandths }, sim: false);
Run("P17 G41 sem ponto altura/H ausente", F("G0 X50 Y40\nG0 Z5\nG1 Z-5 F100\nM5\nG1 X80"), sim: false);
Run("P18 torno 1o G00 dentro da barra", "O1\n(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG0 X30 Z-20\nG0 X60\nG0 Z5\nM30\n");
}
if (part == "nc2")
{
string FT(string body, string t = "FRESA D10") => "O1\n(BRUTO 100 X 80 X 20)\nG90 G21 G17 G54\nT1 M6 (" + t + ")\nS3000 M3\n" + body + "\nM30\n";
Run("P11a G42 com degrau 2 mm e raio 5", FT("G0 X-10 Y-20 Z5\nG1 Z-2 F300\nG42 D1 X0 Y0\nX30\nY2\nX32\nY0\nX60\nG40 Y-20\nG0 Z50"), sim: false);
Run("P11c G41 rasgo 6 mm com fresa D10 (contorno interno)", FT("G0 X20 Y20 Z5\nG1 Z-2 F300\nG41 D1 X10 Y10\nX60\nY16\nX10\nY10\nG40 X20 Y13\nG0 Z50"), sim: false);
Run("P11b G41 -> G42 sem G40", FT("G0 X0 Y-20 Z5\nG1 Z-2 F300\nG41 D1 X0 Y0\nY50\nG42 X60\nY0\nG40 Y-20\nG0 Z50"), sim: false);
var frame = CncStudio.Core.Scene.RotaryProgramHeader.Supposed(ProgramAnalyzer.Analyze(FT("G0 X-20 Y40 Z50\nG0 A90.\nG0 Z-5\nG0 X120\nG0 Z50"), Dialect.Fanuc, S).ToolPath);
Run("P3 voxel com A90: G0 atravessa o bruto", FT("G0 X-20 Y10 Z50\nG0 A90.\nG0 Z30\nG0 X120\nG0 Z100"), s: S with { PartFrame = frame });
{
  string t = FT("G0 X-20 Y-10 Z100\nG0 A90.\nG0 Z30\nG0 X120\nG0 Z100");
  var a = ProgramAnalyzer.Analyze(t, Dialect.Fanuc, S with { PartFrame = frame });
  var r = SimulationFactory.Create(a, null, t);
  double v0 = r.Voxels!.Volume; r.Simulation.RunToEnd();
  Console.WriteLine($"  bruto {r.Voxels.Bounds.Min.X:0.#},{r.Voxels.Bounds.Min.Y:0.#},{r.Voxels.Bounds.Min.Z:0.#} a {r.Voxels.Bounds.Max.X:0.#},{r.Voxels.Bounds.Max.Y:0.#},{r.Voxels.Bounds.Max.Z:0.#}; volume {v0:0} -> {r.Voxels.Volume:0}; colisoes={r.Simulation.RapidCollisions.Count}");
}
}
if (part == "vol")
{
  Console.WriteLine("HEIGHTMAP: rasgo reto com fresa de topo; volume exato = L*D*p + pi*R^2*p");
  foreach (int cells in new[] { 200, 320, 400, 800 }) foreach (double y in new[] { 40.0, 40.1 }) foreach (double d in new[] { 10.0, 3.0 })
  {
    var st = Stock.Block(0, 100, 0, 80, -20, 0); var h = HeightMap.CreateForStock(st, cells);
    var mv = new[] { new Move(new(20, y, 5), new(20, y, -5), MotionMode.Linear, 1, 100, 1), new Move(new(20, y, -5), new(80, y, -5), MotionMode.Linear, 2, 100, 1) };
    new MaterialSimulator(h, mv, d).RunToEnd(); double v = 0; foreach (float z in h.Heights) v += (h.TopZ - z) * h.CellSize * h.CellSize;
    double ex = 60 * d * 5 + Math.PI * d * d / 4 * 5; int mid = h.Columns / 2, w = 0; for (int r = 0; r < h.Rows; r++) if (h[mid, r] < -1) w++;
    Console.WriteLine($"  celulas={cells} celula={h.CellSize:0.####} D={d} y={y}: vol={v:0.0} exato={ex:0.0} erro={(v / ex - 1) * 100:0.00}% largura={w * h.CellSize:0.###}");
  }
  Console.WriteLine("TORNO: cilindro D50 -> D40 x 30");
  { string t = "O1\n(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG0 X52 Z2\nG0 X40\nG1 Z-30 F0.2\nX52\nG0 Z2\nM30\n"; var a = ProgramAnalyzer.Analyze(t, Dialect.Fanuc, S); var r = SimulationFactory.Create(a, null, t); var b = r.Bar!; double V() { double v = 0; for (int i = 0; i < b.Slices; i++) v += Math.PI * ((double)b.Outer[i] * b.Outer[i] - (double)b.Inner[i] * b.Inner[i]) * b.SliceLength; return v; } double v0 = V(); r.Simulation.RunToEnd(); double ex = Math.PI * (625 - 400) * 30; Console.WriteLine($"  fatias={b.Slices} fatia={b.SliceLength:0.####} removido={v0 - V():0.0} exato={ex:0.0} erro={((v0 - V()) / ex - 1) * 100:0.000}%"); }
}
if (part == "perf")
{
  Console.WriteLine($"CPU nucleos={Environment.ProcessorCount} .NET={Environment.Version}");
  foreach (var f in args.Skip(1))
  {
    string t = File.ReadAllText(f); var d = DialectDetector.FromFileName(f); if (f.Contains("mcs")) d = Dialect.Mcs;
    ProgramAnalyzer.Analyze(t, d, S);
    var sw = Stopwatch.StartNew(); var a = ProgramAnalyzer.Analyze(t, d, S); double ta = sw.Elapsed.TotalMilliseconds;
    var fr = CncStudio.Core.Scene.RotaryProgramHeader.Read(t); if (fr is not null) a = ProgramAnalyzer.Analyze(t, d, S with { PartFrame = fr });
    foreach (int c in new[] { 200, 400, 800 })
    {
      sw.Restart(); var r = SimulationFactory.Create(a, null, t, c); double tc = sw.Elapsed.TotalMilliseconds; sw.Restart(); r.Simulation.RunToEnd(); double tr = sw.Elapsed.TotalMilliseconds;
      Console.WriteLine($"{Path.GetFileName(f)} linhas={t.Split('\n').Length} mov={a.ToolPath.Moves.Count} analise={ta:0.0}ms {r.Simulation.GetType().Name} c={c} montar={tc:0.0}ms simular={tr:0.0}ms colisoes={r.Simulation.RapidCollisions.Count}");
    }
  }
  var sb = new System.Text.StringBuilder("O1\n(BRUTO 100 X 80 X 20)\nG90 G21 G17 G54\nT1 M6 (FRESA D10)\nS3000 M3\nG0 X0 Y0 Z5\nG1 Z-1 F500\n");
  for (int i = 0; i < 200000; i++) sb.Append(CultureInfo.InvariantCulture, $"X{i % 1000 * 0.1:0.0} Y{i / 1000 * 0.4:0.0}\n");
  string big = sb.Append("G0 Z50\nM30\n").ToString();
  for (int k = 0; k < 2; k++) { var sw = Stopwatch.StartNew(); var a = ProgramAnalyzer.Analyze(big, Dialect.Fanuc, S); double ta = sw.Elapsed.TotalMilliseconds; var r = SimulationFactory.Create(a, null, big); sw.Restart(); r.Simulation.RunToEnd(); Console.WriteLine($"sintetico 200 mil blocos: analise={ta:0}ms simular(400)={sw.Elapsed.TotalMilliseconds:0}ms mov={a.ToolPath.Moves.Count}"); }
}
if (part == "cam")
{
  const string dir = "CAMINHO_DO_REPOSITORIO/tests/CncStudio.Core.Tests/Cam/trabalhos-referencia/";
  CamJob Load(string n) { var l = CamJobJson.FromJson(File.ReadAllText(dir + n + ".casillas-job").Replace("\r\n", "\n")); if (!l.Ok) throw new(l.Error); return l.Job!; }
  var bank = new ToolBank("fresa", "Fresa", ToolBankMachine.Mill) { Tools = [new BankTool(1) { Name = "Fresa D20", Diameter = 20, Type = BankToolType.EndMill }, new BankTool(2) { Name = "Fresa D6", Diameter = 6, Type = BankToolType.EndMill }] };
  CamJob Job(bool first, bool rest, PocketStrategy st, bool top, JobOpKind kind = JobOpKind.Pocket)
  {
    var job = Load("fresa-bloco-siemens"); var pocket = job.Operations[2] with { ContourIndex = 0, Levels = new CamLevels(50, 2, 0, -6, 3) };
    var ad = new PocketParams(60, 0) { Strategy = PocketStrategy.Adaptive, Entry = PocketEntry.Helix, HelixDiameter = 24, HelixPitch = 1, OptimalLoad = 4 };
    var o1 = pocket with { Tool = new CamTool(1, 20, 3000, 800, 300, "Fresa D20"), PocketParams = ad, Levels = new CamLevels(50, 2, 0, top ? -3 : -6, 3) };
    var o2 = pocket with { Tool = new CamTool(2, 6, 6000, 600, 200, "Fresa D6"), TopFromStock = top, PocketParams = new PocketParams(60, 0) { Strategy = st, Entry = rest ? PocketEntry.Default : PocketEntry.Helix, HelixDiameter = 8, HelixPitch = 1, OptimalLoad = 1.5, Rest = rest, RestThin = 0.3 } };
    job.Operations.Clear(); if (first) job.Operations.Add(o1); job.Operations.Add(o2); return job;
  }
  string Sig(CamOperation o) { double l = 0; for (int i = 1; i < o.Moves.Count; i++) if (o.Moves[i].Kind != MoveKind.Rapid) l += o.Moves[i].XY.DistanceTo(o.Moves[i - 1].XY); return $"mov={o.Moves.Count} corteXY={l:0.0}mm hash={string.Join("|", o.Moves.Select(m => $"{m.Kind}{m.X:0.000},{m.Y:0.000},{m.Z:0.000}")).GetHashCode(StringComparison.Ordinal):X8}"; }
  void Cmp(string n, bool rest, PocketStrategy st, bool top)
  {
    Console.WriteLine($"\n--- {n}");
    foreach (bool first in new[] { false, true }) { var sw = Stopwatch.StartNew(); var b = CamJobBuilder.Build(Job(first, rest, st, top), null, bank); Console.WriteLine($"  op Ø6 {(first ? "DEPOIS da Ø20" : "sozinha      ")}: ok={b.Ok} {(b.Ok ? Sig(b.Operations[^1]) : string.Join("; ", b.Errors))} ({sw.ElapsedMilliseconds} ms)"); foreach (var w in b.Warnings.Take(4)) Console.WriteLine("     aviso: " + w); }
  }
  foreach (var st in Enum.GetValues<PocketStrategy>()) Cmp($"bolsao {st}, sem resto", false, st, false);
  Cmp("bolsao Adaptive com Rest", true, PocketStrategy.Adaptive, false);
  Cmp("bolsao Adaptive com TopFromStock", false, PocketStrategy.Adaptive, true);
  foreach (var n in Directory.GetFiles(dir, "fresa*.casillas-job").Select(Path.GetFileNameWithoutExtension))
  { var j = Load(n!); var sw = Stopwatch.StartNew(); var t = CamStockTimeline.Compute(j, null, bank); Console.WriteLine($"{n}: ops={j.Operations.Count} estados=[{string.Join(",", t.States.Select(s => s.Status))}] {sw.ElapsedMilliseconds} ms"); }
}
if (part == "nc3")
{
  var frame = new CncStudio.Core.Scene.RotaryPartFrame(0, 0, false, 0, 0, false) { HasA = true, HasB = false };
  foreach (string g in new[] { "G1", "G0" }) foreach (double z in new[] { 70.0, -10.0 }) foreach (double y in new[] { 10.0, -10.0 })
  {
    string t = FormattableString.Invariant($"O1\n(BRUTO 100 X 80 X 20)\nG90 G21 G17 G54\nT1 M6 (FRESA D10)\nS3000 M3\nG0 X-20 Y{y} Z200 A90.\nG0 Z{z}\n{g} X120 F500\nG0 Z200\nM30\n");
    var a = ProgramAnalyzer.Analyze(t, Dialect.Fanuc, S with { PartFrame = frame }); var r = SimulationFactory.Create(a, null, t); double v0 = r.Voxels!.Volume; r.Simulation.RunToEnd();
    Console.WriteLine($"A90 {g} Y{y} Z{z}: volume {v0:0} -> {r.Voxels.Volume:0}, colisoes={r.Simulation.RapidCollisions.Count}, avisos=[{string.Join(" | ", a.Diagnostics.Select(d => d.LineNumber + ":" + d.Message[..Math.Min(60, d.Message.Length)]))}]");
  }
  // desempenho voxel e erro de volume com faceamento de lado
  var sb = new System.Text.StringBuilder("O1\n(BRUTO 100 X 80 X 20)\nG90 G21 G17 G54\nT1 M6 (FRESA D10)\nS3000 M3\nG0 X-20 Y10 Z200 A90.\n");
  for (int i = 0; i < 1000; i++) sb.Append(CultureInfo.InvariantCulture, $"G1 X{(i % 2 == 0 ? 120 : -20)} Y{(i / 2 % 20)} Z{78 - i / 40 * 0.5} F500\n");
  string big = sb.Append("G0 Z200\nM30\n").ToString();
  foreach (int c in new[] { 200, 320, 400 }) { var a = ProgramAnalyzer.Analyze(big, Dialect.Fanuc, S with { PartFrame = frame }); var sw = Stopwatch.StartNew(); var r = SimulationFactory.Create(a, null, big, c); double m = sw.Elapsed.TotalMilliseconds; sw.Restart(); r.Simulation.RunToEnd(); Console.WriteLine($"voxel cells={c} voxel={r.Voxels!.VoxelSize:0.###}mm grade={r.Voxels.Nx}x{r.Voxels.Ny}x{r.Voxels.Nz} montar={m:0}ms simular 1000 passes={sw.Elapsed.TotalMilliseconds:0}ms volume={r.Voxels.Volume:0}"); }
  // rasgo em voxel sem giro: volume conhecido
  foreach (double vs in new[] { 0.625, 0.3125, 0.25 }) { var v = new VoxelStock(Stock.Block(0, 100, 0, 80, -20, 0).Bounds, vs); double v0 = v.Volume; v.TrySweep(new(20, 40, -5), new(80, 40, -5), new(0, 0, 1), ToolProfile.Flat(10), 25, 1, out _); double ex = 3000 + Math.PI * 125; Console.WriteLine($"voxel {vs}: rasgo removido={v0 - v.Volume:0.0} exato={ex:0.0} erro={((v0 - v.Volume) / ex - 1) * 100:0.00}%"); }
}
if (part == "cam2")
{
  const string dir = "CAMINHO_DO_REPOSITORIO/tests/CncStudio.Core.Tests/Cam/trabalhos-referencia/";
  CamJob Load(string n) { var l = CamJobJson.FromJson(File.ReadAllText(dir + n + ".casillas-job").Replace("\r\n", "\n")); if (!l.Ok) throw new(l.Error); return l.Job!; }
  var bank = new ToolBank("fresa", "Fresa", ToolBankMachine.Mill) { Tools = [new BankTool(1) { Name = "D20", Diameter = 20, Type = BankToolType.EndMill }, new BankTool(2) { Name = "D6", Diameter = 6, Type = BankToolType.EndMill }] };
  foreach (bool top in new[] { false, true }) foreach (double z1 in new[] { -3.0, -4.0 }) foreach (bool first in new[] { false, true })
  {
    var job = Load("fresa-bloco-siemens"); var pocket = job.Operations[2] with { ContourIndex = 0, Tool = new CamTool(2, 6, 6000, 600, 200, "D6") };
    var pp = new PocketParams(60, 0) { Strategy = PocketStrategy.Rings, Entry = PocketEntry.Helix, HelixDiameter = 8, HelixPitch = 1 };
    job.Operations.Clear(); if (first) job.Operations.Add(pocket with { PocketParams = pp, Levels = new CamLevels(50, 2, 0, z1, 3) });
    job.Operations.Add(pocket with { PocketParams = pp, Levels = new CamLevels(50, 2, 0, -9, 3), TopFromStock = top });
    var b = CamJobBuilder.Build(job, null, bank); var m = b.Ok ? b.Operations[^1].Moves : [];
    Console.WriteLine($"TopFromStock={top} anterior={(first ? "ate Z" + z1 : "nenhuma")}: ok={b.Ok} mov={m.Count} niveis de corte=[{string.Join(" ", m.Where(x => x.Kind != MoveKind.Rapid).GroupBy(x => Math.Round(x.Z, 2)).Where(g => g.Count() > 10).Select(g => g.Key))}] {string.Join("; ", b.Errors)} {string.Join(" / ", b.Warnings.Where(w => w.Contains("material")))}");
  }
}
if (part == "cam3")
{
  foreach (double safe in new[] { 50.0, 3.0 }) foreach (var (nome, holes, two) in new[] { ("1 furo", new[] { 1 }, false), ("2 furos", new[] { 1, 2 }, false), ("2 ops 1 furo", new[] { 1 }, true) })
  {
    var job = new CamJob { Name = "RAPIDO", ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy, PartHeight = 20, Coolant = false };
    job.Contours.Add(Contour.Rectangle(0, 0, 60, 60)); job.Contours.Add(Contour.Circle(new Point2(15, 15), 4)); job.Contours.Add(Contour.Circle(new Point2(45, 45), 4));
    job.SetStock(null, new JobStockShape(StockShapeKind.Margins) { XMinus = 0, XPlus = 0, YMinus = 0, YPlus = 0, ZTop = 5, ZBottom = 0 });
    CamOperationSpec D(int t) => CamJobInfo.NewOperation(JobOpKind.Drilling, ContourSide.Inside, holes[0], new CamTool(t, 8, 1000, 100, 100, "T" + t)) with { Levels = new CamLevels(safe, 2, 0, -10, 5), ContourIndices = holes };
    job.Operations.Add(D(2)); if (two) job.Operations.Add(D(3));
    var b = CamJobBuilder.Build(job, null); Console.WriteLine($"\n### Z seguro {safe}, bruto com topo em Z+5, {nome}: ok={b.Ok} {string.Join("; ", b.Errors)}");
    if (!b.Ok) continue;
    string prog = CamJobBuilder.Build(job, null).Program;
    if (safe < 10 && holes.Length == 1) Console.WriteLine(prog);
    var bounds = ProgramAnalyzer.Analyze(prog, Dialect.Fanuc, MachineSettings.Default);
    string withStock = prog.Contains("BRUTO") ? prog : prog;
    var tl = CamStockTimeline.Compute(job, null);
    Console.WriteLine($"  timeline: estados={string.Join(",", tl.States.Select(s => s.Status + "/hits=" + s.RapidHits))}");
    var ln = CamJobValidation.RapidsInStock(prog); Console.WriteLine($"  Validar RapidsInStock = {(ln is null ? "null (nao conferido)" : "[" + string.Join(",", ln) + "]")}");
    foreach (var it in CamJobValidation.Check(job, null, null, b, null, ln)) Console.WriteLine("  item: " + it);
    foreach (var w in b.Warnings) Console.WriteLine("  aviso build: " + w);
  }
}
if (part == "extra")
{
  var a = ProgramAnalyzer.Analyze(F("G0 X10 Y10 Z50\nG91 G0 A90.\nG91 G0 A90.\nG90 G0 X20"), Dialect.Fanuc, S);
  Console.WriteLine("G91 A90 duas vezes (esperado 180): " + string.Join(" ", Enumerable.Range(0, a.ToolPath.Moves.Count).Select(i => a.ToolPath.RotaryAt(i).A)));
  a = ProgramAnalyzer.Analyze("G90 G17 G71\nG0 X50 Y0 Z5\nG0 A=IC(90)\nG0 A=IC(90)\nG0 X10\nM30\n", Dialect.Siemens, S);
  Console.WriteLine("A=IC(90) duas vezes (esperado 180): " + string.Join(" ", Enumerable.Range(0, a.ToolPath.Moves.Count).Select(i => a.ToolPath.RotaryAt(i).A)));
  Run("torno G28 e 1a descida dentro da barra", "O1\n(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG28 U0 W0\nG0 X30 Z-20\nG0 X60\nG0 Z5\nM30\n");
  Run("torno G28 e X Z separados", "O1\n(BRUTO D50 X 80)\nG21 G99\nT0101\nG97 S1000 M3\nG28 U0 W0\nG0 X30\nG0 Z-20\nG0 X60\nG0 Z5\nM30\n");
  var job = new CamJob { Name = "RAPIDO", Dialect = CamDialect.Siemens, ProgramNumber = 1001, WorkOffset = 54, Zero = JobZero.Legacy, PartHeight = 20, Coolant = false };
  job.Contours.Add(Contour.Rectangle(0, 0, 60, 60)); job.Contours.Add(Contour.Circle(new Point2(15, 15), 4));
  job.SetStock(null, new JobStockShape(StockShapeKind.Margins) { XMinus = 0, XPlus = 0, YMinus = 0, YPlus = 0, ZTop = 5, ZBottom = 0 });
  job.Operations.Add(CamJobInfo.NewOperation(JobOpKind.Drilling, ContourSide.Inside, 1, new CamTool(2, 8, 1000, 100, 100, "T2")) with { Levels = new CamLevels(3, 2, 0, -10, 5), ContourIndices = [1] });
  var b = CamJobBuilder.Build(job, null); Console.WriteLine(b.Program); var ln = CamJobValidation.RapidsInStock(b.Program, CamDialect.Siemens); Console.WriteLine("Siemens RapidsInStock=" + (ln is null ? "null" : "[" + string.Join(",", ln) + "]"));
}
