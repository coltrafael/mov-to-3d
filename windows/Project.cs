using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Path=System.IO.Path;
// The project file (.mov3d): a ZIP with project.json and the results of the engines. The format is described in
// the project contract. While it is open the results live in a work folder, where the engines read and write them.

// A shape chosen after tracking, not tracked yet: what is needed to track the object again.
class NewShape {public int Id,Frame;public string Shape;public double[] Box,Point;}

class Project:IDisposable {
 public const string Extension=".mov3d",Made="0.5.0 Build 7";
 public class Newer:Exception{}
 public class Bad:Exception{public Bad(Exception inner=null):base(null,inner){}}
 const long Largest=512L<<20;
 static readonly string[] Kinds={"camera","objects","people","surface"};
 public string File;
 // Written by this window at least once. Listed: asked for by name, so it shows among the recent ones even when empty.
 public bool Written,Listed;
 public string Camera,Objects,People,Surface;// entry names; null: none
 // The marked surfaces, tracked or not, as they go into project.json.
 public object[] Surfaces=new object[0];
 public string Depth,Normals;// videos of the maps, full path
 public string MapPath(string key){return key=="depth"?Depth:Normals;}
 public void SetMap(string key,string path){if(key=="depth")Depth=path;else Normals=path;}
 static readonly string[] MapKeys={"depth","normals"};
 public int[] Range;
 public readonly HashSet<int> Removed=new HashSet<int>(),PartsOff=new HashSet<int>();
 public readonly Dictionary<string,string> Colors=new Dictionary<string,string>();// layer key: "#rrggbb"
 public List<NewShape> NewShapes=new List<NewShape>();// as in the file
 public readonly string Work;
 Dictionary<string,object> data=new Dictionary<string,object>();
 // Relative paths of the maps as read, and the folder they count from: kept while a file is missing.
 readonly Dictionary<string,string> relatives=new Dictionary<string,string>();
 string mapsFrom;
 readonly FileStream guard;
 int number;

 public Project(string file){
  File=file;
  Work=Path.Combine(FrameCache.Folder,"projeto-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(Work);
  // Held while this window lives: Sweep leaves the folder alone.
  guard=new FileStream(Path.Combine(Work,"lock"),FileMode.Create,FileAccess.ReadWrite,FileShare.None);
 }
 public string Name{get{return Path.GetFileName(File);}}
 public string Folder{get{return Path.GetDirectoryName(File);}}
 public bool HasResults{get{return Camera!=null||Objects!=null||People!=null||Depth!=null||Normals!=null||Surfaces.Length>0;}}
 public string At(string entry){return Path.Combine(Work,entry);}
 // A name for the result of a new tracking. The previous one stays until the new one ends well.
 public string Next(string kind){
  foreach(var e in new[]{Camera,Objects,People,Surface}){
   var m=e==null?null:Regex.Match(e,@"\d+");
   if(m!=null)number=Math.Max(number,int.Parse(m.Value));
  }
  return kind+"-"+(++number)+".json";
 }
 public void Dispose(){
  guard.Dispose();
  try{Directory.Delete(Work,true);}catch{}
 }
 // Work folders of runs that ended without cleaning up. One in use has its lock held.
 public static void Sweep(){
  try{
   foreach(var d in Directory.GetDirectories(FrameCache.Folder,"projeto-*"))try{
    var file=Path.Combine(d,"lock");
    if(!System.IO.File.Exists(file)&&Directory.GetCreationTimeUtc(d)>DateTime.UtcNow.AddMinutes(-5))continue;
    using(new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){}
    Directory.Delete(d,true);
   }catch{}
  }catch{}
 }

 // ---- reading ----
 static byte[] Bytes(ZipArchive zip,string name){
  var entry=zip.GetEntry(name);
  if(entry==null||entry.Length>Largest)throw new Bad();
  var all=new MemoryStream();
  using(var input=entry.Open()){
   var buffer=new byte[1<<16];int n;
   while((n=input.Read(buffer,0,buffer.Length))>0){all.Write(buffer,0,n);if(all.Length>entry.Length)throw new Bad();}
  }
  if(all.Length!=entry.Length)throw new Bad();
  return all.ToArray();
 }
 static Dictionary<string,object> Table(object value){
  var d=value as Dictionary<string,object>;
  if(d==null)throw new Bad();
  return d;
 }
 static IEnumerable<int> Ids(object value){
  var a=value as object[];
  return a==null?new int[0]:a.Select(v=>(int)Json.Number(v));
 }
 // The "system" mark of a project another system wrote; null when it is ours or cannot be told. Looked at before
 // anything else is checked: the rest of such a file may be different.
 public const string This="windows";
 public static string OtherSystem(string file){
  try{
   using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
    string text;
    // Our projects are ZIP files. A small plain JSON is recognized too.
    if(stream.ReadByte()=='P'){
     stream.Position=0;
     using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true))text=Encoding.UTF8.GetString(Bytes(zip,"project.json"));
    }else{
     if(stream.Length>1<<22)return null;
     stream.Position=0;text=new StreamReader(stream,Encoding.UTF8).ReadToEnd();
    }
    var mark=Json.Get((Dictionary<string,object>)Json.Read(text.TrimStart('\uFEFF')),"system");
    return mark==null||mark as string==This?null:mark as string??"";
   }
  }catch(Exception){return null;}
 }
 // Throws Newer, Bad, or what the file system says when the file cannot be read.
 public static Project Load(string file){
  using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
   var p=new Project(file){Written=true};
   try{
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true)){
     var d=Table(Json.Read(Encoding.UTF8.GetString(Bytes(zip,"project.json"))));
     if(Json.Get(d,"format") as string!="mov3d")throw new Bad();
     if(Json.Number(d["version"])>1)throw new Newer();
     var v=Table(d["video"]);
     if(!(v["path"] is string)||!(Json.Number(v["width"])>0&&Json.Number(v["height"])>0&&Json.Number(v["frames"])>0))throw new Bad();
     // Only the three entries the project names are taken out, and only under a plain name.
     foreach(var kind in Kinds){
      var value=Json.Get(d,kind);
      if(value==null)continue;
      var name=value as string;
      if(name==null||!Regex.IsMatch(name,"^"+kind+@"-\d{1,9}\.json\z"))throw new Bad();
      System.IO.File.WriteAllBytes(p.At(name),Bytes(zip,name));
      if(kind=="camera")p.Camera=name;else if(kind=="objects")p.Objects=name;else if(kind=="people")p.People=name;else p.Surface=name;
     }
     var range=Json.Get(d,"range") as object[];
     if(range!=null&&range.Length==2)p.Range=Ids(range).ToArray();
     p.Removed.UnionWith(Ids(Json.Get(d,"removed")));p.PartsOff.UnionWith(Ids(Json.Get(d,"parts_off")));
     p.Surfaces=Json.Get(d,"surfaces") as object[]??new object[0];
     // Optional; what cannot be read is left out.
     var paint=Json.Get(d,"colors") as Dictionary<string,object>;
     if(paint!=null)foreach(var c in paint){var hex=c.Value as string;if(hex!=null&&Regex.IsMatch(hex,@"^#[0-9a-fA-F]{6}\z"))p.Colors[c.Key]=hex.ToLowerInvariant();}
     var shapes=Json.Get(d,"reshaped") as object[];
     if(shapes!=null)foreach(var o in shapes)try{
      var j=(Dictionary<string,object>)o;object box=Json.Get(j,"box"),point=Json.Get(j,"point");
      var n=new NewShape{Id=(int)Json.Number(j["id"]),Frame=(int)Json.Number(j["frame"]),Shape=(string)j["shape"],Box=box==null?null:Json.Numbers(box),Point=point==null?null:Json.Numbers(point)};
      if(Studio.Shapes.Contains(n.Shape)&&(n.Box==null||n.Box.Length==4))p.NewShapes.Add(n);
     }catch{}
     p.mapsFrom=p.Folder;
     foreach(var key in MapKeys){
      if(Json.Get(d,key)==null)continue;
      var map=Table(d[key]);
      string full=(string)map["path"],relative=p.relatives[key]=Json.Get(map,"relative") as string;
      p.SetMap(key,Places(p.Folder,relative,full).FirstOrDefault(System.IO.File.Exists)??full);
     }
     p.data=d;
    }
    return p;
   }catch(Newer){p.Dispose();throw;}
   catch(Bad){p.Dispose();throw;}
   catch(Exception e){p.Dispose();throw new Bad(e);}
  }
 }

 // ---- the video ----
 Dictionary<string,object> Video_{get{return (Dictionary<string,object>)data["video"];}}
 public string VideoStored{get{return (string)Video_["path"];}}
 public string VideoName{get{return Path.GetFileName(VideoStored.Replace('/','\\'));}}
 // Where the video may be: beside the project first, then where it was. Only files that exist.
 public List<string> VideoPlaces(){return Places(Folder,Json.Get(Video_,"relative") as string,VideoStored).Where(System.IO.File.Exists).ToList();}
 public bool Fits(Video v){
  return v.Width==(int)Json.Number(Video_["width"])&&v.Height==(int)Json.Number(Video_["height"])&&v.Count==(int)Json.Number(Video_["frames"]);
 }
 static IEnumerable<string> Places(string folder,string relative,string full){
  var found=new List<string>();
  Action<Func<string>> add=get=>{try{var p=get();if(!found.Contains(p,StringComparer.OrdinalIgnoreCase))found.Add(p);}catch{}};
  if(!string.IsNullOrEmpty(relative))add(()=>Path.GetFullPath(Path.Combine(folder,relative.Replace('/','\\'))));
  if(!string.IsNullOrEmpty(full))add(()=>Path.GetFullPath(full));
  return found;
 }
 // From the folder of the project, with "/". Null on another disk.
 public static string Relative(string folder,string path){
  if(!string.Equals(Path.GetPathRoot(folder),Path.GetPathRoot(path),StringComparison.OrdinalIgnoreCase))return null;
  var a=folder.TrimEnd('\\').Split('\\');var b=path.Split('\\');
  int n=0;
  while(n<a.Length&&n<b.Length-1&&string.Equals(a[n],b[n],StringComparison.OrdinalIgnoreCase))n++;
  return string.Join("/",Enumerable.Repeat("..",a.Length-n).Concat(b.Skip(n)));
 }

 // ---- writing ----
 static Dictionary<string,object> Copy(object value){
  var d=value as Dictionary<string,object>;
  return d==null?new Dictionary<string,object>():new Dictionary<string,object>(d);
 }
 // A temporary file beside the target, read back and compared, then put in its place. A failure at any point
 // leaves a project that was already there as it was. Fields this version does not know are kept.
 public void Write(string target,string videoPath,Video video){
  string folder=Path.GetDirectoryName(target);
  var d=Copy(data);
  d["format"]="mov3d";d["version"]=1;d["app"]=Made;d["system"]=This;
  var v=Copy(Json.Get(data,"video"));
  v["path"]=videoPath;v["relative"]=Relative(folder,videoPath);v["width"]=video.Width;v["height"]=video.Height;v["frames"]=video.Count;v["fps"]=video.Fps;v["duration"]=video.Length;
  d["video"]=v;d["range"]=Range;d["camera"]=Camera;d["objects"]=Objects;d["people"]=People;
  foreach(var key in MapKeys){
   var path=MapPath(key);string kept;
   if(path==null){if(key=="depth")d[key]=null;else d.Remove(key);continue;}
   var map=Copy(Json.Get(data,key));
   map["path"]=path;
   map["relative"]=!System.IO.File.Exists(path)&&string.Equals(folder,mapsFrom,StringComparison.OrdinalIgnoreCase)&&relatives.TryGetValue(key,out kept)?kept:Relative(folder,path);
   d[key]=map;
  }
  // Only with surfaces: projects without them stay as they were.
  if(Surfaces.Length==0){d.Remove("surfaces");d.Remove("surface");}
  else{d["surfaces"]=Surfaces;if(Surface==null)d.Remove("surface");else d["surface"]=Surface;}
  if(Colors.Count==0)d.Remove("colors");else d["colors"]=Colors.ToDictionary(c=>c.Key,c=>(object)c.Value);
  if(NewShapes.Count==0)d.Remove("reshaped");
  else d["reshaped"]=NewShapes.Select(n=>new Dictionary<string,object>{{"id",n.Id},{"shape",n.Shape},{"frame",n.Frame},{"box",n.Box},{"point",n.Point}}).ToArray();
  d["removed"]=Removed.OrderBy(i=>i).ToArray();d["parts_off"]=PartsOff.OrderBy(i=>i).ToArray();
  var entries=new List<KeyValuePair<string,byte[]>>{new KeyValuePair<string,byte[]>("project.json",new UTF8Encoding(false).GetBytes(Json.Write(d)))};
  foreach(var e in new[]{Camera,Objects,People,Surfaces.Length>0?Surface:null})if(e!=null)entries.Add(new KeyValuePair<string,byte[]>(e,System.IO.File.ReadAllBytes(At(e))));

  bool there=System.IO.File.Exists(target);
  string temp=target+"."+Guid.NewGuid().ToString("N")+".part";
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite)){
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true,Encoding.UTF8))
     foreach(var e in entries)using(var output=zip.CreateEntry(e.Key,CompressionLevel.Optimal).Open())output.Write(e.Value,0,e.Value.Length);
    stream.Flush(true);
    stream.Position=0;
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true)){
     if(zip.Entries.Count!=entries.Count)throw new IOException();
     foreach(var e in entries)if(!Bytes(zip,e.Key).SequenceEqual(e.Value))throw new IOException();
    }
   }
   // An antivirus may hold a file just written for a moment.
   for(int i=0;;i++)try{
    if(System.IO.File.Exists(target))System.IO.File.Replace(temp,target,null);else System.IO.File.Move(temp,target);
    break;
   }catch(Exception){if(i==4)throw;Thread.Sleep(200);}
  }finally{
   // Should a failed exchange have taken the old file away, the new one is the only copy: it stays.
   if(!there||System.IO.File.Exists(target))try{System.IO.File.Delete(temp);}catch{}
  }
  File=target;Written=true;data=d;
  relatives.Clear();mapsFrom=folder;
  foreach(var key in MapKeys)if(MapPath(key)!=null)relatives[key]=Json.Get((Dictionary<string,object>)d[key],"relative") as string;
 }
}

// The project in the window: when it is asked for, saved, opened and left.
public partial class Studio {
 Project project;
 string saveError;
 bool dirty,savedNow,asking;
 // Set while leaving with "Don't save": the file keeps the shapes it has.
 bool discarding;
 // Small changes are gathered before the file is written again.
 readonly DispatcherTimer saving=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1500)};
 static bool Same(string a,string b){return a!=null&&b!=null&&string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 bool Ask(string question){return MessageBox.Show(this,question,T.App,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}

 void Changed(){
  if(project==null)return;
  dirty=true;saving.Stop();saving.Start();UpdateTitle();
 }
 void SaveLater(object sender,EventArgs e){
  if(!dirty){saving.Stop();return;}
  if(!ComponentDispatcher.IsThreadModal)Save();
 }
 List<NewShape> ShapesNow(){return items.Where(i=>i.Reshaped&&i.Result==null).Select(i=>new NewShape{Id=i.Id,Shape=i.Shape,Frame=i.Frame,Box=i.Box,Point=i.Point}).ToList();}
 static string ShapeKey(IEnumerable<NewShape> list){return string.Join(",",list.OrderBy(n=>n.Id).Select(n=>n.Id+":"+n.Shape));}
 // A changed shape that is not in the file yet.
 bool ShapeUnsaved{get{return project!=null&&video!=null&&ShapeKey(ShapesNow())!=ShapeKey(project.NewShapes);}}
 void Write(string target){
  project.Range=Ranged?new[]{rangeA,rangeB}:null;
  project.Colors.Clear();foreach(var c in colors)project.Colors[c.Key]=c.Value;
  project.Surfaces=surfaces.Select(x=>(object)x.Stored()).ToArray();
  var before=project.NewShapes;
  if(!discarding)project.NewShapes=ShapesNow();
  try{project.Write(target,videoPath,video);}catch{project.NewShapes=before;throw;}
  dirty=false;saveError=null;
  Remember();UpdateTitle();
 }
 // False when the file could not be written: the panel says so, and what is in memory stays.
 bool Save(){
  saving.Stop();
  if(project==null||video==null)return true;
  SaveNames();
  if(project.Surfaces.Length==0)project.Surfaces=surfaces.Select(x=>(object)x.Stored()).ToArray();
  // Nothing tracked and no file of its own yet: an older project chosen to be replaced is left as it is.
  if(!project.Written&&!project.HasResults){dirty=false;return true;}
  bool failed=saveError!=null;
  try{Write(project.File);}
  catch(Exception e){saveError=T.SaveFailed+" "+e.Message;dirty=true;if(state!=State.Start)DrawPanel();return false;}
  if(failed&&state!=State.Start)DrawPanel();
  return true;
 }
 void Flush(){SaveNames();if(dirty)Save();}
 void Remember(){
  if(project==null||video==null||!project.Written||!(project.HasResults||project.Listed))return;
  Recents.Put(new Recent{project=project.File,video=videoPath,width=video.Width,height=video.Height,duration=video.Length,
   state=track!=null?Status(track):objects!=null||Tracked_.Count>0?"objetos":people!=null?"pessoas":project.Depth!=null?"profundidade":project.Normals!=null?"normais":"novo",fps=video.Fps});
  // The small picture of the start screen, from the frames of the preview.
  if(cache!=null&&cache.Count>0)Thumbs.Save(project.File,cache.Get(Math.Min(rangeA,cache.Count-1)));
 }

 // Where to save, asked again while the folder takes no files. Null when the user gives up.
 string AskProject(){
  var folder=project!=null?project.Folder:Path.GetDirectoryName(videoPath);
  var name=project!=null?project.Name:Path.GetFileName(Files.Free(Path.Combine(folder,Path.GetFileNameWithoutExtension(videoPath)+Project.Extension)));
  for(;;){
   var dialog=new SaveFileDialog{Title=T.SaveTitle,Filter=T.ProjectFilter,InitialDirectory=folder,FileName=name,DefaultExt=Project.Extension,OverwritePrompt=true};
   if(dialog.ShowDialog(this)!=true)return null;
   var target=dialog.FileName;
   if(!target.EndsWith(Project.Extension,StringComparison.OrdinalIgnoreCase))target=Files.Free(target+Project.Extension);
   if(Files.Writable(target+"."+Guid.NewGuid().ToString("N")+".tmp"))return target;
   MessageBox.Show(this,T.FolderReadOnly,T.App,MessageBoxButton.OK,MessageBoxImage.Warning);
   folder=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);name=Path.GetFileName(target);
  }
 }
 // The first tracking of a video asks where its project goes. False: nothing is tracked.
 bool EnsureProject(){
  if(project!=null)return true;
  for(;;){
   var target=AskProject();
   if(target==null||video==null)return false;
   project=new Project(target);
   // A new file is made right away. One chosen to be replaced only changes when a tracking ends well.
   if(!File.Exists(target))try{Write(target);}
   catch(Exception e){project.Dispose();project=null;MessageBox.Show(this,T.SaveFailed+"\n"+e.Message,T.App);continue;}
   UpdateTitle();
   return true;
  }
 }
 bool SaveAs(){
  if(video==null)return false;
  var target=AskProject();
  if(target==null||video==null)return false;
  bool fresh=project==null;
  if(fresh)project=new Project(target);
  SaveNames();
  bool listed=project.Listed;project.Listed=true;
  try{Write(target);}
  catch(Exception e){
   project.Listed=listed;
   if(fresh){project.Dispose();project=null;}
   MessageBox.Show(this,T.SaveFailed+"\n"+e.Message,T.App);return false;
  }
  savedNow=true;DrawPanel();
  return true;
 }
 // Ctrl+S.
 void SaveKey(){
  if(state==State.Start||video==null)return;
  if(project==null){if(!Busy)SaveAs();return;}
  project.Listed=true;SaveNames();
  try{Write(project.File);savedNow=true;}
  catch(Exception e){saveError=T.SaveFailed+" "+e.Message;dirty=true;}
  DrawPanel();
 }
 // Before the present video is left: what is still only in memory goes to the file. False: stay.
 bool Leave(){
  if(project==null)return true;
  SaveNames();
  if(ShapeUnsaved){
   int choice=AskSave(T.SaveChanges);
   if(choice<0)return false;
   if(choice>0)dirty=true;else discarding=true;
  }
  try{
   while(dirty||saveError!=null){
    if(Save())break;
    var answer=MessageBox.Show(this,T.LeaveUnsaved+"\n\n"+saveError,T.App,MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Yes);
    if(answer==MessageBoxResult.Cancel)return false;
    if(answer==MessageBoxResult.No){dirty=false;saveError=null;break;}
    if(SaveAs())break;
   }
   return true;
  }finally{discarding=false;}
 }
 // 1 save, 0 do not, -1 cancel. A window of our own, so the buttons say what they do.
 int AskSave(string question){
  int answer=-1;
  var box=new Window{Owner=this,Title=T.App,Width=420,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Theme.Panel,FontFamily=Theme.Font,FontSize=12};
  var row=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
  Action<string,int> add=(text,value)=>{
   var b=Theme.Button(text,null,28,value==1);b.MinWidth=96;b.Margin=new Thickness(8,0,0,0);b.IsDefault=value==1;b.IsCancel=value<0;
   b.Click+=(s,e)=>{answer=value;box.Close();};row.Children.Add(b);
  };
  add(T.SaveYes,1);add(T.SaveNo,0);add(T.CancelShort,-1);
  var body=new System.Windows.Controls.StackPanel{Margin=new Thickness(18)};
  body.Children.Add(Theme.Label(question,13));body.Children.Add(row);
  box.Content=body;box.ShowDialog();
  return answer;
 }

 // ---- opening ----
 // A project or a video: from the button, a drop, the recent list, the command line or a second start.
 public void Open(string path){
  if(Busy)return;
  try{path=Path.GetFullPath(path);}catch{return;}
  if(!File.Exists(path)){
   if(!Leave())return;
   startWarning=string.Format(T.MissingWarning,Path.GetFileName(path),Path.GetDirectoryName(path));ToStart();return;
  }
  bool ours=!path.EndsWith(Project.Extension,StringComparison.OrdinalIgnoreCase);
  // A project of the Mac app: only say so. Nothing is left, changed or listed.
  var other=ours?null:Project.OtherSystem(path);
  if(other!=null){MessageBox.Show(this,other=="mac"?T.ProjectMac:T.ProjectElsewhere,T.App,MessageBoxButton.OK,MessageBoxImage.Information);return;}
  if(!Leave())return;
  if(ours){Unload();Read(path,null);return;}
  Project opened;
  try{opened=Project.Load(path);}
  catch(Exception e){
   var message=e is Project.Newer?T.ProjectNewer:e is Project.Bad?T.ProjectBad:T.ProjectUnread;
   MessageBox.Show(this,string.Format(message,Path.GetFileName(path)),T.App,MessageBoxButton.OK,MessageBoxImage.Warning);return;
  }
  var at=opened.VideoPlaces().FirstOrDefault()??Locate(opened,string.Format(T.VideoMissing,opened.VideoName));
  if(at==null){opened.Dispose();return;}
  Unload();Read(at,opened);
 }
 string Locate(Project p,string message){
  if(!Ask(message+"\n\n"+T.LocateAsk))return null;
  var dialog=new OpenFileDialog{Filter=T.VideoFilter,InitialDirectory=p.Folder};
  return dialog.ShowDialog(this)==true?dialog.FileName:null;
 }
 // The file found for the project turned out to be another video.
 void WrongVideo(string path){
  var p=project;
  var next=p.VideoPlaces().SkipWhile(v=>!Same(v,path)).Skip(1).FirstOrDefault()??Locate(p,string.Format(T.WrongVideo,Path.GetFileName(path)));
  project=null;
  if(next==null){p.Dispose();ToStart();}
  else{Unload();Read(next,p);}
 }
 // Puts back what the project holds.
 void Restore(){
  try{if(project.Camera!=null)track=Track.Load(project.At(project.Camera),video);}
  catch(Exception){
   var name=project.Name;ToStart();
   MessageBox.Show(this,string.Format(T.ProjectBad,name),T.App,MessageBoxButton.OK,MessageBoxImage.Warning);return;
  }
  colors.Clear();foreach(var c in project.Colors)colors[c.Key]=c.Value;
  LoadObjects();LoadPeople();LoadMaps();LoadSurfaces();
  project.NewShapes=ShapesNow();
  bool moved=!Same(project.VideoStored,videoPath);
  Remember();
  Go(Measured?State.Result:State.Ready);
  // The video was found somewhere else: the project keeps the new place.
  if(moved){dirty=true;Save();}
 }
 void ToStart(){Unload();videoPath=null;Go(State.Start);}
 // The house button: saves and goes back to the start screen.
 void Home(){
  if(state==State.Start)return;
  if(Busy&&!Ask(T.HomeRunning))return;
  if(tracker==null&&Unsaved&&!Ask(T.HomePending))return;
  StopWork();
  if(!Leave()){Go(Measured?State.Result:State.Ready);return;}
  startWarning=null;ToStart();
 }
 // Cancels whatever is running and removes what it left behind.
 void StopWork(){
  if(jobStop!=null){var stop=jobStop;var clean=jobClean;jobStop=jobClean=null;stop();clean();}
  var running=analysis??tracker;
  if(running!=null){
   var file=analysis!=null?partial:trackPartial;
   running.Kill();
   try{running.Process.WaitForExit(5000);}catch{}
   Delete(file);
  }
  if(export!=null){export.Kill();export=null;}
  analysis=tracker=null;partial=trackPartial=null;
 }

 // ---- a second start ----
 // Called on the pipe thread. "wait": this window is leaving, ask again.
 internal string Request(string path){
  try{
   return (string)Dispatcher.Invoke(new Func<string>(()=>{
    if(closing||asking)return "wait";
    Dispatcher.BeginInvoke(new Action(()=>Arrive(path)));
    return "ok";
   }));
  }catch(Exception){return "wait";}
 }
 void Arrive(string path){
  if(closing)return;
  Instance.Front(new WindowInteropHelper(this).Handle);
  // A question or a dialog already open comes first.
  if(path.Length==0||ComponentDispatcher.IsThreadModal)return;
  if(Busy){MessageBox.Show(this,T.FinishFirst,T.App);return;}
  // Already on screen.
  if(state!=State.Start&&Same(path,project!=null?project.File:videoPath))return;
  if(Unsaved&&Project.OtherSystem(path)==null&&!Ask(T.OpenPending))return;
  ShowManual(false);Open(path);
 }
}
