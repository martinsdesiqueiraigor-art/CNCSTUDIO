using CncStudio.Core; using CncStudio.Core.Cam; using CncStudio.Core.Cam3D; using CncStudio.Core.Geometry; using CncStudio.Core.Dialects; using CncStudio.Core.Trajectory;
using System.Globalization;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var T = new CamTool(1, 10, 3000, 600, 200, "TOPO D10");
Contour Poly(params (double x,double y)[] p) => new Contour(Enumerable.Range(0,p.Length).Select(i=>Segment2.Line(new Point2(p[i].x,p[i].y), new Point2(p[(i+1)%p.Length].x,p[(i+1)%p.Length].y))).ToList());
CamJob Job(){ var j=new CamJob{Name="P",ProgramNumber=1,WorkOffset=54,Zero=JobZero.Legacy}; return j; }
void H(string s)=>Console.WriteLine("\n===== "+s);
void Show(JobBuild b){ foreach(var e in b.Errors) Console.WriteLine("ERRO "+e); foreach(var w in b.Warnings) Console.WriteLine("AVISO "+w); }

TriangleMesh Boxes(params (double x0,double y0,double z0,double x1,double y1,double z1)[] bs){ var l=new List<(Point3,Point3,Point3)>(); foreach(var q in bs){ Point3 P(int i)=>new((i&1)==0?q.x0:q.x1,(i&2)==0?q.y0:q.y1,(i&4)==0?q.z0:q.z1); int[][] f=[[0,2,3],[0,3,1],[4,5,7],[4,7,6],[0,1,5],[0,5,4],[2,6,7],[2,7,3],[0,4,6],[0,6,2],[1,3,7],[1,7,5]]; foreach(var t in f) l.Add((P(t[0]),P(t[1]),P(t[2])));} return new TriangleMesh(l);}
H("P1b DXF comum: retangulo de cantos redondos, girado, coordenadas com 4 e 6 casas");
foreach(int dec in new[]{4,6,8,12,15}) foreach(double rot in new[]{0.0,30.0,17.0}){
 string N(double v)=>Math.Round(v,dec).ToString("0.###############");
 double a=rot*Math.PI/180; (double X,double Y) R(double x,double y)=>(x*Math.Cos(a)-y*Math.Sin(a),x*Math.Sin(a)+y*Math.Cos(a));
 var sb=new System.Text.StringBuilder("0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
 void L(double x0,double y0,double x1,double y1){var p=R(x0,y0);var q=R(x1,y1); sb.Append($"0\nLINE\n8\n0\n10\n{N(p.X)}\n20\n{N(p.Y)}\n11\n{N(q.X)}\n21\n{N(q.Y)}\n");}
 void A(double cx,double cy,double r,double s0,double s1){var p=R(cx,cy); sb.Append($"0\nARC\n8\n0\n10\n{N(p.X)}\n20\n{N(p.Y)}\n40\n{N(r)}\n50\n{N((s0+rot)%360)}\n51\n{N((s1+rot)%360)}\n");}
 double W=83.7,HH=47.3,r=7.35;
 L(r,0,W-r,0);A(W-r,r,r,270,360);L(W,r,W,HH-r);A(W-r,HH-r,r,0,90);L(W-r,HH,r,HH);A(r,HH-r,r,90,180);L(0,HH-r,0,r);A(r,r,r,180,270);
 sb.Append("0\nENDSEC\n0\nEOF\n");
 var dx=DxfImporter.ParseInMillimeters(sb.ToString());
 if(dx.Contours.Count==0){Console.WriteLine($"casas {dec} giro {rot}: nao fechou: {string.Join(";",dx.Warnings)}");continue;}
 foreach(var side in new[]{ContourSide.Outside,ContourSide.Inside}) foreach(var kind in new[]{JobOpKind.Contour,JobOpKind.Pocket}){ if(kind==JobOpKind.Pocket&&side==ContourSide.Outside)continue;
 var j=Job(); j.Contours.Add(dx.Contours[0]);
 j.Stock=new JobStock(-60,-20,200,150,20); j.Operations.Add(new CamOperationSpec(kind,T,new CamLevels(20,2,0,-5,5)){ContourIndex=0,ContourParams=new ContourParams(side),PocketParams=new PocketParams(60,0.3,2)});
 var b=CamJobBuilder.Build(j,null); if(b.Program.Length==0){Show(b);continue;}
 var an=ProgramAnalyzer.Analyze(b.Program,Dialect.Fanuc); var full=an.ToolPath.Moves.Where(m=>m.IsArc&&Math.Abs(m.Sweep)>6.2).ToList();
 var ls=b.Program.Split('\n'); var poly=dx.Contours[0]; double worst=0; if(side==ContourSide.Inside){ var smp=poly.Sample(0.001); foreach(var m in an.ToolPath.Moves) for(int k=0;k<=24;k++){var q=m.PointAt(k/24.0); if(q.Z>-0.01)continue; var pt=new Point2(q.X,q.Y); double dist=smp.Min(z=>z.DistanceTo(pt)); bool ins=CamOperationsInside(smp,pt); worst=Math.Max(worst,ins?5-dist:5+dist);} }
 Console.WriteLine($"casas {dec} giro {rot} {side} {kind}: invasao da parede {worst:0.##} mm; avisos [{string.Join(" | ",b.Warnings)}]; voltas inteiras = {full.Count} "+string.Join(" ; ",full.Take(1).Select(m=>ls[m.LineNumber-1])));
 if(dec==4&&rot==30&&side==ContourSide.Outside) File.WriteAllText("./probe-A/p1b.nc",b.Program);
 }}

H("P8 detalhe"); { var j=Job(); j.Contours.Add(Poly((0,0),(60,0),(60,40),(0,40))); j.Contours.Add(Contour.Circle(new Point2(30,20),1.5));
 j.Operations.Add(new CamOperationSpec(JobOpKind.Drilling,new CamTool(2,3,2000,200,100,"BROCA D3"),new CamLevels(20,2,0,-1,5)){ContourIndex=1,Drill=new DrillSpec(DrillCycleKind.Drill,0,0)});
 j.Operations.Add(new CamOperationSpec(JobOpKind.Pocket,T,new CamLevels(20,2,0,-10,10)){ContourIndex=0,PocketParams=new PocketParams{Entry=PocketEntry.PreDrill}});
 var b=CamJobBuilder.Build(j,null); var ls=b.Program.Split('\n').ToList(); int i=ls.FindIndex(x=>x.StartsWith("T1")); Console.WriteLine(string.Join("\n",ls.Skip(i).Take(8))); }
H("P11 torno: arco minusculo da compensacao da ponta");
foreach(double drop in new[]{0.02,0.002,0.0005}) foreach(var d in new[]{CamDialect.Fanuc,CamDialect.Siemens}){ Point2[] pts=[new(0,10),new(-20,10),new(-40,10-drop),new(-40,15),new(-60,15)];
 var pr=LatheProfile.From(Enumerable.Range(1,pts.Length-1).Select(i=>Segment2.Line(pts[i-1],pts[i])).ToList(),out _)!;
 var j=new LatheJob{Name="N",Profile=pr,Dialect=d}; var t=new LatheTool(1,"CNMG",200,3000,0){NoseRadius=0.8,Reference=LatheToolReference.TheoreticalTip};
 var o=LatheJobInfo.NewOperation(LatheOpKind.Turning,false,t); j.Operations.Add(o with{Turning=o.Turning! with{Compensation=NoseCompensation.Computer}});
 var b=LatheJobBuilder.Build(j); foreach(var e in b.Errors)Console.WriteLine("ERRO "+e); Console.WriteLine($"queda {drop} {d}: "+string.Join(" | ",b.Program.Split('\n').Where(x=>x.Contains("G02")||x.Contains("G03")||(x.Contains("G01 X")&&x.Contains("Z"))))); 
 if(b.Program.Length>0){var an=ProgramAnalyzer.Analyze(b.Program,d==CamDialect.Fanuc?Dialect.Fanuc:Dialect.Siemens,new CncStudio.Core.Execution.MachineSettings{Machine=CncStudio.Core.Execution.MachineKind.Lathe}); Console.WriteLine($"   voltas inteiras lidas: {an.ToolPath.Moves.Count(m=>m.IsArc&&Math.Abs(m.Sweep)>6.2)}");}}
static bool CamOperationsInside(IReadOnlyList<Point2> p, Point2 q){ bool c=false; for(int i=0,j=p.Count-1;i<p.Count;j=i++) if((p[i].Y>q.Y)!=(p[j].Y>q.Y)&&q.X<(p[j].X-p[i].X)*(q.Y-p[i].Y)/(p[j].Y-p[i].Y)+p[i].X)c=!c; return c; }
