using CncStudio.Core.Cam; using CncStudio.Core.Tests.PecasTeste;
Directory.SetCurrentDirectory("./probe-D/cov");
{ LatheJob job = LatheJobJson.FromJson(T1Part.Read("T1.casillas-job")).Job!; ToolBank bank = ToolBankJson.Parse(T1Part.Read("T1.casillas-ferramentas")).Bank!;
  string program = T1Part.Read("T1.nc"); T1Sim sim = T1Sim.Run(program, CamHandoff.CreateLathe(job, program, null, bank));
  Console.WriteLine($"SKIP 1: RapidNotes={sim.RapidNotes.Count}"); foreach (var n in sim.RapidNotes) Console.WriteLine("  "+n); }
{ LatheJob job = T1Part.Job(); job.Operations.RemoveAt(job.Operations.FindIndex(o => o.Label == "CANAL ALIVIO"));
  LatheBuild b = LatheJobBuilder.Build(job, null, T1Part.Bank()); Console.WriteLine($"SKIP 2: Ok={b.Ok} avisos do build: "+string.Join(" | ", b.Warnings));
  foreach (var i in LatheJobValidation.Check(job, null, T1Part.Bank(), null, null)) Console.WriteLine($"  Validar: {i.State}: {i.Text}"); }
