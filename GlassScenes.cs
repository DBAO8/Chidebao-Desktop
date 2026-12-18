using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GlassBoard;
using WPath=System.IO.Path;

namespace FourScenes {
 partial class Scenes {
  #if VIDEO_IMPORT_TEST
  static readonly string Data=WPath.Combine(AppDomain.CurrentDomain.BaseDirectory,"模拟导入");
  #else
  static readonly string Data=GlassBoard.Store.Folder;
  #endif
  static readonly string Root=VideoImport.Root;
  static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static readonly string Library=Local+@"\Lively Wallpaper\Library";
  static readonly string Last=Data+@"\last-scene.txt";
  static readonly string[] Legacy={"tv","wave","rain","ink"};
  static readonly string[] Keys={"season-1","season-2","season-3","season-4"};
  static readonly string[] Names={"海风启程","飞瀑惊跃","湖畔小憩","椰影假日"};
  static readonly string[] Events={"open","restore","tv","wave","rain","ink","panel","overview","season-1","season-2","season-3","season-4"};
  static readonly string Prefix=@"Local\GlassBoard.SceneSwitch.v1.";
  static EventWaitHandle[] handles;
  static Controller controller;
  static Window picker;
  static DispatcherTimer timer;
  static string current="orig";
  static string MapKey(string key){
   int i=Array.IndexOf(Legacy,key);return i<0?key:Keys[i];
  }
  static bool Available(string key){
   if(!IsClip(key))return false;
   return File.Exists(WPath.Combine(Root,key,"wallpaper.mp4"))&&File.Exists(WPath.Combine(Root,key,"cover.jpg"))&&File.Exists(WPath.Combine(Root,key,"LivelyInfo.json"));
  }
  static string Fallback(string exclude){
   return Keys.FirstOrDefault(k=>k!=exclude&&Available(k))??Videos().FirstOrDefault(k=>k!=exclude)??"orig";
  }
  static string Initial(string token){
   string direct=MapKey(token);
   if(Available(direct))return direct;
   try{
    if(File.Exists(Last)){
     string k=MapKey(File.ReadAllText(Last).Trim());
     if(Available(k)||k=="orig")return k;
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}
   return Fallback(null);
  }
  static string active;
  static string ReviewSubfolder="Review";
  static void Log(string s){Store.Trace("SCENES "+s);}
  static void Error(Exception ex){Store.Log(ex);MessageBox.Show(ex.Message,"迟德宝桌面",MessageBoxButton.OK,MessageBoxImage.Warning);}
  static string Project(string key){return key=="orig" ? priorProject : Library+@"\wallpapers\GlassBoard-"+key;}
  static string LivelyExe(){
   foreach(var p in Process.GetProcessesByName("Lively")){
    try{string f=p.MainModule.FileName;
     if(f.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+@"\WindowsApps\12030rocksdanister.LivelyWallpaper_",StringComparison.OrdinalIgnoreCase)&&f.EndsWith(@"\Build\Lively.exe",StringComparison.OrdinalIgnoreCase))return f;
    }catch(Exception e){Store.Log(e);}finally{p.Dispose();}
   }
   return null;
  }
  static void SendWallpaper(string key){
   if(IsClip(key))SceneLink.Ensure(key);if(key!="orig"&&!Keys.Contains(key)&&!IsClip(key))throw new InvalidDataException("无法识别这张壁纸。");
   var path=Project(key);
   if(key=="orig" && String.IsNullOrEmpty(path)){CloseOurWallpaper();return;}
   string check=Local+@"\Packages\12030rocksdanister.LivelyWallpaper_97hta09mmv6hy\LocalCache\Local\Lively Wallpaper\Library"+path.Substring(Library.Length);
   if(!File.Exists(check+@"\LivelyInfo.json"))throw new FileNotFoundException("壁纸文件找不到了，请检查 Lively Wallpaper 壁纸库。");
   string exe=LivelyExe();
   if(exe==null){
    Process.Start("explorer.exe",@"shell:AppsFolder\12030rocksdanister.LivelyWallpaper_97hta09mmv6hy!App");
    for(int i=0;i<22 && exe==null;i++){Thread.Sleep(300);exe=LivelyExe();}
    if(exe==null)throw new Exception("请先从开始菜单启动 Lively Wallpaper，再切换主题。");
    Thread.Sleep(1700);
   }
   using(var p=Process.Start(new ProcessStartInfo(exe,"setwp --file \""+path+"\" --monitor 1"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
    if(p!=null && p.WaitForExit(1500) && p.ExitCode!=0)throw new Exception("壁纸未能切换。请打开 Lively Wallpaper 后重试。");
   }
  }
  static void Commit(string key){
   Log("Wallpaper "+key);
   active=key;
   current=key;File.WriteAllText(Last,key);PrepareSound(key);
  }
  static void RestoreWallpaper(){try{SendWallpaper("orig");active="orig";}catch(Exception ex){Error(ex);}}
  static void Recover(){try{DesktopVisibility.Recover();}catch(Exception ex){Store.Log(ex);}try{TaskbarAutoHide.Restore();}catch(Exception ex){Store.Log(ex);}}
  static void Undo(){
   try{DesktopVisibility.RestoreOriginal();}catch(Exception ex){Store.Log(ex);}
   try{TaskbarAutoHide.Restore();}catch(Exception ex){Store.Log(ex);}
   if(active!=null && active!="orig" && Matches(active))RestoreWallpaper();
   Log("Exit, original wallpaper and shell requested");
  }
  static SolidColorBrush Col(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
  static TextBlock Txt(string s,int size,string color,bool strong=false){
   return new TextBlock{Text=s,FontSize=size,Foreground=Col(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
  }
  static Button Bare(FrameworkElement el){
   var b=new Button{Cursor=Cursors.Hand,Content=el,Background=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
   var view=new FrameworkElementFactory(typeof(ContentPresenter));view.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(Button.ContentProperty));
   b.Template=new ControlTemplate(typeof(Button)){VisualTree=view};
   return b;
  }
  static Button Flat(string label,bool primary=false){
   var z=new Border{Background=Col(primary?"D7E5FF":"293245"),CornerRadius=new CornerRadius(9),Padding=new Thickness(16,9,16,9),Child=Txt(label,14,primary?"162644":"F3F7FF",true)};
   var b=Bare(z);
   b.MouseEnter+=(s,e)=>z.Background=Col(primary?"FFFFFF":"374966");
   b.MouseLeave+=(s,e)=>z.Background=Col(primary?"D7E5FF":"293245");
   b.Click+=(s,e)=>Log("Choice "+label);
   System.Windows.Automation.AutomationProperties.SetName(b,label);return b;
  }
  static void Proof(){
   try{
    var dir=WPath.Combine(Data,ReviewSubfolder);Directory.CreateDirectory(dir);
    var area=SystemParameters.WorkArea;
    string report=DateTime.Now.ToString("s")+" "+area+" AutoHide="+TaskbarAutoHide.Enabled+" nativeHidden="+DesktopVisibility.IsHidden(true)+" replacement="+controller.Prefs.ReplaceWindowsTaskbar+" iconsHidden="+DesktopVisibility.IsHidden(false)+"\r\n";
    var visual=new DrawingVisual();
    using(var g=visual.RenderOpen()){
     foreach(var w in Application.Current.Windows.OfType<GlassWindow>().Where(w=>w.IsVisible && (w is DockWindow || w is WidgetWindow || w is BoardWindow))){
      w.UpdateLayout();report+=w.Title+" "+w.Left+","+w.Top+" "+w.ActualWidth+"x"+w.ActualHeight+"\r\n";
      var pic=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth*1.5),(int)Math.Ceiling(w.ActualHeight*1.5),144,144,PixelFormats.Pbgra32);
      pic.Render(w);g.DrawImage(pic,new Rect(w.Left,w.Top,w.ActualWidth,w.ActualHeight));
     }
    }
    var page=new RenderTargetBitmap((int)Math.Round(SystemParameters.PrimaryScreenWidth*1.5),(int)Math.Round(SystemParameters.PrimaryScreenHeight*1.5),144,144,PixelFormats.Pbgra32);
    page.Render(visual);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(page));
    using(var file=File.Create(dir+@"\layout.png"))enc.Save(file);
    File.WriteAllText(dir+@"\review.txt",report);
   }catch(Exception ex){Store.Log(ex);}
  }
  static void OnEvent(string token){
   if(token=="restore"){if(!Busy)controller.Quit();}
   else if(token=="open")Show();
   else if(token=="overview"){controller.Settings(6);Log("Overview requested");}
   else if(token=="panel")controller.Toggle(true);
   else if(Available(MapKey(token)))Pick(MapKey(token));
  }
  [STAThread]public static int Main(string[] args){
   string action=args.Length>0?args[0]:(System.IO.Path.GetFileNameWithoutExtension(System.Reflection.Assembly.GetExecutingAssembly().Location)=="迟德宝桌面"?"overview":"start");
   if(action=="--startup")action="start";
   if(action.StartsWith("--"))return GlassBoard.Program.Main(args);
   if(!Events.Contains(action)&&action!="start"&&action!="review")return 2;
   bool created;
   using(var mutex=new Mutex(true,@"Local\GlassBoard.Desktop.v1",out created)){
    if(!created){
     try{using(var ev=EventWaitHandle.OpenExisting(Prefix+((action=="start"||action=="review")?"open":action)))ev.Set();}
     catch(WaitHandleCannotBeOpenedException){MessageBox.Show("另一版本正在运行，请先从托盘退出它，再打开迟德宝桌面。","迟德宝桌面");return 1;}
     return 0;
    }
    try{
     Recover();
     if(action=="restore"){RestoreWallpaper();return 0;}
     handles=Events.Select(t=>new EventWaitHandle(false,EventResetMode.AutoReset,Prefix+t)).ToArray();
     Directory.CreateDirectory(Data);
     priorProject=ReadPriorProject();
     current=Initial(action);
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     app.Exit+=(s,e)=>Undo();
     app.DispatcherUnhandledException+=(s,e)=>{Error(e.Exception);e.Handled=true;};
     controller=new Controller();
     Log(DesktopVisibility.SetHidden(false,true));
     app.SessionEnding+=(s,e)=>controller.SaveSession();
     string initial=current;
     if(initial=="orig"){active="orig";}
     else if(Matches(initial)&&LivelyExe()!=null){Commit(initial);}
     else app.Dispatcher.BeginInvoke(new Action(async ()=>{
       try{
        await SwitchTo(initial);
        if(picker!=null){DrawVideoList();RefreshThemes();}
        string lastPick=pendingKey; pendingKey=null;
        if(lastPick!=null&&Available(lastPick))Pick(lastPick);
       }
       catch(Exception ex){Error(ex);}
     }));
     timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(230)};
     timer.Tick+=(s,e)=>{SyncSound();for(int i=0;i<Events.Length;i++)if(!Busy&&handles[i].WaitOne(0)){OnEvent(Events[i]);break;}};
     timer.Start();
     if(action=="review"){
      var verify=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};int n=0;
      verify.Tick+=(s,e)=>{Proof();if(++n>=4)verify.Stop();};verify.Start();
     }
     if(action=="open"||action=="panel"||action=="overview")OnEvent(action);
     app.Run();GC.KeepAlive(controller);return 0;
    }catch(Exception ex){Undo();Error(ex);return 1;}
    finally{if(handles!=null)foreach(var h in handles)h.Dispose();}
   }
  }
 }
}

