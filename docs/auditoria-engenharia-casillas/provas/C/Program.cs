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

Console.WriteLine("== A: zero na base, topo digitado = altura (26) x topo digitado = 0");
var (ia,_)=In(flange,ft); var pa=AssistPlanner.Plan(ia); Show(pa);
foreach(var top in new[]{26.0,0.0}){ var rv=PlanReview.Review(pa,ia,null,Deps(pa),ReleaseStrategy.OmitContour,new PlanHeights(top+50,top+2,top),exit:1); Console.WriteLine($"  revisao ok={rv.Ok} {rv.Error}"); Build(Job(ia,rv.Operations!,new JobStock(-52,-52,104,104,26),new JobZero(ZeroPoint.Drawing,ZeroLevel.Bottom)),Bank(ft),$"topo {top}, Z0 na base"); }

Console.WriteLine("== B: morsa x degrau aberto (degrau ate -16; pega 14 => topo do mordente -12)");
foreach(var grip in new[]{14.0,8.0}){
var st=new StockSolid(StockSolidKind.Box,-52,52,-52,52,-26,0); var vise=AssistLibrary.Defaults().Vises[1];
var vr=ViseCheck.Run(vise,ViseAxis.Y,grip,st,pa,ia.Contours,Deps(pa),ReleaseStrategy.OmitContour,0); Console.WriteLine($"  pega {grip} falta: "+string.Join(";",vr.Missing)); foreach(var l in vr.Lines)Console.WriteLine($"   {l.Kind}: {l.Text}");}
{var rv=PlanReview.Review(pa,ia,null,Deps(pa),ReleaseStrategy.OmitContour,new PlanHeights(50,2,0),exit:1); var j=Job(ia,rv.Operations!,new JobStock(-52,-52,104,104,26),JobZero.Legacy); var it=CamJobBuilder.BuildOperations(j,null)[0].Result!.Operation!; double r=it.Moves.Count>0?25:0; var low=it.Moves.Where(m=>m.Z<-12).ToList(); Console.WriteLine($"  degrau: {low.Count} movimentos abaixo de Z-12; centro da fresa Y max {low.Max(m=>m.Y):0.##}, borda {low.Max(m=>m.Y)+r:0.##} (mordente comeca em Y 52), Z min {low.Min(m=>m.Z)}");}

Console.WriteLine("== C: furo cego que abre por BAIXO (D10, Z0..12, peca de 20)");
var blind=Revolve((5,0),(30,0),(30,20),(0,20),(0,12),(5,12)); BankTool[] ct=[Mill(1,16,45),Drill(2,10)];
var (ic,_)=In(blind,ct); var pc=AssistPlanner.Plan(ic); Show(pc);
{var rv=PlanReview.Review(pc,ic,null,Deps(pc),ReleaseStrategy.OmitContour,new PlanHeights(50,2,0),exit:1); Console.WriteLine($"  revisao ok={rv.Ok} {rv.Error}"); Build(Job(ic,rv.Operations!,new JobStock(-32,-32,64,64,20),JobZero.Legacy),Bank(ct),"C Assist",30);}
{var placed=CamJobPart.Place(blind,[],true); var f=MeshFeatures.Analyze(placed); var hr=HoleRecognizer.Recognize(f,placed); foreach(var g in hr.Groups)Console.WriteLine($"  CAM grupo D{g.Diameter} faces {g.Faces.Count}: "+g); foreach(var g in hr.Rejected)Console.WriteLine("  CAM rejeitado: "+g.Reason);
 var j=new CamJob{Name="P",ProgramNumber=1,WorkOffset=54,Zero=JobZero.Legacy,Stock=new JobStock(-32,-32,64,64,20),PartHeight=20,PartMesh=placed};
 if(hr.Groups.Count>0){ var a=CamJobPart.AddDrilling(j,hr.Groups[0].Faces); var o=j.Operations[a.Index]; Console.WriteLine($"  CAM Furacao: topo {o.Levels.TopZ} aprox {o.Levels.ClearanceZ} seguro {o.Levels.SafeZ} fundo {o.Levels.BottomZ}");}}

Console.WriteLine("== D: furo cego D24 x 10 em disco de 20, broca D22 + fresa D16");
var cup=Revolve((0,0),(40,0),(40,20),(12,20),(12,10),(0,10)); BankTool[] dt=[Mill(1,16,45),Drill(10,22)];
var (id,_)=In(cup,dt); var pd=AssistPlanner.Plan(id); Show(pd); foreach(var d in PlanReview.DepthsOf(pd))Console.WriteLine($"  campo {d.Key} {d.Label} {d.Presumed}");
foreach(var dd in new double[]{10,3}){ var dep=Deps(pd); foreach(var d in PlanReview.DepthsOf(pd).Where(d=>d.Kind==JobOpKind.Drilling))dep[d.Key]=dd; var rv=PlanReview.Review(pd,id,null,dep,ReleaseStrategy.OmitContour,new PlanHeights(50,2,0),exit:1); Console.WriteLine($"  broca {dd}: revisao ok={rv.Ok} {rv.Error} | {string.Join("|",rv.Notes)}"); if(rv.Ok){Build(Job(id,rv.Operations!,new JobStock(-42,-42,84,84,20),JobZero.Legacy),Bank(dt),"D broca "+dd,40);} }

Console.WriteLine("== E: bruto 3 mm mais alto que a peca, revisao com topo 0 e aproximacao 2");
{var rv=PlanReview.Review(pa,ia,null,Deps(pa),ReleaseStrategy.OmitContour,new PlanHeights(50,2,0),exit:1); var j=Job(ia,rv.Operations!,new JobStock(-52,-52,104,104,29),JobZero.Legacy); j.Stock=null; j.StockShape=new JobStockShape(StockShapeKind.Margins){XMinus=2,XPlus=2,YMinus=2,YPlus=2,ZTop=3,ZBottom=0}; Build(j,Bank(ft),"E topo +3");}
Console.WriteLine("== F: rebaixo concentrico D16 x 5 sobre furo D8 passante");
var cb=Revolve((4,0),(30,0),(30,20),(8,20),(8,15),(4,15)); BankTool[] ff=[Mill(1,6,45),Drill(2,8),Drill(3,16)];
var (ig,_)=In(cb,ff); Show(AssistPlanner.Plan(ig)); {var placed=CamJobPart.Place(cb,[],true); var hr=HoleRecognizer.Recognize(MeshFeatures.Analyze(placed),placed); Console.WriteLine($"  CAM grupos {hr.Groups.Count}; "+string.Join(" | ",hr.Rejected.Select(r=>r.Reason)));}
Console.WriteLine("== G: mesmo T, dois diametros, digitados a mao (sem F)");
{var j=new CamJob{Name="G",ProgramNumber=1,WorkOffset=54,Zero=JobZero.Legacy,Stock=new JobStock(0,0,100,60,10)}; j.Contours.Add(Contour.Rectangle(0,0,100,60)); j.Contours.Add(Contour.Rectangle(20,20,40,20));
 foreach(var (d,i) in new[]{(10.0,1),(6.0,1)}) j.Operations.Add(new CamOperationSpec(JobOpKind.Pocket,new CamTool(1,d,5000,500,200,"T"+d),new CamLevels(50,2,0,-3,2)){ContourIndex=i,PocketParams=pa.Operations[0].PocketParams});
 var r=CamJobBuilder.Build(j,null); Console.WriteLine($"  Ok={r.Ok} {string.Join(";",r.Errors)} avisos {string.Join("|",r.Warnings)}"); var h=CamHandoff.Create(j,r.Program,null); Console.WriteLine("  pacote: "+string.Join(", ",h.Tools.Select(t=>$"T{t.Number} D{t.Diameter}"))+" ; O do Code: "+string.Join(", ",CamHandoffCode.Diameters(h).Select(k=>$"T{k.Key}=D{k.Value}")));}
