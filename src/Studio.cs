using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Diagnostics;
using System.Security.Cryptography;
using P=System.IO.Path;
using B=System.Windows.Media.Brush;
namespace GlassBoard {
 internal static class Studio {
  internal const string Ink="#252421",White="#FCFBF7",Mute="#E0DDD6",Lime="#CCFA49",Lilac="#B6A4FA";
  public static B C(string s){return Polish.Color(s);}
  public static TextBlock T(string t,double sz=13,string color=White,bool bold=false){
   return new TextBlock{Text=t,FontSize=sz,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=C(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  }
  public static TextBlock G(string name,double sz=16,string color=White){
   var g=T(name,sz,color);g.FontFamily=new FontFamily("Segoe MDL2 Assets");g.HorizontalAlignment=HorizontalAlignment.Center;return g;
  }
  public static Border Box(UIElement e,string color,int r=16,double pad=0){
   return new Border{Background=C(color),CornerRadius=new CornerRadius(r),Child=e,Padding=new Thickness(pad)};
  }
  public static void At(Grid g,UIElement e,int col=0,int row=0){Grid.SetRow(e,row);Grid.SetColumn(e,col);g.Children.Add(e);}
  public static Grid Split(params double[] w){
   var g=new Grid();foreach(double n in w)g.ColumnDefinitions.Add(new ColumnDefinition{Width=n<=0?new GridLength(-n,GridUnitType.Star):new GridLength(n)});return g;
  }
  public static void Side(DockPanel d,UIElement u,Dock place){DockPanel.SetDock(u,place);d.Children.Add(u);}
  public static void Gap(FrameworkElement e,double l=0,double t=0,double r=0,double b=0){e.Margin=new Thickness(l,t,r,b);}
  static ControlTemplate naked;
  public static Button Hit(FrameworkElement el,string desc,Action invoke){
   if(naked==null){
    var f=new FrameworkElementFactory(typeof(ContentPresenter));f.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(Button.ContentProperty));
    naked=new ControlTemplate(typeof(Button)){VisualTree=f};naked.Seal();
   }
   var b=new Button{Template=naked,Content=el,Cursor=Cursors.Hand,ToolTip=desc,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
   b.Click+=(s,e)=>{try{invoke();}catch(Exception ex){MessageBox.Show(ex.Message,"迟德宝桌面");}};
   b.MouseEnter+=(s,e)=>el.Opacity=.84;b.MouseLeave+=(s,e)=>el.Opacity=1;
   System.Windows.Automation.AutomationProperties.SetName(b,desc);return b;
  }
  public static Button Pill(string label,Action click,string color="#27FFFFFF",string ink=White){
   var t=T(label,13,ink,true);t.HorizontalAlignment=HorizontalAlignment.Center;var bg=Box(t,color,18);bg.Padding=new Thickness(14,7,14,7);return Hit(bg,label,click);
  }
  static ControlTemplate scroll;
  public static void Scrolls(Window w){
   if(scroll==null)scroll=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
    <Grid Background='Transparent'><Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
     <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
     <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#76EAE8E1' Margin='2,3' CornerRadius='4'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
     <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
    </Track></Grid></ControlTemplate>");
   var bar=new Style(typeof(ScrollBar));var trigger=new Trigger{Property=ScrollBar.OrientationProperty,Value=Orientation.Vertical};trigger.Setters.Add(new Setter(FrameworkElement.WidthProperty,10d));trigger.Setters.Add(new Setter(Control.TemplateProperty,scroll));bar.Triggers.Add(trigger);w.Resources[typeof(ScrollBar)]=bar;
  }
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
  static LinearGradientBrush Smoke(bool translucent){
   var bg=new LinearGradientBrush{StartPoint=new Point(.08,0),EndPoint=new Point(.94,1)};
   string[] colors=translucent?new[]{"#DA645D50","#E5504D49","#DF4B494D","#E05F615A"}:new[]{"#6B6356","#504E49","#4C4A4D","#5C6057"};
   for(int i=0;i<4;i++)bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colors[i]),i/3.0));
   bg.Freeze();return bg;
  }
  public static void WindowSkin(Window w,bool title=false){
   w.Background=Smoke(false);w.Foreground=C(White);w.FontFamily=new FontFamily("Microsoft YaHei UI");Scrolls(w);
   if(title){
    w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.CanResize;
    WindowChrome.SetWindowChrome(w,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),CornerRadius=new CornerRadius(22),GlassFrameThickness=new Thickness(-1),UseAeroCaptionButtons=false});
   }
   w.SourceInitialized+=(s,e)=>{try{
    var hwnd=new WindowInteropHelper(w).Handle;int flag=2;DwmSetWindowAttribute(hwnd,33,ref flag,4);flag=1;DwmSetWindowAttribute(hwnd,20,ref flag,4);flag=0x004C504F;DwmSetWindowAttribute(hwnd,35,ref flag,4);
    flag=3;if(title&&DwmSetWindowAttribute(hwnd,38,ref flag,4)==0){var h=HwndSource.FromHwnd(hwnd);if(h!=null&&h.CompositionTarget!=null)h.CompositionTarget.BackgroundColor=Colors.Transparent;w.Background=Smoke(true);}
   }catch{}};
  }
  public static Grid Header(Window w,Action profile){
   var g=Split(36,-1,121,36,36);g.Height=40;Gap(g,0,0,0,14);g.Background=Brushes.Transparent;
   var mark=new Grid{Width=27,Height=27,VerticalAlignment=VerticalAlignment.Center};
   mark.Children.Add(new System.Windows.Shapes.Path{Stroke=C(Lime),StrokeThickness=3.3,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Data=Geometry.Parse("M 23,13 A 10,10 0 1 0 13,23 M 13,13 L 22,22")});
   mark.Children.Add(new Ellipse{Width=4,Height=4,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Fill=C(Lime)});At(g,mark);
   var title=T("迟德宝桌面",20,White,true);Gap(title,9);At(g,title,1);
   var prof=Split(25,-1);At(prof,G("\uE77B",14),0);At(prof,T("迟德宝",13,White,true),1);var chip=Box(prof,"#22FFFFFF",18);chip.Padding=new Thickness(9,0,7,0);
   var p=Hit(chip,"迟德宝 · 关于与支持",profile);Gap(p,0,3,13,3);At(g,p,2);
   var mini=Hit(Box(G("\uE921",13),"#14FFFFFF",16),"最小化",()=>w.WindowState=WindowState.Minimized);
   var close=Hit(Box(G("\uE8BB",13),"#18FFFFFF",16),"关闭",()=>w.Close());Gap(mini,2,4,2,4);Gap(close,2,4,2,4);At(g,mini,3);At(g,close,4);
   g.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;else if(e.LeftButton==MouseButtonState.Pressed)try{w.DragMove();}catch{}};
   return g;
  }
  static readonly string[] Labels={"应用面板","底栏","快捷键","桌面组件","通用设置","关于与支持","总览","使用指南","动效"};
  static readonly string[] Icons={"\uE80A","\uE7F4","\uE765","\uECAA","\uE713","\uE77B","\uE80F","\uE82D","\uE945"};
  public static void Nav(DockPanel host,TabControl tabs){
   var f=new FrameworkElementFactory(typeof(ContentPresenter));f.SetValue(ContentPresenter.ContentSourceProperty,"SelectedContent");f.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);f.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Stretch);tabs.Template=new ControlTemplate(typeof(TabControl)){VisualTree=f};
   host.Children.Remove(tabs);
   var rail=new StackPanel{Margin=new Thickness(6,8,6,8)};
   var sv=new ScrollViewer{Content=rail,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   var shell=Box(sv,"#330F0F0D",23);shell.Width=147;Gap(shell,0,0,17);Side(host,shell,Dock.Left);host.Children.Add(tabs);
   var map=new Dictionary<int,Action<bool>>();
   foreach(int n in new[]{6,0,1,3,8,2,4,7,5}){
    int i=n;var row=Split(32,-1);var ic=G(Icons[i],16);var text=T(Labels[i],13.5,White,true);Gap(text,5);At(row,ic);At(row,text,1);
    var surface=Box(row,"#00000000",20);surface.Height=38;surface.Padding=new Thickness(5,0,4,0);
    var btn=Hit(surface,Labels[i],()=>tabs.SelectedIndex=i);Gap(btn,0,1,0,1);rail.Children.Add(btn);
    map[i]=sel=>{surface.Background=C(sel?White:"#00000000");text.Foreground=C(sel?Ink:White);ic.Foreground=C(sel?Ink:i==5?Lime:Mute);};
    if(i==6||i==4){var l=new Border{Height=1,Background=C("#28FFFFFF")};Gap(l,9,7,9,7);rail.Children.Add(l);}
   }
   Action sync=()=>{foreach(var r in map)r.Value(r.Key==tabs.SelectedIndex);};
   tabs.SelectionChanged+=(s,e)=>{if(e.Source==tabs)sync();};sync();
  }
  public static StackPanel Page(string name,TabControl tabs){
   int n=tabs.Items.Count;var body=new StackPanel();bool flat=n==6||n==5;
   if(!flat){var caption=T(Labels[n],21,White,true);Gap(caption,0,0,0,9);body.Children.Add(caption);}
   var wrap=Box(body,flat?"#00000000":"#3024201D",20,flat?0:17);Gap(wrap,0,0,5,0);
   var viewport=new ScrollViewer{Content=wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
   tabs.Items.Add(new TabItem{Header=Labels[n],Content=viewport});return body;
  }
  public static void Compact(StackPanel panel){
   foreach(FrameworkElement item in panel.Children.OfType<FrameworkElement>()){
    if(item is CheckBox){var m=item.Margin;item.Margin=new Thickness(m.Left,6,m.Right,6);}
    if(item is TextBlock){var text=(TextBlock)item;text.TextWrapping=TextWrapping.Wrap;if(text.FontSize<16){var m=item.Margin;item.Margin=new Thickness(m.Left,Math.Min(10,m.Top),m.Right,Math.Min(9,m.Bottom));}}
   }
   for(int i=panel.Children.Count-2;i>=0;i--){
    var t=panel.Children[i] as TextBlock;var e=panel.Children[i+1] as FrameworkElement;
    if(t==null||!(e is Slider||e is ComboBox)||t.Text.Length>32)continue;
    panel.Children.RemoveAt(i+1);panel.Children.RemoveAt(i);
    var row=Split(-1,-1.14);t.Margin=new Thickness(0,4,10,4);e.Margin=new Thickness(0,3,0,3);At(row,t);At(row,e,1);row.MinHeight=35;panel.Children.Insert(i,row);
   }
  }
  public static BitmapSource FileThumb(string p,int width){
   using(var stream=File.OpenRead(p)){var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;im.DecodePixelWidth=width;im.StreamSource=stream;im.EndInit();im.Freeze();return im;}
  }
  public static void Profile(StackPanel panel,Window owner){
   var title=T("迟德宝桌面",24,White,true);Gap(title,0,0,0,14);panel.Children.Add(title);
   var info=new DockPanel{LastChildFill=true};
   var open=Pill("打开主页",Controller.OpenRepository,Lime,Ink);open.VerticalAlignment=VerticalAlignment.Center;Side(info,open,Dock.Right);
   var copyLink=Pill("复制地址",Controller.CopyProfileUrl);copyLink.VerticalAlignment=VerticalAlignment.Center;Gap(copyLink,3,0,8);Side(info,copyLink,Dock.Right);
   var contact=new StackPanel();var headline=T("迟德宝  ·  GitHub",14,White,true);contact.Children.Add(headline);
   var link=T(Controller.RepositoryUrl,13,Lime);Gap(link,0,3);contact.Children.Add(link);
   info.Children.Add(Hit(contact,"打开迟德宝的 GitHub 主页",Controller.OpenRepository));
   panel.Children.Add(Box(info,"#55171815",16,13));
   var meta=new DockPanel();Gap(meta,2,7,0,0);
   var license=Hit(T("开源许可  ↗",12,Mute),"查看版权与开源许可",()=>Process.Start(new ProcessStartInfo("notepad.exe",string.Concat((char)34,P.Combine(AppDomain.CurrentDomain.BaseDirectory,"LICENSE"),(char)34))));
   Side(meta,license,Dock.Right);meta.Children.Add(T("迟德宝桌面  ·  让常用软件、壁纸和组件随手可用。",12,Mute));panel.Children.Add(meta);
  }
 }

 public partial class Controller {
  static readonly string LocalDesk=GlassBoard.Store.Folder;
  static string LastName(out string file){
   string name="当前桌面";file=null;
   try{
    string key=File.ReadAllText(LocalDesk+@"\last-scene.txt").Trim();
    if(!System.Text.RegularExpressions.Regex.IsMatch(key,@"^(season-[1-4]|clip-[a-f0-9]{16})$"))return name;
    string scene=LocalDesk+@"\Scenes\"+key;
    file=scene+@"\cover.jpg";
    var match=System.Text.RegularExpressions.Regex.Match(File.ReadAllText(scene+@"\LivelyInfo.json"),"\"Title\"\\s*:\\s*\"([^\"]+)\"");
    if(match.Success)name=match.Groups[1].Value;
   }catch{}
   return name;
  }
  static FrameworkElement Circle(int amount,int total){
   int percent=total==0?0:(int)Math.Round(amount*100.0/total);
   var box=new Grid{Height=141,Width=141,HorizontalAlignment=HorizontalAlignment.Center};
   var circle=new Ellipse{Stroke=Studio.C("#26FFFFFF"),StrokeThickness=12,Margin=new Thickness(6)};box.Children.Add(circle);
   double start=-Math.PI/2+.10,span=6.08*percent/100.0;
   Func<double,double,Point> point=(r,a)=>new Point(70.5+r*Math.Cos(a),70.5+r*Math.Sin(a));
   var path=new StreamGeometry();using(var pen=path.Open()){
    pen.BeginFigure(point(58.5,start),false,false);
    pen.ArcTo(point(58.5,start+span),new Size(58.5,58.5),0,span>Math.PI,SweepDirection.Clockwise,true,false);
   }path.Freeze();box.Children.Add(new System.Windows.Shapes.Path{Data=path,Stroke=Studio.C(Studio.Lime),StrokeThickness=12,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
   var inner=new Ellipse{Stroke=Studio.C(Studio.Lilac),StrokeThickness=6,StrokeDashArray=new DoubleCollection(new[]{.21,.59}),Opacity=.86,Margin=new Thickness(23)};box.Children.Add(inner);
   var col=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};col.Children.Add(Studio.T(percent+"%",23,Studio.White,true));var t=Studio.T("已归类",11,Studio.Mute);t.HorizontalAlignment=HorizontalAlignment.Center;col.Children.Add(t);box.Children.Add(col);return box;
  }
  static void StartPanel(string file,string args=""){
   try{if(!File.Exists(file))throw new IOException("入口暂时不可用，请检查 "+file);Process.Start(new ProcessStartInfo(file,args){WorkingDirectory=P.GetDirectoryName(file),UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"迟德宝桌面");}
  }
  void Overview(StackPanel p,Window owner){
   var main=Studio.Split(-.84,-1.28);p.Children.Add(main);var panel=new StackPanel();
   int all=Prefs.Apps.Count,matched=Prefs.Apps.Count(a=>!FeatureRules.InGroup(a,"未分组")&&a.Group!="待修复");
   var intro=new StackPanel();intro.Children.Add(Studio.T("我的桌面",23,Studio.White,true));
   var summary=Studio.T(all+" 个入口    /    "+Prefs.Groups.Count+" 个分组",12,Studio.Mute);Studio.Gap(summary,0,5);intro.Children.Add(summary);panel.Children.Add(intro);
   var ring=Circle(matched,all);Studio.Gap(ring,0,24,0,24);panel.Children.Add(ring);
   var grid=Studio.Split(-1,-1);panel.Children.Add(grid);
   for(int i=0;i<2;i++){
    var stat=new StackPanel();var value=Studio.T((i==0?Prefs.Apps.Count(a=>a.Pinned):all-matched).ToString(),22,Studio.White,true);value.HorizontalAlignment=HorizontalAlignment.Center;stat.Children.Add(value);
    var note=Studio.T(i==0?"底栏固定":"待核对",12,Studio.Mute);note.HorizontalAlignment=HorizontalAlignment.Center;stat.Children.Add(note);Studio.At(grid,stat,i);
   }
   var launch=Studio.Pill("打开应用面板   ↗",()=>{owner.Close();Toggle(true);},Studio.Lime,Studio.Ink);Studio.Gap(launch,0,26);launch.Height=36;panel.Children.Add(launch);
   var left=Studio.Box(panel,"#3F211F1A",21,18);Studio.Gap(left,0,0,11);Studio.At(main,left);
   var right=new Grid();right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});right.RowDefinitions.Add(new RowDefinition{Height=new GridLength(144)});Studio.At(main,right,1);
   string file;string name=LastName(out file);
   var cover=Studio.Box(null,"#3E3C38",18);
   try{if(file!=null&&File.Exists(file))cover.Background=new ImageBrush(Studio.FileThumb(file,570)){Stretch=Stretch.UniformToFill};}catch{}
   var label=new DockPanel();var open=Studio.Box(Studio.G("\uE8A7",14),Studio.Ink,15);open.Width=open.Height=30;Studio.Side(label,open,System.Windows.Controls.Dock.Right);label.Children.Add(Studio.T(name,17,Studio.Ink,true));
   var desc=Studio.Box(label,"#EDFAF9F5",14);desc.Padding=new Thickness(13,6,7,6);desc.VerticalAlignment=VerticalAlignment.Bottom;Studio.Gap(desc,10,0,10,10);
   var badge=Studio.Box(Studio.T("当前壁纸",12,Studio.White,true),"#B5282624",13);badge.HorizontalAlignment=HorizontalAlignment.Left;badge.VerticalAlignment=VerticalAlignment.Top;Studio.Gap(badge,12,11);badge.Padding=new Thickness(12,5,12,5);
   var composite=new Grid();composite.Children.Add(badge);composite.Children.Add(desc);cover.Child=composite;
   var switcher=Studio.Hit(cover,"切换主题或添加视频",()=>{StartPanel(System.Reflection.Assembly.GetExecutingAssembly().Location,"open");owner.Close();});Studio.At(right,switcher);
   var small=Studio.Split(-1,-1);Studio.Gap(small,0,10);Studio.At(right,small,0,1);
   int count=Prefs.Apps.Count;
   foreach(int n in new[]{0,1}){
    int i=n;var text=new StackPanel();var first=new DockPanel();Studio.Side(first,Studio.G("\uE8A7",13,Studio.Ink),System.Windows.Controls.Dock.Right);first.Children.Add(Studio.T(i==0?"应用面板":"桌面组件",14,Studio.Ink,true));text.Children.Add(first);
    var amount=Studio.T((i==0?count:WidgetRules.Kinds.Count(k=>WidgetRules.Enabled(Prefs.Widgets,k))+(Prefs.Widgets.IslandEnabled?1:0)).ToString(),28,Studio.Ink,true);Studio.Gap(amount,0,13,0,3);text.Children.Add(amount);
    text.Children.Add(Studio.T(i==0?"软件及文件入口":(Prefs.Widgets.Weather?Prefs.Widgets.City+"天气已启用":"已开启组件"),12,"#4A4543"));
    var card=Studio.Box(text,i==0?Studio.White:Studio.Lilac,18,15);
    var b=Studio.Hit(card,i==0?"应用面板":"桌面组件",()=>{if(i==1)settingsTabs.SelectedIndex=3;else{owner.Close();Toggle(true);}});
    if(i==0)Studio.Gap(b,0,0,5);else Studio.Gap(b,5);Studio.At(small,b,i);
   }
   var links=Studio.Split(-1,-1,-1);Studio.Gap(links,0,11);p.Children.Add(links);
   var actions=new Action[]{()=>{owner.Close();OpenControlCenter();},()=>settingsTabs.SelectedIndex=2,()=>settingsTabs.SelectedIndex=5};
   var names=new[]{"控制中心","快捷键","迟德宝主页"};var logos=new[]{"\uE9E9","\uE765","\uE77B"};
   for(int j=0;j<3;j++){int idx=j;var hl=Studio.Split(34,-1,24);Studio.At(hl,Studio.G(logos[j],17,j==0?Studio.Lime:Studio.Mute));Studio.At(hl,Studio.T(names[j],13,Studio.White,true),1);Studio.At(hl,Studio.G("\uE76C",11,Studio.Mute),2);var btn=Studio.Hit(Studio.Box(hl,"#3D221E1C",16,8),names[j],actions[idx]);btn.Height=51;Studio.Gap(btn,0,0,j==2?0:9);Studio.At(links,btn,j);}
  }
 }
}
