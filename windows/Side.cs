using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.IO.Path;
// The right panel: the properties of the chosen layer, the Export tab and the running job.
public partial class Studio {
 readonly StackPanel body=new StackPanel(),footer=new StackPanel(),jobSteps=new StackPanel();
 readonly HashSet<string> folded=new HashSet<string>();
 Button propertiesTab,exportsTab;
 ProgressBar bar;
 TextBlock percent,pointsText;
 int destination;// 0 After Effects, 1 Blender, 2 Fusion
 bool sendObjects=true,sendPeople=true,sendSurfaces=true;
 static readonly string[] Kinds_={".jsx",".py",".setting"};

 UIElement SidePanel(){
  var grid=new Grid{Background=Theme.Panel};
  foreach(var h in new[]{28.0,1,0,-1})grid.RowDefinitions.Add(new RowDefinition{Height=h<0?GridLength.Auto:h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};
  propertiesTab=Tab(T.Properties,()=>{exportTab=false;DrawPanel();});exportsTab=Tab(T.ExportMenu,()=>{exportTab=true;DrawPanel();});
  tabs.Children.Add(propertiesTab);tabs.Children.Add(exportsTab);
  grid.Children.Add(tabs);
  Place(grid,new Border{Background=Theme.Line},1,0);
  Place(grid,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body,Focusable=false},2,0);
  Place(grid,new Border{BorderBrush=Theme.Line,BorderThickness=new Thickness(0,1,0,0),Child=footer},3,0);
  return grid;
 }

 // Keyboard users stay where they were when the panel is built again.
 void Side(){
  var focused=Keyboard.FocusedElement as DependencyObject;
  string back=focused!=null&&(Within(body,focused)||Within(footer,focused))?AutomationProperties.GetName(focused):null;
  body.Children.Clear();footer.Children.Clear();bar=null;percent=pointsText=null;cameraHere=null;
  Picked(propertiesTab,!exportTab);Picked(exportsTab,exportTab);
  if(Working)JobSide();
  else{
   if(exportTab)ExportSide();else Properties();
   Footer();
  }
  if(back!=null)Dispatcher.BeginInvoke(new Action(()=>{var e=Named(body,back)??Named(footer,back);if(e!=null)e.Focus();}));
 }
 static bool Within(DependencyObject root,DependencyObject e){
  for(;e!=null;e=LogicalTreeHelper.GetParent(e)??(e is Visual?VisualTreeHelper.GetParent(e):null))if(e==root)return true;
  return false;
 }
 static Control Named(DependencyObject root,string name){
  foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()){
   var c=child as Control;
   if(c!=null&&c.Focusable&&AutomationProperties.GetName(c)==name)return c;
   var found=Named(child,name);
   if(found!=null)return found;
  }
  return null;
 }

 // ---- pieces ----
 // key: the layer whose color the square changes.
 void Head(Brush color,UIElement name,string about=null,Brush aboutColor=null,string key=null){
  var row=new DockPanel{Height=36,Margin=new Thickness(12,0,12,0)};
  if(color!=null){
   FrameworkElement square=new Rectangle{Width=10,Height=10,Fill=color};
   if(key!=null){
    var paint=Theme.Flat(square,T.LayerColor,T.LayerColor);paint.Width=paint.Height=18;paint.Margin=new Thickness(-4,0,4,0);
    paint.Click+=(s,e)=>Palette(paint,key);square=paint;
   }else square.Margin=new Thickness(0,0,8,0);
   DockPanel.SetDock(square,Dock.Left);row.Children.Add(square);
  }
  if(about!=null){var state_=Theme.Label(about,12,aboutColor??Theme.Muted);state_.Margin=new Thickness(8,0,0,0);state_.TextWrapping=TextWrapping.NoWrap;DockPanel.SetDock(state_,Dock.Right);row.Children.Add(state_);}
  row.Children.Add(name);
  body.Children.Add(new Border{BorderBrush=Theme.Line,BorderThickness=new Thickness(0,0,0,1),Child=row});
 }
 void Head(Brush color,string name,string about=null,Brush aboutColor=null,string key=null){Head(color,Theme.Line1(name,13,null,true),about,aboutColor,key);}
 // A block with its own line below.
 StackPanel Block(Thickness padding){
  var content=new StackPanel{Margin=padding};
  body.Children.Add(new Border{BorderBrush=Theme.Line,BorderThickness=new Thickness(0,0,0,1),Child=content});
  return content;
 }
 // A titled block that opens and closes.
 StackPanel Fold(string title){
  var block=Block(new Thickness(0));
  bool closed=folded.Contains(title);
  var row=new DockPanel{Margin=new Thickness(12,0,12,0)};
  var icon=Theme.Icon(closed?Theme.Closed:Theme.Open,12,Theme.Text);icon.Margin=new Thickness(0,1,6,0);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
  row.Children.Add(Theme.Line1(title,12,null,true));
  var head=Theme.Flat(row,title,null,true);head.Height=26;head.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  head.Click+=(s,e)=>{if(!folded.Remove(title))folded.Add(title);Side();};
  block.Children.Add(head);
  var content=new StackPanel{Margin=new Thickness(30,0,12,10),Visibility=closed?Visibility.Collapsed:Visibility.Visible};
  block.Children.Add(content);
  return content;
 }
 static TextBlock Fact(StackPanel to,string label,string value,Brush color=null){
  var row=new DockPanel{MinHeight=22,Margin=new Thickness(0,0,0,2)};
  var name=Theme.Label(label,12,Theme.Muted);name.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(name,Dock.Left);row.Children.Add(name);
  var text=Theme.Label(value,12,color);text.TextAlignment=TextAlignment.Right;row.Children.Add(text);
  AutomationProperties.SetName(text,label+": "+value);
  to.Children.Add(row);return text;
 }
 static void Say(StackPanel to,string text,Brush color=null,double top=4){
  var label=Theme.Label(text,12,color??Theme.Muted);label.Margin=new Thickness(0,top,0,0);to.Children.Add(label);
 }
 // A row of buttons; the first one takes what is left.
 static Grid Buttons(params Button[] list){
  var grid=new Grid();
  for(int i=0;i<list.Length;i++){
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=i==0?new GridLength(1,GridUnitType.Star):GridLength.Auto});
   if(i>0)list[i].Margin=new Thickness(6,0,0,0);
   Grid.SetColumn(list[i],i);grid.Children.Add(list[i]);
  }
  return grid;
 }
 void Actions(params Button[] list){var g=Buttons(list);g.Margin=new Thickness(12,10,12,10);body.Children.Add(g);}

 // Warnings, errors and what the search says: in the panel whatever is chosen.
 void Notices(){
  var list=new List<UIElement>();
  Action<string,Brush,bool> say=(text,color,bold)=>{if(text!=null)list.Add(Theme.Label(text,12,color,bold));};
  if(problem!=null){say(problemTitle,Theme.Warn,true);say(problem,Theme.Text,false);}
  if(saveError!=null){
   say(saveError,Theme.Warn,false);
   var elsewhere=Theme.Button(T.SaveElsewhere);elsewhere.Click+=(s,e)=>SaveAs();list.Add(elsewhere);
  }
  say(objectWarning,Theme.Warn,false);say(peopleWarning,Theme.Warn,false);say(peopleNote,Theme.Warn,false);say(surfaceNote,Theme.Warn,false);
  foreach(var m in Maps){say(m.Note,Theme.Warn,false);if(m.Made!=null)say(m.Warning,Theme.Warn,false);}
  if(detector!=null){
   say(T.Searching,Theme.Muted,false);
   var stop=Theme.Button(T.CancelSearch);stop.Click+=(s,e)=>Find();list.Add(stop);
  }else say(objectNote,Theme.Muted,false);
  if(list.Count==0)return;
  var block=Block(new Thickness(12,8,12,8));
  foreach(FrameworkElement e in list){e.Margin=new Thickness(0,block.Children.Count==0?0:6,0,0);block.Children.Add(e);}
 }

 // ---- properties ----
 void Properties(){
  var item=ItemAt(selected);
  if(video==null){Head(Theme.CameraTrack,T.Camera);Notices();if(problem==null)Say(Block(new Thickness(12,8,12,8)),T.Reading,null,0);return;}
  if(item!=null)ObjectSide(item);
  else if(selected=="objects")ObjectsSide();
  else if(SurfaceAt(selected)!=null)SurfaceSide(SurfaceAt(selected));
  else if(selected=="surfaces")SurfacesSide();
  else if(PeoplePanel)PeopleSide();
  else if(selected=="depth")MapSide(depthMap);
  else if(selected=="normals")MapSide(normalMap);
  else CameraSide();
 }
 string Covering(int count,int[] range){return count<Length_(range)?T.PartialShort:range==null?T.WholeShort:T.RangeShort;}
 void CameraSide(){
  var tint=Tint("cam",Theme.CameraTrack);
  if(track==null)Head(tint,T.Camera,T.CameraUntracked,null,"cam");
  else{bool all=track.Count==Length_(track.Range);Head(tint,T.Camera,Covering(track.Count,track.Range),all?null:Theme.Warn,"cam");}
  Notices();
  if(track!=null&&state==State.Result){
   var result=Fold(T.ResultSection);
   int total=Length_(track.Range);
   Fact(result,T.Measured,string.Format(T.MeasuredValue,track.Count,total));
   if(!double.IsNaN(track.Error))Fact(result,T.PointError,string.Format(T.Culture,T.Pixels,(track.Error*video.Width/track.Width).ToString("0.0",T.Culture)));
   Fact(result,T.Lens,string.Format(T.LensValue,(track.F/Math.Max(track.Width,track.Height)*36).ToString("0",T.Culture),track.Measured?T.LensMeasured:T.LensAssumed));
   pointsText=Fact(result,T.PointsHere,track.PointsAt(frame).ToString());
   var covered=Covered(track.Range);
   var gaps=new List<string>();
   for(int i=covered[0];i<=covered[1];i++){
    if(track.Frames[i]!=null)continue;
    int j=i;while(j+1<=covered[1]&&track.Frames[j+1]==null)j++;
    gaps.Add(string.Format(T.GapValue,video.Times[i].ToString("0.0",T.Culture),video.End(j).ToString("0.0",T.Culture)));i=j;
   }
   if(gaps.Count>0)Fact(result,gaps.Count>1?T.Gaps:T.Gap,string.Join("\n",gaps.Take(3))+(gaps.Count>3?"\n"+string.Format(T.MoreGaps,gaps.Count-3):""),Theme.Warn);
   if(track.Rotation)Fact(result,T.Motion,T.RotationOnly);
   if(track.Crowded)Say(result,T.CrowdedWarning,Theme.Warn,6);
   CameraHere(Fold(T.CameraSection));
  }
  var facts=Fold(T.Video);
  Fact(facts,T.Resolution,video.Width+" × "+video.Height);Fact(facts,T.Rate,Rate(video.Fps));Fact(facts,T.Duration,Length(video.Length));
  // Where to start with objects, or the ones already chosen.
  if(items.Count==0)Chooser(Fold(T.Objects));
  else ObjectList(Fold(T.Objects));
  // Each tool works on its own: without a tracked camera, things are measured against the picture.
  if(track==null&&problem==null)Say(Block(new Thickness(12,8,12,10)),T.EachAlone,null,0);
 }

 // The two ways of choosing objects. While searching, the cancel is at the top of the panel.
 void Chooser(StackPanel to){
  Say(to,picking?T.ClickObject:T.NoObjectsYet,null,0);
  var find=Theme.Button(T.FindObjects);find.IsEnabled=detector==null&&export==null;find.Click+=(s,e)=>Find();find.Margin=new Thickness(0,8,0,0);to.Children.Add(find);
  var pick=Theme.Button(picking?T.CancelPick:T.PickObject);pick.IsEnabled=detector==null&&export==null;pick.Click+=(s,e)=>Pick(!picking);pick.Margin=new Thickness(0,6,0,0);to.Children.Add(pick);
 }
 // Every chosen object, tracked or not: a click selects it, the X takes it off.
 void ObjectList(StackPanel to){
  foreach(var i in items){
   var item=i;
   var row=new DockPanel{MinHeight=26};
   var drop=Theme.IconButton(Theme.Cross,T.RemoveObject+": "+item.Name,22,22,false,10);drop.IsEnabled=detector==null&&export==null;drop.Click+=(s,e)=>Remove(item);
   DockPanel.SetDock(drop,Dock.Right);row.Children.Add(drop);
   var at=Theme.Label(item.Result!=null?"":item.Kept!=null||item.Reshaped?T.TrackAgainNeeded:T.NotTrackedShort,11.5,item.Reshaped&&item.Result==null?Theme.Warn:Theme.Muted);
   at.Margin=new Thickness(6,0,4,0);at.TextWrapping=TextWrapping.NoWrap;DockPanel.SetDock(at,Dock.Right);row.Children.Add(at);
   var line=new DockPanel();
   var square=new Rectangle{Width=9,Height=9,Fill=ColorOf(item),Margin=new Thickness(0,0,8,0)};DockPanel.SetDock(square,Dock.Left);line.Children.Add(square);
   line.Children.Add(Theme.Line1(item.Name));
   var name=Theme.Flat(line,item.Name,item.Name);name.HorizontalContentAlignment=HorizontalAlignment.Stretch;name.Click+=(s,e)=>Select("obj:"+item.Id);
   if(selected=="obj:"+item.Id)name.Background=Theme.Row;
   row.Children.Add(name);to.Children.Add(row);
  }
 }
 // What the two object tools open.
 void ObjectsSide(){
  Head(Theme.Objects[0],T.Objects);
  Notices();
  Chooser(Fold(T.AddObjects));
  if(items.Count==0)return;
  ObjectList(Fold(T.ChosenObjects));
  var go=Theme.Button(Pending?T.TrackObjects:T.TrackAgainShort);go.IsEnabled=detector==null&&export==null;go.Click+=(s,e)=>TrackObjects();
  Actions(go);
 }

 void ObjectSide(Item item){
  bool free=detector==null&&export==null;
  var r=item.Result;
  var name=Theme.Box(item.Name,T.ObjectNameField+": "+item.Name);
  name.ToolTip=item.Name;
  name.TextChanged+=(s,e)=>{
   Rename(item,name.Text);name.ToolTip=item.Name;
   Layers();Refresh(true);
  };
  name.LostKeyboardFocus+=(s,e)=>{CommitPending();SaveNames();};
  name.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){FocusManager.SetFocusedElement(this,null);Focus();CommitPending();SaveNames();e.Handled=true;}};
  var range=objects==null?null:objects.Range;
  bool changed=r==null&&item.Reshaped;
  Head(ColorOf(item),name,changed?T.TrackAgainNeeded:r==null?T.NotTracked:r.Count==0?null:Covering(r.Count,range),changed?Theme.Warn:null,"obj:"+item.Id);
  Notices();
  var section=Fold(T.ObjectName);
  var row=new DockPanel{MinHeight=28};
  var label=Theme.Label(T.ShapeField,12,Theme.Muted);DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);
  var shape=Theme.Combo(T.ShapeField);shape.Width=130;shape.HorizontalAlignment=HorizontalAlignment.Right;shape.IsEnabled=free;
  foreach(var k in Shapes)shape.Items.Add(ShapeName(k));
  shape.SelectedIndex=Array.IndexOf(Shapes,item.Shape);
  shape.SelectionChanged+=(s,e)=>{
   var k=Shapes[Math.Max(0,shape.SelectedIndex)];
   if(k==item.Shape)return;
   Reshape(item,k);
   Dispatcher.BeginInvoke(new Action(()=>Go(state)));
  };
  row.Children.Add(shape);section.Children.Add(row);
  if(changed)Say(section,item.Kept!=null?string.Format(T.ShapeChanged,ShapeName(item.Kept.Shape)):T.ShapePending,Theme.Warn,6);
  if(r==null&&item.Shape=="other")Say(section,T.PickShape);
  if(Outside(item))Say(section,T.ObjectOutside,Theme.Warn);
  if(r!=null){
   var result=Fold(T.ResultSection);
   if(r.Count==0)Say(result,T.NotFollowed,Theme.Warn,0);
   else{
    Fact(result,T.Measured,string.Format(T.MeasuredValue,r.Count,Length_(range)));
    Fact(result,T.Distance,r.Distance=="measured"?T.DistanceMeasured:T.DistanceEstimated);
    Fact(result,T.Turn,r.Rotation=="full"?(r.Shape=="ball"?T.TurnRough:T.TurnMeasured):r.Rotation=="axis"?T.TurnTilt:T.TurnNone);
   }
  }
  var go=Theme.Button(Pending?T.TrackObjects:T.TrackAgainShort);go.IsEnabled=free;go.Click+=(s,e)=>TrackObjects();
  var drop=Theme.Button(T.RemoveObject,T.RemoveObject+": "+item.Name);drop.IsEnabled=free;drop.Click+=(s,e)=>Remove(item);
  Actions(go,drop);
  if(items.Count>1)ObjectList(Fold(T.ChosenObjects));
 }

 void PeopleSide(){
  Head(Tint("people",Theme.PeopleTrack),T.People,people==null?T.NotTracked:null,null,"people");
  Notices();
  var what=Fold(T.WhatToFollow);
  var go=Theme.Button(T.TrackPeople);
  Action able=()=>go.IsEnabled=detector==null&&export==null&&(face.IsChecked==true||hands.IsChecked==true||bodies.IsChecked==true);
  foreach(var c in new[]{face,hands,bodies}){
   var parent=c.Parent as Panel;if(parent!=null)parent.Children.Remove(c);
   c.HorizontalAlignment=HorizontalAlignment.Left;c.Click-=PartsChanged;c.Click+=PartsChanged;what.Children.Add(c);
  }
  able();go.Click+=(s,e)=>TrackPeople();
  Actions(go);
  if(people==null)return;
  var found_=Fold(T.PartsFound);
  foreach(var p in people.Parts){
   var part=p;
   var on=Theme.Check(part.Title);on.IsChecked=part.On;on.ToolTip=T.PartSwitch;on.IsEnabled=export==null;
   on.Click+=(s,e)=>SetPart(part,on.IsChecked==true);
   found_.Children.Add(on);
   var line=Theme.Label(string.Format(T.PartSummary,part.Count,Length_(people.Range)),11.5,Theme.Muted);line.Margin=new Thickness(20,0,0,6);found_.Children.Add(line);
  }
 }
 void SetPart(Part part,bool on){
  Record(string.Format(on?T.StepOn:T.StepOff,part.Title),()=>{
   part.On=on;saved=exportError=null;
   if(on)project.PartsOff.Remove(part.Id);else project.PartsOff.Add(part.Id);
  });
  Changed();DrawPanel();Refresh(true);
 }
 void PartsChanged(object sender,RoutedEventArgs e){DrawPanel();}

 // Depth and normals: the same panel, with a line on what normals are for and a choice of quality for depth.
 void MapSide(Map m){
  var made=m.Made;
  Head(Tint(m.Key,m.Color),m.Title,made==null?null:made.Count<video.Count?T.RangeShort:T.WholeShort,null,m.Key);
  Notices();
  bool free=detector==null&&export==null;
  if(m.Normals)Say(Block(new Thickness(12,8,12,10)),T.NormalsAbout,null,0);
  var quality=m.Normals?null:Fold(T.Quality);
  if(quality!=null)foreach(var q in new[]{new[]{"rapida",T.QualityFast,T.QualityFastNote},new[]{"alta",T.QualityHigh,T.QualityHighNote}}){
   var key=q[0];
   var text=new StackPanel{Margin=new Thickness(0,1,0,1)};text.Children.Add(Theme.Label(q[1]));text.Children.Add(Theme.Label(q[2],11.5,Theme.Muted));
   var radio=Theme.Radio(text,q[1]+": "+q[2],"quality",depthQuality==key);radio.IsEnabled=free;radio.MinHeight=34;
   radio.Checked+=(s,e)=>depthQuality=key;
   quality.Children.Add(radio);
  }
  if(made!=null){
   var result=Fold(T.ResultSection);
   Fact(result,T.Frames,made.Count.ToString());Fact(result,T.FormatLabel,"ProRes 4444 (.mov)");
   Say(result,m.Normals?T.NormalsOnlyAfter:T.DepthOnlyAfter,null,4);
  }
  var missing=m.Missing;bool there=missing.Length==0;
  // One download for all that is missing, its size said on the button.
  var get=there?null:m.Normals?string.Format(T.GetNormalsModel,Model.Megabytes(missing.Sum(x=>x.Size))):T.GetDepthModel;
  var go=Theme.Button(get??(made!=null?T.MakeAgain:m.Normals?T.MakeNormals:T.MakeDepth));go.IsEnabled=free;
  go.Click+=(s,e)=>{if(m.Missing.Length==0)MakeMap(m);else DownloadModels(m);};
  if(made==null)Actions(go);
  else{
   var path=made.File;
   var folder=Theme.Button(T.ShowInFolder);folder.ToolTip=path;folder.Click+=(s,e)=>Process.Start("explorer.exe","/select,"+Child.Quote(path));
   Actions(go,folder);
  }
  if(!there){var note=Theme.Label(T.DepthModelNote,12,Theme.Muted);note.Margin=new Thickness(12,0,12,10);body.Children.Add(note);}
 }

 // ---- export ----
 static string Listed(IList<string> list){
  return list.Count<2?string.Join("",list):string.Join(", ",list.Take(list.Count-1))+T.And+list[list.Count-1];
 }
 CheckBox Goes(StackPanel to,string text,bool on,bool enabled,Action<bool> set){
  var box=Theme.Check(text);box.IsChecked=on&&enabled;box.IsEnabled=enabled&&export==null;box.ToolTip=text;
  box.Click+=(s,e)=>{set(box.IsChecked==true);saved=exportError=null;DrawPanel();};
  to.Children.Add(box);return box;
 }
 void ExportSide(){
  Notices();
  var to=Fold(T.Destination);
  var kinds=new[]{T.AfterEffects,T.Blender,T.FusionFull};
  for(int i=0;i<kinds.Length;i++){
   int k=i;
   var line=new DockPanel();var end=Theme.Label(Kinds_[i],12,Theme.Muted);DockPanel.SetDock(end,Dock.Right);line.Children.Add(end);line.Children.Add(Theme.Line1(kinds[i]));
   var radio=Theme.Radio(line,kinds[i],"destination",destination==i);radio.MinHeight=24;radio.IsEnabled=export==null;
   radio.Checked+=(s,e)=>{destination=k;saved=exportError=null;Dispatcher.BeginInvoke(new Action(DrawPanel));};
   to.Children.Add(radio);
  }
  var with=Fold(T.GoesAlong);
  if(video!=null){
   // The camera always goes: a line that says so, not a switch.
   if(track!=null){
    var camera=Theme.Label(saved!=null?string.Format(T.CameraNulls,nulls):T.ExportCaption);camera.MinHeight=22;with.Children.Add(camera);
   }else if(Measured)Say(with,T.StillCaption,null,0);
   var followed=Followed;
   var flat=Tracked_;
   if(flat.Count>0){
    Goes(with,flat.Count>3?string.Format(T.NSurfaces,flat.Count):Listed(flat.Select(s=>s.Name).ToList()),sendSurfaces,destination==0,v=>sendSurfaces=v);
    if(destination!=0)Say(with,T.SurfaceOnlyAfter);
    else if(sendSurfaces&&flat.Any(s=>s.Stale))Say(with,T.SurfaceStale,Theme.Warn,6);
   }
   if(followed.Count>0)Goes(with,followed.Count>3?string.Format(T.NObjects,followed.Count):Listed(followed.Select(i=>i.Name).ToList()),sendObjects,true,v=>sendObjects=v);
   if(ChosenParts.Count>0)Goes(with,T.People,sendPeople,true,v=>sendPeople=v);
   foreach(var m in Maps){var map=m;if(m.Made!=null)Goes(with,m.Normals?T.NormalsMapItem:T.DepthMapItem,m.Send,destination==0,v=>map.Send=v);}
   if(HasMesh){
    var old=wireframe.Parent as Panel;if(old!=null)old.Children.Remove(wireframe);
    wireframe.IsEnabled=destination==0&&sendObjects&&export==null;wireframe.IsChecked=Prefs.Wireframe&&destination==0&&sendObjects;wireframe.ToolTip=T.WireframeHint;
    with.Children.Add(wireframe);
    if(destination!=0)Say(with,T.WireframeWhere);
   }
   if(depth!=null&&destination!=0)Say(with,T.DepthOnlyAfter);
   if(normals!=null&&destination!=0)Say(with,T.NormalsOnlyAfter);
   if(items.Any(i=>i.Result==null))Say(with,T.PendingNotExported,Theme.Warn,6);
  }
  if(!CanSend){Say(with,T.NothingToExport,null,4);return;}
  var file=Fold(T.FileSection);
  var path=saved??Suggested(Kinds_[destination]);
  var shownPath=Theme.Label(path,12);
  file.Children.Add(new Border{Background=Theme.Field,Padding=new Thickness(7,5,7,5),Child=shownPath,ToolTip=path});
  Say(file,destination==1?T.RunInBlender:destination==2?T.RunInFusion:T.RunInAfter,null,6);
  if(exportError!=null)Say(file,exportError,Theme.Warn,6);
  if(saved!=null){
   Say(file,string.Format(T.SavedScript,Path.GetFileName(saved)),Theme.Text,6);
   var done=saved;
   var folder=Theme.Button(T.OpenFolder);folder.Margin=new Thickness(0,6,0,0);folder.HorizontalAlignment=HorizontalAlignment.Left;
   folder.Click+=(s,e)=>Process.Start("explorer.exe","/select,"+Child.Quote(done));
   file.Children.Add(folder);
  }
 }

 // ---- the two buttons at the bottom ----
 void Footer(){
  var camera=Theme.Button(track==null?T.Track:T.TrackAgain,null,28);
  camera.IsEnabled=video!=null&&export==null&&detector==null;camera.Click+=(s,e)=>Analyze();camera.MinWidth=134;
  var send=Theme.Button(export!=null?T.Exporting:T.ExportMenu,null,28,true);
  send.IsEnabled=export==null&&(exportTab?CanSend:video!=null&&(Measured||depth!=null||normals!=null));
  send.Click+=(s,e)=>{if(!exportTab){exportTab=true;DrawPanel();}else ChooseScript(Kinds_[destination]);};
  var grid=new Grid{Margin=new Thickness(12,10,12,10)};
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});grid.ColumnDefinitions.Add(new ColumnDefinition());
  send.Margin=new Thickness(6,0,0,0);Grid.SetColumn(send,1);grid.Children.Add(camera);grid.Children.Add(send);
  footer.Children.Add(grid);
 }

 // ---- while something runs ----
 void JobSide(){
  string title,cancelText;Action stop;
  if(state==State.Analyzing){
   Head(Theme.CameraTrack,T.Camera);title=T.Analyzing;cancelText=T.Cancel;
   stop=()=>{if(analysis!=null)analysis.Kill();};
  }else if(state==State.Tracking){
   Head(Theme.Objects[0],T.Objects);title=T.TrackingTitle;cancelText=T.CancelObjects;
   stop=()=>{if(tracker!=null)tracker.Kill();};
  }else{
   if(selected=="people")Head(Theme.PeopleTrack,T.People);else if(selected=="surfaces")Head(Theme.Surfaces[0],T.Surfaces);else if(selected=="normals")Head(Theme.NormalsTrack,T.Normals);else Head(Theme.DepthTrack,T.Depth);
   title=jobTitle;cancelText=jobCancel;
   stop=()=>{if(jobStop!=null)jobStop();};
  }
  var block=Block(new Thickness(12));
  var top=new DockPanel();
  percent=Theme.Label("",12,null,true);DockPanel.SetDock(percent,Dock.Right);top.Children.Add(percent);
  top.Children.Add(Theme.Label(title,12,null,true));block.Children.Add(top);
  bar=Theme.Bar();bar.Margin=new Thickness(0,10,0,0);block.Children.Add(bar);
  var parent=jobSteps.Parent as Panel;if(parent!=null)parent.Children.Remove(jobSteps);
  block.Children.Add(jobSteps);
  var cancel=Theme.Button(cancelText,null,28);
  cancel.Click+=(s,e)=>{cancel.IsEnabled=false;((TextBlock)cancel.Content).Text=T.Canceling;stop();};
  cancel.Margin=new Thickness(12,10,12,10);footer.Children.Add(cancel);
  if(state==State.Analyzing)ShowProgress();else if(state==State.Tracking)ShowTracking();else ShowJob();
 }
 // One line of the job: what is done, what runs now, what comes later.
 void Step_(string name,string value,bool now){
  var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
  var at=Theme.Label(value,12,now?Theme.White:Theme.Muted);at.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(at,Dock.Right);row.Children.Add(at);
  row.Children.Add(Theme.Label(name,12,now?Theme.White:Theme.Muted));
  jobSteps.Children.Add(row);
 }
 // A percentage only where each frame is counted. The other steps have no measure, so none is made up.
 void ShowProgress(){
  if(bar==null||video==null||state!=State.Analyzing)return;
  bool counted=step==1&&liveFrame>=0;
  bar.IsIndeterminate=!counted;
  int done=Math.Max(1,liveFrame-rangeA+1),all=rangeB-rangeA+1;
  if(counted)bar.Value=Math.Min(100,done*100/all);
  percent.Text=counted?(int)bar.Value+"%":string.Format(T.StepOf,step+1,4);
  jobSteps.Children.Clear();
  string[] names_={T.StepRead,T.StepFollow,T.StepLens,T.StepBuild};
  for(int i=0;i<names_.Length;i++)Step_(names_[i],i<step?T.StepDone:i==step&&counted?string.Format(T.StepFrame,Math.Min(done,all),all):i==step?"…":"",i==step);
 }
}
