using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GlassBoard;

namespace FourScenes {
 partial class Scenes {
  static bool switching,removing;
  static bool Busy {get{return importing||removing||switching;}}
  static readonly string LivelyData=Local+@"\Packages\12030rocksdanister.LivelyWallpaper_97hta09mmv6hy\LocalCache\Local\Lively Wallpaper";
  static readonly string LayoutPath=Path.Combine(LivelyData,"WallpaperLayout.json");
  static string pendingKey;
  static bool Matches(string key){
   try{
    var screens=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(File.ReadAllText(LayoutPath));
    string display=System.Windows.Forms.Screen.PrimaryScreen.DeviceName;
    foreach(var row in screens){
     var screen=row["LivelyScreen"] as Dictionary<string,object>;
     if(screen==null||!Object.Equals(screen["DeviceName"],display)||Object.Equals(screen["isStale"],true))continue;
     return String.Equals(row["LivelyInfoPath"] as string,Project(key),StringComparison.OrdinalIgnoreCase);
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(KeyNotFoundException){}
   return false;
  }
  // Only decode the selected wallpaper. No screenshots of the user's open windows.
  static BitmapSource Decode(Stream data){
   var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=data;b.EndInit();b.Freeze();return b;
  }
  static string priorProject;
  static string ReadPriorProject(){
   try{
    var screens=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(File.ReadAllText(LayoutPath));
    foreach(var row in screens){
     var screen=row["LivelyScreen"] as Dictionary<string,object>;
     if(screen==null||!Object.Equals(screen["DeviceName"],System.Windows.Forms.Screen.PrimaryScreen.DeviceName)||Object.Equals(screen["isStale"],true))continue;
     string value=row["LivelyInfoPath"] as string;
     if(String.IsNullOrEmpty(value)||value.IndexOf('"')!=-1)continue;
     var path=Path.GetFullPath(value);
     if(path.StartsWith(Library+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return path;
    }
   }catch(Exception ex){Log("未读取到 Lively 上一张壁纸。"+ex.Message);}
   return null;
  }
  static void CloseOurWallpaper(){
   if(!IsClip(active)||!Matches(active))return;
   var exe=LivelyExe();if(exe==null)return;
   using(var proc=Process.Start(new ProcessStartInfo(exe,"closewp --monitor 1"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
    if(proc!=null&&proc.WaitForExit(5000)&&proc.ExitCode!=0)throw new IOException("请在 Lively 中关闭当前壁纸。");
   }
  }
  static BitmapSource Poster(string key){
   bool video=IsClip(key);
   if(video)try{
    string file=Path.Combine(Root,key,"wallpaper.mp4");
    var cfg=new ProcessStartInfo(Path.Combine(VideoImport.Tools,"ffmpeg.exe"),"-hide_banner -nostdin -v error -protocol_whitelist file -i \""+file+"\" -map 0:V:0 -an -frames:v 1 -vf \"scale=1920:1080:force_original_aspect_ratio=decrease\" -q:v 2 -f image2pipe -c:v mjpeg pipe:1"){
     CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,WorkingDirectory=Root};
    using(var proc=Process.Start(cfg))using(var output=new MemoryStream()){
     var copy=proc.StandardOutput.BaseStream.CopyToAsync(output);
     if(!proc.WaitForExit(1400)){proc.Kill();proc.WaitForExit(700);}
     if(copy.Wait(700)&&proc.HasExited&&proc.ExitCode==0&&output.Length>0){output.Position=0;return Decode(output);}
    }
   }catch(Exception ex){Log("First frame unavailable: "+ex.Message);}
   string path=Path.Combine(Root,key,"cover.jpg");
   using(var f=File.OpenRead(path))return Decode(f);
  }
  [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder b,int n);
  [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
  [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int ExStyle(IntPtr h,int index);
  [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetStyle(IntPtr h,int index,int value);
  [DllImport("dwmapi.dll")]static extern int DwmFlush();
  // Put a click-through tool window directly in front of the desktop, behind all
  // regular programs and widgets. It is briefly owned by the shell, never topmost.
  sealed class Handoff : IDisposable {
   readonly Window panel;
   IntPtr hwnd;
   public Handoff(BitmapSource image){
    var brush=new ImageBrush(image){Stretch=Stretch.UniformToFill};brush.Freeze();
    panel=new Window{Title="壁纸切换",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
     ShowActivated=false,Focusable=false,ShowInTaskbar=false,AllowsTransparency=true,
     Background=brush,Opacity=0,IsHitTestVisible=false,WindowStartupLocation=WindowStartupLocation.Manual,
     Left=0,Top=0,Width=SystemParameters.PrimaryScreenWidth,Height=SystemParameters.PrimaryScreenHeight};
   }
   void Place(){
    IntPtr shell=GetShellWindow();
    if(shell==IntPtr.Zero)throw new IOException("桌面窗口尚未就绪。");
    IntPtr after=GetWindow(shell,3);
    for(int i=0;i<96&&after!=IntPtr.Zero;i++){
     if(after==hwnd)return;
     var cls=new StringBuilder(48);GetClassName(after,cls,48);
     if(cls.ToString()!="WorkerW"&&cls.ToString()!="Progman")break;
     after=GetWindow(after,3);
    }
    if(!SetWindowPos(hwnd,after,0,0,0,0,0x213))throw new IOException("无法准备壁纸画面。");
   }
   public async Task Present(){
    var helper=new WindowInteropHelper(panel);helper.Owner=GetShellWindow();hwnd=helper.EnsureHandle();
    SetStyle(hwnd,-20,(ExStyle(hwnd,-20)|0x080000a0)&~0x40000);
    panel.Show();Place();panel.Opacity=1;panel.UpdateLayout();
    await panel.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
    await Task.Delay(42);Place();DwmFlush();
    if(!IsWindowVisible(hwnd))throw new IOException("壁纸预览未能显示。");
   }
   public void Dispose(){if(hwnd!=IntPtr.Zero)panel.Close();}
  }
  static async Task WaitReady(string key){
   var clock=Stopwatch.StartNew();
   while(clock.ElapsedMilliseconds<9500){
    await Task.Delay(65);
    if(!Matches(key))continue;
    // Lively writes the layout once the new renderer has attached to the monitor.
    // Check again after the new surface has been composited.
    await Task.Delay(140);
    if(Matches(key)){DwmFlush();return;}
   }
   throw new IOException("新壁纸尚未就绪，请稍后重试。");
  }
  static async Task SwitchTo(string key){
   if(switching)throw new InvalidOperationException("正在切换壁纸。");
   if(!IsClip(key)&&key!="orig")throw new InvalidDataException("壁纸编号无效。");
   if(active==key&&Matches(key))return;
   switching=true;var previous=active;
   try{
    if(IsClip(key))SceneLink.Ensure(key);
    if(key=="orig"){
     await Task.Run(()=>SendWallpaper(key));
     Commit(key);return;
    }
    string dir=Path.Combine(LivelyData,"Library","wallpapers","GlassBoard-"+key);
    if(!File.Exists(Path.Combine(dir,"LivelyInfo.json")))throw new IOException("壁纸文件不完整。");
    var image=await Task.Run(()=>Poster(key));
    using(var handoff=new Handoff(image)){
     await handoff.Present();
     Log("Frame ready "+key);
     Exception failure=null;
     try {
      await Task.Run(()=>SendWallpaper(key));
      await WaitReady(key);
      Commit(key);
      Log("Handoff ready "+key);
     }catch(Exception ex){failure=ex;}
     if(failure!=null){
      if(previous!=null&&previous!="orig"&&!Matches(previous)){
       try{await Task.Run(()=>SendWallpaper(previous));await WaitReady(previous);Commit(previous);}
       catch(Exception ex){Log("Rollback failed: "+ex.Message);}
      }
      throw failure;
     }
    }
   }finally{switching=false;}
  }
 }
}


