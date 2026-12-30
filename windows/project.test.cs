using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Win32;
using Path=System.IO.Path;
// Run by check.cmd, built from the sources of the app with /define:TEST: the project file, what a second start may
// send, and the file type that the installer registers and the uninstaller takes away.
// Arguments: the compiled installer and uninstaller. Data goes to MOV3D_TEST_DATA, registry keys to a key of its own.
// Undo and redo, driven through the window itself, which is never shown.
public partial class Studio {
 static byte[] Atom(string type,params byte[][] parts){
  var body=parts.SelectMany(p=>p).ToArray();
  return Big(8+body.Length,4).Concat(Encoding.GetEncoding(28591).GetBytes(type)).Concat(body).ToArray();
 }
 static byte[] Big(long v,int n){return Enumerable.Range(0,n).Select(i=>(byte)(v>>8*(n-1-i))).ToArray();}
 // The smallest MOV the reader takes.
 static void Mov_(string file,int w,int h,int frames,string comment){
  var entry=new byte[24].Concat(Big(w,2)).Concat(Big(h,2)).Concat(new byte[4]).ToArray();
  var text=Encoding.UTF8.GetBytes(comment);
  var table=Atom("stbl",Atom("stsd",new byte[8],Atom("ap4h",entry)),Atom("stsz",new byte[8],Big(frames,4)));
  File.WriteAllBytes(file,Atom("mdat",new byte[100]).Concat(Atom("moov",Atom("trak",Atom("mdia",Atom("minf",table))),Atom("udta",Atom("\u00a9cmt",Big(text.Length,2),new byte[2],text)))).ToArray());
 }
 // Layer colors and a shape changed without tracking: what goes into the project, and what undo does.
 internal static void ChoicesTest(string root,Action<bool,string> check){
  var folder=Path.Combine(root,"escolhas");Directory.CreateDirectory(folder);
  var path=Path.Combine(folder,"v.mp4");File.WriteAllText(path,"x");
  var file=Path.Combine(folder,"v.mov3d");
  Func<Studio> window=()=>{
   var s=new Studio();
   s.video=new Video{Path=path,Width=64,Height=36,Fps=24,Times=Enumerable.Range(0,10).Select(i=>i/24.0).ToArray()};
   s.videoPath=path;s.rangeA=0;s.rangeB=9;return s;
  };
  Func<Studio> reopen=()=>{var s=window();s.project=Project.Load(file);foreach(var c in s.project.Colors)s.colors[c.Key]=c.Value;s.LoadObjects();s.project.NewShapes=s.ShapesNow();return s;};
  var w=window();
  check(!System.Windows.SystemParameters.MenuDropAlignment,"menus alinhados à esquerda do item");
  w.project=new Project(file);
  var frames=Enumerable.Range(0,10).Select(i=>i==3?"{\"t\":[0,0,1],\"box\":[0.1,0.1,0.3,0.3]}":"null");
  var name=w.project.Next("objects");
  File.WriteAllText(w.project.At(name),"{\"f\":400,\"width\":64,\"height\":36,\"camera\":\"still\",\"objects\":[{\"id\":1,\"name\":\"Lata\",\"shape\":\"cylinder\",\"size\":[1,2],\"frames\":["+string.Join(",",frames)+"]}]}");
  w.project.Objects=name;w.LoadObjects();w.Write(file);w.Go(State.Ready);
  Func<string> held=()=>{using(var zip=new System.IO.Compression.ZipArchive(File.OpenRead(file)))using(var reader=new StreamReader(zip.GetEntry("project.json").Open()))return reader.ReadToEnd();};
  check(w.items.Count==1&&w.items[0].Result!=null&&!held().Contains("colors")&&!held().Contains("reshaped"),"projeto sem cor nem troca não ganha campos");

  w.Reshape(w.items[0],"ball");
  check(w.items[0].Result==null&&w.ShapeUnsaved&&!w.Unsaved&&!w.dirty&&!held().Contains("reshaped"),"trocar o formato fica por salvar, sem salvar sozinho");
  w.SetColor("obj:1","#ef7f7f");
  check(w.dirty&&w.history.Next(false).Label==string.Format(T.StepColor,"Lata"),"a cor entra no desfazer e marca o projeto");
  w.Save();
  check(!w.ShapeUnsaved&&held().Contains("#ef7f7f")&&held().Contains("reshaped"),"o salvamento automático guarda a cor e a troca");
  w.project.Dispose();
  w=reopen();
  var item=w.items[0];
  check(item.Shape=="ball"&&item.Result==null&&item.Kept!=null&&item.Kept.Shape=="cylinder"&&item.Box!=null&&!w.ShapeUnsaved&&w.colors["obj:1"]=="#ef7f7f","reabre com o formato novo, por rastrear, e a cor");
  w.Go(State.Ready);
  w.Reshape(item,"cylinder");
  check(w.items[0].Result!=null&&w.ShapeUnsaved,"de volta ao formato medido, o resultado volta");
  w.Undo(false);
  check(w.items[0].Shape=="ball"&&!w.ShapeUnsaved,"desfazer a troca não salva sozinho");
  // As "Don't save" does.
  w.Reshape(w.items[0],"box");w.discarding=true;w.Write(file);w.discarding=false;
  check(held().Contains("ball")&&!held().Contains("\"shape\":\"box\"")&&w.ShapeUnsaved,"não salvar mantém o formato do arquivo");
  w.SetColor("obj:1",null);w.Save();
  check(!held().Contains("colors"),"cor padrão tira o campo");
  w.Undo(false);
  check(w.colors["obj:1"]=="#ef7f7f"&&held().Contains("#ef7f7f"),"desfazer a cor padrão volta a cor");
  w.Unload();
  check(w.colors.Count==0,"outro projeto começa com as cores de sempre");
 }
 // Surfaces: marked, saved with and without a tracking, reopened, undone.
 internal static void SurfaceTest(string root,Action<bool,string> check){
  var folder=Path.Combine(root,"superfícies");Directory.CreateDirectory(folder);
  var path=Path.Combine(folder,"v.mp4");File.WriteAllText(path,"x");
  var file=Path.Combine(folder,"v.mov3d");
  Func<Studio> window=()=>{
   var s=new Studio();
   s.video=new Video{Path=path,Width=640,Height=360,Fps=24,Times=Enumerable.Range(0,4).Select(i=>i/24.0).ToArray()};
   s.videoPath=path;s.rangeA=0;s.rangeB=3;return s;
  };
  var w=window();w.project=new Project(file);w.Write(file);w.Go(State.Ready);
  check(!Surface.Convex(new[]{new[]{0.0,0},new[]{10.0,0},new[]{0.0,10},new[]{10.0,10}})&&!Surface.Convex(new[]{new[]{0.0,0},new[]{10.0,0},new[]{3.0,3},new[]{0.0,10}}),"cantos cruzados ou côncavos");
  var q=Surface.Ordered(new[]{new[]{10.0,90},new[]{100.0,95},new[]{100.0,10},new[]{8.0,12}});
  check(q[0][0]==8&&q[1][0]==100&&q[1][1]==10&&q[3][1]==90,"ordem dos cantos");
  var middle=Surface.Inside(q,0,1);
  check(Math.Abs(middle[0]-q[3][0])<1e-9&&Math.Abs(middle[1]-q[3][1])<1e-9,"grade em perspectiva");
  w.Place_(true);foreach(var c in q)w.AddPlaced(c);
  check(w.surfaces.Count==1&&w.selected=="surf:1"&&!w.placing&&!w.Unsaved,"quatro cantos viram uma superfície");
  w.Save();
  var again=window();again.project=Project.Load(file);again.LoadSurfaces();
  check(again.surfaces.Count==1&&again.surfaces[0].Result==null&&again.surfaces[0].Refs[0].Corners[1][0]==100,"reabre a marcação sem rastreio");
  var name=w.project.Next("surface");
  File.WriteAllText(w.project.At(name),"{\"version\":1,\"width\":640,\"height\":360,\"surfaces\":[{\"id\":1,\"mode\":\"all\",\"refs\":[{\"frame\":0,\"corners\":[[8,12],[100,10],[100,95],[10,90]]}],\"frames\":[{\"c\":[[8,12],[100,10],[100,95],[10,90]],\"q\":1},null,null,null]}]}");
  w.project.Surface=name;w.surfaces[0].Result=Surface.Load(w.project.At(name),w.video)[1];w.Save();
  var read=window();read.project=Project.Load(file);read.LoadSurfaces();
  check(read.surfaces.Count==1&&read.surfaces[0].Result!=null&&!read.surfaces[0].Stale,"reabre o resultado");
  check(w.surfaces[0].Result!=null&&w.surfaces[0].Result.Count==1&&!w.surfaces[0].Stale,"resultado lido");
  w.Remove(w.surfaces[0]);w.Save();
  again=window();again.project=Project.Load(file);again.LoadSurfaces();
  check(again.surfaces.Count==0,"tirada some do projeto");
  w.Undo(false);
  check(w.surfaces.Count==1&&w.surfaces[0].Result!=null,"desfazer devolve a superfície e o resultado");
  w.surfaces[0].Mode="edge";
  check(w.surfaces[0].Stale,"outro tipo de rastreio pede rastrear de novo");
  w.Unload();
  check(w.surfaces.Count==0,"outro projeto começa sem superfícies");
 }
 internal static void HistoryTest(string root,Action<bool,string> check){
  var folder=Path.Combine(root,"histórico");Directory.CreateDirectory(folder);
  var path=Path.Combine(folder,"v.mp4");File.WriteAllText(path,"x");
  var w=new Studio();
  w.video=new Video{Path=path,Width=64,Height=36,Fps=24,Times=Enumerable.Range(0,50).Select(i=>i/24.0).ToArray()};
  w.videoPath=path;w.rangeA=0;w.rangeB=49;
  var file=Path.Combine(folder,"v.mov3d");
  w.project=new Project(file);w.Write(file);w.Go(State.Ready);

  var map=Path.Combine(folder,"v-profundidade.mov");
  Mov_(map,64,36,11,"{\"version\":1,\"first\":5}");
  var loaded=DepthMaps.Load(map,w.video);
  check(loaded!=null&&loaded.First==5&&loaded.Count==11&&loaded.Has(5)&&loaded.Has(15)&&!loaded.Has(16)&&!loaded.Has(4),"lê o vídeo da profundidade");
  check(DepthMaps.Load(map,new Video{Width=36,Height=64,Times=w.video.Times})==null&&DepthMaps.Load(path,w.video)==null,"recusa o que não é deste vídeo");
  Mov_(map,64,36,50,"{\"version\":1}");
  check(DepthMaps.Load(map,w.video).Count==50,"mapa do vídeo inteiro");
  var normal=Path.Combine(folder,"v-normais.mov");
  Mov_(normal,64,36,50,"{\"version\":1,\"type\":\"normal\"}");
  check(DepthMaps.Load(normal,w.video,true).Count==50&&DepthMaps.Load(normal,w.video)==null&&DepthMaps.Load(map,w.video,true)==null,"normais e profundidade não se confundem");

  Func<string,string> entry=name=>File.ReadAllText(w.project.At(name));
  // The state, what the file holds and the names inside the objects.
  Func<string> now=()=>{
   w.Save();
   var held=w.project.Objects==null?"":string.Join(",",((object[])((Dictionary<string,object>)Json.Read(entry(w.project.Objects)))["objects"]).Select(o=>(Dictionary<string,object>)o).Where(o=>w.items.Any(i=>i.Id==(int)o["id"])).Select(o=>(string)o["name"]));
   using(var zip=new System.IO.Compression.ZipArchive(File.OpenRead(file)))using(var reader=new StreamReader(zip.GetEntry("project.json").Open()))
    return w.Snap().Key+"|"+reader.ReadToEnd()+"|"+held+"|"+string.Join(",",w.items.Select(i=>i.Name+":"+i.Shape));
  };
  var states=new List<string>{now()};
  Action<string> step=what=>{states.Add(now());check(states[states.Count-1]!=states[states.Count-2],what+" muda o estado");};
  Func<string,int,string> json=(kind,n)=>{var name=w.project.Next(kind);File.WriteAllText(w.project.At(name),"{\"f\":400,\"width\":480,\"height\":270,\"cloud\":[],\"frames\":["+string.Join(",",Enumerable.Repeat("null",50))+"],\"n\":"+n+"}");return name;};
  Action<int> camera=n=>{
   var before=w.Snap();var name=json("camera",n);
   w.track=Track.Load(w.project.At(name),w.video);w.project.Camera=name;
   w.Push(T.StepCamera,before);w.Go(State.Result);
  };
  camera(1);step("rastrear a câmera");
  w.Add(new Found{Name="Vaso",Shape="other",Box=new[]{.1,.1,.3,.3}},3,null);step("escolher");
  w.Add(new Found{Name="Lata",Shape="cylinder",Box=new[]{.5,.5,.7,.7}},3,null);step("escolher outro");
  // An object tracking, as OnTracked does it.
  {
   var before=w.Snap();var name=w.project.Next("objects");
   File.WriteAllText(w.project.At(name),Json.Write(new Dictionary<string,object>{{"objects",w.items.Select(i=>new Dictionary<string,object>{{"id",i.Id},{"name",i.Name}}).ToArray()}}));
   w.project.Objects=name;w.objects=new ObjectFile{File=w.project.At(name)};
   foreach(var i in w.items){i.Result=new Tracked{Id=i.Id,Name=i.Name,Shape=i.Shape,Frames=new ObjFrame[50]};i.Stored=true;}
   w.Push(T.StepObjects,before);w.Go(State.Result);step("rastrear objetos");
  }
  // Typing letter by letter is one step.
  foreach(var typed in new[]{"Vaso a","Vaso al","Vaso alto"})w.Rename(w.items[0],typed);
  w.CommitPending();step("renomear");
  check(w.history.Next(false).Label==string.Format(T.StepRename,"Vaso alto"),"nome do passo");
  w.Reshape(w.items[0],"box");step("trocar formato");
  w.Remove(w.items[0]);step("remover");
  check(w.history.Next(false).Label==string.Format(T.StepRemove,"Vaso alto")&&w.project.Removed.Count==1,"remover guarda o id");
  // A whole drag of the range is one step.
  for(int a=1;a<=8;a++)w.SetRange(a,49,false);
  w.SetRange(8,40,true);step("trecho");
  // People and their switches.
  {
   var before=w.Snap();var name=json("people",0);
   w.people=new PeopleFile{File=w.project.At(name),Parts=new List<Part>{new Part{Id=2,Name="Rosto",Kind="face",Links=new int[0][],Frames=new double[50][][]}}};w.project.People=name;
   w.Push(T.StepPeople,before);step("rastrear pessoas");
  }
  w.SetPart(w.people.Parts[0],false);step("desligar parte");
  w.SetPart(w.people.Parts[0],true);step("ligar parte");
  w.SetPart(w.people.Parts[0],false);step("desligar de novo");
  {
   var before=w.Snap();
   w.depth=DepthMaps.Load(map,w.video);w.project.Depth=map;
   w.Push(T.StepDepth,before);step("profundidade");
  }
  camera(2);step("rastrear a câmera de novo");

  int last=states.Count-1;
  for(int i=last-1;i>=0;i--){w.Undo(false);check(now()==states[i],"desfazer volta ao estado "+i);}
  check(w.history.Next(false)==null&&w.track==null&&w.items.Count==0&&w.depth==null&&File.Exists(map),"tudo desfeito; o vídeo da profundidade fica no disco");
  w.Undo(false);check(now()==states[0],"desfazer sem passos não faz nada");
  for(int i=1;i<=last;i++){w.Undo(true);check(now()==states[i],"refazer chega ao estado "+i);}
  check(w.history.Next(true)==null&&File.Exists(map),"tudo refeito");

  // What is saved can be opened again after undoing.
  w.Undo(false);w.Undo(false);w.Undo(false);
  using(var again=Project.Load(file))check(again.Camera==w.project.Camera&&again.Objects==w.project.Objects&&again.Depth==null&&again.PartsOff.Count==0&&again.Removed.Count==1&&File.ReadAllText(again.At(again.Camera))==entry(w.project.Camera),"o arquivo guarda só o atual");

  // A new action drops what could be redone.
  w.SetRange(2,30,true);
  check(w.history.Next(true)==null,"ação nova apaga o refazer");
  w.SetRange(2,30,true);w.Undo(false);
  check(w.rangeA==8&&w.rangeB==40,"repetir o mesmo trecho não é um passo");

  // A file of an earlier step was deleted: warn and stay.
  var kept=now();
  File.Delete(map);
  w.Undo(true);w.problem=null;
  var lost=w.history.Next(false).Shot.ObjectsEntry;
  var bytes=File.ReadAllBytes(w.project.At(lost));File.Delete(w.project.At(lost));
  int shown=w.rangeA,left=w.items.Count;
  w.Undo(false);
  check(w.problem==T.UndoMissing&&w.rangeA==shown&&w.items.Count==left&&w.history.Next(false)!=null,"arquivo sumido: avisa e não muda");
  File.WriteAllBytes(w.project.At(lost),bytes);w.Undo(false);
  check(w.problem==null&&w.rangeA==8,"com o arquivo de volta, desfaz");

  for(int i=0;i<130;i++)w.SetRange(i%2,40,true);
  int undone=0;while(w.history.Next(false)!=null){w.Undo(false);undone++;}
  check(undone==History.Most,"guarda até 100 passos: "+undone);
  w.Unload();
  check(w.history.Next(false)==null&&w.history.Next(true)==null,"outro projeto começa sem histórico");
 }
}

// The preview's zoom, the trails and the camera numbers of the panel.
public partial class Studio {
 internal static void ViewTest(string root,Action<bool,string> check){
  var z=new Zoom{Width=1920,Ratio=16.0/9,Dpi=1.5,View=new System.Windows.Size(900,600)};
  var p=new System.Windows.Point(610,240);
  Func<double[]> under=()=>new[]{(p.X-z.Area.X)/z.Area.Width,(p.Y-z.Area.Y)/z.Area.Height};
  var before=under();
  z.Set(2,p);var after_=under();
  check(Math.Abs(before[0]-after_[0])<1e-9&&Math.Abs(before[1]-after_[1])<1e-9&&Math.Abs(z.Percent-200)<1e-9&&Math.Abs(z.Area.Width-2560)<1e-9,"zoom mantém o ponto sob o mouse");
  z.Pan(1e6,0);check(Math.Abs(z.Area.X)<1e-9,"arrastar não deixa vão");
  z.At(p,100);check(z.Percent==800,"máximo de 800%");
  z.At(p,1e-6);check(z.Level==0&&Math.Abs(z.Area.Width-Math.Min(888,588*16.0/9))<1e-9&&Math.Abs(z.Area.X+z.Area.Width/2-450)<1e-9,"mínimo é ajustar");

  // Poses that turn and travel; frame 2 has no camera and one point is seen only in part of the shot.
  var frames=Enumerable.Range(0,6).Select(i=>{
   if(i==2)return null;
   double a=.07*i-.1,b=.05*i,ca=Math.Cos(a),sa=Math.Sin(a),cb=Math.Cos(b),sb=Math.Sin(b);
   return (object)new Dictionary<string,object>{{"C",new[]{.3*i,-.05*i,.1*i*i}},{"R",new[]{cb,sb*sa,sb*ca,0,ca,-sa,-sb,cb*sa,cb*ca}},{"inliers",40+i}};
  }).ToArray();
  var cloud=Enumerable.Range(0,40).Select(j=>new[]{j%7-3.0,j%5-2.0,6.0+j%11}).ToArray();
  var seen=Enumerable.Range(0,40).Select(j=>new[]{j%3,j%3==0?5:4}).ToArray();
  var trails=Enumerable.Range(0,40).Select(j=>new double[]{1,10,20,11,21,12,22}).ToArray();
  var file=Path.Combine(root,"vista.json");
  File.WriteAllText(file,Json.Write(new Dictionary<string,object>{{"f",430.0},{"width",480},{"height",270},{"frames",frames},{"cloud",cloud},{"seen",seen},{"trails",trails}}));
  var video=new Video{Width=1920,Height=1080,Fps=24,Times=Enumerable.Range(0,6).Select(i=>i/24.0).ToArray()};
  var t=Track.Load(file,video);
  check(t.Trail(0,0)==null&&t.Trail(0,1)==null&&t.Trail(0,2).SequenceEqual(new double[]{10,20,11,21})&&t.Trail(0,3).Length==6&&t.Trail(0,4)==null,"rastro interrompe onde o ponto não foi visto");
  check(t.PointsAt(1)==41&&t.Frames[2]==null,"pontos do quadro");
  var script=Path.Combine(root,"vista.js");
  File.WriteAllText(script,"const fs=require('fs'),a=require(require('path').resolve('after.cjs'));const s=a.scene(JSON.parse(fs.readFileSync(process.argv[2],'utf8')),{w:1920,h:1080,fps:24,times:[0,1,2,3,4,5].map(i=>i/24)},'v.mp4');console.log(JSON.stringify([s.pos,s.rot]))");
  var run=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("node","\""+script+"\" \""+file+"\""){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true});
  var said=(object[])Json.Read(run.StandardOutput.ReadToEnd());run.WaitForExit();
  var space=new AfterSpace(t,video);
  int key=0;double worst=0;
  for(int i=0;i<6;i++){
   if(t.Frames[i]==null){check(space.Position(i)==null&&space.Orientation(i)==null,"quadro sem medida");continue;}
   var pos=Json.Numbers(((object[])said[0])[key]);var rot=Json.Numbers(((object[])said[1])[key]);key++;
   for(int k=0;k<3;k++)worst=Math.Max(worst,Math.Max(Math.Abs(pos[k]-space.Position(i)[k]),Math.Abs(rot[k]-space.Orientation(i)[k])));
  }
  check(key==5&&worst<1e-6,"posição e rotação iguais às do After: "+worst);
 }
}

static class ProjectTest {
 static int failed,count;
 static void Check(bool ok,string what){count++;if(!ok){failed++;Console.WriteLine("FALHOU: "+what);}}
 static string Throws(Action act){try{act();return "nada";}catch(Exception e){return e.GetType().Name;}}

 static void Zip(string file,params string[] pairs){
  File.Delete(file);
  using(var zip=ZipFile_(file,FileMode.CreateNew,ZipArchiveMode.Create))
   for(int i=0;i<pairs.Length;i+=2){var bytes=Encoding.UTF8.GetBytes(pairs[i+1]);using(var o=zip.CreateEntry(pairs[i]).Open())o.Write(bytes,0,bytes.Length);}
 }
 static ZipArchive ZipFile_(string file,FileMode mode,ZipArchiveMode kind){return new ZipArchive(new FileStream(file,mode),kind);}
 static Dictionary<string,object> Table(string file){
  using(var zip=ZipFile_(file,FileMode.Open,ZipArchiveMode.Read))using(var reader=new StreamReader(zip.GetEntry("project.json").Open()))return (Dictionary<string,object>)Json.Read(reader.ReadToEnd());
 }
 static string[] Names(string file){using(var zip=ZipFile_(file,FileMode.Open,ZipArchiveMode.Read))return zip.Entries.Select(e=>e.Name).OrderBy(n=>n,StringComparer.Ordinal).ToArray();}
 static string Header(string more){return "{\"format\":\"mov3d\",\"version\":1,\"video\":{\"path\":\"C:\\\\nada\\\\a.mp4\",\"relative\":\"a.mp4\",\"width\":64,\"height\":36,\"frames\":3}"+more+"}";}

 [STAThread] static int Main(string[] args){
  var root=Path.Combine(Path.GetTempPath(),"MOV3D-check-"+Guid.NewGuid().ToString("N"));
  try{Files_(root);Studio.HistoryTest(root,Check);Studio.ChoicesTest(root,Check);Studio.SurfaceTest(root,Check);Studio.ViewTest(root,Check);Pipe();if(args.Length>1)Registry_(args[0],args[1]);}
  catch(Exception e){failed++;Console.WriteLine("FALHOU: "+e);}
  finally{try{Directory.Delete(root,true);}catch{}}
  Console.WriteLine("projeto: "+(count-failed)+" de "+count+" conferências passaram");
  return failed==0?0:1;
 }

 static void Files_(string root){
  var folder=Path.Combine(root,"cenas à noite");
  Directory.CreateDirectory(Path.Combine(folder,"videos"));
  var video=Path.Combine(folder,"videos","plano #1 %20.mp4");File.WriteAllText(video,"x");
  var info=new Video{Path=video,Width=64,Height=36,Fps=24,Times=new[]{0,1/24.0,2/24.0}};
  var file=Path.Combine(folder,"plano.mov3d");

  var p=new Project(file);
  var first=p.Next("camera");File.WriteAllText(p.At(first),"{\"a\":1}");p.Camera=first;
  p.Objects=p.Next("objects");File.WriteAllText(p.At(p.Objects),"{\"b\":2}");
  p.Range=new[]{1,2};p.Removed.Add(3);p.PartsOff.Add(2);
  p.Depth=Path.Combine(folder,"plano-profundidade.mov");File.WriteAllText(p.Depth,"x");
  p.Write(file,video,info);
  Check(first=="camera-1.json"&&p.Objects=="objects-2.json","numeração das entradas");
  Check(Names(file).SequenceEqual(new[]{"camera-1.json","objects-2.json","project.json"}),"só as entradas citadas");
  var d=Table(file);var v=(Dictionary<string,object>)d["video"];
  Check((string)d["format"]=="mov3d"&&(int)d["version"]==1&&(string)v["relative"]=="videos/plano #1 %20.mp4"&&(string)v["path"]==video,"project.json");
  Check((string)((Dictionary<string,object>)d["depth"])["relative"]=="plano-profundidade.mov"&&d["people"]==null,"profundidade e ausentes");
  Check(Project.Relative(@"D:\a\b",@"D:\a\c\v.mp4")=="../c/v.mp4"&&Project.Relative(@"D:\a",@"E:\v.mp4")==null,"caminho relativo");

  // A new result replaces the earlier entry only; the one of a failed run is never written.
  var second=p.Next("camera");File.WriteAllText(p.At(second),"{\"a\":2}");
  p.Write(file,video,info);
  Check(second=="camera-3.json"&&!Names(file).Contains(second),"rastreio sem sucesso não entra");
  p.Camera=second;p.Write(file,video,info);
  Check(Names(file).Contains(second)&&!Names(file).Contains(first),"o novo substitui o anterior");

  // A write that cannot end leaves the file as it was, and nothing beside it.
  var before=File.ReadAllBytes(file);
  File.SetAttributes(file,FileAttributes.ReadOnly);
  p.Removed.Add(9);
  Check(Throws(()=>p.Write(file,video,info))!="nada","gravação negada é avisada");
  File.SetAttributes(file,FileAttributes.Normal);
  Check(File.ReadAllBytes(file).SequenceEqual(before)&&Directory.GetFiles(folder,"*.part").Length==0,"o projeto anterior fica intacto");
  p.Camera="camera-99.json";
  Check(Throws(()=>p.Write(file,video,info))!="nada"&&File.ReadAllBytes(file).SequenceEqual(before),"entrada que falta não estraga o projeto");
  p.Camera=second;

  // Moved with its video: found beside the project, and fields of a later app are kept.
  var moved=Path.Combine(root,"outra pasta çã");
  var work=p.Work;p.Dispose();
  Check(!Directory.Exists(work),"a pasta de trabalho some ao fechar");
  Directory.Move(folder,moved);
  file=Path.Combine(moved,"plano.mov3d");
  p=Project.Load(file);
  Check(p.Camera==second&&File.ReadAllText(p.At(second))=="{\"a\":2}"&&p.Range.SequenceEqual(new[]{1,2})&&p.Removed.SetEquals(new[]{3})&&p.PartsOff.SetEquals(new[]{2}),"leitura");
  Check(p.VideoPlaces().SequenceEqual(new[]{Path.Combine(moved,"videos","plano #1 %20.mp4")})&&p.Depth==Path.Combine(moved,"plano-profundidade.mov"),"vídeo e profundidade achados depois de mover");
  Check(p.Fits(info)&&!p.Fits(new Video{Width=64,Height=36,Times=new double[4]})&&!p.Fits(new Video{Width=36,Height=64,Times=new double[3]}),"confere o vídeo");
  // The normal map: an optional field, only written when there is one.
  Check((string)Table(file)["system"]=="windows"&&!Table(file).ContainsKey("normals")&&Project.OtherSystem(file)==null,"marca do sistema e campo opcional");
  var normal=Path.Combine(moved,"plano-normais.mov");File.WriteAllText(normal,"x");
  p.Normals=normal;p.Write(file,p.VideoPlaces()[0],info);
  using(var again=Project.Load(file))Check(again.Normals==normal&&again.HasResults,"o projeto lembra das normais");
  File.Delete(normal);p.Write(file,p.VideoPlaces()[0],info);
  Check((string)((Dictionary<string,object>)Table(file)["normals"])["relative"]=="plano-normais.mov","normais ausentes continuam citadas");
  p.Normals=null;p.Write(file,p.VideoPlaces()[0],info);
  Check(!Table(file).ContainsKey("normals"),"sem normais, sem campo");
  // The depth video is gone: its name stays as it was.
  File.Delete(p.Depth);p.Write(file,p.VideoPlaces()[0],info);
  Check((string)((Dictionary<string,object>)Table(file)["depth"])["relative"]=="plano-profundidade.mov","profundidade ausente continua citada");

  // Held by a living window, or left behind.
  var orphan=Path.Combine(FrameCache.Folder,"projeto-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(orphan);File.WriteAllText(Path.Combine(orphan,"lock"),"");
  Project.Sweep();
  Check(!Directory.Exists(orphan)&&Directory.Exists(p.Work)&&File.Exists(p.At(second)),"limpeza de pastas órfãs");
  p.Dispose();

  var bad=Path.Combine(moved,"ruim.mov3d");
  Zip(bad,"project.json",Header(",\"futuro\":{\"x\":7}"),"sobra.json","{}");
  p=Project.Load(bad);p.Write(bad,video,info);
  Check(((Dictionary<string,object>)Table(bad)["futuro"]).ContainsKey("x")&&Names(bad).SequenceEqual(new[]{"project.json"}),"campo desconhecido preservado");
  p.Dispose();
  var whole=File.ReadAllBytes(file);
  foreach(int size in new[]{0,10,whole.Length/2,whole.Length-3}){
   File.WriteAllBytes(bad,whole.Take(size).ToArray());
   Check(Throws(()=>Project.Load(bad))=="Bad","cortado em "+size+" bytes");
  }
  Zip(bad,"project.json",Header("").Replace("\"version\":1","\"version\":2"));
  Check(Throws(()=>Project.Load(bad))=="Newer","versão maior");
  Zip(bad,"project.json",Header(",\"camera\":\"camera-1.json\""));
  Check(Throws(()=>Project.Load(bad))=="Bad","entrada que falta");
  foreach(var name in new[]{"../camera-1.json","a/camera-1.json","camera-1.json\n","con.json","objects-1.json"}){
   Zip(bad,"project.json",Header(",\"camera\":"+Json.Write(name)),name.Trim(),"{}");
   Check(Throws(()=>Project.Load(bad))=="Bad","nome recusado: "+name.Trim());
  }
  // Another system's project is told apart before anything else, and left as it is.
  Zip(bad,"project.json","{\"system\":\"mac\",\"qualquer\":[1]}");
  var as_=File.ReadAllBytes(bad);
  Check(Project.OtherSystem(bad)=="mac"&&File.ReadAllBytes(bad).SequenceEqual(as_),"projeto do Mac");
  File.WriteAllText(bad,"\uFEFF{\"system\":\"linux\"}",System.Text.Encoding.UTF8);
  Check(Project.OtherSystem(bad)=="linux","outro sistema, JSON puro");
  Zip(bad,"project.json",Header(""));
  Check(Project.OtherSystem(bad)==null,"sem o campo abre normalmente");
  File.WriteAllText(bad,"qualquer coisa");
  Check(Project.OtherSystem(bad)==null&&Throws(()=>Project.Load(bad))=="Bad","arquivo não reconhecido");
  Zip(bad,"project.json","{\"format\":\"outro\",\"version\":1}");
  Check(Throws(()=>Project.Load(bad))=="Bad","outro formato");
  Check(Directory.GetDirectories(FrameCache.Folder,"projeto-*").Length==0,"nenhuma pasta de trabalho sobra");
 }

 static void Pipe(){
  var here=Assembly.GetExecutingAssembly().Location;
  Check(Instance.Valid("")&&Instance.Valid(here),"aceita nada ou um arquivo que existe");
  foreach(var no in new[]{null,"relativo.mp4",here+".nada",@"\\.\pipe\x",@"\\?\C:\x","C:\\a<b",new string('a',40000)})
   Check(!Instance.Valid(no),"recusa "+(no==null?"nulo":no.Length>60?"texto longo":no));
 }

 // ---- the file type ----
 static void Registry_(string installer,string uninstaller){
  const BindingFlags hidden=BindingFlags.NonPublic|BindingFlags.Static;
  var associate=Assembly.LoadFrom(installer).GetType("Setup").GetMethod("Associate",hidden);
  var remove=Assembly.LoadFrom(uninstaller).GetType("Uninstall").GetMethod("Dissociate",hidden);
  string key=@"Software\MOV3D-test-"+Guid.NewGuid().ToString("N");
  try{
   using(var classes=Registry.CurrentUser.CreateSubKey(key)){
    Func<string,string,string> value=(at,name)=>{using(var k=classes.OpenSubKey(at))return k==null?null:k.GetValue(name) as string;};
    Func<string,bool> there=at=>{using(var k=classes.OpenSubKey(at))return k!=null;};
    associate.Invoke(null,new object[]{classes,@"C:\Pasta A\Build6\MOV3D.exe",null});
    Check(value(".mov3d","")=="MOV3D.Project"&&value(@"MOV3D.Project\shell\open\command","")=="\"C:\\Pasta A\\Build6\\MOV3D.exe\" \"%1\""&&value(@"MOV3D.Project\DefaultIcon","")==@"C:\Pasta A\Build6\Project.ico","registro");
    remove.Invoke(null,new object[]{classes,@"C:\Pasta B\Build6"});
    Check(there("MOV3D.Project")&&there(".mov3d"),"outra pasta não remove");
    remove.Invoke(null,new object[]{classes,@"C:\Pasta A\Build6"});
    Check(!there("MOV3D.Project")&&!there(".mov3d"),"a própria pasta remove");
    using(var ext=classes.CreateSubKey(".mov3d"))ext.SetValue("","Outro.Programa");
    associate.Invoke(null,new object[]{classes,@"C:\Pasta A\Build6\MOV3D.exe","Outro.Programa"});
    Check(value(".mov3d","")=="Outro.Programa"&&there(@".mov3d\OpenWithProgids"),"não toma o tipo de outro programa");
    remove.Invoke(null,new object[]{classes,@"C:\Pasta A\Build6"});
    Check(value(".mov3d","")=="Outro.Programa"&&!there(@".mov3d\OpenWithProgids")&&!there("MOV3D.Project"),"remove só o que é seu");
    classes.DeleteSubKeyTree(".mov3d");
    // Registered for everybody by another program: this user's keys must not cover it.
    associate.Invoke(null,new object[]{classes,@"C:\Pasta A\Build6\MOV3D.exe","Outro.Programa"});
    Check(value(".mov3d","")==null,"não cobre o padrão de todos os usuários");
   }
  }finally{Registry.CurrentUser.DeleteSubKeyTree(key,false);}
 }
}
