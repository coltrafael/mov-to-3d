using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path=System.IO.Path;
// Flat surfaces (a screen, a sign, a picture): the four corners are marked in the preview, surface.cjs follows them.
// Corners are pixels of the video, with decimals, in the order top left, top right, bottom right, bottom left.

// The corners as the person placed them on one frame. Never changed once made: another mark takes its place.
class SurfaceRef {
 public int Frame;public double[][] Corners;
 public string Key{get{return Frame+":"+string.Join(",",Corners.SelectMany(c=>c).Select(v=>v.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)));}}
}
// What a tracking gave: per frame the corners, or null; and what it was asked with.
class SurfaceTrack {
 public string Mode,Asked;
 public double[][][] Frames;
 public int[] Range;
 public int Count{get{return Frames.Count(f=>f!=null);}}
}
class Surface {
 public int Id;
 public string Name,Fallback,Mode="all";
 public List<SurfaceRef> Refs=new List<SurfaceRef>();
 public SurfaceTrack Result;
 public Surface Copy(){var s=(Surface)MemberwiseClone();s.Refs=new List<SurfaceRef>(Refs);return s;}
 public SurfaceRef At(int frame){return Refs.FirstOrDefault(r=>r.Frame==frame);}
 public static string Marks(IEnumerable<SurfaceRef> refs){return string.Join(";",refs.OrderBy(r=>r.Frame).Select(r=>r.Key));}
 // Marked or set up otherwise than what was tracked.
 public bool Stale{get{return Result!=null&&(Result.Mode!=Mode||Result.Asked!=Marks(Refs));}}
 public Dictionary<string,object> Stored(){
  return new Dictionary<string,object>{{"id",Id},{"name",Name},{"mode",Mode},{"refs",Refs.Select(r=>new Dictionary<string,object>{{"frame",r.Frame},{"corners",r.Corners}}).ToArray()}};
 }
 static double[][] Corners_(object value){
  var a=value as object[];
  if(a==null||a.Length!=4)return null;
  var c=Array.ConvertAll(a,Json.Numbers);
  return c.All(p=>p.Length==2&&!p.Any(v=>double.IsNaN(v)||double.IsInfinity(v)))?c:null;
 }
 static List<SurfaceRef> Refs_(object value,int count){
  var list=new List<SurfaceRef>();
  var a=value as object[];
  if(a!=null)foreach(Dictionary<string,object> r in a){
   int frame=(int)Json.Number(r["frame"]);var corners=Corners_(r["corners"]);
   if(corners!=null&&frame>=0&&frame<count&&Convex(corners))list.Add(new SurfaceRef{Frame=frame,Corners=corners});
  }
  return list;
 }
 // An entry of the project. Null when it cannot be used.
 public static Surface Read(object value,int count){
  try{
   var d=(Dictionary<string,object>)value;
   var s=new Surface{Id=(int)Json.Number(d["id"]),Name=(string)d["name"],Mode=Json.Get(d,"mode") as string=="edge"?"edge":"all",Refs=Refs_(d["refs"],count)};
   s.Fallback=s.Name;
   return s.Name!=null&&s.Refs.Count>0?s:null;
  }catch{return null;}
 }
 // The JSON of surface.cjs: the tracking of each surface, by id.
 public static Dictionary<int,SurfaceTrack> Load(string file,Video video){
  var d=(Dictionary<string,object>)Json.Read(File.ReadAllText(file,Encoding.UTF8));
  if((int)Json.Number(d["width"])!=video.Width||(int)Json.Number(d["height"])!=video.Height)throw new Exception(T.BadSurfaces);
  var range=Prefs.Range(d,video.Count);
  var all=new Dictionary<int,SurfaceTrack>();
  foreach(Dictionary<string,object> j in (object[])d["surfaces"]){
   var frames=(object[])j["frames"];
   if(frames.Length!=video.Count)throw new Exception(T.BadSurfaces);
   var t=new SurfaceTrack{Mode=Json.Get(j,"mode") as string,Range=range,Asked=Marks(Refs_(j["refs"],video.Count)),Frames=new double[frames.Length][][]};
   for(int i=0;i<frames.Length;i++){
    var p=frames[i] as Dictionary<string,object>;
    if(p==null)continue;
    if((t.Frames[i]=Corners_(p["c"]))==null)throw new Exception(T.BadSurfaces);
   }
   all[(int)Json.Number(j["id"])]=t;
  }
  return all;
 }
 // ---- shapes ----
 static double Cross(double[] a,double[] b,double[] c){return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]);}
 // Four corners going round one way, without a fold or a dent.
 public static bool Convex(double[][] q){
  var s=Enumerable.Range(0,4).Select(i=>Cross(q[i],q[(i+1)%4],q[(i+2)%4])).ToArray();
  return s.All(v=>v>1)||s.All(v=>v<-1);
 }
 // Clockwise on screen, starting at the corner nearest to the top left, whatever order they were clicked in.
 public static double[][] Ordered(double[][] q){
  var c=Cross(q[0],q[1],q[2])<0?new[]{q[0],q[3],q[2],q[1]}:q;
  int first=Enumerable.Range(0,4).OrderBy(i=>c[i][0]+c[i][1]).First();
  return Enumerable.Range(0,4).Select(i=>c[(first+i)%4]).ToArray();
 }
 // The point (u,v) of the unit square on the quadrilateral, in perspective.
 public static double[] Inside(double[][] q,double u,double v){
  double[] a=q[0],b=q[1],c=q[2],d=q[3];
  double sx=a[0]-b[0]+c[0]-d[0],sy=a[1]-b[1]+c[1]-d[1],x1=b[0]-c[0],x2=d[0]-c[0],y1=b[1]-c[1],y2=d[1]-c[1],det=x1*y2-x2*y1;
  double g=(sx*y2-x2*sy)/det,h=(x1*sy-sx*y1)/det,w=g*u+h*v+1;
  return new[]{((b[0]-a[0]+g*b[0])*u+(d[0]-a[0]+h*d[0])*v+a[0])/w,((b[1]-a[1]+g*b[1])*u+(d[1]-a[1]+h*d[1])*v+a[1])/w};
 }
}

public partial class Studio {
 readonly List<Surface> surfaces=new List<Surface>();
 int nextSurface=1;
 // Placing the four corners of a new surface, on frame placeFrame.
 bool placing;
 int placeFrame;
 readonly List<double[]> placed=new List<double[]>();
 // The corner under the mouse button: its surface (null for one being placed), the corners as they are dragged, and
 // what keeps the corner from jumping to the pointer.
 Surface held;
 double[][] dragging;
 int grabbed=-1;
 bool dragged;
 Vector offset;
 Point pressed;
 string surfaceNote;
 // The present frame at the size of the video, to mark corners on the right pixel.
 BitmapSource sharp;
 int sharpFrame=-1;
 Child sharpRun;

 bool SurfacePanel{get{return selected=="surfaces"||selected.StartsWith("surf:");}}
 Surface SurfaceAt(string key){return surfaces.FirstOrDefault(s=>"surf:"+s.Id==key);}
 Brush ColorOf(Surface s){return Tint("surf:"+s.Id,Theme.Surfaces[(s.Id-1)%Theme.Surfaces.Length]);}
 string HexOf(Surface s){var c=((SolidColorBrush)ColorOf(s)).Color;return string.Format("#{0:x2}{1:x2}{2:x2}",c.R,c.G,c.B);}
 List<Surface> Tracked_{get{return surfaces.Where(s=>s.Result!=null&&s.Result.Count>0).ToList();}}

 void ClearSurfaces(){
  surfaces.Clear();nextSurface=1;placing=false;placed.Clear();held=null;dragging=null;grabbed=-1;surfaceNote=null;sendSurfaces=true;DropSharp();
 }
 // What the project holds: the marks, and the tracking of those that have one.
 void LoadSurfaces(){
  surfaces.Clear();nextSurface=1;
  if(project==null)return;
  Dictionary<int,SurfaceTrack> tracked=null;
  if(project.Surface!=null)try{tracked=Surface.Load(project.At(project.Surface),video);}catch{surfaceNote=T.BadSurfaces;}
  foreach(var entry in project.Surfaces){
   var s=Surface.Read(entry,video.Count);
   if(s==null||surfaces.Any(o=>o.Id==s.Id))continue;
   SurfaceTrack t;
   if(tracked!=null&&tracked.TryGetValue(s.Id,out t))s.Result=t;
   surfaces.Add(s);
  }
  nextSurface=Math.Max(surfaces.Count==0?0:surfaces.Max(s=>s.Id),tracked==null||tracked.Count==0?0:tracked.Keys.Max())+1;
 }

 // ---- marking ----
 void OpenSurfaces(){if(picking)Pick(false);tool=screen.Tool=0;sceneTab=false;viewed=null;Select("surfaces");}
 void Place_(bool on){
  if(on&&picking)Pick(false);
  placing=on;placed.Clear();surfaceNote=null;
  if(on){Play(false);viewed=null;sceneTab=false;tool=0;selected="surfaces";exportTab=false;placeFrame=frame;}
  DrawPanel();Refresh(true);
 }
 void AddPlaced(double[] corner){
  if(placeFrame!=frame){placed.Clear();placeFrame=frame;}
  placed.Add(corner);surfaceNote=null;
  if(placed.Count==4)Complete();
  DrawPanel();Refresh(true);
 }
 // Four corners: a surface, or a warning and one corner less.
 void Complete(){
  var quad=placed.ToArray();
  if(!Surface.Convex(quad)){surfaceNote=T.NotQuad;placed.RemoveAt(3);return;}
  int n=1;while(surfaces.Any(s=>s.Name==T.SurfaceTool+" "+n))n++;
  var name=T.SurfaceTool+" "+n;
  Record(string.Format(T.StepMark,name),()=>{
   colors.Remove("surf:"+nextSurface);
   surfaces.Add(new Surface{Id=nextSurface++,Name=name,Fallback=name,Refs=new List<SurfaceRef>{new SurfaceRef{Frame=placeFrame,Corners=Surface.Ordered(quad)}}});
  });
  placing=false;placed.Clear();
  selected="surf:"+surfaces[surfaces.Count-1].Id;exportTab=false;
  Changed();
 }
 // The corners shown for a surface on this frame, and whether they are of this frame at all. A frame that was not
 // measured shows the nearest measured one, pale, so that it can be marked there.
 double[][] CornersAt(Surface s,int i,out bool here){
  here=true;
  var mark=s.At(i);
  if(mark!=null)return mark.Corners;
  if(s.Result==null){here=false;return null;}
  if(s.Result.Frames[i]!=null)return s.Result.Frames[i];
  here=false;
  var f=s.Result.Frames;
  for(int d=1;d<f.Length;d++){
   if(i-d>=0&&f[i-d]!=null)return f[i-d];
   if(i+d<f.Length&&f[i+d]!=null)return f[i+d];
  }
  return null;
 }

 // ---- the mouse on the preview ----
 bool SurfacesOn{get{return video!=null&&(state==State.Result||state==State.Ready)&&!ShowingMap;}}
 Point OnView(double[] p){var a=screen.Shown;return new Point(a.X+p[0]/video.Width*a.Width,a.Y+p[1]/video.Height*a.Height);}
 double[] OnVideo(Point p){
  var a=screen.Shown;
  return new[]{Math.Round((p.X-a.X)/a.Width*video.Width,3),Math.Round((p.Y-a.Y)/a.Height*video.Height,3)};
 }
 static int Near(double[][] view,Point p,Func<double[],Point> at){
  int best=-1;double near=11;
  for(int i=0;i<view.Length;i++){var d=(at(view[i])-p).Length;if(d<near){near=d;best=i;}}
  return best;
 }
 // True when a corner was taken.
 bool GrabCorner(Point p){
  if(!SurfacesOn||!SurfacePanel||shown!=frame||export!=null||screen.Shown.IsEmpty)return false;
  held=null;grabbed=-1;
  if(placing){
   if(placeFrame!=frame||placed.Count==0)return false;
   grabbed=Near(placed.ToArray(),p,OnView);
   if(grabbed<0)return false;
   dragging=placed.ToArray();
  }else{
   var s=SurfaceAt(selected);bool here;
   var quad=s==null||hidden.Contains("surf:"+s.Id)?null:CornersAt(s,frame,out here);
   if(quad==null)return false;
   grabbed=Near(quad,p,OnView);
   if(grabbed<0)return false;
   held=s;dragging=(double[][])quad.Clone();
  }
  offset=OnView(dragging[grabbed])-p;pressed=p;dragged=false;
  Play(false);
  return true;
 }
 void DragCorner(Point p){
  if(grabbed<0)return;
  if(!dragged&&(p-pressed).Length<.5)return;
  dragged=true;
  dragging[grabbed]=OnVideo(p+offset);
  screen.InvalidateVisual();
 }
 void DropCorner(){
  if(grabbed<0)return;
  int corner=grabbed;var quad=dragging;var s=held;
  grabbed=-1;dragging=null;held=null;
  if(!dragged){screen.InvalidateVisual();return;}
  if(s==null){
   placed[corner]=quad[corner];surfaceNote=null;
  }else if(!Surface.Convex(quad))surfaceNote=T.NotQuad;
  else{
   surfaceNote=null;
   Record(string.Format(T.StepCorner,s.Name),()=>{
    s.Refs.RemoveAll(r=>r.Frame==frame);
    s.Refs.Add(new SurfaceRef{Frame=frame,Corners=quad});
    saved=exportError=null;
   });
   Changed();
  }
  DrawPanel();Refresh(true);
 }
 // A click that took no corner: places one, or chooses the surface under it.
 bool SurfaceClick(Point fraction){
  if(!SurfacesOn||shown!=frame)return false;
  var p=new[]{Math.Round(fraction.X*video.Width,3),Math.Round(fraction.Y*video.Height,3)};
  if(placing){if(export==null)AddPlaced(p);return true;}
  foreach(var s in surfaces){
   bool here=false;var quad=hidden.Contains("surf:"+s.Id)?null:CornersAt(s,frame,out here);
   if(quad==null||!here)continue;
   var sides=Enumerable.Range(0,4).Select(i=>{var a=quad[i];var b=quad[(i+1)%4];return (b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0])>0;}).ToArray();
   if(sides.All(v=>v==sides[0])){Select("surf:"+s.Id);return true;}
  }
  return false;
 }
 // Where the magnifier looks, and the lines that meet there, in fractions of the picture.
 bool Aim(Point mouse,out Point at,out Point[] lines){
  at=default(Point);lines=null;
  if(!SurfacesOn||!SurfacePanel||shown!=frame||playing||screen.Shown.IsEmpty)return false;
  double[][] quad=dragging;int corner=grabbed;
  if(corner<0){
   if(placing)at=Fraction(OnVideo(mouse));
   else{
    var s=SurfaceAt(selected);bool here;
    quad=s==null||hidden.Contains("surf:"+s.Id)?null:CornersAt(s,frame,out here);
    if(quad==null||Near(quad,mouse,OnView)<0)return false;
    corner=Near(quad,mouse,OnView);
   }
  }
  if(corner>=0){
   at=Fraction(quad[corner]);
   lines=(quad.Length==4?new[]{quad[(corner+1)%4],quad[(corner+3)%4]}:quad.Where((c,i)=>i!=corner).ToArray()).Select(Fraction).ToArray();
  }else if(placing&&placeFrame==frame&&placed.Count>0)lines=new[]{Fraction(placed[placed.Count-1])};
  return true;
 }
 Point Fraction(double[] p){return new Point(p[0]/video.Width,p[1]/video.Height);}

 // ---- drawing ----
 void DrawSurfaces(DrawingContext g,Rect area){
  if(!SurfacesOn||shown!=frame)return;
  Func<double[],Point> at=p=>new Point(area.X+p[0]/video.Width*area.Width,area.Y+p[1]/video.Height*area.Height);
  foreach(var s in surfaces){
   if(hidden.Contains("surf:"+s.Id))continue;
   bool here,chosen=selected=="surf:"+s.Id;
   var quad=held==s&&dragging!=null?dragging:CornersAt(s,frame,out here);
   here=held==s&&dragging!=null||quad!=null&&(s.At(frame)!=null||s.Result!=null&&s.Result.Frames[frame]!=null);
   // Without a measure only the chosen surface shows, pale, to be marked again.
   if(quad==null||!here&&!chosen)continue;
   var color=ColorOf(s);
   if(!here)g.PushOpacity(.4);
   var thin=new Pen(color,1);
   if(Surface.Convex(quad)){
    g.PushOpacity(.6);
    for(int i=1;i<4;i++){
     g.DrawLine(thin,at(Surface.Inside(quad,i/4.0,0)),at(Surface.Inside(quad,i/4.0,1)));
     g.DrawLine(thin,at(Surface.Inside(quad,0,i/4.0)),at(Surface.Inside(quad,1,i/4.0)));
    }
    g.Pop();
   }
   var pen=new Pen(color,chosen?1.8:1.3);
   for(int i=0;i<4;i++)g.DrawLine(pen,at(quad[i]),at(quad[(i+1)%4]));
   // Marked corners are filled, measured ones hollow.
   if(chosen||s.At(frame)!=null)foreach(var c in quad){var p=at(c);g.DrawRectangle(s.At(frame)!=null&&held!=s?color:null,pen,new Rect(p.X-4,p.Y-4,8,8));}
   var box=new[]{quad.Min(c=>c[0])/video.Width,quad.Min(c=>c[1])/video.Height,quad.Max(c=>c[0])/video.Width,quad.Max(c=>c[1])/video.Height};
   NameTag(g,area,box,s.Name,color);
   if(!here)g.Pop();
  }
  if(placing&&placeFrame==frame&&placed.Count>0){
   var list=(grabbed>=0&&held==null?dragging:placed.ToArray()).Select(at).ToArray();
   var pen=new Pen(Theme.Surfaces[(nextSurface-1)%Theme.Surfaces.Length],1.5);
   for(int i=0;i+1<list.Length;i++)g.DrawLine(pen,list[i],list[i+1]);
   foreach(var p in list)g.DrawRectangle(pen.Brush,null,new Rect(p.X-4,p.Y-4,8,8));
  }
 }

 // ---- the frame at full size ----
 void DropSharp(){if(sharpRun!=null){sharpRun.Kill();sharpRun=null;}sharp=null;sharpFrame=-1;}
 // The preview keeps small pictures. While corners are placed the present frame is read again at full size.
 BitmapSource Sharp(){
  if(!SurfacePanel||playing||!SurfacesOn||Math.Max(video.Width,video.Height)<=FrameCache.Longest)return null;
  if(sharpFrame==frame)return sharp;
  if(sharpRun!=null)return null;
  int i=frame,w=video.Width,h=video.Height,ticket=generation;
  var seek=Math.Max(0,video.Times[i]-.5/video.Fps).ToString("0.######",System.Globalization.CultureInfo.InvariantCulture);
  Child child;
  try{child=sharpRun=Child.Start("ffmpeg.exe","-v error -nostdin -protocol_whitelist file -ss "+seek+" -i "+Child.Quote(videoPath)+" -frames:v 1 -vf scale="+w+":"+h+" -fps_mode passthrough -pix_fmt rgb24 -f rawvideo pipe:1");}
  catch{sharpFrame=i;sharp=null;return null;}
  Task.Run(()=>{
   BitmapSource got=null;
   try{
    child.Process.ErrorDataReceived+=(s,e)=>{};child.Process.BeginErrorReadLine();
    var input=child.Process.StandardOutput.BaseStream;
    var pixels=new byte[w*h*3];int used=0,n;
    while(used<pixels.Length&&(n=input.Read(pixels,used,pixels.Length-used))>0)used+=n;
    if(used==pixels.Length){got=BitmapSource.Create(w,h,96,96,PixelFormats.Rgb24,null,pixels,w*3);got.Freeze();}
   }catch{}
   Ui(ticket,()=>{
    child.Dispose();
    if(sharpRun!=child)return;
    sharpRun=null;sharpFrame=i;sharp=got;Refresh(true);
   });
  });
  return null;
 }

 // ---- the panel ----
 void SurfaceList(StackPanel to){
  foreach(var i in surfaces){
   var s=i;
   var row=new DockPanel{MinHeight=26};
   var drop=Theme.IconButton(Theme.Cross,T.RemoveObject+": "+s.Name,22,22,false,10);drop.IsEnabled=export==null;drop.Click+=(a,e)=>Remove(s);
   DockPanel.SetDock(drop,Dock.Right);row.Children.Add(drop);
   var at=Theme.Label(s.Result==null?T.NotTrackedShort:s.Stale?T.TrackAgainNeeded:"",11.5,s.Stale?Theme.Warn:Theme.Muted);
   at.Margin=new Thickness(6,0,4,0);at.TextWrapping=TextWrapping.NoWrap;DockPanel.SetDock(at,Dock.Right);row.Children.Add(at);
   var line=new DockPanel();
   var square=new System.Windows.Shapes.Rectangle{Width=9,Height=9,Fill=ColorOf(s),Margin=new Thickness(0,0,8,0)};DockPanel.SetDock(square,Dock.Left);line.Children.Add(square);
   line.Children.Add(Theme.Line1(s.Name));
   var name=Theme.Flat(line,s.Name,s.Name);name.HorizontalContentAlignment=HorizontalAlignment.Stretch;name.Click+=(a,e)=>Select("surf:"+s.Id);
   if(selected=="surf:"+s.Id)name.Background=Theme.Row;
   row.Children.Add(name);to.Children.Add(row);
  }
 }
 void Marking(StackPanel to){
  if(placing){Say(to,T.ClickCorners,Theme.Text,0);Say(to,string.Format(T.CornersPlaced,placeFrame==frame?placed.Count:0));Say(to,T.SharpHint);}
  var b=Theme.Button(placing?T.CancelMark:T.MarkSurface);b.IsEnabled=export==null&&video!=null;b.Click+=(s,e)=>Place_(!placing);
  b.Margin=new Thickness(0,placing?8:0,0,0);to.Children.Add(b);
 }
 Button TrackButton(){
  var go=Theme.Button(surfaces.Any(s=>s.Result==null)?surfaces.Count>1?T.TrackSurfaces:T.TrackSurface:T.TrackAgainShort);
  go.IsEnabled=detector==null&&export==null&&surfaces.Count>0&&!placing;go.Click+=(s,e)=>TrackSurfaces();
  return go;
 }
 void SurfacesSide(){
  Head(Theme.Surfaces[0],T.Surfaces);
  Notices();
  var block=Block(new Thickness(12,8,12,10));
  if(!placing&&surfaces.Count==0){Say(block,T.NoSurfaces,null,0);Say(block,T.SharpHint);Say(block,"",null,0);}
  Marking(block);
  if(surfaces.Count==0)return;
  SurfaceList(Fold(T.ChosenObjects));
  Actions(TrackButton());
 }
 void SurfaceSide(Surface s){
  bool free=detector==null&&export==null;
  var name=Theme.Box(s.Name,T.SurfaceName+": "+s.Name);
  name.ToolTip=s.Name;
  name.TextChanged+=(a,e)=>{
   var said=name.Text.Trim();var next=said.Length>0?said:s.Fallback;
   if(next==s.Name)return;
   Begin("surf"+s.Id,()=>string.Format(T.StepRename,surfaces.Where(o=>o.Id==s.Id).Select(o=>o.Name).FirstOrDefault()));
   s.Name=next;name.ToolTip=next;saved=exportError=null;Changed();Layers();Refresh(true);
  };
  name.LostKeyboardFocus+=(a,e)=>CommitPending();
  name.KeyDown+=(a,e)=>{if(e.Key==Key.Enter){FocusManager.SetFocusedElement(this,null);Focus();CommitPending();e.Handled=true;}};
  var r=s.Result;
  Head(ColorOf(s),name,r==null?T.NotTracked:s.Stale?T.TrackAgainNeeded:Covering(r.Count,r.Range),s.Stale?Theme.Warn:null,"surf:"+s.Id);
  Notices();
  var use=Fold(T.UseFor);
  foreach(var m in new[]{new[]{"all",T.WholeSurface,T.WholeNote},new[]{"edge",T.EdgeOnly,T.EdgeNote}}){
   var key=m[0];
   var text=new StackPanel{Margin=new Thickness(0,1,0,1)};text.Children.Add(Theme.Label(m[1]));text.Children.Add(Theme.Label(m[2],11.5,Theme.Muted));
   var radio=Theme.Radio(text,m[1]+": "+m[2],"surfaceMode",s.Mode==key);radio.IsEnabled=free;radio.MinHeight=34;
   radio.Checked+=(a,e)=>{
    if(s.Mode==key)return;
    Record(string.Format(T.StepMode,s.Name),()=>{s.Mode=key;saved=exportError=null;});
    Changed();Dispatcher.BeginInvoke(new Action(DrawPanel));
   };
   use.Children.Add(radio);
  }
  var marks=Fold(T.CornerSection);
  Say(marks,T.CornerHint,null,0);
  Fact(marks,T.MarkedFrames,string.Join(", ",s.Refs.Select(o=>o.Frame+1).OrderBy(i=>i)));
  var here=s.At(frame);
  if(here!=null&&s.Refs.Count>1){
   var drop=Theme.Button(T.DropMark);drop.IsEnabled=free;drop.Margin=new Thickness(0,6,0,0);
   drop.Click+=(a,e)=>{Record(string.Format(T.StepCorner,s.Name),()=>{s.Refs.Remove(here);saved=exportError=null;});Changed();DrawPanel();Refresh(true);};
   marks.Children.Add(drop);
  }
  if(Ranged&&!s.Refs.Any(o=>InStretch(o.Frame)))Say(marks,T.SurfaceOutside,Theme.Warn);
  if(s.Stale)Say(marks,T.SurfaceStale,Theme.Warn,6);
  if(r!=null){
   var result=Fold(T.ResultSection);
   Fact(result,T.Measured,string.Format(T.MeasuredValue,r.Count,Length_(r.Range)));
   if(r.Count<=s.Refs.Count)Say(result,T.SurfaceNone,Theme.Warn,6);
  }
  var remove=Theme.Button(T.RemoveObject,T.RemoveObject+": "+s.Name);remove.IsEnabled=free;remove.Click+=(a,e)=>Remove(s);
  Actions(TrackButton(),remove);
  var block=Block(new Thickness(12,8,12,10));
  Marking(block);
  if(surfaces.Count>1)SurfaceList(Fold(T.ChosenObjects));
 }
 void Remove(Surface s){
  Record(string.Format(T.StepRemove,s.Name),()=>{surfaces.Remove(s);saved=exportError=null;});
  if(selected=="surf:"+s.Id)selected=surfaces.Count>0?"surf:"+surfaces[0].Id:"surfaces";
  hidden.Remove("surf:"+s.Id);
  Changed();DrawPanel();Refresh(true);
 }

 // ---- tracking ----
 void TrackSurfaces(){
  if(Busy||video==null||detector!=null||surfaces.Count==0)return;
  // Marked outside the stretch: stays in the list, and is not asked for.
  var wanted=surfaces.Where(s=>s.Refs.Any(r=>InStretch(r.Frame))).Select(s=>s.Copy()).ToList();
  if(wanted.Count==0){surfaceNote=T.SurfaceOutside;DrawPanel();return;}
  Play(false);placing=false;placed.Clear();SaveNames();
  if(!EnsureProject()||Busy)return;
  string target=project.At(project.Next("surface")),part=target+".part";
  var request=Path.Combine(FrameCache.Folder,"pedido-"+Guid.NewGuid().ToString("N")+".json");
  Child child;
  try{
   Directory.CreateDirectory(FrameCache.Folder);
   File.WriteAllText(request,Json.Write(new Dictionary<string,object>{{"surfaces",wanted.Select(s=>s.Stored()).ToArray()}}),new UTF8Encoding(false));
   child=Child.Start("node.exe","surface.cjs "+Child.Quote(videoPath)+" "+Child.Quote(request)+" "+Child.Quote(part),RangeEnv());
  }catch(Exception e){Delete(request);surfaceNote=e.Message;DrawPanel();return;}
  int ticket=generation;
  var back=selected;
  surfaceNote=problem=null;saved=exportError=null;viewed=null;sceneTab=false;
  StartJob("surfaces",T.SurfaceTitle,T.SurfaceNote,T.CancelObjects,T.ConfirmCloseSurfaces,child.Kill,()=>{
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
     Ui(ticket,()=>{
      if(jobStop==null||child.Killed||Json.Get(d,"surface")==null)return;
      int n=(int)Json.Number(d["surface"]),of=(int)Json.Number(d["of"]);
      jobPercent=100*(n-1+Json.Number(d["frame"])/Json.Number(d["total"]))/of;
      jobOf=string.Format(T.SurfaceStep,n,of);
      ShowJob();
     });
    },out error);
   }catch{}
   Delete(request);
   Ui(ticket,()=>OnSurfaces(child,code,error,part,target,back));
  });
 }
 void OnSurfaces(Child child,int code,string error,string part,string target,string back){
  bool canceled=child.Killed;
  child.Dispose();EndJob();
  string message=null;Dictionary<int,SurfaceTrack> loaded=null;
  if(!canceled){
   if(code!=0||!File.Exists(part))message=error.Length>0?error:T.SurfaceFailed;
   else try{
    Surface.Load(part,video);
    File.Move(part,target);
    loaded=Surface.Load(target,video);
   }catch(Exception e){message=e.Message;}
  }
  Delete(part);
  selected=SurfaceAt(back)!=null?back:surfaces.Count>0?"surf:"+surfaces[0].Id:"surfaces";
  if(loaded!=null){
   CommitPending();var before=Snap();
   project.Surface=Path.GetFileName(target);
   foreach(var s in surfaces){SurfaceTrack t;s.Result=loaded.TryGetValue(s.Id,out t)?t:null;}
   Push(T.StepSurfaces,before);
   Go(State.Result);
   Save();
   return;
  }
  surfaceNote=message;
  Go(Measured?State.Result:State.Ready);
 }
 // What after.cjs reads: the surfaces that go, under their present names and colors.
 string SurfaceExport(IList<Surface> list){
  var d=new Dictionary<string,object>{{"version",1},{"width",video.Width},{"height",video.Height}};
  if(list[0].Result.Range!=null)d["range"]=list[0].Result.Range;
  d["surfaces"]=list.Select(s=>new Dictionary<string,object>{{"name",s.Name},{"color",HexOf(s)},
   {"frames",s.Result.Frames.Select(f=>f==null?null:new Dictionary<string,object>{{"c",f}}).ToArray()}}).ToArray();
  return Json.Write(d);
 }
}
