using System;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
// Colors, icons and the few restyled controls. No color is written anywhere else.
static class Theme {
 public static readonly FontFamily Font=new FontFamily("Segoe UI");
 const string HBack="#161616",HStart="#202020",HHeader="#2e2e2e",HPanel="#262626",HLine="#121212",HFill="#353535",HBorder="#454545",HField="#1a1a1a",
  HRow="#3d3d3d",HActive="#454545",HMenu="#303030",HMenuBorder="#111111",HHover="#4a4a4a",HText="#dcdcdc",HMuted="#a3a3a3",HWhite="#ffffff",
  HPrimary="#565656",HPrimaryBorder="#707070",HAccent="#5ea3ec",HChecked="#b8b8b8",HDark="#141414",HWarn="#e3cf57",HThumb="#5a5a5a",HBox="#808080";
 public static readonly Brush Back=Color(HBack),Start=Color(HStart),Header=Color(HHeader),Panel=Color(HPanel),Line=Color(HLine),Fill=Color(HFill),Border=Color(HBorder),
  Field=Color(HField),Row=Color(HRow),Active=Color(HActive),Hover=Color(HHover),RowHover=Color(HMenu),Text=Color(HText),Muted=Color(HMuted),White=Color(HWhite),Idle=Color("#b4b4b4"),Shade=Color("#8e8e8e"),
  Primary=Color(HPrimary),PrimaryBorder=Color(HPrimaryBorder),Accent=Color(HAccent),Dark=Color(HDark),Warn=Color(HWarn),Dash=Color(HThumb),Range=Color("#8a8a8a"),
  Tick=Color("#6a6a6a"),Rule=Color("#444444"),Outside=Color("#80161616"),Veil=Color("#b0161616"),Points=Color("#7ff0d8"),Bone=Color("#cfc4ff"),BoneLine=Color("#b0cfc4ff"),Spin=Color("#ffffff"),
  CameraTrack=Color("#3fa693"),PeopleTrack=Color("#6b6b6b"),DepthTrack=Color("#a8a8a8"),NormalsTrack=Color("#9a9be8"),
  Whole=Color("#6fcfbd"),Part=Color("#e3cf57"),Gone=Color("#ef9a7a"),Near=Color("#ececec"),Far=Color("#6a6a6a");
 // What a layer can be painted with.
 public static readonly string[] Palette={"#3fa693","#e3cf57","#86b6ee","#dd8fcb","#a6cf78","#b79be8","#e59a78","#ef7f7f","#5ea3ec","#7ff0d8","#a8a8a8","#ececec"};
 public static readonly Brush[] Objects={Color("#e3cf57"),Color("#86b6ee"),Color("#dd8fcb"),Color("#a6cf78"),Color("#b79be8"),Color("#e59a78")};
 // Flat surfaces, apart from the colors of objects.
 public static readonly Brush[] Surfaces={Color("#7ff0d8"),Color("#ef7f7f"),Color("#5ea3ec"),Color("#e59a78")};
 public static Brush Color(string hex){var b=new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}

 // The text that reads best over a color: dark or white.
 public static Brush On(Brush back){
  var c=((SolidColorBrush)back).Color;
  Func<byte,double> linear=v=>v<=10?v/3294.6:Math.Pow((v/255.0+.055)/1.055,2.4);
  return .2126*linear(c.R)+.7152*linear(c.G)+.0722*linear(c.B)>.18?Dark:White;
 }
 // Windows may be set to align menus to the right of their item; WPF obeys it, and they open out of the window.
 // Only this process is changed, through the cache WPF keeps of that setting. Without that field, nothing happens.
 static bool leftDone;
 static void LeftMenus(){
  if(leftDone)return;leftDone=true;
  try{
   var field=typeof(SystemParameters).GetField("_menuDropAlignment",BindingFlags.NonPublic|BindingFlags.Static);
   if(field==null)return;
   Action fix=()=>{try{if(SystemParameters.MenuDropAlignment)field.SetValue(null,false);}catch{}};
   fix();
   // A change of the system settings reads it again.
   SystemParameters.StaticPropertyChanged+=(s,e)=>fix();
  }catch{}
 }

 // Line icons on a 16 x 16 grid.
 // The mark is filled: the left half with the top, and the right half in shade.
 public const string Logo="M2 5L8 8V11L5 9.5V14L2 12.5Z M8 2L11 3.5L8 5L5 3.5Z",LogoShade="M14 5L8 8V11L11 9.5V14L14 12.5Z";
 public const string Hand="M8 2v12M2 8h12M6 4l2-2 2 2M6 12l2 2 2-2M4 6L2 8l2 2M12 6l2 2-2 2",Lens="M7 2.5a4.5 4.5 0 1 0 .01 0M10.5 10.5L14 14";
 public const string House="M2 8l6-5.5L14 8M3.5 7v6.5h9V7M6.5 13.5v-4h3v4",Minimize="M4 8h8",Maximize="M4.5 4.5h7v7h-7z",Restore="M4 6h6v6H4zM6 6V4h6v6h-2",Cross="M4 4l8 8M12 4l-8 8",
  Select="M4 2.5L12 8.5H8L6 13Z",Pick="M2.5 5V2.5H5M11 2.5h2.5V5M13.5 11v2.5H11M5 13.5H2.5V11M8 5.5v5M5.5 8h5",
  Cube="M8 2.5l5 2.75v5.5L8 13.5l-5-2.75v-5.5zM3 5.25L8 8l5-2.75M8 8v5.5",Person="M8 2.5a2.5 2.5 0 1 0 .01 0M3 14c0-6 10-6 10 0",DepthIcon="M2.5 11.5h11M4 8.5h8M5.5 5.5h5M7 2.5h2",NormalsIcon="M2 11.5L8 14.5l6-3-6-3zM8 11.5V2M5.5 4.5L8 2l2.5 2.5",
  First="M4 3v10M12 3.5L6 8l6 4.5z",Previous="M10.5 3.5L5 8l5.5 4.5z",Play="M4.5 2.5L12.5 8l-8 5.5z",Pause="M5 3v10M11 3v10",Next="M5.5 3.5L11 8l-5.5 4.5z",Last="M12 3v10M4 3.5L10 8l-6 4.5z",
  MarkIn="M10 3H6v10h4",MarkOut="M6 3h4v10H6",Eye="M1.5 8c3-5 10-5 13 0-3 5-10 5-13 0M8 6.3a1.7 1.7 0 1 0 .01 0",Open="M5 6.5L8 9.5l3-3",Closed="M6.5 5L9.5 8l-3 3",
  Film="M2 3h12v10H2zM5 3v10M11 3v10M2 8h3M11 8h3",Arrow="M3 8h10M9 4l4 4-4 4",
  Quad="M4 4.5L12 3L13 11.5L3 13ZM3 3.5h2v2H3zM11 2h2v2h-2zM12 10.5h2v2h-2zM2 12h2v2H2z",
  Loop="M2.5 8V7c0-1.7 1.3-3 3-3H13M11 2l2 2-2 2M13.5 8v1c0 1.7-1.3 3-3 3H3M5 10l-2 2 2 2";

 public static Path Stroke(string data,Brush color,bool filled=false,double width=1.25){
  var path=new Path{Data=Geometry.Parse(data),Stroke=color,StrokeThickness=width,StrokeStartLineCap=PenLineCap.Square,StrokeEndLineCap=PenLineCap.Square,SnapsToDevicePixels=false};
  if(filled)path.Fill=color;
  return path;
 }
 public static FrameworkElement Icon(string data,double size,Brush color,bool filled=false){
  var canvas=new Canvas{Width=16,Height=16};canvas.Children.Add(Stroke(data,color,filled));
  return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }

 public static FrameworkElement Mark(double size){
  var canvas=new Canvas{Width=16,Height=16};
  canvas.Children.Add(new Path{Data=Geometry.Parse(Logo),Fill=Text});canvas.Children.Add(new Path{Data=Geometry.Parse(LogoShade),Fill=Shade});
  return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }

 const string Ns="xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
 static object Xaml(string s){return XamlReader.Parse(s);}
 const string Focus="<Setter Property='FocusVisualStyle'><Setter.Value><Style><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Rectangle Stroke='"+HWhite+"' StrokeThickness='1' SnapsToDevicePixels='True'/></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>";
 static Style ButtonStyle(int radius,string over){
  return (Style)Xaml("<Style "+Ns+" TargetType='Button'>"+Focus+"<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid>"
   +"<Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='"+radius+"' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Border>"
   +"<Border x:Name='o' Background='"+HWhite+"' CornerRadius='"+radius+"' Opacity='0' IsHitTestVisible='False'/></Grid><ControlTemplate.Triggers>"
   +"<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='o' Property='Opacity' Value='"+over+"'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='o' Property='Opacity' Value='0.12'/></Trigger>"
   +"<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
 }
 static readonly Style Rounded=ButtonStyle(3,"0.06"),Square=ButtonStyle(0,"0.06");

 public static TextBlock Label(string text,double size=12,Brush color=null,bool bold=false){
  return new TextBlock{Text=text,FontSize=size,Foreground=color??Text,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
 }
 // One line, cut with an ellipsis.
 public static TextBlock Line1(string text,double size=12,Brush color=null,bool bold=false){
  var l=Label(text,size,color,bold);l.TextWrapping=TextWrapping.NoWrap;l.TextTrimming=TextTrimming.CharacterEllipsis;return l;
 }
 // The plain button, or the main one.
 public static Button Button(string text,string name=null,double height=26,bool primary=false){
  var label=new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextAlignment=TextAlignment.Center};
  var b=new Button{Style=Rounded,Content=label,Height=height,Padding=new Thickness(10,0,10,0),Background=primary?Primary:Fill,BorderBrush=primary?PrimaryBorder:Border,BorderThickness=new Thickness(1),
   Foreground=primary?White:Text,FontSize=12,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
  AutomationProperties.SetName(b,name??text);
  return b;
 }
 // A button that shows only its content: rows, tabs and icons.
 public static Button Flat(UIElement content,string name,string tip=null,bool square=false){
  var b=new Button{Style=square?Square:Rounded,Content=content,Padding=new Thickness(0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Text,FontSize=12,
   HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,ToolTip=tip};
  AutomationProperties.SetName(b,name);return b;
 }
 public static Button IconButton(string icon,string name,double width,double height,bool filled=false,double size=15){
  var b=Flat(Icon(icon,size,Text,filled),name,name);b.Width=width;b.Height=height;return b;
 }
 public static Button WindowButton(string name,string icon){
  var b=Flat(Icon(icon,14,Muted),name,name,true);b.Width=40;return b;
 }

 public static CheckBox Check(string text){
  var c=(CheckBox)Xaml("<CheckBox "+Ns+" IsChecked='True' Foreground='"+HText+"' FontSize='12' MinHeight='22' VerticalAlignment='Center'><CheckBox.Style><Style TargetType='CheckBox'>"+Focus+"<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>"
   +"<DockPanel Background='Transparent'><Border x:Name='box' DockPanel.Dock='Left' Width='13' Height='13' CornerRadius='2' BorderThickness='1' BorderBrush='"+HBox+"' Background='"+HFill+"' VerticalAlignment='Center'><Path x:Name='tick' Data='M2,5.5 L4.5,8 L9,2.8' Stroke='"+HDark+"' StrokeThickness='1.8' Visibility='Collapsed'/></Border><ContentPresenter Margin='7,0,0,0' VerticalAlignment='Center'/></DockPanel>"
   +"<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='box' Property='Background' Value='"+HChecked+"'/><Setter TargetName='box' Property='BorderBrush' Value='"+HChecked+"'/><Setter TargetName='tick' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></CheckBox.Style></CheckBox>");
  c.Content=new TextBlock{Text=text,TextTrimming=TextTrimming.CharacterEllipsis};
  AutomationProperties.SetName(c,text);
  return c;
 }
 public static RadioButton Radio(UIElement content,string name,string group,bool on){
  var r=(RadioButton)Xaml("<RadioButton "+Ns+" Foreground='"+HText+"' FontSize='12' MinHeight='22' HorizontalContentAlignment='Stretch'><RadioButton.Style><Style TargetType='RadioButton'>"+Focus+"<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>"
   +"<DockPanel Background='Transparent'><Grid DockPanel.Dock='Left' Width='13' Height='13' VerticalAlignment='Center'><Ellipse x:Name='ring' Stroke='"+HBox+"' Fill='"+HFill+"' StrokeThickness='1'/><Ellipse x:Name='dot' Margin='3' Fill='"+HChecked+"' Visibility='Collapsed'/></Grid><ContentPresenter Margin='7,0,0,0' VerticalAlignment='Center'/></DockPanel>"
   +"<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='ring' Property='Stroke' Value='"+HChecked+"'/><Setter TargetName='dot' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></RadioButton.Style></RadioButton>");
  r.Content=content;r.GroupName=group;r.IsChecked=on;
  AutomationProperties.SetName(r,name);
  return r;
 }
 public static ComboBox Combo(string name){
  var c=(ComboBox)Xaml("<ComboBox "+Ns+" Foreground='"+HText+"' FontSize='12' Height='24'><ComboBox.ItemContainerStyle><Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='"+HText+"'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='b' Background='Transparent' Padding='8,3,8,4'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='"+HHover+"'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></ComboBox.ItemContainerStyle>"
   +"<ComboBox.Style><Style TargetType='ComboBox'>"+Focus+"<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>"
   +"<ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='"+HField+"' BorderBrush='"+HBorder+"' BorderThickness='1' CornerRadius='3'><Path Data='M0,0 L3.5,3.5 L7,0' Stroke='"+HText+"' StrokeThickness='1.25' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,7,0'/></Border></ControlTemplate></ToggleButton.Template></ToggleButton>"
   +"<ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' Margin='7,0,20,1' VerticalAlignment='Center'/>"
   +"<Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'><Border Background='"+HMenu+"' BorderBrush='"+HMenuBorder+"' BorderThickness='1' Padding='0,4' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}'><StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/></Border></Popup>"
   +"</Grid><ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></ComboBox.Style></ComboBox>");
  AutomationProperties.SetName(c,name);
  return c;
 }
 // A field that reads as plain text until it is pointed at or edited.
 public static TextBox Box(string text,string name){
  var t=(TextBox)Xaml("<TextBox "+Ns+" Foreground='"+HText+"' CaretBrush='"+HText+"' FontSize='13' FontWeight='SemiBold' Height='22'><TextBox.Style><Style TargetType='TextBox'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='b' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='3'><ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Margin='1,0,1,1'/></Border>"
   +"<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='"+HField+"'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='Background' Value='"+HField+"'/><Setter TargetName='b' Property='BorderBrush' Value='"+HWhite+"'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></TextBox.Style></TextBox>");
  t.Text=text;t.MaxLength=60;
  AutomationProperties.SetName(t,name);
  return t;
 }
 public static ProgressBar Bar(){
  var bar=(ProgressBar)Xaml("<ProgressBar "+Ns+" Height='4' Maximum='100'><ProgressBar.Template><ControlTemplate TargetType='ProgressBar'><Border Background='"+HField+"' ClipToBounds='True'><Grid x:Name='PART_Track'>"
   +"<Border x:Name='PART_Indicator' HorizontalAlignment='Left' Background='"+HAccent+"'/><Border x:Name='run' Width='70' HorizontalAlignment='Left' Background='"+HAccent+"' Visibility='Collapsed'><Border.RenderTransform><TranslateTransform x:Name='move' X='-70'/></Border.RenderTransform></Border></Grid></Border>"
   +"<ControlTemplate.Triggers><Trigger Property='IsIndeterminate' Value='True'><Setter TargetName='PART_Indicator' Property='Visibility' Value='Hidden'/><Setter TargetName='run' Property='Visibility' Value='Visible'/>"
   +"<Trigger.EnterActions><BeginStoryboard x:Name='go'><Storyboard><DoubleAnimation Storyboard.TargetName='move' Storyboard.TargetProperty='X' From='-70' To='290' Duration='0:0:1.4' RepeatBehavior='Forever'/></Storyboard></BeginStoryboard></Trigger.EnterActions><Trigger.ExitActions><StopStoryboard BeginStoryboardName='go'/></Trigger.ExitActions></Trigger></ControlTemplate.Triggers></ControlTemplate></ProgressBar.Template></ProgressBar>");
  AutomationProperties.SetName(bar,T.Progress);return bar;
 }
 // Menus, the thin scroll bar and the tooltips.
 public static ResourceDictionary Resources(){
  LeftMenus();
  const string shadow="<Border.Effect><DropShadowEffect BlurRadius='16' ShadowDepth='5' Direction='270' Opacity='0.5'/></Border.Effect>";
  return (ResourceDictionary)Xaml("<ResourceDictionary "+Ns+">"
   +"<Style TargetType='Menu'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Menu'><StackPanel Orientation='Horizontal' IsItemsHost='True'/></ControlTemplate></Setter.Value></Setter></Style>"
   +"<Style x:Key='{x:Type ContextMenu}' TargetType='ContextMenu'><Setter Property='HasDropShadow' Value='True'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'><Border Background='"+HMenu+"' BorderBrush='"+HMenuBorder+"' BorderThickness='1' Padding='0,4' MinWidth='250' Margin='0,0,12,14'>"+shadow+"<StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/></Border></ControlTemplate></Setter.Value></Setter></Style>"
   +"<Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='0,4' Background='"+HBorder+"'/></ControlTemplate></Setter.Value></Setter></Style>"
   +"<Style x:Key='{x:Type MenuItem}' TargetType='MenuItem'><Setter Property='Foreground' Value='"+HText+"'/><Setter Property='FontSize' Value='12'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Grid><Border x:Name='b' Background='Transparent' Height='25' Padding='14,0'><DockPanel><TextBlock x:Name='more' DockPanel.Dock='Right' Margin='18,0,0,0' Text='&#9656;' Foreground='"+HMuted+"' VerticalAlignment='Center' Visibility='Collapsed'/><TextBlock x:Name='keys' DockPanel.Dock='Right' Margin='24,0,0,0' Text='{TemplateBinding InputGestureText}' Foreground='"+HMuted+"' VerticalAlignment='Center'/><TextBlock x:Name='mark' Width='16' Text='' VerticalAlignment='Center'/><ContentPresenter ContentSource='Header' VerticalAlignment='Center'/></DockPanel></Border>"
   +"<Popup x:Name='PART_Popup' IsOpen='{Binding IsSubmenuOpen,RelativeSource={RelativeSource TemplatedParent}}' Placement='Right' VerticalOffset='-5' AllowsTransparency='True' Focusable='False'><Border Background='"+HMenu+"' BorderBrush='"+HMenuBorder+"' BorderThickness='1' Padding='0,4' MinWidth='200' Margin='0,0,12,14'>"+shadow+"<StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/></Border></Popup></Grid>"
   +"<ControlTemplate.Triggers><Trigger Property='HasItems' Value='True'><Setter TargetName='more' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='"+HHover+"'/></Trigger><Trigger Property='IsCheckable' Value='False'><Setter TargetName='mark' Property='Visibility' Value='Collapsed'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='mark' Property='Text' Value='&#10003;'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"
   +"<Style x:Key='Top' TargetType='MenuItem'><Setter Property='Foreground' Value='"+HText+"'/><Setter Property='FontSize' Value='12'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Grid><Border x:Name='b' Background='Transparent' Height='30' Padding='9,0'><ContentPresenter ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/></Border>"
   +"<Popup x:Name='PART_Popup' IsOpen='{Binding IsSubmenuOpen,RelativeSource={RelativeSource TemplatedParent}}' Placement='Bottom' AllowsTransparency='True' Focusable='False'><Border Background='"+HMenu+"' BorderBrush='"+HMenuBorder+"' BorderThickness='1' Padding='0,4' MinWidth='250' Margin='0,0,12,14'>"+shadow+"<StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/></Border></Popup></Grid>"
   +"<ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='"+HActive+"'/></Trigger><Trigger Property='IsSubmenuOpen' Value='True'><Setter TargetName='b' Property='Background' Value='"+HActive+"'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"
   +"<Style TargetType='ToolTip'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='"+HMenu+"' BorderBrush='"+HMenuBorder+"' BorderThickness='1' Padding='8,4'><ContentPresenter TextElement.Foreground='"+HText+"'/></Border></ControlTemplate></Setter.Value></Setter></Style>"
   +"<Style TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='"+HThumb+"' CornerRadius='4'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>"
   +"</ResourceDictionary>");
 }
}
// A drawn element that screen readers can find by name.
class Drawn:FrameworkElement {
 protected override AutomationPeer OnCreateAutomationPeer(){return new FrameworkElementAutomationPeer(this);}
}
// Three parts in a row: the middle one centered, unless a side needs the room.
class Centered:System.Windows.Controls.Panel {
 protected override Size MeasureOverride(Size room){
  double h=0;foreach(UIElement c in Children){c.Measure(new Size(double.PositiveInfinity,room.Height));h=Math.Max(h,c.DesiredSize.Height);}
  return new Size(double.IsInfinity(room.Width)?0:room.Width,h);
 }
 protected override Size ArrangeOverride(Size size){
  double a=Children[0].DesiredSize.Width,m=Children[1].DesiredSize.Width,b=Children[2].DesiredSize.Width;
  double x=Math.Max(a+8,Math.Min((size.Width-m)/2,size.Width-b-m-8));
  Children[0].Arrange(new Rect(0,0,a,size.Height));
  Children[1].Arrange(new Rect(x,0,m,size.Height));
  Children[2].Arrange(new Rect(Math.Max(x+m,size.Width-b),0,b,size.Height));
  return size;
 }
}
