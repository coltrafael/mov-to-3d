using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
// Preview frames come from the app's FFmpeg, not from the codecs of Windows. They are kept as JPEG
// in one temporary file, so any frame can be reached exactly and little memory is used.
class FrameCache:IDisposable {
 public static readonly string Folder=Path.Combine(Recents.Folder,"cache");
 public const int Longest=960;
 public volatile bool Done,Failed,Full;
 readonly List<long> ends=new List<long>();
 readonly object gate=new object();
 readonly string file;
 Stream store;
 Child ffmpeg;
 bool closed;
 public int Count{get{lock(gate)return ends.Count;}}
 // Removes what earlier runs left behind. A file still in use by another window stays.
 public static void Sweep(){
  try{foreach(var f in Directory.GetFiles(Folder,"preview-*.mjpg"))try{File.Delete(f);}catch{}}catch{}
 }
 public FrameCache(string video,int width,int height){
  double k=Math.Min(1.0,(double)Longest/Math.Max(width,height));
  int w=Math.Max(2,(int)Math.Round(width*k)),h=Math.Max(2,(int)Math.Round(height*k));
  Directory.CreateDirectory(Folder);
  file=Path.Combine(Folder,"preview-"+Guid.NewGuid().ToString("N")+".mjpg");
  // No write buffer: a full disk fails on the write itself, never later while reading.
  store=new FileStream(file,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.Read,1);
  var thread=new Thread(()=>Fill(video,w,h)){IsBackground=true,Priority=ThreadPriority.BelowNormal};
  thread.SetApartmentState(ApartmentState.STA);
  thread.Start();
 }
 void Fill(string video,int w,int h){
  try{
   var child=Child.Start("ffmpeg.exe","-v error -nostdin -protocol_whitelist file -i "+Child.Quote(video)+" -vf scale="+w+":"+h+" -fps_mode passthrough -pix_fmt rgb24 -f rawvideo pipe:1");
   lock(gate){if(closed){child.Kill();child.Dispose();return;}ffmpeg=child;}
   child.Process.ErrorDataReceived+=(s,e)=>{};child.Process.BeginErrorReadLine();
   var input=child.Process.StandardOutput.BaseStream;
   var pixels=new byte[w*h*3];
   for(;;){
    int used=0,n;
    while(used<pixels.Length&&(n=input.Read(pixels,used,pixels.Length-used))>0)used+=n;
    if(used<pixels.Length)break;
    var encoder=new JpegBitmapEncoder{QualityLevel=85};
    encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w,h,96,96,PixelFormats.Rgb24,null,pixels,w*3)));
    var jpeg=new MemoryStream();encoder.Save(jpeg);
    lock(gate){
     if(closed)return;
     store.Seek(0,SeekOrigin.End);jpeg.WriteTo(store);ends.Add(store.Length);
    }
   }
   Failed=Count==0;
  }catch(Exception e){
   // ERROR_HANDLE_DISK_FULL and ERROR_DISK_FULL: what was cached so far stays usable.
   int code=Marshal.GetHRForException(e)&0xFFFF;
   if(e is IOException&&(code==39||code==112))Full=true;else Failed=true;
   if(ffmpeg!=null)ffmpeg.Kill();
  }
  Done=true;
 }
 public BitmapSource Get(int i){
  byte[] data;
  lock(gate){
   if(closed||i<0||i>=ends.Count)return null;
   long start=i==0?0:ends[i-1];
   data=new byte[ends[i]-start];
   store.Seek(start,SeekOrigin.Begin);
   for(int used=0;used<data.Length;)used+=store.Read(data,used,data.Length-used);
  }
  var image=new BitmapImage();
  image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=new MemoryStream(data);image.EndInit();image.Freeze();
  return image;
 }
 public void Dispose(){
  Child child;
  lock(gate){
   if(closed)return;
   closed=true;child=ffmpeg;ffmpeg=null;
   store.Dispose();
  }
  if(child!=null){child.Kill();try{child.Process.WaitForExit(2000);}catch{}child.Dispose();}
  try{File.Delete(file);}catch{}
 }
}

// The picture and, over it, crosses of a fixed size on screen.
class Screen:Drawn {
 public readonly Zoom Zoom=new Zoom();
 // Recent path of each point, in the grid of the points.
 public IList<double[]> Trails;
 // 0 selects, 1 moves, 2 zooms. Space: the space bar is held; Dragged: the view was moved with it.
 public int Tool;
 public bool Space,Dragged;
 public bool Picking;
 public Action AltZoomed;
 Point from;
 bool panning;
 BitmapSource picture;
 IList<double> points;
 double gridWidth,gridHeight,ratio=16.0/9;
 string note;
 Pen Cross=new Pen(Theme.Points,1.3);
 public void Tint(Brush color){if(Cross.Brush!=color)Cross=new Pen(color,1.3);}
 public Action<DrawingContext,Rect> Overlay;
 public Action<Point> Click;// in fractions of the picture
 // Clicks also count outside the picture.
 public bool Anywhere;
 // Handles over the picture: Grab says whether the press took one. Points are of the view.
 public Func<Point,bool> Grab;public Action<Point> Drag;public Action LetGo;
 // Where the magnifier looks while the pointer is here: a point and the far ends of the lines through it.
 public delegate bool Look(Point mouse,out Point at,out Point[] lines);
 public Look Aim;
 public Rect Shown{get{return shownArea;}}
 bool holding;
 Point? pointer;
 Rect shownArea;
 public void Format(int width,int height){ratio=(double)width/height;Zoom.Width=width;Zoom.Ratio=ratio;InvalidateVisual();}
 public Screen(){ClipToBounds=true;}
 public void ShowCursor(){Cursor=panning||Space||Tool==1?Cursors.SizeAll:Tool==2||Picking?Cursors.Cross:null;}
 void Measure_(){Zoom.View=RenderSize;Zoom.Dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;}
 public void Show(BitmapSource image,IList<double> crosses,double width,double height,string message){
  picture=image;points=crosses;gridWidth=width;gridHeight=height;note=message;InvalidateVisual();
 }
 protected override void OnMouseDown(MouseButtonEventArgs e){
  var p=e.GetPosition(this);
  if(shownArea.IsEmpty)return;
  Measure_();
  bool left=e.ChangedButton==MouseButton.Left;
  if(e.ChangedButton==MouseButton.Middle||left&&(Space||Tool==1)){
   panning=true;from=p;CaptureMouse();ShowCursor();e.Handled=true;
   if(Space)Dragged=true;
  }else if(left&&Tool==0&&Grab!=null&&Grab(p)){
   holding=true;pointer=p;CaptureMouse();e.Handled=true;InvalidateVisual();
  }else if(left&&Tool==2){
   bool away=(Keyboard.Modifiers&ModifierKeys.Alt)!=0;
   Zoom.At(p,away?.5:2);InvalidateVisual();e.Handled=true;
   if(away&&AltZoomed!=null)AltZoomed();
  }else if(left&&Click!=null&&(Anywhere||shownArea.Contains(p))){e.Handled=true;Click(new Point((p.X-shownArea.X)/shownArea.Width,(p.Y-shownArea.Y)/shownArea.Height));}
 }
 protected override void OnMouseLeave(MouseEventArgs e){pointer=null;InvalidateVisual();}
 protected override void OnMouseMove(MouseEventArgs e){
  Point at;Point[] lines;
  var before=pointer;pointer=e.GetPosition(this);
  if(holding&&Drag!=null){Drag(pointer.Value);return;}
  if(!panning&&Aim!=null&&(Aim(pointer.Value,out at,out lines)||before!=null&&Aim(before.Value,out at,out lines)))InvalidateVisual();
  if(!panning||!IsMouseCaptured)return;
  var p=e.GetPosition(this);
  Measure_();Zoom.Pan(p.X-from.X,p.Y-from.Y);from=p;InvalidateVisual();
 }
 void Release(){if(!holding)return;holding=false;if(LetGo!=null)LetGo();}
 protected override void OnMouseUp(MouseButtonEventArgs e){if(holding){Release();ReleaseMouseCapture();return;}if(panning){panning=false;ReleaseMouseCapture();ShowCursor();}}
 protected override void OnLostMouseCapture(MouseEventArgs e){Release();panning=false;ShowCursor();}
 protected override void OnMouseWheel(MouseWheelEventArgs e){
  if(shownArea.IsEmpty)return;
  Measure_();Zoom.At(e.GetPosition(this),Math.Pow(Zoom.Notch,e.Delta/120.0));InvalidateVisual();e.Handled=true;
 }
 // A small square beside the pointer with the picture enlarged around the corner, pixel by pixel.
 void Magnify(DrawingContext g){
  Point at;Point[] lines;
  if(pointer==null||panning||Aim==null||!Aim(pointer.Value,out at,out lines))return;
  const double side=150;
  var p=pointer.Value;
  double x=p.X+24+side<ActualWidth?p.X+24:p.X-24-side,y=p.Y+24+side<ActualHeight?p.Y+24:p.Y-24-side;
  var box=new Rect(x,y,side,side);
  // At least six screen units per pixel of the video.
  double scale=Math.Max(6/Zoom.Dpi,3*shownArea.Width/Zoom.Width),wide=Zoom.Width*scale,high=wide/ratio;
  var full=new Rect(x+side/2-at.X*wide,y+side/2-at.Y*high,wide,high);
  var image=new DrawingGroup();RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
  using(var c=image.Open())c.DrawImage(picture,full);
  g.DrawRectangle(Theme.Back,null,box);
  g.PushClip(new RectangleGeometry(box));
  g.DrawDrawing(image);
  var middle=new Point(x+side/2,y+side/2);
  var line=new Pen(Theme.Points,1);
  if(lines!=null)foreach(var q in lines)g.DrawLine(line,middle,new Point(full.X+q.X*wide,full.Y+q.Y*high));
  var cross=new Pen(Theme.White,1);
  g.DrawLine(cross,new Point(middle.X-12,middle.Y),new Point(middle.X-3,middle.Y));g.DrawLine(cross,new Point(middle.X+3,middle.Y),new Point(middle.X+12,middle.Y));
  g.DrawLine(cross,new Point(middle.X,middle.Y-12),new Point(middle.X,middle.Y-3));g.DrawLine(cross,new Point(middle.X,middle.Y+3),new Point(middle.X,middle.Y+12));
  g.Pop();
  g.DrawRectangle(null,new Pen(Theme.Border,1),box);
 }
 protected override void OnRender(DrawingContext g){
  g.DrawRectangle(Theme.Back,null,new Rect(RenderSize));
  shownArea=Rect.Empty;
  if(ActualWidth<=12||ActualHeight<=12)return;
  Measure_();
  var area=Zoom.Area;
  double width=Math.Min(area.Width,ActualWidth-12);
  if(picture!=null){
   g.DrawImage(picture,area);
   if(Trails!=null&&Trails.Count>0&&gridWidth>0){
    var paths=new StreamGeometry();
    using(var c=paths.Open())foreach(var p in Trails){
     c.BeginFigure(new Point(area.X+p[0]/gridWidth*area.Width,area.Y+p[1]/gridHeight*area.Height),false,false);
     for(int i=2;i+1<p.Length;i+=2)c.LineTo(new Point(area.X+p[i]/gridWidth*area.Width,area.Y+p[i+1]/gridHeight*area.Height),true,false);
    }
    paths.Freeze();
    g.PushOpacity(.55);g.DrawGeometry(null,new Pen(Cross.Brush,1),paths);g.Pop();
   }
   if(points!=null&&gridWidth>0)for(int i=0;i+1<points.Count;i+=2){
    double x=area.X+points[i]/gridWidth*area.Width,y=area.Y+points[i+1]/gridHeight*area.Height;
    g.DrawLine(Cross,new Point(x-3.5,y),new Point(x+3.5,y));g.DrawLine(Cross,new Point(x,y-3.5),new Point(x,y+3.5));
   }
   shownArea=area;
   if(Overlay!=null)Overlay(g,area);
  }
  if(note!=null){
   // Over a picture the message goes to its lower edge, on a plate of its own.
   var text=new FormattedText(note,T.Culture,FlowDirection.LeftToRight,new Typeface(Theme.Font,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),12,Theme.Muted,null,TextFormattingMode.Display,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(100,width),TextAlignment=TextAlignment.Center};
   double top=picture==null?ActualHeight/2-text.Height/2:Math.Min(area.Bottom,ActualHeight)-text.Height-18;
   if(picture!=null)g.DrawRoundedRectangle(Theme.Panel,null,new Rect(ActualWidth/2-text.Width/2-12,top-7,text.Width+24,text.Height+14),3,3);
   g.DrawText(text,new Point(ActualWidth/2-text.MaxTextWidth/2,top));
  }
  if(picture!=null)Magnify(g);
  // How large the picture is shown, in a corner.
  if(picture!=null){
   var percent=new FormattedText(Math.Round(Zoom.Percent)+"%",T.Culture,FlowDirection.LeftToRight,new Typeface(Theme.Font,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),11,Theme.Muted,null,TextFormattingMode.Display,VisualTreeHelper.GetDpi(this).PixelsPerDip);
   var at=new Point(ActualWidth-percent.Width-10,ActualHeight-percent.Height-6);
   g.DrawRoundedRectangle(Theme.Veil,null,new Rect(at.X-5,at.Y-1,percent.Width+10,percent.Height+2),3,3);
   g.DrawText(percent,at);
  }
 }
}

