using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Path=System.IO.Path;
// People: what anatomy.cjs writes (hands, faces, bodies), how they are drawn and tracked.

class Part {
 public int Id;
 public string Name,Kind;
 public int[][] Links;
 // Per frame the points as x,y in parts of the picture plus 1 when it can be believed; null when not seen.
 public double[][][] Frames;
 public bool On=true;
 public int Count{get{return Frames.Count(f=>f!=null);}}
 // Shown in the present language. The stored name stays as it was made, for the exports.
 static readonly string[] Portuguese={"Mão direita","Mão esquerda","Rosto","Corpo"},English={"Right hand","Left hand","Face","Body"};
 public string Title{get{
  var m=System.Text.RegularExpressions.Regex.Match(Name,"^("+string.Join("|",Portuguese)+"|"+string.Join("|",English)+@")((?: \d+)?(?: \((?:outra|other)\))*)$");
  if(!m.Success)return Name;
  int i=Math.Max(Array.IndexOf(Portuguese,m.Groups[1].Value),Array.IndexOf(English,m.Groups[1].Value));
  return (T.En?English:Portuguese)[i]+m.Groups[2].Value.Replace(T.En?"(outra)":"(other)",T.En?"(other)":"(outra)");
 }}
}

// The JSON of anatomy.cjs, plus "track": the camera file its scale belongs to.
class PeopleFile {
 public string File,Camera,Track;
 public double F;
 public int Width,Height;
 public List<Part> Parts=new List<Part>();
 public int[] Range;
 public bool Still{get{return Camera=="still";}}
 public bool Fits(Track track){
  if(track==null)return Still;
  return !Still&&Width==track.Width&&Height==track.Height&&Math.Abs(F-track.F)<1e-6&&(Track==null||string.Equals(Track,Path.GetFileName(track.File),StringComparison.OrdinalIgnoreCase));
 }
 static Dictionary<string,object> Read(string file){return (Dictionary<string,object>)Json.Read(System.IO.File.ReadAllText(file,Encoding.UTF8));}
 public static PeopleFile Load(string file,Video video){
  var d=Read(file);
  var p=new PeopleFile{File=file,F=Json.Number(d["f"]),Width=(int)Json.Number(d["width"]),Height=(int)Json.Number(d["height"]),Camera=(string)d["camera"],Track=Json.Get(d,"track") as string};
  if(!(p.F>0&&p.Width>0&&p.Height>0)||(p.Camera!="tracked"&&p.Camera!="still")||Math.Abs((double)video.Width*p.Height/(video.Height*(double)p.Width)-1)>.004)throw new Exception(T.BadPeople);
  p.Range=Prefs.Range(d,video.Count);
  foreach(Dictionary<string,object> j in (object[])d["tracks"]){
   var part=new Part{Id=(int)Json.Number(j["id"]),Name=(string)j["name"],Kind=(string)j["kind"],
    Links=((object[])j["links"]).Select(l=>Array.ConvertAll(Json.Numbers(l),v=>(int)v)).ToArray()};
   var frames=(object[])j["frames"];
   if(frames.Length!=video.Count)throw new Exception(T.BadPeople);
   part.Frames=new double[frames.Length][][];
   for(int i=0;i<frames.Length;i++){
    var f=frames[i] as Dictionary<string,object>;
    if(f==null)continue;
    part.Frames[i]=((object[])f["points"]).Select(q=>{var v=Json.Numbers(q);return new[]{v[0],v[1],v[3]};}).ToArray();
    if(part.Links.Any(l=>l.Length!=2||l[0]<0||l[1]<0||l[0]>=part.Frames[i].Length||l[1]>=part.Frames[i].Length))throw new Exception(T.BadPeople);
   }
   p.Parts.Add(part);
  }
  foreach(Dictionary<string,object> a in (object[])d["anchors"])if(((object[])a["frames"]).Length!=video.Count)throw new Exception(T.BadPeople);
  return p;
 }
 // The points of the switched on parts, as objects for the exporters, named "part: point" so they sort together.
 public List<object> Anchors(){
  var list=new List<object>();
  foreach(Dictionary<string,object> a in (object[])Read(File)["anchors"]){
   var id=Json.Get(a,"track");
   var part=id==null?null:Parts.FirstOrDefault(p=>p.Id==(int)Json.Number(id));
   if(part==null||!part.On)continue;
   var name=(string)a["name"];
   if(!name.StartsWith(part.Name+": "))a["name"]=part.Name+": "+name;
   // The exporters count missing frames inside the stretch these points were made with.
   if(Range!=null)a["range"]=Range;
   list.Add(a);
  }
  return list;
 }
}

public partial class Studio {
 PeopleFile people;
 readonly CheckBox skeletons=Theme.Check(T.People),face=Theme.Check(T.Face),hands=Theme.Check(T.Hands),bodies=Theme.Check(T.Body);
 string peopleNote,peopleWarning;
 static readonly Pen Bone=BonePen();
 static Pen BonePen(){var p=new Pen(Theme.BoneLine,1.2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};p.Freeze();return p;}
 List<Part> ChosenParts{get{return people==null?new List<Part>():people.Parts.Where(p=>p.On&&p.Count>0).ToList();}}

 // What the project holds; people measured with another camera only give a warning.
 void LoadPeople(){
  people=null;peopleWarning=peopleNote=null;
  if(project==null||project.People==null)return;
  try{
   var p=PeopleFile.Load(project.At(project.People),video);
   if(p.Fits(track)){
    people=p;
    foreach(var part in p.Parts)part.On=!project.PartsOff.Contains(part.Id);
   }else if(track!=null)peopleWarning=T.OldPeople;
  }catch{peopleWarning=T.BadPeople;}
 }

 // ---- preview ----
 void DrawPeople(DrawingContext g,Rect area){
  if(!ObjectsOn||shown!=frame||people==null||skeletons.IsChecked!=true||ShowingMap)return;
  g.PushClip(new RectangleGeometry(area));
  foreach(var part in ChosenParts.Where(p=>!hidden.Contains("part:"+p.Id))){
   var f=part.Frames[frame];
   if(f==null)continue;
   // A chosen color paints the skeleton too.
   bool painted=colors.ContainsKey("people")||colors.ContainsKey("part:"+part.Id);
   var bone=painted?new Pen(ColorOf(part),1.2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round}:Bone;
   var joint=painted?ColorOf(part):Theme.Bone;
   foreach(var l in part.Links){
    var a=f[l[0]];var b=f[l[1]];
    if(a[2]!=1||b[2]!=1)continue;
    g.DrawLine(bone,new Point(area.X+a[0]*area.Width,area.Y+a[1]*area.Height),new Point(area.X+b[0]*area.Width,area.Y+b[1]*area.Height));
   }
   // Joints of hands and bodies; a face has too many points for that.
   if(part.Kind!="face")foreach(var q in f)if(q[2]==1)g.DrawEllipse(joint,null,new Point(area.X+q[0]*area.Width,area.Y+q[1]*area.Height),1.7,1.7);
  }
  g.Pop();
 }

 // ---- tracking ----
 void TrackPeople(){
  if(Busy||video==null||detector!=null)return;
  var parts=new List<object>();
  if(hands.IsChecked==true)parts.Add("hands");if(face.IsChecked==true)parts.Add("face");if(bodies.IsChecked==true)parts.Add("body");
  if(parts.Count==0)return;
  Play(false);picking=false;screen.Cursor=null;SaveNames();
  if(!EnsureProject()||Busy)return;
  string target=project.At(project.Next("people")),part=target+".part";
  var request=Path.Combine(FrameCache.Folder,"pessoas-"+Guid.NewGuid().ToString("N")+".json");
  var camera=track==null?null:track.File;
  Child child;
  try{
   Directory.CreateDirectory(FrameCache.Folder);
   File.WriteAllText(request,Json.Write(new Dictionary<string,object>{{"parts",parts},{"people",2}}),new UTF8Encoding(false));
   child=Child.Start("node.exe","anatomy.cjs "+Child.Quote(videoPath)+" "+(camera==null?"-":Child.Quote(camera))+" "+Child.Quote(request)+" "+Child.Quote(part),RangeEnv());
  }catch(Exception e){Delete(request);peopleNote=e.Message;DrawPanel();return;}
  int ticket=generation;
  peopleNote=problem=null;saved=exportError=null;relative=true;
  StartJob("people",T.PeopleTitle,T.PeopleLoading,T.CancelObjects,T.ConfirmClosePeople,child.Kill,()=>{
   try{child.Process.WaitForExit(5000);}catch{}
   Delete(part);Delete(request);
  });
  Task.Run(()=>{
   int code=-1;string error="";
   try{
    code=child.Listen(line=>{
     if(!line.StartsWith("{"))return;
     Dictionary<string,object> d;
     try{d=(Dictionary<string,object>)Json.Read(line);}catch{return;}
     Ui(ticket,()=>{if(state==State.Job&&!child.Killed)OnAnatomy(d);});
    },out error);
   }catch{}
   Delete(request);
   Ui(ticket,()=>OnPeople(child,code,error,part,target,camera));
  });
 }
 // The pass forward counts every frame. The way back from each piece has no known total, so no number is made up.
 void OnAnatomy(Dictionary<string,object> d){
  int at,total;bool back;
  try{at=(int)Json.Number(d["frame"]);total=(int)Json.Number(d["total"]);back=(string)d["step"]=="back";}catch{return;}
  jobPercent=back||total<1?-1:at*100.0/total;
  jobNote=back?T.PeopleBack:T.PeopleForward;
  jobOf=string.Format(T.FrameOf,Math.Min(total,at),total);
  ShowJob();
  SetFrame(Math.Max(0,Math.Min(video.Count-1,At(at-1))));
 }
 void OnPeople(Child child,int code,string error,string part,string target,string camera){
  bool canceled=child.Killed;
  child.Dispose();EndJob();
  string message=null;PeopleFile loaded=null;
  if(!canceled){
   if(code!=0||!File.Exists(part))message=code==7?T.ExitNobody:error.Length>0?error:T.PeopleFailed;
   else try{
    var d=(Dictionary<string,object>)Json.Read(File.ReadAllText(part,Encoding.UTF8));
    if(camera!=null)d["track"]=Path.GetFileName(camera);
    File.WriteAllText(part,Json.Write(d),new UTF8Encoding(false));
    PeopleFile.Load(part,video);
    File.Move(part,target);
    loaded=PeopleFile.Load(target,video);
   }catch(Exception e){message=e.Message;}
  }
  Delete(part);
  if(loaded!=null){
   CommitPending();var before=Snap();
   people=loaded;project.People=Path.GetFileName(target);project.PartsOff.Clear();peopleWarning=null;found=null;skeletons.IsChecked=true;
   Push(T.StepPeople,before);
   Go(State.Result);
   // Show the first frame where somebody was seen.
   int first=Enumerable.Range(0,video.Count).FirstOrDefault(i=>loaded.Parts.Any(p=>p.Frames[i]!=null));
   SetFrame(first);
   Save();
   return;
  }
  peopleNote=message;
  Go(jobFrom);
  SetFrame(rangeA);
 }
}
