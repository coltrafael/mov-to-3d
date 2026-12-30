using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
[assembly: AssemblyVersion("0.5.0.7")]
// Without this WPF would behave as in .NET 4.0.
[assembly: TargetFramework(".NETFramework,Version=v4.8")]
public partial class Studio:Window {
 enum State{Start,Ready,Analyzing,Tracking,Job,Result}
 State state;
 Video video;
 Track track;
 FrameCache cache;
 Child probe,analysis,export;
 bool constant,warned;
 string previewProblem,videoPath,problem,problemTitle,startWarning,saved,exportError,partial;
 int generation,frame,shown=-2,nulls,step,liveFrame=-1,liveCount;
 bool closing,keyboard,playing;
 double playFrom;
 readonly Stopwatch clock=new Stopwatch();
 readonly DispatcherTimer loading=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
 double[] livePoints;
 int liveWidth,liveHeight;

 readonly Grid root=new Grid();
 readonly Grid work=new Grid(),pages=new Grid(),start=new Grid();
 readonly Screen screen=new Screen();
 readonly Timeline timeline=new Timeline();
 readonly Button maximize;
 readonly CheckBox dots=Theme.Check(T.Points),wireframe=Theme.Check(T.WireframeItem);

 public Studio(){
  Title=T.App;Width=1280;Height=800;MinWidth=960;MinHeight=640;WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Background=Theme.Line;Foreground=Theme.Text;FontFamily=Theme.Font;FontSize=12;UseLayoutRounding=true;AllowDrop=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  Resources.MergedDictionaries.Add(Theme.Resources());
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=30,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0,0,0,1),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});

  maximize=Theme.WindowButton(T.Maximize,Theme.Maximize);
  wireframe.Click+=(s,e)=>{Prefs.Wireframe=wireframe.IsChecked==true;saved=exportError=null;DrawPanel();};
  foreach(var c in new[]{dots,trails,mesh,skeletons,names})c.Click+=(s,e)=>{Layers();Refresh(true);};
  ToolTipService.SetShowOnDisabled(trails,true);
  screen.Zoom.Reset();scene.Changed=()=>Chrome();
  screen.Overlay=(g,area)=>{DrawSurfaces(g,area);DrawPeople(g,area);DrawObjects(g,area);};screen.Click=ScreenClick;
  screen.Grab=GrabCorner;screen.Drag=DragCorner;screen.LetGo=DropCorner;screen.Aim=Aim;
  timeline.Seek=i=>{if(!Working){Play(false);SetFrame(i);}};
  timeline.Stretch=SetRange;timeline.Pick=Select;timeline.Eye=Eye;timeline.Expand=()=>{peopleOpen=!peopleOpen;Layers();};timeline.Paint=Palette;
  AutomationProperties.SetName(screen,T.Preview);AutomationProperties.SetName(timeline.Ruler,T.Timeline);AutomationProperties.SetHelpText(timeline.Ruler,T.TimelineHelp);

  foreach(var h in new[]{30.0,1,0,1,22}){root.RowDefinitions.Add(new RowDefinition{Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});}
  root.Children.Add(TitleBar());
  Place(pages,start,0,0);Place(pages,Work(),0,0);Place(root,pages,2,0);Place(root,StatusBar(),4,0);
  // The 1 px rows between the parts show this, also in pictures taken of the window content.
  root.Background=Theme.Line;
  Content=root;

  PreviewKeyDown+=Keys;
  PreviewKeyUp+=KeysUp;
  Deactivated+=(s,e)=>{spaceHeld=screen.Space=false;screen.ShowCursor();};
  PreviewMouseDown+=(s,e)=>keyboard=false;
  PreviewDragOver+=(s,e)=>{e.Effects=!Busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  PreviewDrop+=(s,e)=>{e.Handled=true;var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(!Busy&&files!=null&&files.Length>0)Open(files[0]);};
  StateChanged+=(s,e)=>Maximized();
  SourceInitialized+=(s,e)=>HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Hook);
  Closing+=OnClosing;
  Closed+=(s,e)=>{loading.Stop();saving.Stop();if(probe!=null)probe.Kill();DropMaps();if(detector!=null)detector.Kill();if(export!=null)export.Kill();if(jobStop!=null)jobStop();if(cache!=null)cache.Dispose();if(project!=null)project.Dispose();};
  saving.Tick+=SaveLater;
  loading.Tick+=(s,e)=>{if(cache!=null)Refresh(false);};
  loading.Start();
  FrameCache.Sweep();Project.Sweep();
  Go(State.Start);
 }
 bool Busy{get{return analysis!=null||tracker!=null||export!=null||jobStop!=null;}}
 bool Working{get{return state==State.Analyzing||state==State.Tracking||state==State.Job;}}
 static void Place(Grid grid,UIElement child,int row,int column){Grid.SetRow(child,row);Grid.SetColumn(child,column);grid.Children.Add(child);}

 // ---- language ----
 // Not while something is being made: the restart would throw it away.
 bool CanRestart{get{return !Busy&&detector==null;}}
 // The app starts again in the other language, with the present video opened as from the recent list.
 void ChangeLanguage(string to){
  if(to==(T.En?"en":"pt")||!CanRestart)return;
  if(Unsaved&&!Ask(T.RestartAsk))return;
  if(!Leave())return;
  Prefs.Language=to;
  var reopen=state==State.Start?null:project!=null&&project.Written&&File.Exists(project.File)?project.File:videoPath;
  // The new window waits for this one to be gone before it takes its place.
  var args="/after "+Process.GetCurrentProcess().Id+(reopen!=null?" "+Child.Quote(reopen):"");
  try{Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,args){UseShellExecute=false,WorkingDirectory=Child.Root});}
  catch{MessageBox.Show(this,T.RestartFailed,T.App);return;}
  Close();
 }
 static void Notepad(string file){try{Process.Start("notepad.exe",Child.Quote(System.IO.Path.Combine(Child.Root,file)));}catch(Exception e){MessageBox.Show(e.Message,T.App);}}
 static void Web(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{MessageBox.Show(T.OpenInBrowser+url,T.App);}}

 // ---- states ----
 void Go(State to){
  state=to;
  start.Visibility=to==State.Start?Visibility.Visible:Visibility.Collapsed;
  work.Visibility=to==State.Start?Visibility.Collapsed:Visibility.Visible;
  timeline.Active=video!=null&&!Working;
  if(video!=null)ShowRange();
  if(to==State.Start){DrawStart();Chrome();}else DrawPanel();
  Refresh(true);
 }
 static string Rate(double fps){return fps.ToString("0.###",T.Culture);}
 static string Length(double s){
  return s>=60?string.Format(T.Culture,T.Minutes,(int)s/60,(int)s%60):string.Format(T.Culture,T.Seconds,Math.Round(s,s<10?1:0));
 }
 // Everything around the picture that depends on what is there: the panel, the layers, the bars.
 void DrawPanel(){
  if(state==State.Start)return;
  if(selected.StartsWith("obj:")&&ItemAt(selected)==null)selected="cam";
  if(selected.StartsWith("surf:")&&SurfaceAt(selected)==null)selected="surfaces";
  Chrome();Layers();Side();savedNow=false;
 }

 // ---- video ----
 void Choose(){
  if(Busy)return;
  var dialog=new OpenFileDialog{Filter=T.OpenFilter};
  if(dialog.ShowDialog(this)==true)Open(dialog.FileName);
 }
 // p: the project the video belongs to, or null for a new one.
 void Read(string path,Project p){
  int ticket=generation;
  project=p;videoPath=path;startWarning=null;
  Go(State.Ready);
  Child child;
  try{child=probe=Child.Start("node.exe","probe.cjs "+Child.Quote(path));}
  catch(Exception e){problemTitle=T.ErrorTitle;problem=e.Message;DrawPanel();return;}
  Task.Run(()=>{
   string error="",line;
   var found=new Video{Path=path};
   try{
    child.Process.ErrorDataReceived+=(s,e)=>{if(e.Data!=null&&e.Data.Length>0)error=e.Data;};child.Process.BeginErrorReadLine();
    line=child.Process.StandardOutput.ReadLine();
    var size=(Dictionary<string,object>)Json.Read(line);
    found.Width=(int)Json.Number(size["w"]);found.Height=(int)Json.Number(size["h"]);
    Ui(ticket,()=>{
     // Without a preview the video can still be tracked.
     screen.Format(found.Width,found.Height);
     try{cache=new FrameCache(path,found.Width,found.Height);}
     catch(Exception e){int code=Marshal.GetHRForException(e)&0xFFFF;previewProblem=code==39||code==112?T.DiskFull:T.PreviewFailed;}
     Refresh(true);
    });
    line=child.Process.StandardOutput.ReadLine();
    var times=(Dictionary<string,object>)Json.Read(line);
    found.Fps=Json.Number(times["fps"]);found.Times=Json.Numbers(times["times"]);
    Ui(ticket,()=>{
     if(project!=null&&!project.Fits(found)){WrongVideo(path);return;}
     video=found;constant=found.Constant;
     LoadRange();
     if(project!=null)Restore();else Go(State.Ready);
    });
   }catch{
    try{child.Process.WaitForExit(3000);}catch{}
    Ui(ticket,()=>{problemTitle=T.ErrorTitle;problem=error.Length>0?error:T.ReadFailed;DrawPanel();Refresh(true);});
   }finally{Ui(ticket,()=>{if(probe==child)probe=null;});child.Dispose();}
  });
 }
 void Unload(){
  saving.Stop();dirty=savedNow=false;saveError=null;
  ClearObjects();ClearSurfaces();generation++;Play(false);
  if(probe!=null){probe.Kill();probe=null;}
  if(cache!=null){cache.Dispose();cache=null;}
  if(project!=null){project.Dispose();project=null;}
  ShowManual(false);colors.Clear();discarding=false;rangeA=rangeB=0;ForgetHistory();DropMaps();
  selected="cam";exportTab=peopleOpen=false;viewed=null;hidden.Clear();sendObjects=sendPeople=true;foreach(var m in Maps){m.Made=null;m.Note=m.Warning=null;m.Send=true;}pointsText=null;
  foreach(var c in new[]{dots,trails,mesh,skeletons,names})c.IsChecked=true;
  tool=0;screen.Tool=0;screen.Space=spaceHeld=sceneTab=false;screen.Zoom.Reset();screen.ShowCursor();after=null;afterOf=null;cameraHere=null;
  video=null;track=null;people=null;peopleNote=peopleWarning=null;problem=previewProblem=saved=exportError=null;warned=false;frame=0;shown=-2;liveFrame=-1;livePoints=null;
  screen.Show(null,null,0,0,null);timeline.Set(null,new List<Layer>(),null,0,0);
 }
 // Runs on the window thread, unless another video was opened meanwhile.
 void Ui(int ticket,Action act){Dispatcher.BeginInvoke(new Action(()=>{if(ticket==generation&&!closing)act();}));}
 // "completo" and "trecho" mean that everything asked for was measured.
 string Status(Track t){return t.Count<Length_(t.Range)?"parte":t.Range==null?"completo":"trecho";}

 // ---- analysis ----
 void Analyze(){
  if(Busy||video==null)return;
  Play(false);SaveNames();
  if(!EnsureProject()||Busy)return;
  if(detector!=null){detector.Kill();detector=null;}
  picking=false;screen.Cursor=null;found=null;objectNote=null;
  string target=project.At(project.Next("camera")),part=target+".part";
  Child child;
  relative=false;
  try{child=Child.Start("node.exe","video.cjs "+Child.Quote(videoPath),new[]{"MOV3D_OUTPUT",part,"MOV3D_PROGRESS","1"}.Concat(RangeEnv()).ToArray());}
  catch(Exception e){problemTitle=T.ErrorTitle;problem=e.Message;Go(Measured?State.Result:State.Ready);return;}
  analysis=child;partial=part;
  int ticket=generation;
  step=0;liveFrame=-1;liveCount=0;livePoints=null;problem=saved=exportError=null;selected="cam";exportTab=false;
  Go(State.Analyzing);SetFrame(0);
  Task.Run(()=>{
   int code=-1;
   try{
    string error;
    code=child.Listen(line=>{
     if(!line.StartsWith("PROGRESS "))return;
     var d=(Dictionary<string,object>)Json.Read(line.Substring(9));
     Ui(ticket,()=>{if(analysis==child&&!child.Killed)Progress(d);});
    },out error);
   }catch{}
   Ui(ticket,()=>Finish(child,code,part,target));
  });
 }
 void Progress(Dictionary<string,object> d){
  var stage=(string)d["stage"];
  int to=stage=="follow"?1:stage=="lens"?2:stage=="build"?3:0;
  if(Json.Get(d,"width")!=null){liveWidth=(int)Json.Number(d["width"]);liveHeight=(int)Json.Number(d["height"]);}
  if(to==1){liveFrame=At((int)Json.Number(d["frame"]));liveCount=(int)Json.Number(d["n"]);livePoints=Json.Numbers(d["points"]);}
  step=to;
  ShowProgress();Layers();Status_();
  if(to==1)SetFrame(Math.Min(liveFrame,video.Count-1));
  else Refresh(true);
 }
 void Finish(Child child,int code,string part,string target){
  bool canceled=child.Killed;
  analysis=null;partial=null;child.Dispose();
  string message=null;Track loaded=null;
  if(!canceled){
   if(code!=0||!File.Exists(part))message=code==4?T.ExitTexture:code==5?T.ExitStill:code==6?T.ExitLost:code==124?T.ExitTimeout:T.ExitOther;
   else try{
    File.Move(part,target);
    loaded=Track.Load(target,video);
   }catch(Exception e){message=e.Message;}
  }
  Delete(part);
  SetFrame(rangeA);
  if(loaded!=null){
   CommitPending();var before=Snap();
   track=loaded;project.Camera=System.IO.Path.GetFileName(target);saved=exportError=problem=null;
   LoadObjects();LoadPeople();
   Push(T.StepCamera,before);
   Go(State.Result);Save();
  }else{
   // Whatever was there before stays, on screen and in the project.
   problemTitle=T.FailedTitle;problem=message;selected="cam";
   // A camera that stands still or gets lost gives no depth, but objects can still be followed against the frame.
   if(track==null&&!canceled&&(code==4||code==5||code==6))problem+=" "+T.ObjectsAnyway;
   Go(Measured?State.Result:State.Ready);
  }
  SetFrame(rangeA);
 }
 static void Delete(string file){try{if(File.Exists(file))File.Delete(file);}catch{}}

 // ---- export ----
 // The file the save dialog proposes: next to the project, unless its folder takes no files.
 string Suggested(string kind){
  var source=project!=null?project.File:videoPath;
  return Files.Free(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(source),System.IO.Path.GetFileNameWithoutExtension(source)+kind));
 }
 // What goes along, as chosen on the Export tab.
 List<Item> SentObjects{get{return sendObjects?Followed:new List<Item>();}}
 List<Part> SentParts{get{return sendPeople?ChosenParts:new List<Part>();}}
 DepthMaps SentDepth{get{return depthMap.Send?depth:null;}}
 DepthMaps SentNormals{get{return normalMap.Send?normals:null;}}
 List<Surface> SentSurfaces{get{return sendSurfaces?Tracked_:new List<Surface>();}}
 // Only After takes the maps.
 bool CanSend{get{return video!=null&&(track!=null||SentObjects.Count>0||SentParts.Count>0||destination==0&&(SentDepth!=null||SentNormals!=null||SentSurfaces.Count>0));}}
 void ChooseScript(string kind=".jsx"){
  if(Busy||!CanSend)return;
  Flush();
  var source=project!=null?project.File:videoPath;
  // Next to the project, unless its folder takes no files: then next to the video.
  var folder=System.IO.Path.GetDirectoryName(source);
  if(!Files.Writable(System.IO.Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp")))folder=System.IO.Path.GetDirectoryName(videoPath);
  var suggested=Files.Free(System.IO.Path.Combine(folder,System.IO.Path.GetFileNameWithoutExtension(source)+kind));
  var dialog=new SaveFileDialog{Filter=kind==".py"?T.BlenderFilter:kind==".setting"?T.FusionFilter:T.ScriptFilter,InitialDirectory=System.IO.Path.GetDirectoryName(suggested),FileName=System.IO.Path.GetFileName(suggested),OverwritePrompt=false,DefaultExt=kind};
  if(dialog.ShowDialog(this)==true)Export(dialog.FileName);
 }
 public void Export(string file){
  var parts=SentParts;var map=SentDepth;var normal=SentNormals;var sent=SentObjects;var flat=SentSurfaces;
  if(Busy||(track==null&&(objects==null||sent.Count==0)&&parts.Count==0&&map==null&&normal==null&&flat.Count==0))return;
  Flush();if(detector!=null){detector.Kill();detector=null;}
  saved=null;exportError=null;
  if(File.Exists(file)){exportError=T.ScriptExists;DrawPanel();return;}
  Child child;string only=null,marked=null;
  try{
   var ext=System.IO.Path.GetExtension(file).ToLowerInvariant();
   var args=(ext==".py"?"blender.cjs ":ext==".setting"?"fusion.cjs ":"after.cjs ")+(track!=null?Child.Quote(track.File):"-")+" "+Child.Quote(videoPath)+" "+Child.Quote(file);
   // The script gets a copy with only the objects still in the list, under their present names,
   // and the points of the switched on parts of people, which the exporters take as more objects.
   var list=sent.Count>0&&objects!=null?ObjectFile.Named(objects.File,sent,true):null;
   if(parts.Count>0){
    var d=list!=null?(Dictionary<string,object>)Json.Read(list):new Dictionary<string,object>{{"version",1},{"width",people.Width},{"height",people.Height},{"f",people.F},{"camera",people.Camera},{"objects",new object[0]}};
    d["objects"]=((object[])d["objects"]).Concat(people.Anchors()).ToArray();
    list=Json.Write(d);
   }
   if(list!=null){
    Directory.CreateDirectory(FrameCache.Folder);
    only=System.IO.Path.Combine(FrameCache.Folder,"objetos-"+Guid.NewGuid().ToString("N")+".json");
    File.WriteAllText(only,list,new System.Text.UTF8Encoding(false));
   }
   bool after_=ext==".jsx";
   if(after_&&flat.Count>0){
    Directory.CreateDirectory(FrameCache.Folder);
    marked=System.IO.Path.Combine(FrameCache.Folder,"superficies-"+Guid.NewGuid().ToString("N")+".json");
    File.WriteAllText(marked,SurfaceExport(flat),new System.Text.UTF8Encoding(false));
   }
   // Objects, then what only After takes: depth, surfaces, normals. They go by place: "-" holds an empty one.
   var tail=new[]{only,after_&&map!=null?map.File:null,marked,after_&&normal!=null?normal.File:null};
   for(int i=0,last=Array.FindLastIndex(tail,a=>a!=null);i<=last;i++)args+=" "+(tail[i]==null?"-":Child.Quote(tail[i]));
   child=export=Child.Start("node.exe",args,ext==".jsx"&&sent.Count>0&&HasMesh&&Prefs.Wireframe?new[]{"MOV3D_WIREFRAME","1"}:new string[0]);
  }catch(Exception e){if(only!=null)Delete(only);if(marked!=null)Delete(marked);exportError=e.Message;DrawPanel();return;}
  int ticket=generation;
  exportTab=true;DrawPanel();
  Task.Run(()=>{
   string output="",error="";int code=-1;
   try{
    var errors=child.Process.StandardError.ReadToEndAsync();
    output=child.Process.StandardOutput.ReadToEnd();error=errors.Result.Trim();child.Process.WaitForExit();code=child.Process.ExitCode;
   }catch{}
   if(only!=null)Delete(only);
   if(marked!=null)Delete(marked);
   Ui(ticket,()=>{
    export=null;child.Dispose();
    var said=output.Trim().Split(' ');
    if(code==0&&said.Length>=3&&int.TryParse(said[2].Trim(),out nulls)){saved=System.IO.Path.GetFullPath(file);if(error.Length>0)exportError=error;}
    else exportError=error.Length>0?error:T.ExportFailed;
    if(state==State.Result||state==State.Ready)DrawPanel();
   });
  });
 }

 // Something to show and export besides the maps.
 bool Measured{get{return track!=null||objects!=null||people!=null||surfaces.Any(s=>s.Result!=null);}}

 bool HasMesh{get{return objects!=null&&Followed.Any(i=>i.Result.Shape!="other"&&i.Result.Frames.Any(f=>f!=null&&f.R!=null));}}

 // ---- preview ----
 void Step(int by){if(video!=null&&!Working){Play(false);SetFrame(frame+by);}}
 void SetFrame(int i){
  frame=video==null?0:Math.Max(0,Math.Min(video.Count-1,i));
  Refresh(true);
 }
 // force: the frame, the points or the state changed. Otherwise only new cached frames matter.
 void Refresh(bool force){
  timeline.Show(frame,rangeA,rangeB);
  ShowTime();
  if(pointsText!=null&&state==State.Result&&track!=null)pointsText.Text=track.PointsAt(frame).ToString();
  if(cameraHere!=null&&state==State.Result)ShowCameraHere();
  // The scene does not need the pictures of the video.
  if(ShowingScene){if(force)ShowScene();return;}
  if(cache==null){screen.Show(null,null,0,0,previewProblem??(videoPath!=null&&problem==null?T.LoadingPreview:null));return;}
  int available=Math.Min(frame,cache.Count-1);
  bool full=cache.Full;
  // A map frame still being read is asked for again.
  if(!force&&!mapWaiting&&available==shown&&full==warned&&!(available<0&&cache.Failed))return;
  shown=available;warned=full;
  IList<double> points=null;double w=0,h=0;
  screen.Trails=null;
  screen.Anywhere=placing;
  if(state==State.Result&&dots.IsChecked==true&&shown==frame&&track!=null&&!ShowingMap){
   var ids=new List<int>();
   points=track.Project(frame,ids);w=track.Width;h=track.Height;
   if(trails.IsChecked==true&&track.Trails!=null)screen.Trails=ids.Select(j=>track.Trail(j,frame)).Where(p=>p!=null).ToList();
  }
  if(state==State.Analyzing&&shown==liveFrame&&step==1){points=livePoints;w=liveWidth;h=liveHeight;}
  mapWaiting=false;
  screen.Tint(Tint("cam",Theme.Points));
  var picture=ShowingMap&&shown==frame?MapFrame(viewed,frame):null;
  screen.Show(picture??(shown==frame?Sharp():null)??cache.Get(shown),points,w,h,full?T.DiskFull:shown<0?(cache.Failed?T.PreviewFailed:T.LoadingPreview):mapWaiting?T.LoadingPreview:null);
 }
 bool[] Filled(){
  if(video==null)return null;
  // Without a tracked camera its lane stays empty.
  if(state==State.Result||state==State.Tracking||state==State.Job)return track==null?null:Array.ConvertAll(track.Frames,p=>p!=null);
  if(state==State.Analyzing){var r=new bool[video.Count];for(int i=rangeA;i<=rangeB&&i<r.Length;i++)r[i]=step>1||i<=liveFrame;return r;}
  return null;
 }
 void Play(bool on){
  if(on&&(video==null||cache==null||Working))return;
  if(on==playing)return;
  playing=on;
  if(on){
   if(looping&&(frame<rangeA||frame>=rangeB))SetFrame(rangeA);
   else if(frame>=video.Count-1)SetFrame(0);
   playFrom=video.Times[frame];clock.Restart();CompositionTarget.Rendering+=Tick;
  }else CompositionTarget.Rendering-=Tick;
  play.Content=Theme.Icon(on?Theme.Pause:Theme.Play,15,Theme.Text,!on);
  AutomationProperties.SetName(play,on?T.Pause:T.Play);play.ToolTip=on?T.Pause:T.Play;
 }
 // Follows the real frame times and skips frames when drawing falls behind.
 void Tick(object sender,EventArgs e){
  double t=playFrom+clock.Elapsed.TotalSeconds;
  if(looping&&(t>=video.End(rangeB)||t<video.Times[rangeA])){Restart();return;}
  if(t>=video.Length){SetFrame(video.Count-1);Play(false);return;}
  int i=video.At(t);
  if(i>=cache.Count&&cache.Full){if(looping&&rangeA<cache.Count)Restart();else{Play(false);SetFrame(cache.Count-1);}return;}
  if(i>=cache.Count&&!cache.Done){playFrom=video.Times[frame];clock.Restart();return;}
  if(i!=frame)SetFrame(i);
 }
 void Restart(){SetFrame(rangeA);playFrom=video.Times[rangeA];clock.Restart();}
 void Keys(object sender,KeyEventArgs e){
  if(e.Key==Key.Tab)keyboard=true;
  if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){if(!e.IsRepeat)SaveKey();e.Handled=true;return;}
  if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control){if(!e.IsRepeat){ShowManual(false);Choose();}e.Handled=true;return;}
  if(e.Key==Key.F1){if(!e.IsRepeat)ShowManual(!ManualOpen);e.Handled=true;return;}
  // The manual keeps the keys to itself.
  if(ManualOpen){if(e.Key==Key.Escape){ShowManual(false);e.Handled=true;}return;}
  if(e.Key==Key.Escape&&placing){Place_(false);e.Handled=true;return;}
  if(e.Key==Key.Escape&&picking){Pick(false);e.Handled=true;return;}
  if(e.Key==Key.Escape&&tool!=0){UseTool(0);e.Handled=true;return;}
  // Menus, lists and fields keep their keys.
  var at=Keyboard.FocusedElement;
  // Undo and redo. Inside a text field they are the field's own.
  var held=Keyboard.Modifiers;
  if((held&ModifierKeys.Control)!=0&&(held&ModifierKeys.Alt)==0&&(e.Key==Key.Z||e.Key==Key.Y&&held==ModifierKeys.Control)&&!(at is TextBox)){
   Undo(e.Key==Key.Y||(held&ModifierKeys.Shift)!=0);e.Handled=true;return;
  }
  if(at is TextBox||at is MenuItem||at is ContextMenu||at is ComboBox||at is ComboBoxItem||keyboard&&at is RadioButton)return;
  if(video==null||Working||state==State.Start||(Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Alt))!=0)return;
  // Shift+/ fits the window, on the keyboards of here and of there.
  if((Keyboard.Modifiers&ModifierKeys.Shift)!=0&&(e.Key==Key.OemQuestion||e.Key==Key.AbntC1||e.Key==Key.Divide)){FitView();e.Handled=true;return;}
  if(e.Key==Key.V||(e.Key==Key.H||e.Key==Key.Z)&&!ShowingScene){UseTool(e.Key==Key.H?1:e.Key==Key.Z?2:0);e.Handled=true;return;}
  int big=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:1;
  if(e.Key==Key.Space){
   // A control reached with Tab keeps the space bar.
   if(keyboard&&Keyboard.FocusedElement is ButtonBase)return;
   // A key held down repeats: that would pause and play again.
   // On the video the key waits for its release: held with a drag it moves the view.
   if(!e.IsRepeat){if(ShowingScene)Play(!playing);else{spaceHeld=screen.Space=true;screen.Dragged=false;screen.ShowCursor();}}
  }else if(e.Key==Key.I)Mark(true);
  else if(e.Key==Key.O)Mark(false);
  else if(e.Key==Key.Left)Step(-big);
  else if(e.Key==Key.Right)Step(big);
  else if(e.Key==Key.Home)Step(-video.Count);
  else if(e.Key==Key.End)Step(video.Count);
  else return;
  e.Handled=true;
 }

 // ---- window ----
 [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index,uint dpi);
 // Moved to a monitor with another scale.
 protected override void OnDpiChanged(DpiScale before,DpiScale now){
  base.OnDpiChanged(before,now);
  Maximized();Layers();screen.InvalidateVisual();
 }
 void ToggleMaximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void Maximized(){
  bool full=WindowState==WindowState.Maximized;
  // A maximized window reaches past the screen by the width of its frame: keep the content inside.
  var scale=VisualTreeHelper.GetDpi(this);
  uint dpi=(uint)Math.Round(scale.PixelsPerInchX);
  double k=scale.DpiScaleX,x=(GetSystemMetricsForDpi(32,dpi)+GetSystemMetricsForDpi(92,dpi))/k,y=(GetSystemMetricsForDpi(33,dpi)+GetSystemMetricsForDpi(92,dpi))/k;
  root.Margin=full?new Thickness(x,y,x,y):new Thickness(0);
  maximize.Content=Theme.Icon(full?Theme.Restore:Theme.Maximize,14,Theme.Muted);
  maximize.ToolTip=full?T.Restore:T.Maximize;AutomationProperties.SetName(maximize,full?T.Restore:T.Maximize);
 }
 // Windows 11 shows its snap layouts over the maximize button only when it is reported as such.
 IntPtr Hook(IntPtr window,int message,IntPtr w,IntPtr l,ref bool handled){
  const int HitTest=0x84,Down=0xA1,Up=0xA2,Leave=0x2A2,MaxButton=9;
  if(message==HitTest&&maximize.IsVisible){
   long v=l.ToInt64();
   var p=maximize.PointFromScreen(new Point((short)v,(short)(v>>16)));
   if(p.X>=0&&p.Y>=0&&p.X<maximize.ActualWidth&&p.Y<maximize.ActualHeight){handled=true;maximize.Background=Theme.Line;return (IntPtr)MaxButton;}
   maximize.Background=Brushes.Transparent;
  }else if(message==Down&&w.ToInt64()==MaxButton)handled=true;
  else if(message==Up&&w.ToInt64()==MaxButton){handled=true;ToggleMaximize();}
  else if(message==Leave)maximize.Background=Brushes.Transparent;
  return IntPtr.Zero;
 }
 void OnClosing(object sender,System.ComponentModel.CancelEventArgs e){
  // A second start waits while this is being decided.
  asking=true;
  try{
   var question=jobStop!=null?jobQuestion:analysis!=null?T.ConfirmClose:tracker!=null?T.ConfirmCloseObjects:null;
   if(question!=null&&MessageBox.Show(this,question,T.App,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}
   // The work may have ended while the question was open.
   StopWork();
   if(!Leave()){e.Cancel=true;return;}
   closing=true;
  }finally{asking=false;}
 }

 [STAThread] public static void Main(string[] args){
  // Together with app.manifest: WPF redraws sharp on each monitor. There is no app.config to say so.
  AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
  // A change of language starts the app again: let the old one leave first.
  if(args.Length>1&&args[0]=="/after"){
   try{Process.GetProcessById(int.Parse(args[1])).WaitForExit(30000);}catch{}
   args=args.Skip(2).ToArray();
  }
  string file=null;
  if(args.Length>0)try{file=System.IO.Path.GetFullPath(args[0]);}catch{}
  var mutex=Instance.Claim(file!=null&&File.Exists(file)?file:null);
  if(mutex==null)return;
  try{
   var app=new Application();
   app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,T.App);e.Handled=true;};
   var window=new Studio();
   Instance.Listen(window.Request);
   if(file!=null)window.ContentRendered+=(s,e)=>window.Open(file);
   app.Run(window);
  }finally{mutex.ReleaseMutex();}
 }
}
