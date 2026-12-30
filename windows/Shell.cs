using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
// Around the picture: title bar and menus, tools, viewer tabs, transport, timeline layers and status bar.
public partial class Studio {
 // What the panel is about: "cam", "obj:id", "people", "part:id", "depth" or "normals".
 string selected="cam";
 bool exportTab,peopleOpen;
 // Layers hidden in the preview only. Camera and people use the switches over the picture.
 readonly HashSet<string> hidden=new HashSet<string>();
 readonly CheckBox names=Theme.Check(T.NamesSwitch);
 readonly Menu menu=new Menu{Background=Brushes.Transparent,Focusable=false};
 readonly TextBlock caption=new TextBlock{FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,IsHitTestVisible=false};
 readonly TextBlock time=Theme.Label("",16,Theme.Accent),frameText=Theme.Label("",12,Theme.Muted),rangeText=Theme.Label("",12,Theme.Muted),statusLeft=Theme.Line1("",11.5,Theme.Muted),statusRight=Theme.Label("",11.5,Theme.Muted);
 Button home,previous,play,next,toFirst,toLast,markIn,markOut,wholeVideo,toolPick,toolFind,toolPeople,toolDepth,toolNormals,videoTab,mapTab,normalsTab,loopButton,toolSurface;
 // Playback starts over at the end; with a range marked, over the range only.
 bool looping=Prefs.Loop;
 // Colors chosen for layers, by layer key, as "#rrggbb".
 readonly Dictionary<string,string> colors=new Dictionary<string,string>();
 FrameworkElement logo,scenePane;
 Button through;

 // ---- title bar ----
 UIElement TitleBar(){
  var bar=new Grid{Background=Theme.Header};
  bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});bar.ColumnDefinitions.Add(new ColumnDefinition());bar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var left=new StackPanel{Orientation=Orientation.Horizontal};
  home=Theme.Flat(Theme.Icon(Theme.House,16,Theme.Text),T.Home,T.Home,true);home.Width=40;home.Click+=(s,e)=>Home();left.Children.Add(home);
  var brand=new StackPanel{Orientation=Orientation.Horizontal};
  var mark=Theme.Mark(16);mark.Width=40;brand.Children.Add(mark);brand.Children.Add(Theme.Label(T.App));
  left.Children.Add(logo=brand);
  AddMenu(T.FileMenu,FileItems);AddMenu(T.EditMenu,EditItems);AddMenu(T.ViewMenu,ViewItems);AddMenu(T.TrackMenu,TrackItems);AddMenu(T.ExportMenu,ExportItems);AddMenu(T.Help,HelpItems);
  left.Children.Add(menu);
  var buttons=new StackPanel{Orientation=Orientation.Horizontal};
  var minimize=Theme.WindowButton(T.Minimize,Theme.Minimize);var close=Theme.WindowButton(T.Close,Theme.Cross);
  minimize.Click+=(s,e)=>WindowState=WindowState.Minimized;
  maximize.Click+=(s,e)=>ToggleMaximize();
  close.Click+=(s,e)=>Close();
  buttons.Children.Add(minimize);buttons.Children.Add(maximize);buttons.Children.Add(close);
  foreach(var b in new UIElement[]{home,menu,minimize,maximize,close})WindowChrome.SetIsHitTestVisibleInChrome((IInputElement)b,true);
  Grid.SetColumn(buttons,2);bar.Children.Add(left);bar.Children.Add(buttons);
  // Centered on the window, and kept clear of the menus.
  Grid.SetColumnSpan(caption,3);bar.Children.Add(caption);
  SizeChangedEventHandler fit=(s,e)=>caption.MaxWidth=Math.Max(0,bar.ActualWidth-2*Math.Max(left.ActualWidth,buttons.ActualWidth)-24);
  bar.SizeChanged+=fit;left.SizeChanged+=fit;
  return bar;
 }
 void UpdateTitle(){
  caption.Inlines.Clear();
  if(state==State.Start||videoPath==null){Title=T.App;return;}
  string name=System.IO.Path.GetFileName(project!=null?project.File:videoPath);
  bool unsaved=dirty||saveError!=null||Unsaved||ShapeUnsaved;
  caption.Inlines.Add(new Run((unsaved?"* ":"")+name){Foreground=Theme.Muted});
  caption.Inlines.Add(new Run(" — "+T.App){Foreground=Theme.Text});
  Title=name+" - "+T.App;
 }

 // ---- menus ----
 // Filled each time it opens, with what can be done at that moment.
 void AddMenu(string title,Action<ItemsControl> fill){
  var top=new MenuItem{Header=title,Style=(Style)FindResource("Top")};
  top.Items.Add(new MenuItem());
  top.SubmenuOpened+=(s,e)=>{if(e.OriginalSource!=top)return;top.Items.Clear();fill(top);};
  menu.Items.Add(top);
 }
 // The action runs after the menu closed, so a dialog does not open under it.
 MenuItem Entry(ItemsControl to,string title,Action act,bool enabled=true,string keys=""){
  var item=new MenuItem{Header=title,InputGestureText=keys,IsEnabled=enabled};
  item.Click+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{ShowManual(false);act();}));
  to.Items.Add(item);return item;
 }
 void Switch(ItemsControl to,string title,bool on,bool enabled,Action act){
  var item=Entry(to,title,act,enabled);item.IsCheckable=true;item.IsChecked=on;
 }
 static void Separate(ItemsControl to){to.Items.Add(new Separator());}
 void FileItems(ItemsControl to){
  Entry(to,T.OpenDots,Choose,!Busy,"Ctrl+O");
  Entry(to,T.SaveProject,SaveKey,video!=null&&(project!=null||!Busy),"Ctrl+S");
  Entry(to,T.SaveProjectAs,()=>SaveAs(),video!=null&&!Busy);
  Separate(to);
  Entry(to,T.Home,Home,state!=State.Start);
  Entry(to,T.Exit,Close,true,"Alt+F4");
 }
 void ViewItems(ItemsControl to){
  bool overlay=!ShowingMap&&!ShowingScene,solids=!ShowingMap;
  Switch(to,T.Points,dots.IsChecked==true,overlay&&dots.Visibility==Visibility.Visible,()=>Flip(dots));
  Switch(to,T.Trails,trails.IsChecked==true,overlay&&trails.Visibility==Visibility.Visible&&trails.IsEnabled,()=>Flip(trails));
  Switch(to,T.Mesh,mesh.IsChecked==true,solids&&mesh.Visibility==Visibility.Visible,()=>Flip(mesh));
  Switch(to,T.People,skeletons.IsChecked==true,overlay&&skeletons.Visibility==Visibility.Visible,()=>Flip(skeletons));
  Switch(to,T.NamesSwitch,names.IsChecked==true,solids&&names.Visibility==Visibility.Visible,()=>Flip(names));
  Separate(to);
  Switch(to,T.Video,!ShowingMap&&!ShowingScene,video!=null,()=>View(null));
  foreach(var m in Maps){var map=m;Switch(to,m.Title,ShowingMap&&viewed==m,m.Made!=null&&!hidden.Contains(m.Key),()=>View(map));}
  Switch(to,T.SceneTab,ShowingScene,track!=null&&!Working,ViewScene);
  Separate(to);
  Entry(to,T.FitWindow,FitView,video!=null,"Shift+/");
  Entry(to,T.FullSize,FullView,video!=null&&!ShowingScene);
 }
 void Flip(CheckBox box){box.IsChecked=box.IsChecked!=true;Layers();Refresh(true);}
 void View(Map map){viewed=map;sceneTab=false;Chrome();Refresh(true);}
 bool Free{get{return video!=null&&!Busy&&detector==null;}}
 void TrackItems(ItemsControl to){
  // Only the items that say "track" start something; the others open their options in the panel.
  Entry(to,T.Track,Analyze,Free);
  Entry(to,detector!=null?T.CancelSearch:T.FindObjects,()=>{if(detector!=null)Find();else OpenFind();},video!=null&&export==null&&!Working);
  Entry(to,picking?T.CancelPick:T.PickObject,()=>Pick(!picking),Free&&!Working);
  Entry(to,T.TrackObjects,TrackObjects,Free&&items.Count>0);
  Entry(to,T.SurfaceTool,OpenSurfaces,video!=null&&!Working);
  Entry(to,T.People,()=>Select("people"),video!=null);
  Entry(to,T.Depth,()=>Select("depth"),video!=null);
  Entry(to,T.Normals,()=>Select("normals"),video!=null);
  Separate(to);
  Entry(to,T.MarkIn,()=>Mark(true),video!=null&&!Working,"I");
  Entry(to,T.MarkOut,()=>Mark(false),video!=null&&!Working,"O");
  Entry(to,T.WholeVideo,()=>SetRange(0,video.Count-1,true),Ranged&&!Working);
 }
 void ExportItems(ItemsControl to){
  var kinds=new[]{T.AfterEffects,T.Blender,T.FusionFull};
  for(int i=0;i<kinds.Length;i++){
   int k=i;
   Entry(to,kinds[i],()=>{destination=k;exportTab=true;DrawPanel();},video!=null&&!Working);
  }
 }
 static MenuItem Sub(ItemsControl to,string title){var item=new MenuItem{Header=title};to.Items.Add(item);return item;}
 void HelpItems(ItemsControl to){
  Entry(to,T.HowTo,()=>ShowManual(true),true,"F1");
  Separate(to);
  var language=Sub(to,T.Language);
  foreach(var l in new[]{new[]{"pt",T.Portuguese},new[]{"en",T.English}}){
   var code=l[0];bool on=code==(T.En?"en":"pt");
   Switch(language,l[1],on,on||CanRestart,()=>ChangeLanguage(code));
  }
  LicenseItems(Sub(to,T.Licenses));
  SupportItems(Sub(to,T.SupportMenu));
 }
 void LicenseItems(ItemsControl to){
  var files=new[]{new[]{T.LicenseApp,"LICENSE"},new[]{T.LicenseFfmpeg,"FFmpeg-LGPL.txt"},new[]{T.LicenseNode,"Node-LICENSE"},new[]{T.LicenseOpenCv,"OpenCV-JS-LICENSE"},new[]{T.LicenseLlvm,"LLVM-MinGW.txt"}};
  foreach(var f in files){var file=f[1];Entry(to,f[0],()=>Notepad(file));}
 }
 void SupportItems(ItemsControl to){
  Entry(to,T.Support,()=>Web("https://github.com/davisoare55/mov-to-3d#support"));
  Entry(to,T.Letr,()=>Web("https://apps.apple.com/app/id6771157732"));
 }

 // ---- tools ----
 Button Tool(StackPanel to,string icon,string name,Action act){
  var b=Theme.Flat(Theme.Icon(icon,17,Theme.Idle),name,name);b.Width=b.Height=30;b.Margin=new Thickness(0,0,0,2);
  b.Click+=(s,e)=>act();ToolTipService.SetPlacement(b,System.Windows.Controls.Primitives.PlacementMode.Right);to.Children.Add(b);return b;
 }
 static Border Rule(){return new Border{Width=20,Height=1,Background=Theme.Rule,Margin=new Thickness(0,4,0,6)};}
 UIElement Tools(){
  var column=new StackPanel{Margin=new Thickness(0,5,0,0)};
  // A tool only opens its options in the panel; nothing runs before a button there.
  toolSelect=Tool(column,Theme.Select,T.SelectTool,()=>UseTool(0));
  toolHand=Tool(column,Theme.Hand,T.HandTool,()=>UseTool(1));
  toolZoom=Tool(column,Theme.Lens,T.ZoomTool,()=>UseTool(2));
  column.Children.Add(Rule());
  toolPick=Tool(column,Theme.Pick,T.PickObject,()=>Pick(!picking));
  toolFind=Tool(column,Theme.Cube,T.FindObjects,OpenFind);
  toolSurface=Tool(column,Theme.Quad,T.SurfaceTool,OpenSurfaces);
  column.Children.Add(Rule());
  toolPeople=Tool(column,Theme.Person,T.PeopleTool,()=>{tool=screen.Tool=0;Select("people");});
  toolDepth=Tool(column,Theme.DepthIcon,T.DepthTool,()=>{tool=screen.Tool=0;Select("depth");});
  toolNormals=Tool(column,Theme.NormalsIcon,T.NormalsTool,()=>{tool=screen.Tool=0;Select("normals");});
  return new Border{Background=Theme.Panel,Child=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,Focusable=false,Content=column}};
 }
 static void Lit(Button b,bool on,string name=null){
  b.Background=on?Theme.Active:Brushes.Transparent;
  var path=(System.Windows.Shapes.Path)((Canvas)((Viewbox)b.Content).Child).Children[0];
  path.Stroke=on?Theme.White:Theme.Idle;
  if(name!=null){b.ToolTip=name;AutomationProperties.SetName(b,name);}
 }
 bool PeoplePanel{get{return selected=="people"||selected.StartsWith("part:");}}
 bool ToolPanel{get{return selected=="objects"||selected=="depth"||selected=="normals"||PeoplePanel||SurfacePanel;}}
 void OpenFind(){if(picking)Pick(false);tool=screen.Tool=0;Select("objects");}
 // The button of the panel: starts the search, or stops it.
 void Find(){
  if(video==null||Working||export!=null)return;
  if(detector!=null){detector.Kill();objectNote=null;DrawPanel();}else{picking=false;screen.Cursor=null;selected="objects";exportTab=false;Detect(null);}
 }

 // ---- the viewer ----
 Button Tab(string text,Action act){
  var b=Theme.Flat(new TextBlock{Text=text,Margin=new Thickness(12,0,12,0)},text,null,true);
  b.BorderBrush=Theme.Line;b.BorderThickness=new Thickness(0,0,1,0);b.Click+=(s,e)=>act();return b;
 }
 static void Picked(Button tab,bool on){tab.Background=on?Theme.Row:Brushes.Transparent;tab.Foreground=on?Theme.White:Theme.Idle;}
 UIElement Viewer(){
  var grid=new Grid{Background=Theme.Back};
  foreach(var h in new[]{28.0,1,0,1,34})grid.RowDefinitions.Add(new RowDefinition{Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
  var tabs=new DockPanel{Background=Theme.Panel};
  videoTab=Tab(T.Video,()=>View(null));mapTab=Tab(T.Depth,()=>View(depthMap));normalsTab=Tab(T.Normals,()=>View(normalMap));
  sceneButton=Tab(T.SceneTab,ViewScene);ToolTipService.SetShowOnDisabled(sceneButton,true);
  tabs.Children.Add(videoTab);tabs.Children.Add(mapTab);tabs.Children.Add(normalsTab);tabs.Children.Add(sceneButton);
  var switches=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,12,0)};
  foreach(var c in new[]{dots,trails,mesh,skeletons,names}){c.Margin=new Thickness(14,0,0,0);switches.Children.Add(c);}
  tabs.Children.Add(switches);
  grid.Children.Add(tabs);
  Place(grid,new Border{Background=Theme.Line},1,0);
  screen.Margin=new Thickness(0);
  Place(grid,screen,2,0);
  screen.AltZoomed=()=>altZoomed=true;
  // The 3D scene takes the place of the picture, with its own two buttons.
  var space=new Grid();space.Children.Add(scene);
  var over=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,10,8)};
  var fit=Theme.Button(T.FitScene,null,24);fit.ToolTip=T.SceneHint;fit.Click+=(s,e)=>scene.Frame();over.Children.Add(fit);
  through=Theme.Button(T.ThroughCamera,null,24);through.Margin=new Thickness(6,0,0,0);through.Click+=(s,e)=>{scene.ThroughCamera=!scene.ThroughCamera;Chrome();scene.InvalidateVisual();};over.Children.Add(through);
  space.Children.Add(over);scenePane=space;space.Visibility=Visibility.Collapsed;
  Place(grid,space,2,0);
  Place(grid,new Border{Background=Theme.Line},3,0);
  Place(grid,new Border{Background=Theme.Panel,Padding=new Thickness(12,0,12,0),Child=Transport()},4,0);
  return grid;
 }
 Button Move(StackPanel to,string icon,string name,Action act,bool filled){
  var b=Theme.IconButton(icon,name,28,26,filled);b.Click+=(s,e)=>act();to.Children.Add(b);return b;
 }
 UIElement Transport(){
  var row=new Centered();
  var left=new StackPanel{Orientation=Orientation.Horizontal};
  frameText.Margin=new Thickness(12,1,0,0);time.TextWrapping=frameText.TextWrapping=TextWrapping.NoWrap;left.Children.Add(time);left.Children.Add(frameText);
  var middle=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  toFirst=Move(middle,Theme.First,T.ToStartFrame,()=>Step(-video.Count),true);
  previous=Move(middle,Theme.Previous,T.Previous,()=>Step(-1),true);
  play=Move(middle,Theme.Play,T.Play,()=>Play(!playing),true);
  next=Move(middle,Theme.Next,T.Next,()=>Step(1),true);
  toLast=Move(middle,Theme.Last,T.ToEndFrame,()=>Step(video.Count),true);
  loopButton=Move(middle,Theme.Loop,looping?T.LoopOn:T.LoopOff,()=>{looping=!looping;Prefs.Loop=looping;Lit(loopButton,looping,looping?T.LoopOn:T.LoopOff);},false);
  loopButton.Margin=new Thickness(8,0,0,0);
  var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  rangeText.TextWrapping=TextWrapping.NoWrap;rangeText.Margin=new Thickness(0,0,8,0);right.Children.Add(rangeText);
  wholeVideo=Theme.Button(T.WholeVideo,null,22);wholeVideo.ToolTip=T.WholeVideoHint;wholeVideo.Margin=new Thickness(0,0,6,0);wholeVideo.Padding=new Thickness(7,0,7,0);
  wholeVideo.Click+=(s,e)=>SetRange(0,video.Count-1,true);right.Children.Add(wholeVideo);
  markIn=Move(right,Theme.MarkIn,T.HandleStart,()=>Mark(true),false);
  markOut=Move(right,Theme.MarkOut,T.HandleEnd,()=>Mark(false),false);
  row.Children.Add(left);row.Children.Add(middle);row.Children.Add(right);
  return row;
 }
 void ShowTime(){
  if(video==null){time.Text=frameText.Text="";return;}
  time.Text=video.Stamp(frame,constant);
  frameText.Text=string.Format(T.FrameOf,frame+1,video.Count);
 }

 UIElement Work(){
  foreach(var w in new[]{38.0,1,0,1,304})work.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
  work.RowDefinitions.Add(new RowDefinition());work.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1)});work.RowDefinitions.Add(new RowDefinition{Height=new GridLength(232)});
  Place(work,Tools(),0,0);
  Place(work,Viewer(),0,2);
  Place(work,SidePanel(),0,4);
  Grid.SetColumnSpan(timeline,5);Place(work,timeline,2,0);
  // In a low window the picture and the panel keep most of the room.
  work.SizeChanged+=(s,e)=>work.RowDefinitions[2].Height=new GridLength(work.ActualHeight>=720?232:Math.Max(150,Math.Round(work.ActualHeight*.31)));
  return work;
 }

 // ---- the state of what is around the picture ----
 void Chrome(){
  bool start_=state==State.Start,ready=video!=null&&!Working;
  home.Visibility=start_?Visibility.Collapsed:Visibility.Visible;
  logo.Visibility=start_?Visibility.Visible:Visibility.Collapsed;
  // Without a project only File (the first) and Help (the last) have something to do.
  for(int i=1;i<menu.Items.Count-1;i++)((MenuItem)menu.Items[i]).IsEnabled=!start_;
  UpdateTitle();Status_();
  if(start_)return;
  previous.IsEnabled=play.IsEnabled=next.IsEnabled=toFirst.IsEnabled=toLast.IsEnabled=markIn.IsEnabled=markOut.IsEnabled=ready;
  if(!SurfacePanel){placing=false;placed.Clear();}
  // With the surfaces open the view goes farther than the fit, for corners outside the picture.
  screen.Zoom.Least=SurfacePanel?.4:1;
  if(!SurfacePanel&&screen.Zoom.Level>0&&screen.Zoom.Level<screen.Zoom.Fit)screen.Zoom.Reset();
  screen.Picking=picking||placing;screen.Tool=tool;screen.ShowCursor();
  Lit(toolSurface,!picking&&SurfacePanel);
  Lit(toolSelect,tool==0&&!picking&&!ToolPanel);Lit(toolHand,tool==1);Lit(toolZoom,tool==2);
  toolHand.IsEnabled=toolZoom.IsEnabled=video!=null&&!ShowingScene;
  Lit(toolPick,picking,picking?T.CancelPick:T.PickObject);
  Lit(toolFind,!picking&&selected=="objects");
  Lit(toolPeople,!picking&&PeoplePanel);Lit(toolDepth,!picking&&selected=="depth");Lit(toolNormals,!picking&&selected=="normals");
  Lit(loopButton,looping,looping?T.LoopOn:T.LoopOff);loopButton.IsEnabled=ready;
  toolPick.IsEnabled=Free&&!Working&&export==null;
  toolFind.IsEnabled=toolPeople.IsEnabled=toolDepth.IsEnabled=toolNormals.IsEnabled=toolSurface.IsEnabled=video!=null;
  mapTab.Visibility=depth!=null?Visibility.Visible:Visibility.Collapsed;
  normalsTab.Visibility=normals!=null?Visibility.Visible:Visibility.Collapsed;
  mapTab.IsEnabled=!hidden.Contains("depth");normalsTab.IsEnabled=!hidden.Contains("normals");
  sceneButton.IsEnabled=track!=null&&state!=State.Analyzing;sceneButton.ToolTip=track==null?T.SceneNeeds:null;
  Picked(videoTab,!ShowingMap&&!ShowingScene);Picked(mapTab,ShowingMap&&viewed==depthMap);Picked(normalsTab,ShowingMap&&viewed==normalMap);Picked(sceneButton,ShowingScene);
  screen.Visibility=ShowingScene?Visibility.Collapsed:Visibility.Visible;
  scenePane.Visibility=ShowingScene?Visibility.Visible:Visibility.Collapsed;
  through.Background=scene.ThroughCamera?Theme.Active:Theme.Fill;
  // A switch is there when there is something it switches.
  bool over=!ShowingMap&&(state==State.Result||state==State.Ready);
  Func<bool,Visibility> shownIf=on=>on?Visibility.Visible:Visibility.Collapsed;
  dots.Visibility=shownIf(!ShowingMap&&(state==State.Result&&track!=null||state==State.Analyzing));
  trails.Visibility=shownIf(!ShowingMap&&!ShowingScene&&state==State.Result&&track!=null);
  trails.IsEnabled=track!=null&&track.Trails!=null;
  trails.ToolTip=trails.IsEnabled?T.TrailsHint:T.TrailsMissing;
  mesh.Visibility=shownIf(over&&state==State.Result&&items.Any(i=>i.Result!=null));
  skeletons.Visibility=shownIf(over&&!ShowingScene&&state==State.Result&&people!=null);
  names.Visibility=shownIf(over&&(items.Count>0||found!=null||surfaces.Count>0));
 }

 // ---- timeline ----
 string Count(bool[] measured,int total){return measured==null?T.NotTrackedShort:string.Format(T.MeasuredValue,measured.Count(f=>f),total);}
 bool[] Seen(IList<Part> parts){var r=new bool[video.Count];for(int i=0;i<r.Length;i++)r[i]=parts.Any(p=>p.Frames[i]!=null);return r;}
 void Layers(){
  if(video==null||state==State.Start){timeline.Set(null,new List<Layer>(),null,0,0);return;}
  // A layer is there once it was tracked, or while it is being tracked.
  var list=new List<Layer>();
  if(track!=null||state==State.Analyzing){
   var camera=Filled();
   var used=state==State.Analyzing||track==null||!track.Frames.Any(p=>p!=null&&p.Inliers>0)?null:Array.ConvertAll(track.Frames,p=>p==null?0:p.Inliers);
   list.Add(new Layer{Key="cam",Used=used,Name=T.Camera,Color=Tint("cam",Theme.CameraTrack),Height=44,Filled=camera,Hidden=dots.IsChecked!=true,CanHide=track!=null,
    Count=state==State.Analyzing?Count(camera,Length_(Ranged?new[]{rangeA,rangeB}:null)):string.Format(T.MeasuredValue,track.Count,Length_(track.Range))});
  }
  foreach(var item in items){
   var r=item.Result;var key="obj:"+item.Id;
   if(r==null&&item.Kept==null&&!(state==State.Tracking&&asked.Contains(item.Name)))continue;
   list.Add(new Layer{Key=key,Name=item.Name,Color=ColorOf(item),Hidden=hidden.Contains(key),CanHide=true,
    Filled=r==null?null:Array.ConvertAll(r.Frames,f=>f!=null),Guess=r==null?null:Array.ConvertAll(r.Frames,f=>f!=null&&f.Guess),
    Count=r!=null?string.Format(T.MeasuredValue,r.Count,Length_(objects==null?null:objects.Range)):item.Kept!=null?T.TrackAgainNeeded:T.NotTrackedShort});
  }
  foreach(var s in surfaces){
   var key="surf:"+s.Id;var r=s.Result;
   if(r==null&&!(state==State.Job&&jobTitle==T.SurfaceTitle&&s.Refs.Any(o=>InStretch(o.Frame))))continue;
   list.Add(new Layer{Key=key,Name=s.Name,Color=ColorOf(s),Hidden=hidden.Contains(key),CanHide=true,Filled=r==null?null:Array.ConvertAll(r.Frames,f=>f!=null),
    Count=r==null?T.NotTrackedShort:s.Stale?T.TrackAgainNeeded:string.Format(T.MeasuredValue,r.Count,Length_(r.Range))});
  }
  if(people!=null||state==State.Job&&jobTitle==T.PeopleTitle){
   var seen=people==null?null:Seen(ChosenParts);
   list.Add(new Layer{Key="people",Name=T.People,Color=Tint("people",Theme.PeopleTrack),Filled=seen,Hidden=skeletons.IsChecked!=true,CanHide=people!=null,
    CanOpen=people!=null&&people.Parts.Count>0,Open=peopleOpen,Count=Count(seen,Length_(people==null?null:people.Range))});
  }
  if(peopleOpen&&people!=null)foreach(var p in people.Parts){
   var key="part:"+p.Id;var frames=Array.ConvertAll(p.Frames,f=>f!=null);
   list.Add(new Layer{Key=key,Name=p.Title,Color=ColorOf(p),Indent=14,Filled=p.On?frames:null,Hidden=hidden.Contains(key),CanHide=p.On,Count=p.On?Count(frames,Length_(people.Range)):T.NotExported});
  }
  foreach(var m in Maps){
   if(m.Made==null&&!(state==State.Job&&jobTitle==m.Title))continue;
   var map=m.Made==null?null:Enumerable.Range(0,video.Count).Select(m.Made.Has).ToArray();
   list.Add(new Layer{Key=m.Key,Name=m.Title,Color=Tint(m.Key,m.Color),Filled=map,Hidden=hidden.Contains(m.Key),CanHide=m.Made!=null,Count=Count(map,video.Count)});
  }
  timeline.Set(video,list,selected,rangeA,rangeB);
  timeline.Show(frame,rangeA,rangeB);
 }
 void Select(string key){
  if(video==null||Working)return;
  selected=key;exportTab=false;
  DrawPanel();Refresh(true);
 }
 // Only what the preview shows: nothing here changes what is exported.
 void Eye(string key){
  if(key=="cam")dots.IsChecked=dots.IsChecked!=true;
  else if(key=="people")skeletons.IsChecked=skeletons.IsChecked!=true;
  else if(!hidden.Remove(key))hidden.Add(key);
  Chrome();Layers();Refresh(true);
 }

 // ---- layer colors ----
 Brush Tint(string key,Brush usual){string hex;return colors.TryGetValue(key,out hex)?Theme.Color(hex):usual;}
 Brush ColorOf(Item item){return Tint("obj:"+item.Id,Theme.Objects[(item.Id-1)%Theme.Objects.Length]);}
 // A part follows the color of People until it has its own.
 Brush ColorOf(Part part){return Tint("part:"+part.Id,Tint("people",Theme.PeopleTrack));}
 string LayerName(string key){
  var item=ItemAt(key);
  if(item!=null)return item.Name;
  var flat=SurfaceAt(key);
  if(flat!=null)return flat.Name;
  var part=people==null?null:people.Parts.FirstOrDefault(p=>"part:"+p.Id==key);
  return part!=null?part.Title:key=="people"?T.People:key=="depth"?T.Depth:key=="normals"?T.Normals:T.Camera;
 }
 void SetColor(string key,string hex){
  string now;colors.TryGetValue(key,out now);
  if(now==hex)return;
  Record(string.Format(T.StepColor,LayerName(key)),()=>{if(hex==null)colors.Remove(key);else colors[key]=hex;});
  Changed();DrawPanel();Refresh(true);
 }
 // The little list of colors under a layer's square.
 void Palette(FrameworkElement from,string key){
  if(video==null||Working)return;
  var popup=new Popup{PlacementTarget=from,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
  string now;colors.TryGetValue(key,out now);
  var grid=new UniformGrid{Columns=6};
  foreach(var color in Theme.Palette){
   var hex=color;
   var square=new Rectangle{Width=18,Height=18,RadiusX=2,RadiusY=2,Fill=Theme.Color(hex),Stroke=now==hex?Theme.White:null,StrokeThickness=2};
   var b=Theme.Flat(square,T.LayerColor+" "+hex);b.Width=b.Height=26;
   b.Click+=(s,e)=>{popup.IsOpen=false;SetColor(key,hex);};grid.Children.Add(b);
  }
  var usual=Theme.Button(T.DefaultColor);usual.Margin=new Thickness(0,8,0,0);usual.IsEnabled=now!=null;
  usual.Click+=(s,e)=>{popup.IsOpen=false;SetColor(key,null);};
  var panel=new StackPanel{Margin=new Thickness(8)};panel.Children.Add(grid);panel.Children.Add(usual);
  panel.KeyDown+=(s,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}};
  popup.Child=new Border{Background=Theme.RowHover,BorderBrush=Theme.Line,BorderThickness=new Thickness(1),Child=panel};
  popup.Opened+=(s,e)=>grid.Children[0].Focus();
  popup.IsOpen=true;
 }

 // ---- status bar ----
 UIElement StatusBar(){
  var row=new DockPanel{Margin=new Thickness(12,0,12,0)};
  statusRight.Margin=new Thickness(12,0,0,0);statusRight.TextWrapping=TextWrapping.NoWrap;DockPanel.SetDock(statusRight,Dock.Right);row.Children.Add(statusRight);row.Children.Add(statusLeft);
  return new Border{Background=Theme.Header,Child=row};
 }
 // One line about the present state. Warnings and errors are also in the panel.
 void Status_(){
  string left;
  if(state==State.Start){
   int n=Recents.Load().Count;
   left=n==0?T.NoRecent:string.Format(n==1?T.OneRecent:T.ManyRecent,n);
   statusRight.Text=T.Local;
  }else{
   statusRight.Text=T.LocalShort;
   if(video==null)left=problem??T.Reading;
   else if(state==State.Analyzing)left=step==1&&liveFrame>=0?string.Format(T.FollowStatus,liveCount):new[]{T.StepRead,T.StepFollow,T.StepLens,T.StepBuild}[step];
   else if(state==State.Tracking)left=T.TrackingTitle;
   else if(state==State.Job)left=jobTitle;
   else if(saveError!=null)left=saveError;
   else if(picking)left=T.ClickObject;
   else if(detector!=null)left=T.Searching;
   else if(objectNote!=null)left=objectNote;
   else if(export!=null)left=T.Exporting;
   else if(exportError!=null)left=exportError;
   else if(savedNow)left=T.ProjectSaved;
   else if(saved!=null&&exportTab)left=string.Format(T.SavedScript,System.IO.Path.GetFileName(saved));
   else if(problem!=null)left=problem;
   else if(track!=null)left=track.Count==Length_(track.Range)?string.Format(T.CameraDone,track.Count):string.Format(T.CameraPartDone,track.Count,Length_(track.Range));
   else left=T.ReadyStatus;
  }
  statusLeft.Text=left.Replace('\n',' ');statusLeft.ToolTip=state==State.Start||videoPath==null?null:(project!=null?project.File+"\n":"")+videoPath;
 }
}
