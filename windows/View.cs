using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
// How the preview is looked at: zoom and pan, the camera numbers of After Effects and the tools for both.

// Level 0 fits the window; otherwise screen pixels per video pixel (1 = 100%). X, Y: the point of the
// picture, in fractions of it, that stands at the centre of the view. Neither is part of the project.
class Zoom {
 public double Level,X=.5,Y=.5;
 public const double Most=8,Notch=1.2;
 // How far out of the fit the view goes: 1 stops at it.
 public double Least=1;
 public int Width=1920;
 public double Ratio=16.0/9,Dpi=1;
 public Size View;
 public void Reset(){Level=0;X=Y=.5;}
 // Level that shows the whole picture, with a margin of 6 around it.
 public double Fit{get{return Math.Max(1,Math.Min(View.Width-12,(View.Height-12)*Ratio))*Dpi/Width;}}
 public double Percent{get{return (Level>0?Level:Fit)*100;}}
 // Where the whole picture goes, in the units of the view.
 public Rect Area{get{
  double w=(Level>0?Level:Fit)*Width/Dpi,h=w/Ratio;
  return new Rect(View.Width/2-Held(X,w,View.Width)*w,View.Height/2-Held(Y,h,View.Height)*h,w,h);
 }}
 // A picture smaller than the view stays centred; a larger one never leaves a gap at an edge.
 static double Held(double c,double size,double view){return size<=view?.5:Math.Max(view/2/size,Math.Min(1-view/2/size,c));}
 void Keep(){var a=Area;X=(View.Width/2-a.X)/a.Width;Y=(View.Height/2-a.Y)/a.Height;}
 // The point of the picture under p stays under p.
 public void Set(double level,Point p){
  var a=Area;
  double u=(p.X-a.X)/a.Width,v=(p.Y-a.Y)/a.Height,fit=Fit,to=Math.Max(fit*Least,Math.Min(Math.Max(Most,fit),level));
  if(to>=fit*.999&&to<=fit*1.001){Reset();return;}
  Level=to;
  double w=to*Width/Dpi,h=w/Ratio;
  X=u-(p.X-View.Width/2)/w;Y=v-(p.Y-View.Height/2)/h;
  Keep();
 }
 public void At(Point p,double factor){Set((Level>0?Level:Fit)*factor,p);}
 public void Full(){Set(1,new Point(View.Width/2,View.Height/2));}
 public void Pan(double dx,double dy){if(Level<=0)return;var a=Area;X-=dx/a.Width;Y-=dy/a.Height;Keep();}
}

// The camera of a frame as after.cjs writes it for After Effects: the first measured camera stands at the
// default place and the median point it sees lands on the composition centre. Same numbers, a test compares.
class AfterSpace {
 readonly Track track;
 readonly Video video;
 readonly Pose start;
 public readonly double Scale,Zoom;
 static double[] Local(Pose p,double[] X){
  var r=new double[3];
  for(int k=0;k<3;k++)for(int j=0;j<3;j++)r[k]+=p.R[3*k+j]*(X[j]-p.C[j]);
  return r;
 }
 public AfterSpace(Track t,Video v){
  track=t;video=v;
  var measured=Enumerable.Range(0,t.Frames.Length).Where(i=>t.Frames[i]!=null).ToList();
  if(measured.Count==0)return;
  start=t.Frames[measured[0]];
  // Depth of each usable point, from the first camera that sees it.
  var near=new List<double>();var all=new List<double>();
  for(int j=0;j<t.Cloud.Length;j++){
   var at=t.Seen==null?measured:measured.Where(i=>i>=t.Seen[j][0]&&i<=t.Seen[j][1]).ToList();
   if(at.Count==0||!at.All(i=>Local(t.Frames[i],t.Cloud[j])[2]>0))continue;
   double z=Local(t.Frames[at[0]],t.Cloud[j])[2];
   all.Add(z);if(at[0]==measured[0])near.Add(z);
  }
  var depth=near.Count>0?near:all;
  if(depth.Count==0){start=null;return;}
  depth.Sort();
  Zoom=t.F*v.Width/t.Width;
  Scale=Zoom*Math.Min(1/depth[depth.Count/2],1.25/depth[(int)Math.Floor(.95*(depth.Count-1))]);
 }
 // Composition pixels. null without a measure.
 public double[] Position(int i){
  var p=start==null?null:track.Frames[i];
  if(p==null)return null;
  var q=Local(start,p.C);
  return new[]{video.Width/2.0+Scale*q[0],video.Height/2.0+Scale*q[1],Scale*q[2]-Zoom};
 }
 // The Orientation of the After camera, in degrees: Rx*Ry*Rz of the camera-to-world matrix.
 public double[] Orientation(int i){
  var p=start==null?null:track.Frames[i];
  if(p==null)return null;
  var R=new double[9];
  for(int r=0;r<3;r++)for(int c=0;c<3;c++)for(int k=0;k<3;k++)R[3*r+c]+=p.R[3*r+k]*start.R[3*c+k];
  Func<int,int,double> M=(r,c)=>R[3*c+r];
  double deg=180/Math.PI,s=Math.Max(-1,Math.Min(1,M(0,2)));
  var a=Math.Abs(s)>.9999999?new[]{Math.Atan2(M(2,1),M(1,1)),Math.Asin(s),0}:new[]{Math.Atan2(-M(1,2),M(2,2)),Math.Asin(s),Math.Atan2(-M(0,1),M(0,0))};
  return new[]{a[0]*deg,a[1]*deg,a[2]*deg};
 }
}

public partial class Studio {
 // 0 selects, 1 moves the view, 2 zooms.
 int tool;
 bool sceneTab,spaceHeld,altZoomed;
 readonly CheckBox trails=Theme.Check(T.Trails);
 Button toolSelect,toolHand,toolZoom,sceneButton;
 readonly Scene scene=new Scene();
 AfterSpace after;
 Track afterOf;
 TextBlock[] cameraHere;
 TextBlock cameraGone;
 FrameworkElement cameraRows;

 bool ShowingScene{get{return sceneTab&&track!=null&&(state==State.Result||state==State.Ready||state==State.Tracking||state==State.Job);}}
 void ViewScene(){if(track==null)return;if(picking)Pick(false);sceneTab=true;viewed=null;tool=0;Chrome();Refresh(true);}
 void UseTool(int which){
  if(picking)Pick(false);
  tool=which;screen.Tool=which;screen.ShowCursor();
  if(which==0&&ToolPanel)Select("cam");else Chrome();
 }
 void FitView(){if(ShowingScene)scene.Frame();else{screen.Zoom.Reset();screen.InvalidateVisual();}}
 void FullView(){screen.Zoom.Full();screen.InvalidateVisual();}
 // Space: a short touch plays or pauses, held with a drag it moves the view.
 void SpaceUp(){
  if(!spaceHeld)return;
  spaceHeld=false;screen.Space=false;screen.ShowCursor();
  if(!screen.Dragged)Play(!playing);
 }
 void KeysUp(object sender,KeyEventArgs e){
  if(e.Key==Key.Space&&spaceHeld){SpaceUp();e.Handled=true;}
  // Alt+click of the zoom tool must not open the menu bar.
  if(altZoomed&&e.Key==Key.System&&(e.SystemKey==Key.LeftAlt||e.SystemKey==Key.RightAlt)){altZoomed=false;e.Handled=true;}
 }

 // ---- the 3D scene ----
 void ShowScene(){
  scene.Show(track,frame,dots.IsChecked==true,Tint("cam",Theme.Points),Tint("cam",Theme.CameraTrack),(g,view)=>DrawSceneObjects(g,view));
 }
 // The solids where they stand, seen from the view: each is given to Mesh as if the view were its camera.
 void DrawSceneObjects(DrawingContext g,SceneView view){
  if(objects==null||track.Frames[frame]==null)return;
  var pose=track.Frames[frame];
  var file=new ObjectFile{F=view.F,Width=(int)view.Area.Width,Height=(int)view.Area.Height};
  var area=new Rect(view.Area.X,view.Area.Y,file.Width,file.Height);
  foreach(var item in items){
   var o=item.Result;
   if(o==null||hidden.Contains("obj:"+item.Id)||o.Frames[frame]==null)continue;
   var f=o.Frames[frame];
   // Object origin in the world of the camera, then in the view.
   var world=new double[3];
   for(int k=0;k<3;k++)world[k]=pose.C[k]+pose.R[k]*f.T[0]+pose.R[3+k]*f.T[1]+pose.R[6+k]*f.T[2];
   var T_=view.Local(world);
   if(!(T_[2]>1e-3))continue;
   var color=ColorOf(item);
   bool solid=o.Shape!="other"&&f.R!=null;
   if(solid&&mesh.IsChecked==true){
    var turn=o.Rotation!="none"?f.R:new double[]{1,0,0,0,1,0,0,0,1};
    var R=new double[9];
    for(int r=0;r<3;r++)for(int c=0;c<3;c++)for(int k=0;k<3;k++)for(int j=0;j<3;j++)R[3*r+c]+=view.R[3*r+j]*pose.R[3*k+j]*turn[3*k+c];
    var copy=new Tracked{Shape=o.Shape,Size=o.Size,Profile=o.Profile,Rotation=o.Rotation=="full"?"full":"axis",Frames=new[]{new ObjFrame{T=T_,R=R,Box=f.Box,Spin=f.Spin,Guess=f.Guess}}};
    Mesh.Draw(g,area,file,copy,0,color,selected=="obj:"+item.Id);
   }
   var at=new Point(area.X+view.F*T_[0]/T_[2]+area.Width/2,area.Y+view.F*T_[1]/T_[2]+area.Height/2);
   // Without a solid only the place is known.
   if(!solid)g.DrawEllipse(color,null,at,4,4);
   double half=solid?view.F*o.Size.Max()/2/T_[2]:6;
   var box=new[]{(at.X-area.X)/area.Width,(at.Y-half-area.Y)/area.Height,(at.X-area.X)/area.Width,(at.Y+half-area.Y)/area.Height};
   NameTag(g,area,box,item.Name,color);
  }
 }

 // ---- the camera on this frame, in the panel ----
 static StackPanel Axes(StackPanel to,string label,string tip,TextBlock[] into,int from){
  var row=new DockPanel{MinHeight=24,Margin=new Thickness(0,0,0,2),Background=Brushes.Transparent,ToolTip=tip};
  var fields=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(fields,Dock.Right);row.Children.Add(fields);
  for(int k=0;k<3;k++){
   var cell=new DockPanel{Margin=new Thickness(5,0,0,0)};
   var axis=Theme.Label("XYZ".Substring(k,1),11.5,Theme.Muted);DockPanel.SetDock(axis,Dock.Left);cell.Children.Add(axis);
   var value=Theme.Label("",11.5);value.TextAlignment=TextAlignment.Right;value.TextWrapping=TextWrapping.NoWrap;cell.Children.Add(value);
   fields.Children.Add(new Border{Width=62,Height=20,Padding=new Thickness(5,0,5,0),Background=Theme.Field,Child=cell});
   into[from+k]=value;
  }
  row.Children.Add(Theme.Label(label,12,Theme.Muted));to.Children.Add(row);return fields;
 }
 void CameraHere(StackPanel to){
  cameraHere=new TextBlock[6];
  var rows=new StackPanel();
  Axes(rows,T.Position,T.PositionHint,cameraHere,0);Axes(rows,T.RotationField,T.RotationHint,cameraHere,3);
  cameraGone=Theme.Label(T.NoMeasure,12,Theme.Warn);cameraGone.MinHeight=22;
  cameraRows=rows;to.Children.Add(rows);to.Children.Add(cameraGone);
  ShowCameraHere();
 }
 void ShowCameraHere(){
  if(cameraHere==null||track==null||video==null)return;
  if(after==null||afterOf!=track){after=new AfterSpace(track,video);afterOf=track;}
  var p=after.Position(frame);var r=after.Orientation(frame);
  cameraRows.Visibility=p==null?Visibility.Collapsed:Visibility.Visible;
  cameraGone.Visibility=p==null?Visibility.Visible:Visibility.Collapsed;
  if(p==null)return;
  for(int k=0;k<6;k++){
   double v=k<3?p[k]:r[k-3];
   // No "-0,0".
   var text=(Math.Abs(v)<.05?0:v).ToString("0.0",T.Culture);
   cameraHere[k].Text=text;AutomationProperties.SetName(cameraHere[k],(k<3?T.Position:T.RotationField)+" "+"XYZ".Substring(k%3,1)+": "+text);
  }
 }
}
