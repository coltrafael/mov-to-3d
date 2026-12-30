using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Path=System.IO.Path;
// The maps made from the video, depth and normals: their models (downloaded once, on request), the run of depth.cjs
// or normals.cjs, the video it makes and its preview.

// What the app needs from a MOV: size, number of frames and the comment, read from its atoms.
static class Mov {
 static long Big(byte[] b,long at,int n){long v=0;for(int i=0;i<n;i++)v=v<<8|b[at+i];return v;}
 // The atom of this type among those in [from,to): where its content starts and ends. Null when there is none.
 static long[] Find(byte[] b,long from,long to,string type){
  for(long at=from;at+8<=to;){
   long size=Big(b,at,4),head=8;
   if(size==1&&at+16<=to){size=Big(b,at+8,8);head=16;}
   if(size<head||size>to-at)break;
   if(Encoding.GetEncoding(28591).GetString(b,(int)at+4,4)==type)return new[]{at+head,at+size};
   at+=size;
  }
  return null;
 }
 static long[] Path_(byte[] b,params string[] types){
  var at=new long[]{0,b.Length};
  foreach(var t in types){at=Find(b,at[0],at[1],t);if(at==null)throw new InvalidDataException();}
  return at;
 }
 static byte[] Moov(Stream file){
  var head=new byte[16];
  for(long at=0;at+8<=file.Length;){
   file.Position=at;
   int got=file.Read(head,0,16);
   long size=Big(head,0,4),skip=8;
   if(size==1&&got==16){size=Big(head,8,8);skip=16;}
   if(size<skip||size>file.Length-at)break;
   if(Encoding.ASCII.GetString(head,4,4)=="moov"){
    if(size>64<<20)break;
    var all=new byte[size-skip];file.Position=at+skip;
    for(int used=0,n;used<all.Length;used+=n)if((n=file.Read(all,used,all.Length-used))==0)throw new EndOfStreamException();
    return all;
   }
   at+=size;
  }
  throw new InvalidDataException();
 }
 public static void Read(string file,out int width,out int height,out int frames,out string comment){
  byte[] b;
  using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))b=Moov(stream);
  var table=Path_(b,"trak","mdia","minf","stbl");
  var description=Find(b,table[0],table[1],"stsd");var sizes=Find(b,table[0],table[1],"stsz");
  width=(int)Big(b,description[0]+40,2);height=(int)Big(b,description[0]+42,2);
  frames=(int)Big(b,sizes[0]+8,4);
  var text=Path_(b,"udta","\u00a9cmt");
  comment=Encoding.UTF8.GetString(b,(int)text[0]+4,(int)Big(b,text[0],2));
 }
}

// A video of depth.cjs or normals.cjs: one frame per video frame of the stretch it was made with.
class DepthMaps {
 public string File;
 // The video frame of its first frame, and how many it has.
 public int First,Count;
 public bool Has(int i){return i>=First&&i<First+Count;}
 // Null when the file is not a complete map of this video, of the kind asked for.
 public static DepthMaps Load(string file,Video video,bool normals=false){
  try{
   int width,height,count;string comment;
   Mov.Read(file,out width,out height,out count,out comment);
   var d=(Dictionary<string,object>)Json.Read(comment);
   int first=Json.Get(d,"first")==null?0:(int)Json.Number(d["first"]);
   if((Json.Get(d,"type") as string=="normal")!=normals||Json.Number(d["version"])!=1||(Json.Get(d,"first")==null?count!=video.Count:first<0||count<1||first+count>video.Count)||width!=video.Width||height!=video.Height)return null;
   return new DepthMaps{File=file,First=first,Count=count};
  }catch{return null;}
 }
}

// The networks of the maps are too big for the installer. They are fetched once, only when asked, and checked.
class Model {
 public string Name,Url,Hash;
 public long Size;
 public static readonly Model Depth=new Model{Name="depth.onnx",Size=116528885,Hash="eb5926ad36741e911c43cb010cc2f74604aa524744feeaf57979c178ede4bb99",
  Url="https://huggingface.co/looplj/video-depth-anything-small-onnx/resolve/ff810849333df46d37ea18a885fc11689661fe96/video-depth-anything-small-dynamic-fp32.onnx"};
 public static readonly Model Normals=new Model{Name="normal.onnx",Size=75778144,Hash="4afcc0893dbb3c0c63e270f8bb24bfa63ccf2dc68ab9c0c3601fdae4f0aafd9b",
  Url="https://huggingface.co/onnx-community/metric3d-vit-small/resolve/ee63b95d92d2f629b3e019e88f57eea7c1e97d4b/onnx/model_fp16.onnx"};
 // %LOCALAPPDATA%\MOV3D
 public static string Folder=Recents.Folder;
 public bool Present{get{return File.Exists(Path.Combine(Child.Root,Name))||File.Exists(Path.Combine(Folder,Name));}}
 public static long Megabytes(long bytes){return (bytes+500000)/1000000;}
 public class Bad:Exception{public Bad(string message):base(message){}}
 // Into a temporary file, renamed only after size and hash agree. Abort the request to cancel.
 public void Get(HttpWebRequest request,string part,Action<long> progress){
  request.Timeout=request.ReadWriteTimeout=30000;request.UserAgent="MOV3D";
  long total=0;
  using(var response=request.GetResponse())using(var input=response.GetResponseStream())using(var output=File.Open(part,FileMode.CreateNew))using(var sha=SHA256.Create()){
   var buffer=new byte[1<<17];int n;
   while((n=input.Read(buffer,0,buffer.Length))>0){
    total+=n;
    if(total>Size)throw new Bad(T.DownloadWrong);
    output.Write(buffer,0,n);sha.TransformBlock(buffer,0,n,null,0);progress(total);
   }
   sha.TransformFinalBlock(buffer,0,0);
   if(total<Size)throw new IOException(T.DownloadFailed);
   if(BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant()!=Hash)throw new Bad(T.DownloadWrong);
  }
  var final=Path.Combine(Folder,Name);
  if(!File.Exists(final))File.Move(part,final);
 }
}

// One kind of map: what the window keeps of it, and where the two kinds differ.
class Map {
 public readonly string Key;// layer key, color key and field of the project
 public readonly bool Normals;
 public Map(bool normals){Normals=normals;Key=normals?"normals":"depth";}
 public DepthMaps Made;
 public bool Send=true;
 public string Note,Warning;
 // The frames of its video, read like those of the video: decoded once, kept small, never on the window thread.
 public FrameCache Cache;
 public DepthMaps Cached;
 public BitmapSource Picture;
 public int Shown=-1;
 public void Drop(){
  if(Cache!=null)Cache.Dispose();
  Cache=null;Cached=null;Picture=null;Shown=-1;
 }
 public string Title{get{return Normals?T.Normals:T.Depth;}}
 public Brush Color{get{return Normals?Theme.NormalsTrack:Theme.DepthTrack;}}
 public string Script{get{return Normals?"normals.cjs":"depth.cjs";}}
 public string Suffix{get{return Normals?(T.En?"-normals":"-normais"):(T.En?"-depth":"-profundidade");}}
 // The networks a run needs.
 public Model[] Needed{get{return Normals?new[]{Model.Depth,Model.Normals}:new[]{Model.Depth};}}
 public Model[] Missing{get{return Needed.Where(m=>!m.Present).ToArray();}}
}

public partial class Studio {
 readonly Map depthMap=new Map(false),normalMap=new Map(true);
 Map[] Maps{get{return new[]{depthMap,normalMap};}}
 DepthMaps depth{get{return depthMap.Made;}set{depthMap.Made=value;}}
 DepthMaps normals{get{return normalMap.Made;}set{normalMap.Made=value;}}
 string depthQuality="rapida";
 // The map shown in the preview instead of the video; null: the video.
 Map viewed;
 bool mapWaiting;
 bool ShowingMap{get{return viewed!=null&&viewed.Made!=null&&!hidden.Contains(viewed.Key);}}
 void DropMaps(){foreach(var m in Maps)m.Drop();mapWaiting=false;}

 void LoadMaps(){
  viewed=null;
  foreach(var m in Maps){
   m.Made=null;m.Note=m.Warning=null;m.Shown=-1;
   var file=project==null?null:project.MapPath(m.Key);
   // A missing video stays named in the project: it may only be on a disk that is not there now.
   // Said at the top of the panel, where it is seen.
   if(file!=null&&(m.Made=DepthMaps.Load(file,video,m.Normals))==null){
    var said=m.Normals?T.NormalsMissing:T.DepthMissing;
    problemTitle=m.Title;problem=problem==null?said:problem+"\n"+said;
   }
  }
 }
 // The map of a frame for the preview; null while it is not read yet, and outside the stretch of the map.
 BitmapSource MapFrame(Map m,int i){
  var made=m.Made;
  if(made==null||!made.Has(i))return null;
  if(m.Cached!=made){
   m.Drop();
   try{m.Cache=new FrameCache(made.File,video.Width,video.Height);m.Cached=made;}
   catch{return null;}
  }
  if(m.Shown==i)return m.Picture;
  var picture=m.Cache.Get(i-made.First);
  if(picture==null){mapWaiting=!m.Cache.Done;return null;}
  m.Picture=picture;m.Shown=i;return picture;
 }

 // ---- download ----
 // What the map still needs, one after the other, counted as one download.
 void DownloadModels(Map m){
  if(Busy||video==null||detector!=null)return;
  Play(false);m.Note=null;
  var missing=m.Missing;
  if(missing.Length==0){DrawPanel();return;}
  long total=missing.Sum(x=>x.Size);
  string tag="."+Guid.NewGuid().ToString("N")+".part";
  try{
   Directory.CreateDirectory(Model.Folder);
   // What an interrupted run left behind.
   foreach(var x in missing)foreach(var f in Directory.GetFiles(Model.Folder,x.Name+".*.part"))try{File.Delete(f);}catch{}
  }catch(Exception e){m.Note=e.Message;DrawPanel();return;}
  int ticket=generation;bool canceled=false;Task task=null;HttpWebRequest request=null;
  Action remove=()=>{foreach(var x in missing)Delete(Path.Combine(Model.Folder,x.Name+tag));};
  StartJob(m.Key,T.DownloadTitle,T.DepthModelNote,T.CancelDownload,T.ConfirmCloseDownload,()=>{canceled=true;var now=request;if(now!=null)now.Abort();},()=>{
   try{if(task!=null)task.Wait(5000);}catch{}
   remove();
  });
  var last=Stopwatch.StartNew();
  task=Task.Run(()=>{
   string error=null;long before=0;
   try{
    foreach(var x in missing){
     request=(HttpWebRequest)WebRequest.Create(x.Url);
     if(canceled)break;
     x.Get(request,Path.Combine(Model.Folder,x.Name+tag),done=>{
      if(last.ElapsedMilliseconds<200)return;
      last.Restart();long all=before+done;
      Ui(ticket,()=>{if(state!=State.Job||canceled)return;jobPercent=all*100.0/total;jobOf=string.Format(T.Megabytes,Model.Megabytes(all),Model.Megabytes(total));ShowJob();});
     });
     before+=x.Size;
    }
   }catch(Model.Bad e){error=e.Message;}
   catch(Exception e){int code=System.Runtime.InteropServices.Marshal.GetHRForException(e)&0xFFFF;error=code==39||code==112?T.DownloadDisk:T.DownloadFailed;}
   remove();
   Ui(ticket,()=>{
    EndJob();
    m.Note=canceled||m.Missing.Length==0?null:error;
    Go(jobFrom);
   });
  });
 }

 // ---- the run ----
 void MakeMap(Map m){
  if(Busy||video==null||detector!=null)return;
  Play(false);picking=false;screen.Cursor=null;m.Note=null;
  if(!EnsureProject()||Busy)return;
  // Beside the project and under its name.
  var name=Path.GetFileNameWithoutExtension(project.File)+m.Suffix;
  string target=Files.Free(Path.Combine(project.Folder,name+".mov"));
  if(!Files.Writable(target+"."+Guid.NewGuid().ToString("N")+".tmp")){
   MessageBox.Show(this,m.Normals?T.SaveNormalsElsewhere:T.SaveDepthElsewhere,T.App);
   var dialog=new SaveFileDialog{FileName=name+".mov",Filter="QuickTime|*.mov",DefaultExt=".mov",OverwritePrompt=false};
   if(dialog.ShowDialog(this)!=true||!Files.Writable(dialog.FileName+"."+Guid.NewGuid().ToString("N")+".tmp")){m.Note=m.Normals?T.NormalsSaveCanceled:T.SaveCanceled;DrawPanel();return;}
   target=Files.Free(dialog.FileName.EndsWith(".mov",StringComparison.OrdinalIgnoreCase)?dialog.FileName:dialog.FileName+".mov");
  }
  var args=m.Script+" "+Child.Quote(videoPath)+" "+Child.Quote(target);
  if(!m.Normals)args+=" "+depthQuality;
  // The lens of the tracked camera, over the long side of the picture. Without it the engine takes a usual one.
  else if(track!=null){
   double focal=track.F/Math.Max(track.Width,track.Height);
   if(focal>=.2&&focal<=20)args+=" "+focal.ToString("R",CultureInfo.InvariantCulture);
  }
  Child child;
  try{child=Child.Start("node.exe",args,new[]{"LOCALAPPDATA",Path.GetDirectoryName(Model.Folder),"MOV3D_FOCAL",""}.Concat(RangeEnv()).ToArray());}
  catch(Exception e){m.Note=e.Message;DrawPanel();return;}
  int ticket=generation,id=child.Process.Id;string warning=null;relative=true;problem=null;
  StartJob(m.Key,m.Title,T.DepthLoading,T.CancelDepth,m.Normals?T.ConfirmCloseNormals:T.ConfirmCloseDepth,child.Kill,()=>{
   try{child.Process.WaitForExit(5000);}catch{}
   RemovePartial(target,id);
  });
  Task.Run(()=>{
   int code=-1;string error="";
   try{
    code=child.Listen(line=>{
     if(!line.StartsWith("{"))return;
     Dictionary<string,object> d;
     try{d=(Dictionary<string,object>)Json.Read(line);}catch{return;}
     var said=Json.Get(d,"warning") as string;
     if(said!=null)warning=said;
     Ui(ticket,()=>{if(state==State.Job&&!child.Killed)OnMapStep(m,d);});
    },out error);
   }catch{}
   // A canceled or failed run leaves its working folder behind.
   if(code!=0||child.Killed){try{child.Process.WaitForExit(5000);}catch{}RemovePartial(target,id);}
   Ui(ticket,()=>{
    bool canceled=child.Killed;
    child.Dispose();EndJob();
    var made=canceled?null:DepthMaps.Load(target,video,m.Normals);
    if(made!=null){
     CommitPending();var before=Snap();
     m.Made=made;m.Shown=-1;m.Warning=warning;viewed=m;hidden.Remove(m.Key);saved=exportError=null;
     project.SetMap(m.Key,target);
     Push(m.Normals?T.StepNormals:T.StepDepth,before);
    }else if(!canceled)m.Note=code==8?(m.Normals?T.NormalsNoModel:T.DepthNoModel):error.Length>0?error:m.Normals?T.NormalsFailed:T.DepthFailed;
    Go(jobFrom);
    if(made!=null)Save();
   });
  });
 }
 // Depth has two phases (depth, write), normals three (depth, fit, normals).
 void OnMapStep(Map m,Dictionary<string,object> d){
  var warning=Json.Get(d,"warning") as string;
  if(warning!=null){jobWarning=warning;ShowJob();return;}
  int at,total;string step_;
  try{at=(int)Json.Number(d["frame"]);total=(int)Json.Number(d["total"]);step_=(string)d["step"];}catch{return;}
  // The fit reads a few frames of each shot: they are not places in the video.
  bool sample=step_=="fit";
  jobPercent=total<1?-1:at*100.0/total;
  jobNote=!m.Normals?(step_=="write"?T.DepthWriting:T.DepthModelRun):step_=="depth"?T.NormalsDepth:sample?T.NormalsFit:T.NormalsRun;
  jobOf=string.Format(sample?T.SampleOf:T.FrameOf,Math.Min(total,at),total);
  ShowJob();
  if(!sample)SetFrame(Math.Max(0,Math.Min(video.Count-1,At(at-1))));
 }
 // Only the working folder of that very process. The driver may hold a file for a moment.
 static void RemovePartial(string target,int id){
  var left=target+".parcial-"+id;
  for(int i=0;i<20&&Directory.Exists(left);i++)try{Directory.Delete(left,true);}catch{System.Threading.Thread.Sleep(250);}
 }
}
