using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace FourScenes {
 internal static class SceneLink {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sa,uint how,uint flags,IntPtr t);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool DeviceIoControl(SafeFileHandle h,uint code,byte[] input,int len,IntPtr output,int outlen,out int returned,IntPtr overlapped);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder path,uint size,uint flags);
  static string Final(string p){
   using(var h=CreateFile(p,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
    var b=new StringBuilder(1024);
    uint n=h.IsInvalid?0:GetFinalPathNameByHandle(h,b,1024,0);if(n==0||n>=1024)throw new IOException("无法检查视频目录。");
    return b.ToString().Replace(@"\\?\", "");
   }
  }
#if VIDEO_IMPORT_TEST
  internal static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"模拟壁纸库");
#else
  static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)+@"\Packages\12030rocksdanister.LivelyWallpaper_97hta09mmv6hy\LocalCache\Local\Lively Wallpaper\Library\wallpapers";
#endif
  static string ClipPath(string key){
   if(key==null||!System.Text.RegularExpressions.Regex.IsMatch(key,@"\A(?:clip-[a-f0-9]{16}|season-[1-4])\z"))throw new IOException("视频编号无效。");
   return Path.Combine(VideoImport.Root,key);
  }
  // Only unlink our own junction. Never traverse its contents to remove a video.
  internal static bool CheckLink(string key,bool detach){
   string source=ClipPath(key),dest=Path.Combine(Home,"GlassBoard-"+key);
   if(!String.Equals(Final(source),source,StringComparison.OrdinalIgnoreCase))throw new IOException("无法确认视频所在目录。");
   if(!Directory.Exists(Home)||!String.Equals(Final(Home),Home,StringComparison.OrdinalIgnoreCase))throw new IOException("无法确认 Lively 壁纸库位置。");
   FileAttributes flags;
   try{flags=File.GetAttributes(dest);}catch(FileNotFoundException){return false;}
   const FileAttributes required=FileAttributes.ReparsePoint|FileAttributes.Directory;
   if((flags&required)!=required||!String.Equals(Final(dest),source,StringComparison.OrdinalIgnoreCase))
    throw new IOException("壁纸库中存在其他同名项目，已停止删除。");
   if(detach)Directory.Delete(dest,false);
   return true;
  }
  public static void Ensure(string key){
   string source=ClipPath(key),home=Home,dest=Path.Combine(home,"GlassBoard-"+key);
   if(!File.Exists(source+@"\wallpaper.mp4")||!File.Exists(source+@"\LivelyInfo.json")||!String.Equals(Final(source),source,StringComparison.OrdinalIgnoreCase))throw new IOException("无法确认视频所在目录。");
   if(!Directory.Exists(home))throw new IOException("找不到这台电脑的 Lively 壁纸库。");
   if(!Directory.Exists(dest)){
    Directory.CreateDirectory(dest);
    if(File.GetAttributes(dest).HasFlag(FileAttributes.ReparsePoint)||Directory.GetFileSystemEntries(dest).Length!=0)throw new IOException("壁纸库中有同名项目，已保留原内容。");
    byte[] raw=Encoding.Unicode.GetBytes(@"\??\"+source),display=Encoding.Unicode.GetBytes(source);
    byte[] data;
    using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
     w.Write(0xA0000003U);w.Write((ushort)(raw.Length+display.Length+12));w.Write((ushort)0);
     w.Write((ushort)0);w.Write((ushort)raw.Length);w.Write((ushort)(raw.Length+2));w.Write((ushort)display.Length);
     w.Write(raw);w.Write((ushort)0);w.Write(display);w.Write((ushort)0);data=m.ToArray();
    }
    using(var h=CreateFile(dest,0x40000000,0,IntPtr.Zero,3,0x02200000,IntPtr.Zero)){
     int returned;
     if(h.IsInvalid||!DeviceIoControl(h,0x000900a4,data,data.Length,IntPtr.Zero,0,out returned,IntPtr.Zero))
      throw new IOException("创建壁纸库入口失败，请检查目录权限。错误 "+Marshal.GetLastWin32Error());
    }
   }
   if(!String.Equals(Final(dest),source,StringComparison.OrdinalIgnoreCase))throw new IOException("视频库已有其他同名目录，未更改该目录。");
  }
 }
}
