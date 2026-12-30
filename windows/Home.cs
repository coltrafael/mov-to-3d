using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path=System.IO.Path;
// The start screen: opening on the left, the recent projects in a table on the right.

// A small JPEG of each recent project, so the list shows pictures without opening any video.
static class Thumbs {
 const int Wide=170,High=96;
 public static void Save(string project,BitmapSource picture){
  if(picture==null)return;
  try{
   double k=Math.Max((double)Wide/picture.PixelWidth,(double)High/picture.PixelHeight),w=picture.PixelWidth*k,h=picture.PixelHeight*k;
   var drawing=new DrawingVisual();
   RenderOptions.SetBitmapScalingMode(drawing,BitmapScalingMode.HighQuality);
   using(var g=drawing.RenderOpen())g.DrawImage(picture,new Rect((Wide-w)/2,(High-h)/2,w,h));
   var small=new RenderTargetBitmap(Wide,High,96,96,PixelFormats.Pbgra32);small.Render(drawing);
   var jpeg=new JpegBitmapEncoder{QualityLevel=82};jpeg.Frames.Add(BitmapFrame.Create(small));
   var file=Recents.Thumb(project);
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   using(var output=File.Create(file))jpeg.Save(output);
  }catch{}
 }
 public static BitmapSource Load(string project){
  try{
   var file=Recents.Thumb(project);
   if(!File.Exists(file))return null;
   var image=new BitmapImage();
   image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.CreateOptions=BitmapCreateOptions.IgnoreImageCache;image.UriSource=new Uri(file);image.EndInit();image.Freeze();
   return image;
  }catch{return null;}
 }
}

public partial class Studio {
 static readonly double[] TableColumns={40,14,13,11,22};

 void DrawStart(){
  start.Children.Clear();start.ColumnDefinitions.Clear();
  foreach(var w in new[]{260.0,1,0})start.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
  Place(start,StartSide(),0,0);
  Place(start,RecentList(),0,2);
 }

 // Only what opens: everything else is in the menus above.
 UIElement StartSide(){
  var column=new DockPanel{LastChildFill=false};
  var top=new StackPanel{Margin=new Thickness(14)};
  var open=Theme.Button(T.OpenDots,null,32,true);open.Click+=(s,e)=>Choose();top.Children.Add(open);
  var note=Theme.Label(T.DropNote,12,Theme.Muted);note.Margin=new Thickness(0,8,0,0);top.Children.Add(note);
  DockPanel.SetDock(top,Dock.Top);column.Children.Add(top);
  return new Border{Background=Theme.Panel,Child=column};
 }

 static Grid TableRow(){
  var g=new Grid();
  foreach(var w in TableColumns)g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
  return g;
 }
 static void Cell(Grid row,int column,string text,Brush color=null){
  var label=Theme.Line1(text,12,color);label.Margin=new Thickness(12,0,12,0);Place(row,label,0,column);
 }
 UIElement RecentList(){
  var page=new DockPanel{Background=Theme.Start};
  var recents=Recents.Load();
  if(startWarning!=null){
   var warning=new Border{BorderBrush=Theme.Warn,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(3),Padding=new Thickness(12,8,12,8),Margin=new Thickness(16,12,12,0),Child=Theme.Label(startWarning,12,Theme.Warn)};
   DockPanel.SetDock(warning,Dock.Top);page.Children.Add(warning);
  }
  var head=new DockPanel{Height=48,Margin=new Thickness(16,0,12,0)};
  var clear=Theme.Button(T.ClearRecent);DockPanel.SetDock(clear,Dock.Right);head.Children.Add(clear);
  clear.Visibility=recents.Count>0?Visibility.Visible:Visibility.Collapsed;
  clear.Click+=(s,e)=>{if(Ask(T.ClearRecentAsk)){Recents.Clear();startWarning=null;DrawStart();Status_();}};
  head.Children.Add(Theme.Label(T.Recent,15,null,true));
  DockPanel.SetDock(head,Dock.Top);page.Children.Add(head);
  var titles=TableRow();titles.Height=28;titles.Background=Theme.Header;
  var names_=new[]{T.ProjectColumn,T.Resolution,T.RateColumn,T.Duration,T.TrackingColumn};
  for(int i=0;i<names_.Length;i++)Cell(titles,i,names_[i],Theme.Muted);
  var band=new Border{BorderBrush=Theme.Line,BorderThickness=new Thickness(0,1,0,1),Child=titles};
  DockPanel.SetDock(band,Dock.Top);page.Children.Add(band);
  var rows=new StackPanel();
  foreach(var item in recents)rows.Children.Add(Row(item));
  if(recents.Count==0){var empty=Theme.Label(T.NoRecent,12,Theme.Muted);empty.Margin=new Thickness(16,12,16,0);rows.Children.Add(empty);}
  page.Children.Add(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Content=rows});
  return page;
 }
 UIElement Row(Recent item){
  bool there=File.Exists(item.project);
  string name=Path.GetFileName(item.project),video_=Path.GetFileName(item.video),folder=Path.GetDirectoryName(item.project);
  string status=!there?T.Missing:item.state=="pessoas"?T.PeopleTracked:item.state=="objetos"?T.ObjectsTracked:item.state=="profundidade"?T.DepthTracked:item.state=="normais"?T.NormalsTracked:item.state=="completo"?T.Complete:item.state=="trecho"?T.CompleteRange:item.state=="parte"?T.Partial:T.NotAnalyzed;
  var row=TableRow();
  var first=new DockPanel{Margin=new Thickness(12,0,12,0)};
  var frame_=new Border{Width=85,Height=48,Background=Theme.Field,Margin=new Thickness(0,0,14,0)};
  var picture=there?Thumbs.Load(item.project):null;
  if(picture!=null)frame_.Child=new Image{Source=picture,Stretch=Stretch.UniformToFill};
  else frame_.Child=Theme.Icon(there?Theme.Film:Theme.Cross,16,Theme.Muted);
  DockPanel.SetDock(frame_,Dock.Left);first.Children.Add(frame_);
  var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  text.Children.Add(Theme.Line1(name,13,there?Theme.Text:Theme.Muted));
  var under=Theme.Line1(video_+"  ·  "+folder,11.5,Theme.Muted);under.Margin=new Thickness(0,2,0,0);text.Children.Add(under);
  first.Children.Add(text);Place(row,first,0,0);
  Cell(row,1,item.width+" × "+item.height);
  Cell(row,2,item.fps>0?Rate(item.fps):"—");
  Cell(row,3,Length(item.duration));
  Cell(row,4,status,!there?Theme.Gone:item.state=="parte"?Theme.Part:item.state=="novo"?Theme.Muted:Theme.Whole);
  var open=Theme.Flat(row,name+", "+video_+", "+item.width+" × "+item.height+", "+status,item.project,true);
  open.Height=62;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;open.VerticalContentAlignment=VerticalAlignment.Stretch;
  open.Click+=(s,e)=>{
   if(File.Exists(item.project))Open(item.project);
   else{startWarning=string.Format(T.ProjectMissing,name,folder);DrawStart();}
  };
  // Only the list forgets the project: its file and the video stay where they are. Shown when the row is in use.
  var forget=Theme.IconButton(Theme.Cross,T.Forget+": "+name,26,26,false,12);forget.ToolTip=T.ForgetHint;forget.Background=Theme.Fill;
  forget.HorizontalAlignment=HorizontalAlignment.Right;forget.Margin=new Thickness(0,0,16,0);forget.Opacity=0;
  forget.Click+=(s,e)=>{Recents.Remove(item.project);startWarning=null;DrawStart();Status_();};
  var line=new Grid();line.Children.Add(open);line.Children.Add(forget);
  var back=new Border{BorderBrush=Theme.Line,BorderThickness=new Thickness(0,0,0,1),Background=Brushes.Transparent,Child=line};
  Action show=()=>{bool on=line.IsMouseOver||line.IsKeyboardFocusWithin;forget.Opacity=on?1:0;back.Background=on?Theme.RowHover:Brushes.Transparent;};
  line.MouseEnter+=(s,e)=>show();line.MouseLeave+=(s,e)=>show();line.IsKeyboardFocusWithinChanged+=(s,e)=>show();
  return back;
 }
}
