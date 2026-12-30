using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
// The 3D scene tab, drawn by hand: points, camera path, camera, ground and objects, projected to 2D.

// A viewer: R takes world to view (x right, y down, z forward), row by row; F in units of the screen.
class SceneView {
 public double[] R,C;
 public double F;
 public Rect Area;
 public double[] Local(double[] X){
  double x=X[0]-C[0],y=X[1]-C[1],z=X[2]-C[2];
  return new[]{R[0]*x+R[1]*y+R[2]*z,R[3]*x+R[4]*y+R[5]*z,R[6]*x+R[7]*y+R[8]*z};
 }
}

class Scene:Drawn {
 // Points drawn at most: beyond it, the far ones are thinned. Nothing is removed from the data.
 const int Most=5000,Near=3500;
 Track track;
 int frame;
 bool camera;
 Brush points,line;
 Action<DrawingContext,SceneView> objects;
 double[][] drawn=new double[0][];
 // The world of the view is the first measured camera: its down is down, as in the export.
 double[] up=new double[9],origin=new double[3];
 double[] target=new double[3];
 double yaw,pitch,distance=10,radius=5,floor=1;
 public bool ThroughCamera;
 public Action Changed;
 Point last;
 int drag;// 1 turns, 2 moves

 public Scene(){ClipToBounds=true;Focusable=false;}
 public void Show(Track t,int i,bool cameraOn,Brush pointColor,Brush pathColor,Action<DrawingContext,SceneView> solids){
  frame=i;camera=cameraOn;points=pointColor;line=pathColor;objects=solids;
  if(t!=track){track=t;Prepare();Frame();}
  InvalidateVisual();
 }
 // From world to the axes of the first measured camera.
 double[] Turned(double[] X){
  double x=X[0]-origin[0],y=X[1]-origin[1],z=X[2]-origin[2];
  return new[]{up[0]*x+up[1]*y+up[2]*z,up[3]*x+up[4]*y+up[5]*z,up[6]*x+up[7]*y+up[8]*z};
 }
 static double Cut(List<double> sorted,double share){return sorted[(int)Math.Round(share*(sorted.Count-1))];}
 void Prepare(){
  var first=track.Frames.FirstOrDefault(p=>p!=null);
  up=first==null?new double[]{1,0,0,0,1,0,0,0,1}:first.R;origin=first==null?new double[3]:first.C;
  drawn=track.Cloud;
 }
 // Percentiles frame the scene, so that one stray point far away does not shrink everything.
 public void Frame(){
  if(track==null)return;
  var all=track.Cloud.Concat(track.Frames.Where(p=>p!=null).Select(p=>p.C)).Select(Turned).ToList();
  if(all.Count==0)return;
  var size=new double[3];
  for(int k=0;k<3;k++){
   var v=all.Select(p=>p[k]).OrderBy(x=>x).ToList();
   double a=Cut(v,.03),b=Cut(v,.97);
   target[k]=(a+b)/2;size[k]=b-a;
   if(k==1)floor=Cut(v,.95);
  }
  radius=Math.Max(1e-3,Math.Sqrt(size[0]*size[0]+size[1]*size[1]+size[2]*size[2])/2);
  yaw=-.55;pitch=.45;distance=radius*2.6;ThroughCamera=false;
  if(track.Cloud.Length>Most){
   var far=track.Cloud.Select(X=>new{X,p=Turned(X)}).OrderBy(q=>Math.Pow(q.p[0]-target[0],2)+Math.Pow(q.p[1]-target[1],2)+Math.Pow(q.p[2]-target[2],2)).Select(q=>q.X).ToList();
   int step=(far.Count-Near)/(Most-Near)+1;
   drawn=far.Take(Near).Concat(far.Skip(Near).Where((X,n)=>n%step==0)).ToArray();
  }
  InvalidateVisual();if(Changed!=null)Changed();
 }
 // The viewer, in world coordinates.
 public SceneView Look(){
  var v=new SceneView{Area=new Rect(RenderSize)};
  var pose=ThroughCamera&&track!=null?track.Frames[frame]:null;
  if(pose!=null){
   // The picture of the camera, fitted in the view.
   double w=Math.Min(ActualWidth-12,(ActualHeight-12)*track.Width/track.Height);
   v.R=pose.R;v.C=pose.C;v.F=track.F*Math.Max(1,w)/track.Width;
   return v;
  }
  double cy=Math.Cos(yaw),sy=Math.Sin(yaw),cp=Math.Cos(pitch),sp=Math.Sin(pitch);
  double[] right={cy,0,-sy},down={-sy*sp,cp,-cy*sp},ahead={sy*cp,sp,cy*cp};
  var rows=new[]{right,down,ahead};
  v.R=new double[9];v.C=new double[3];
  // view = rows * up * (world - origin - up' * eye)
  for(int r=0;r<3;r++)for(int c=0;c<3;c++)for(int k=0;k<3;k++)v.R[3*r+c]+=rows[r][k]*up[3*k+c];
  for(int c=0;c<3;c++){v.C[c]=origin[c];for(int k=0;k<3;k++)v.C[c]+=up[3*k+c]*(target[k]-distance*ahead[k]);}
  v.F=Math.Max(1,Math.Min(ActualWidth,ActualHeight))*1.1;
  return v;
 }
 Point Screen_(SceneView v,double[] p){return new Point(ActualWidth/2+v.F*p[0]/p[2],ActualHeight/2+v.F*p[1]/p[2]);}
 // A line between two places of the world, cut at the plane just before the viewer.
 void Line(StreamGeometryContext c,SceneView v,double[] A,double[] B){
  var a=v.Local(A);var b=v.Local(B);
  double near=radius*.01;
  if(a[2]<near&&b[2]<near)return;
  if(a[2]<near)a=Between(a,b,(near-a[2])/(b[2]-a[2]));
  if(b[2]<near)b=Between(b,a,(near-b[2])/(a[2]-b[2]));
  c.BeginFigure(Screen_(v,a),false,false);c.LineTo(Screen_(v,b),true,false);
 }
 static double[] Between(double[] a,double[] b,double t){return new[]{a[0]+t*(b[0]-a[0]),a[1]+t*(b[1]-a[1]),a[2]+t*(b[2]-a[2])};}
 static void Stroke(DrawingContext g,Brush color,double width,double opacity,Action<StreamGeometryContext> draw){
  var shape=new StreamGeometry();
  using(var c=shape.Open())draw(c);
  shape.Freeze();
  g.PushOpacity(opacity);g.DrawGeometry(null,new Pen(color,width),shape);g.Pop();
 }
 // From the axes of the first camera back to the world.
 double[] World(double x,double y,double z){
  var r=new double[3];
  for(int c=0;c<3;c++)r[c]=origin[c]+up[c]*x+up[3+c]*y+up[6+c]*z;
  return r;
 }
 protected override void OnRender(DrawingContext g){
  g.DrawRectangle(Theme.Back,null,new Rect(RenderSize));
  if(track==null||ActualWidth<20||ActualHeight<20)return;
  var v=Look();
  bool through=ThroughCamera&&track.Frames[frame]!=null;
  // Ground: a plain grid on round steps, and the three axes at its middle.
  double step=Math.Pow(10,Math.Floor(Math.Log10(radius/2)));
  while(step*10<radius*1.5)step*=2;
  double gx=Math.Round(target[0]/step)*step,gz=Math.Round(target[2]/step)*step,half=step*10;
  Stroke(g,Theme.Rule,1,.8,c=>{
   for(int i=-10;i<=10;i++){
    for(int k=-10;k<10;k+=2){
     Line(c,v,World(gx+i*step,floor,gz+k*step),World(gx+i*step,floor,gz+(k+2)*step));
     Line(c,v,World(gx+k*step,floor,gz+i*step),World(gx+(k+2)*step,floor,gz+i*step));
    }
   }
  });
  var centre=World(gx,floor,gz);
  Stroke(g,Theme.Gone,1.4,1,c=>Line(c,v,centre,World(gx+step,floor,gz)));
  Stroke(g,Theme.Whole,1.4,1,c=>Line(c,v,centre,World(gx,floor-step,gz)));
  Stroke(g,Theme.Accent,1.4,1,c=>Line(c,v,centre,World(gx,floor,gz+step)));
  if(camera){
   var cloud=new StreamGeometry{FillRule=FillRule.Nonzero};
   using(var c=cloud.Open())foreach(var X in drawn){
    var p=v.Local(X);
    if(!(p[2]>radius*.01))continue;
    var at=Screen_(v,p);
    if(at.X<-2||at.Y<-2||at.X>ActualWidth+2||at.Y>ActualHeight+2)continue;
    c.BeginFigure(new Point(at.X-1.25,at.Y-1.25),true,true);
    c.LineTo(new Point(at.X+1.25,at.Y-1.25),false,false);c.LineTo(new Point(at.X+1.25,at.Y+1.25),false,false);c.LineTo(new Point(at.X-1.25,at.Y+1.25),false,false);
   }
   cloud.Freeze();g.DrawGeometry(points,null,cloud);
   // The path breaks where a frame has no camera.
   if(!through){
    Stroke(g,line,2,1,c=>{for(int i=1;i<track.Frames.Length;i++)if(track.Frames[i-1]!=null&&track.Frames[i]!=null)Line(c,v,track.Frames[i-1].C,track.Frames[i].C);});
    var pose=track.Frames[frame];
    if(pose!=null)Stroke(g,Theme.White,1.4,1,c=>Pyramid(c,v,pose,radius*.12));
   }
  }
  if(objects!=null)objects(g,v);
  if(through){
   double w=v.F*track.Width/track.F,h=v.F*track.Height/track.F;
   g.DrawRectangle(null,new Pen(Theme.Tick,1),new Rect((ActualWidth-w)/2,(ActualHeight-h)/2,w,h));
  }
  var note=track.Frames[frame]==null?T.NoMeasure:null;
  if(note!=null){
   var text=new FormattedText(note,T.Culture,FlowDirection.LeftToRight,new Typeface(Theme.Font,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),12,Theme.Warn,null,TextFormattingMode.Display,VisualTreeHelper.GetDpi(this).PixelsPerDip);
   g.DrawText(text,new Point(12,ActualHeight-text.Height-10));
  }
 }
 // Looks where the camera looks, with the shape of its picture and a mark on its top edge.
 void Pyramid(StreamGeometryContext c,SceneView v,Pose p,double deep){
  Func<double,double,double,double[]> at=(x,y,z)=>{
   var r=new double[3];
   for(int k=0;k<3;k++)r[k]=p.C[k]+p.R[k]*x+p.R[3+k]*y+p.R[6+k]*z;
   return r;
  };
  double a=track.Width/2.0/track.F*deep,b=track.Height/2.0/track.F*deep;
  var corners=new[]{at(-a,-b,deep),at(a,-b,deep),at(a,b,deep),at(-a,b,deep)};
  for(int k=0;k<4;k++){Line(c,v,p.C,corners[k]);Line(c,v,corners[k],corners[(k+1)%4]);}
  var top=at(0,-b*1.45,deep);
  Line(c,v,at(-a*.35,-b*1.1,deep),top);Line(c,v,top,at(a*.35,-b*1.1,deep));
 }
 // Left drag turns around the middle; the middle button or Shift moves; the wheel comes closer.
 protected override void OnMouseDown(MouseButtonEventArgs e){
  if(e.ChangedButton==MouseButton.Right)return;
  drag=e.ChangedButton==MouseButton.Middle||(Keyboard.Modifiers&ModifierKeys.Shift)!=0?2:1;
  last=e.GetPosition(this);CaptureMouse();e.Handled=true;
 }
 void Leave_(){if(!ThroughCamera)return;ThroughCamera=false;if(Changed!=null)Changed();}
 protected override void OnMouseMove(MouseEventArgs e){
  if(drag==0||!IsMouseCaptured)return;
  var p=e.GetPosition(this);
  double dx=p.X-last.X,dy=p.Y-last.Y;last=p;
  if(dx==0&&dy==0)return;
  Leave_();
  if(drag==1){
   yaw+=dx*.008;pitch=Math.Max(-1.5,Math.Min(1.5,pitch+dy*.008));
  }else{
   double k=distance/(Math.Max(1,Math.Min(ActualWidth,ActualHeight))*1.1),cy=Math.Cos(yaw),sy=Math.Sin(yaw),cp=Math.Cos(pitch),sp=Math.Sin(pitch);
   target[0]-=k*(dx*cy-dy*sy*sp);target[1]-=k*dy*cp;target[2]-=k*(-dx*sy-dy*cy*sp);
  }
  InvalidateVisual();
 }
 protected override void OnMouseUp(MouseButtonEventArgs e){drag=0;ReleaseMouseCapture();}
 protected override void OnMouseWheel(MouseWheelEventArgs e){
  Leave_();
  distance=Math.Max(radius*.05,Math.Min(radius*40,distance*Math.Pow(.85,e.Delta/120.0)));
  e.Handled=true;InvalidateVisual();
 }
}
