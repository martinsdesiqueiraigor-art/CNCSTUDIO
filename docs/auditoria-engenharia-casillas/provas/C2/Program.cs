using System.Globalization;
using CncStudio.Core.Assist; using CncStudio.Core.Cam; using CncStudio.Core.Cam3D; using CncStudio.Core.Geometry;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var al = new MaterialEntry("Aluminio", MaterialGroup.Aluminum, 300, 0.2, 1.0);
BankTool Mill(int f, double d, double cut, double? so=null) => new(f){Name=$"Topo {d}",Type=BankToolType.EndMill,Diameter=d,Flutes=3,CuttingLength=cut,StickOut=so};
BankTool Drill(int f, double d) => new(f){Name=$"Broca {d}",Type=BankToolType.Drill,Diameter=d,CuttingLength=80,TipAngle=118};
TriangleMesh Revolve(params (double R,double Z)[] p){ const int n=96; var t=new List<(Point3,Point3,Point3)>();
 for(int i=0;i<n;i++){double a0=2*Math.PI*i/n,a1=2*Math.PI*(i+1)/n; Point3 At((double R,double Z) q,double a)=>new(q.R*Math.Cos(a),q.R*Math.Sin(a),q.Z);
  for(int k=0;k<p.Length;k++){var a=p[k];var b=p[(k+1)%p.Length]; if(a.R==0&&b.R==0)continue; if(a.R>0)t.Add((At(a,a0),At(a,a1),At(b,a1))); if(b.R>0)t.Add((At(a,a0),At(b,a1),At(b,a0)));}}
 return new TriangleMesh(t);}
(PlanInput I, StepPlanDrawing D) In(TriangleMesh m, params BankTool[] tools){ var d=StepPlanSource.FromMesh(MeshFeatures.Analyze(m),m.Bounds); Console.WriteLine($"  leitura ok={d.Ok} esp={d.Thickness} contornos={d.Contours.Count} notas: {string.Join(" | ",d.Notes)}");
 return (new PlanInput(d.Contours,d.Thickness,al,tools){Depths=d.Depths,Pockets=d.Pockets,PartThickness=d.Thickness},d);}
void Show(PlanResult p){ foreach(var o in p.Operations) Console.WriteLine($"  op {o.Label} | F{o.Tool.F} D{o.Tool.Diameter} topo {o.Levels.TopZ} fundo {o.Levels.BottomZ} passe {o.Levels.StepDown}"); Console.WriteLine("  fora: "+string.Join(" | ",p.LeftOut)); Console.WriteLine("  notas: "+string.Join(" | ",p.Notes));}
Dictionary<int,double> Deps(PlanResult p)=>PlanReview.DepthsOf(p).ToDictionary(d=>d.Key,d=>d.Presumed);
CamJob Job(PlanInput i, IEnumerable<CamOperationSpec> ops, JobStock s, JobZero z){var j=new CamJob{Name="P",ProgramNumber=1,WorkOffset=54,Zero=z,Stock=s,PartHeight=i.Thickness}; j.Contours.AddRange(i.Contours); j.Operations.AddRange(ops); return j;}
void Build(CamJob j, ToolBank b, string tag, int lines=0){ var tl=CamStockTimeline.Compute(j,null,b); var r=CamJobBuilder.BuildFrom(j,null,tl,b); Console.WriteLine($"  [{tag}] Ok={r.Ok} erros={string.Join(";",r.Errors)}"); Console.WriteLine("   avisos: "+string.Join(" | ",r.Warnings)); Console.WriteLine("   rapidos: "+string.Join(" | ",tl.RapidNotes));
 var zs=System.Text.RegularExpressions.Regex.Matches(r.Program,@"Z(-?[\d.]+)").Select(m=>double.Parse(m.Groups[1].Value)).ToList(); if(zs.Count>0)Console.WriteLine($"   Z min {zs.Min()} Z max {zs.Max()}"); if(lines>0)Console.WriteLine(string.Join("\n",r.Program.Split('\n').Take(lines).Select(l=>"     "+l)));}
var flange=Revolve((12,0),(50,0),(50,10),(22,10),(22,26),(12,26));
BankTool[] ft=[Mill(1,16,45),Mill(9,50,12,60),Drill(10,22)]; ToolBank Bank(BankTool[] t)=>new("b","b",ToolBankMachine.Mill){Tools=[..t]};


var disc=Revolve((5,0),(30,0),(30,20),(5,20)); BankTool[] t2=[Mill(1,16,45),Drill(2,10)];

var blind=Revolve((5,0),(30,0),(30,20),(0,20),(0,12),(5,12)); var pl=CamJobPart.Place(blind,[],true); var f=MeshFeatures.Analyze(pl); var g=HoleRecognizer.Recognize(f,pl).Groups[0];
foreach(var modo in new[]{"modelo","topo corrigido a mao"}){
 var j=new CamJob{Name="P",ProgramNumber=1,WorkOffset=54,Zero=JobZero.Legacy,Stock=new JobStock(-2,-2,64,64,20),PartHeight=20,PartMesh=pl};
 var (idx,err)=CamJobFromGeometry.Add(j,JobOpKind.Drilling,f,g.Faces,[],pl.Bounds.Max.Z); var o=j.Operations[idx[0]]; Console.WriteLine($"{modo}: {err} {o.Levels} ponta passa {o.Drill?.TipThrough}");
 o=o with{MissingFields=[],Tool=new CamTool(2,10,3000,300,300,"Broca 10"){F=2},Drill=new DrillSpec(DrillCycleKind.Drill,0,0){TipAngle=118,TipThrough=true,Exit=1}};
 if(modo!="modelo") o=o with{Levels=o.Levels with{TopZ=0,ClearanceZ=2,SafeZ=50}};
 j.Operations[idx[0]]=o; var tl=CamStockTimeline.Compute(j,null,Bank(t2)); var b=CamJobBuilder.BuildFrom(j,null,tl,Bank(t2)); Console.WriteLine($" ok={b.Ok} {string.Join(";",b.Errors)}"); Console.WriteLine(string.Join("\n",b.Program.Split((char)10).Where(l=>l.Contains("G81")||l.Contains("G43")||l.Contains("BRUTO"))));
 var ri=CamJobValidation.RapidsInStock(b.Program); Console.WriteLine($" RapidHits={tl.States[0].RapidHits} RapidsInStock={(ri is null?"null":string.Join(",",ri))}");
 var c=CamStockCompare.Create(tl,j,pl,out var why); Console.WriteLine(" compare: "+why); if(c is not null) foreach(var x in c.Summary()) Console.WriteLine("  "+x);
}
Console.WriteLine("== H lista de avisos do CAM, 1 furo e 2 furos, aproximacao dentro do bruto");
foreach(int n in new[]{1,2}){ var j=new CamJob{Name="H",ProgramNumber=1,WorkOffset=54,Zero=JobZero.Legacy,Stock=new JobStock(0,0,60,60,20),PartHeight=20}; j.Contours.Add(Contour.Rectangle(0,0,60,60)); for(int i=0;i<n;i++) j.Contours.Add(CamJobPart.Circle(new Point2(20+20*i,30),5));
 j.Operations.Add(new CamOperationSpec(JobOpKind.Drilling,new CamTool(2,10,3000,300,300,"Broca 10"){F=2},new CamLevels(42,-6,-8,-20,5)){ContourIndices=[..Enumerable.Range(1,n)],Drill=new DrillSpec(DrillCycleKind.Drill,0,0){TipAngle=118},Label="Furacao"});
 foreach(var dia in new[]{CamDialect.Fanuc,CamDialect.Siemens}){ j.Dialect=dia; var tl=CamStockTimeline.Compute(j,null,Bank(t2)); var b=CamJobBuilder.BuildFrom(j,null,tl,Bank(t2)); var ri=CamJobValidation.RapidsInStock(b.Program,dia);
 Console.WriteLine($" {dia} {n} furo(s) ok={b.Ok}{string.Join(";",b.Errors)}: RapidHits={tl.States[0].RapidHits} RapidsInStock={(ri is null?"null":"["+string.Join(",",ri)+"]")}"); foreach(var w in CamWarnings.List(new CamWarningInput(j,b){Bank=Bank(t2),States=tl.States,RapidsInStock=ri}).Where(w=>w.Text.Contains("G00")))Console.WriteLine($"    {w.Level}: {w.Full}"); } }
