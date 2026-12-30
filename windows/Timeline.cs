using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
// The timeline: the layers on the left, the ruler and the measured stretches of each one on the right.

class Layer {
 public string Key,Name,Count;
 public Brush Color;
 // Measured frames, and among them the estimated ones.
 public bool[] Filled,Guess;
 // Camera only: points each frame rests on, drawn as an area.
 public int[] Used;
 public bool Hidden,CanHide,CanOpen,Open;
 public int Indent;
 public double Height=27;
}

class Timeline:Grid {
 public const double Column=330;
 const double Pad=14;
 Video video;
 IList<Layer> layers=new List<Layer>();
 string selected,built,shownRow;
 int frame,first,last;
 public Action<int> Seek;
 public Action<int,int,bool> Stretch;
 public Action<string> Pick,Eye;
 public Action Expand;
 public Action<FrameworkElement,string> Paint;
 readonly Track ruler,lanes;
 readonly StackPanel names=new StackPanel();
 FrameworkElement chosen;
 readonly Rectangle above=new Rectangle{Width=1,Fill=Theme.White},below=new Rectangle{Width=1,Fill=Theme.Accent};
 readonly Canvas aboveAt=new Canvas{IsHitTestVisible=false,ClipToBounds=true},belowAt=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
 public UIElement Ruler{get{return ruler;}}
 // While something runs the tracks only show: the eyes go on working.
 public bool Active{set{ruler.IsEnabled=lanes.IsEnabled=value;}}

 public Timeline(){
  Background=Theme.Panel;
  RowDefinitions.Add(new RowDefinition{Height=new GridLength(26)});RowDefinitions.Add(new RowDefinition{Height=new GridLength(1)});RowDefinitions.Add(new RowDefinition());
  Children.Add(Painted(Theme.Header,0));Children.Add(Painted(Theme.Line,1));
  ruler=new Track(this,true){Focusable=true,Cursor=Cursors.Hand};lanes=new Track(this,false){Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Stretch};
  var head=Columns();
  var titles=new DockPanel{Margin=new Thickness(36,0,12,0)};
  var measured=Theme.Label(T.Measured,12,Theme.Muted);DockPanel.SetDock(measured,Dock.Right);titles.Children.Add(measured);
  titles.Children.Add(Theme.Label(T.LayerColumn,12,Theme.Muted));
  head.Children.Add(titles);
  var line=new Border{Background=Theme.Line};SetColumn(line,1);head.Children.Add(line);
  aboveAt.Children.Add(above);
  var top=new Grid();top.Children.Add(ruler);top.Children.Add(aboveAt);SetColumn(top,2);head.Children.Add(top);
  Children.Add(head);
  var body=Columns();body.VerticalAlignment=VerticalAlignment.Stretch;
  body.Children.Add(names);
  var split=new Border{Background=Theme.Line};SetColumn(split,1);body.Children.Add(split);
  belowAt.Children.Add(below);
  var under=new Grid();under.Children.Add(lanes);under.Children.Add(belowAt);SetColumn(under,2);body.Children.Add(under);
  var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Content=body};
  // A lower window keeps the chosen layer in sight.
  scroll.SizeChanged+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{if(chosen!=null)chosen.BringIntoView();}),System.Windows.Threading.DispatcherPriority.Loaded);
  // The ruler keeps the width of the tracks when the scroll bar takes its share.
  scroll.ScrollChanged+=(s,e)=>head.Margin=new Thickness(0,0,Math.Max(0,scroll.ActualWidth-scroll.ViewportWidth),0);
  SetRow(scroll,2);Children.Add(scroll);
  SizeChanged+=(s,e)=>Dispatcher.BeginInvoke(new Action(Needle));
  lanes.SizeChanged+=(s,e)=>Needle();ruler.SizeChanged+=(s,e)=>Needle();
 }
 static Grid Columns(){
  var g=new Grid();
  g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Column)});g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1)});g.ColumnDefinitions.Add(new ColumnDefinition());
  return g;
 }
 static Border Painted(Brush color,int row){var b=new Border{Background=color};SetRow(b,row);return b;}

 // The rows are only built again when something in them changed.
 public void Set(Video source,IList<Layer> list,string sel,int from,int to){
  video=source;layers=list;selected=sel;first=from;last=to;
  var said=(source!=null)+sel+"|"+string.Join("|",list.Select(l=>string.Join("\t",l.Key,l.Name,l.Count,l.Hidden,l.CanHide,l.CanOpen,l.Open,l.Color)));
  if(said!=built){built=said;Rows();}
  lanes.Height=double.NaN;lanes.MinHeight=list.Sum(l=>l.Height+1);
  ruler.InvalidateVisual();lanes.InvalidateVisual();Needle();
 }
 public void Show(int current,int from,int to){
  bool moved=from!=first||to!=last;
  frame=current;first=from;last=to;
  if(moved){ruler.InvalidateVisual();lanes.InvalidateVisual();}
  Needle();
 }
 void Needle(){
  bool there=video!=null&&video.Count>0;
  above.Visibility=below.Visibility=there?Visibility.Visible:Visibility.Hidden;
  if(!there)return;
  double x=Math.Round(ruler.X(video.Times[Math.Min(frame,video.Count-1)]));
  Canvas.SetLeft(above,x);Canvas.SetLeft(below,x);above.Height=ruler.ActualHeight;below.Height=lanes.ActualHeight;
 }
 void Rows(){
  names.Children.Clear();chosen=null;
  if(layers.Count==0&&video!=null){var none=Theme.Label(T.NothingTracked,12,Theme.Muted);none.Margin=new Thickness(36,10,12,0);names.Children.Add(none);}
  foreach(var item in layers){
   var l=item;
   var row=new Grid{Height=l.Height};
   row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(32)});row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition());
   var icon=Theme.Icon(Theme.Eye,15,Theme.Text);icon.Opacity=l.Hidden||!l.CanHide?.3:.9;
   var called=(l.Hidden?T.ShowLayer:T.HideLayer)+" "+l.Name;
   var eye=Theme.Flat(icon,called,called+"\n"+T.EyeHint);eye.Height=24;eye.IsEnabled=l.CanHide;
   ToolTipService.SetShowOnDisabled(eye,true);
   eye.Click+=(s,e)=>Eye(l.Key);row.Children.Add(eye);
   var line=new DockPanel{Margin=new Thickness(4,0,l.CanOpen?34:12,0),LastChildFill=true};
   var square=new Rectangle{Width=9,Height=9,Fill=l.Color};
   var paint=Theme.Flat(square,T.LayerColor+": "+l.Name,T.LayerColor);paint.Width=17;paint.Height=22;paint.Margin=new Thickness(l.Indent,0,0,0);
   paint.Click+=(s,e)=>Paint(paint,l.Key);Grid.SetColumn(paint,1);row.Children.Add(paint);
   var count=Theme.Label(l.Count,12,Theme.Muted);count.TextWrapping=TextWrapping.NoWrap;count.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(count,Dock.Right);line.Children.Add(count);
   line.Children.Add(Theme.Line1(l.Name));
   // The whole name, also when the row cuts it.
   var pick=Theme.Flat(line,l.Name+", "+l.Count,l.Name);pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;pick.VerticalContentAlignment=VerticalAlignment.Stretch;
   pick.Click+=(s,e)=>Pick(l.Key);Grid.SetColumn(pick,2);row.Children.Add(pick);
   if(l.CanOpen){
    var open=Theme.IconButton(l.Open?Theme.Open:Theme.Closed,l.Open?T.HideParts:T.ShowParts,22,22,false,12);open.HorizontalAlignment=HorizontalAlignment.Right;open.Margin=new Thickness(0,0,8,0);
    open.Click+=(s,e)=>Expand();Grid.SetColumn(open,2);row.Children.Add(open);
   }
   var line_=new Border{Background=l.Key==selected?Theme.Row:Theme.Panel,BorderBrush=Theme.Line,BorderThickness=new Thickness(0,0,0,1),Child=row};
   names.Children.Add(line_);
   if(l.Key==selected)chosen=line_;
   // A newly chosen layer is scrolled into view.
   if(l.Key==selected&&shownRow!=selected){shownRow=selected;Dispatcher.BeginInvoke(new Action(()=>line_.BringIntoView()),System.Windows.Threading.DispatcherPriority.Loaded);}
  }
 }

 // The ruler (with the two ends of the chosen stretch) or the tracks.
 class Track:Drawn {
  readonly Timeline t;
  readonly bool isRuler;
  int dragged;// 1 the start of the stretch, 2 its end
  readonly ToolTip hover=new ToolTip();
  public Track(Timeline owner,bool top){t=owner;isRuler=top;}
  Video video{get{return t.video;}}
  double Span{get{return Math.Max(1,ActualWidth-2*Pad);}}
  public double X(double time){return video==null||video.Length<=0?Pad:Pad+time/video.Length*Span;}
  double StartX{get{return X(video.Times[Math.Min(t.first,video.Count-1)]);}}
  double EndX{get{return X(video.End(Math.Min(t.last,video.Count-1)));}}
  protected override void OnRender(DrawingContext g){
   g.DrawRectangle(isRuler?Theme.Header:Theme.Panel,null,new Rect(RenderSize));
   if(isRuler)Ruled(g);else Lanes(g);
  }
  void Ruled(DrawingContext g){
   if(video==null||video.Count==0)return;
   double length=video.Length;
   // The smallest round step that leaves room between the labels.
   double[] steps={.1,.2,.5,1,2,5,10,15,30,60,120,300,600,900,1800,3600};
   double step=steps[steps.Length-1];
   foreach(var s in steps)if(s/length*Span>=Math.Max(80,Span/6)){step=s;break;}
   var pen=new Pen(Theme.Tick,1);
   for(int i=0;i*step/12<=length+1e-6;i++){
    double x=Math.Round(X(i*step/12))+.5,from=i%12==0?0:i%6==0?14:19;
    g.DrawLine(pen,new Point(x,from),new Point(x,22));
    if(i%12!=0)continue;
    var text=new FormattedText(string.Format(T.Culture,T.Seconds,Math.Round(i*step/12,1)),T.Culture,FlowDirection.LeftToRight,new Typeface(Theme.Font,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),11,Theme.Muted,null,TextFormattingMode.Display,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    if(x+4+text.Width<ActualWidth)g.DrawText(text,new Point(x+4,1));
   }
   double a=StartX,b=EndX;
   g.DrawRectangle(Theme.Range,null,new Rect(a,ActualHeight-4,Math.Max(1,b-a),4));
   g.DrawRectangle(Theme.Range,null,new Rect(a-4,ActualHeight-10,4,10));g.DrawRectangle(Theme.Range,null,new Rect(b,ActualHeight-10,4,10));
  }
  void Lanes(DrawingContext g){
   double top=0;
   foreach(var l in t.layers){
    g.DrawRectangle(l.Key==t.selected?Theme.Row:Theme.Panel,null,new Rect(0,top,ActualWidth,l.Height));
    g.DrawRectangle(Theme.Line,null,new Rect(0,top+l.Height,ActualWidth,1));
    if(video!=null&&l.Filled!=null){
     double inset=l.Height>40?5:8,opacity=l.Hidden?.2:l.Key==t.selected?.9:.62;
     int most=l.Used==null?0:l.Used.DefaultIfEmpty(0).Max();
     if(most>0){Area(g,l,most,top+inset,l.Height-2*inset,opacity);top+=l.Height+1;continue;}
     for(int i=0;i<l.Filled.Length&&i<video.Count;){
      if(!l.Filled[i]){i++;continue;}
      bool pale=l.Guess!=null&&l.Guess[i];
      int j=i;while(j+1<l.Filled.Length&&j+1<video.Count&&l.Filled[j+1]&&(l.Guess!=null&&l.Guess[j+1])==pale)j++;
      double a=X(video.Times[i]),b=X(video.End(j));
      g.PushOpacity(pale?opacity*.4:opacity);
      g.DrawRectangle(l.Color,null,new Rect(a,top+inset,Math.Max(1,b-a),l.Height-2*inset));
      g.Pop();i=j+1;
     }
    }
    top+=l.Height+1;
   }
   // Outside the chosen stretch everything is darker.
   if(video==null||video.Count==0||(t.first==0&&t.last>=video.Count-1))return;
   double left=StartX,right=EndX;
   if(left>Pad+.5)g.DrawRectangle(Theme.Outside,null,new Rect(Pad,0,left-Pad,ActualHeight));
   if(right<Pad+Span-.5)g.DrawRectangle(Theme.Outside,null,new Rect(right,0,Pad+Span-right,ActualHeight));
  }
  // The measured stretches, faint, and over them the points of each frame against the most of the shot.
  void Area(DrawingContext g,Layer l,int most,double top,double high,double opacity){
   for(int i=0;i<l.Used.Length&&i<video.Count;){
    if(!l.Filled[i]){i++;continue;}
    int j=i;while(j+1<l.Used.Length&&j+1<video.Count&&l.Filled[j+1])j++;
    double a=X(video.Times[i]),b=Math.Max(a+1,X(video.End(j)));
    g.PushOpacity(opacity*.45);g.DrawRectangle(l.Color,null,new Rect(a,top,b-a,high));g.Pop();
    var shape=new StreamGeometry();
    using(var c=shape.Open()){
     c.BeginFigure(new Point(a,top+high),true,true);
     for(int k=i;k<=j;k++){
      double y=top+high*(1-(double)l.Used[k]/most);
      c.LineTo(new Point(X(video.Times[k]),y),false,false);c.LineTo(new Point(Math.Max(a+1,X(video.End(k))),y),false,false);
     }
     c.LineTo(new Point(b,top+high),false,false);
    }
    shape.Freeze();
    g.PushOpacity(opacity);g.DrawGeometry(l.Color,null,shape);g.Pop();
    i=j+1;
   }
  }
  int FrameAt(double x){return video.At(Math.Max(0,Math.Min(1,(x-Pad)/Span))*video.Length);}
  Layer LayerAt(double y){
   double top=0;
   foreach(var l in t.layers){if(y>=top&&y<top+l.Height+1)return l;top+=l.Height+1;}
   return null;
  }
  // The end of the stretch under the pointer, if any.
  int Handle(Point p){
   if(!isRuler||video==null||video.Count<2||t.Stretch==null)return 0;
   double a=Math.Abs(p.X-(StartX-2)),b=Math.Abs(p.X-(EndX+2));
   return Math.Min(a,b)>7?0:a<=b?1:2;
  }
  // The end stands after its frame, so the pointer picks the frame before it.
  void Drag(double x,bool done){
   int i=FrameAt(dragged==1?x+2:x-2-Span*.5/video.Count);
   if(dragged==1)t.Stretch(Math.Min(i,t.last-1),t.last,done);else t.Stretch(t.first,Math.Max(i,t.first+1),done);
   if(t.Seek!=null)t.Seek(dragged==1?t.first:t.last);
  }
  void Go(double x){if(t.Seek!=null)t.Seek(FrameAt(x));}
  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
   var p=e.GetPosition(this);
   if(!IsEnabled||video==null||video.Count==0)return;
   e.Handled=true;
   if(isRuler){
    Focus();
    // Twice on the ruler: the whole video again.
    if(e.ClickCount==2&&t.Stretch!=null){dragged=0;ReleaseMouseCapture();t.Stretch(0,video.Count-1,true);return;}
   }else{var l=LayerAt(p.Y);if(l!=null)t.Pick(l.Key);}
   dragged=Handle(p);
   CaptureMouse();
   if(dragged==0)Go(p.X);
  }
  protected override void OnMouseMove(MouseEventArgs e){
   var p=e.GetPosition(this);
   if(IsMouseCaptured){if(dragged==0)Go(p.X);else Drag(p.X,false);return;}
   int handle=Handle(p);
   Cursor=handle!=0?Cursors.SizeWE:Cursors.Hand;
   var l=isRuler||video==null?null:LayerAt(p.Y);
   var tip=handle==1?T.HandleStart:handle==2?T.HandleEnd:l!=null&&p.X>=Pad&&l.Guess!=null&&l.Guess[FrameAt(p.X)]?T.Guessed:null;
   if(tip==null&&l!=null&&l.Used!=null&&p.X>=Pad){
    int at=FrameAt(p.X);
    tip=T.GraphHint+"\n"+string.Format(T.GraphValue,at+1,at<l.Used.Length&&l.Filled[at]?l.Used[at].ToString():T.NoMeasure);
   }
   // One tooltip whose text follows the pointer.
   if(!Equals(hover.Content,tip))hover.Content=tip;
   var shown_=tip==null?null:hover;
   if(ToolTip!=shown_)ToolTip=shown_;
  }
  protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
   if(IsMouseCaptured&&dragged!=0)Drag(e.GetPosition(this).X,true);
   dragged=0;ReleaseMouseCapture();
  }
 }
}
