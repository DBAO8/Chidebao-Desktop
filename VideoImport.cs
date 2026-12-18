using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace FourScenes {
 public static class VideoImport {
  internal static readonly string Tools=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tools")+Path.DirectorySeparatorChar;
#if VIDEO_IMPORT_TEST
  internal static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"模拟导入 Scenes");
#else
  internal static readonly string Root=Path.Combine(GlassBoard.Store.Folder,"Scenes");
#endif
  static readonly Encoding Utf=new UTF8Encoding(false);
  static readonly object Gate=new object();
  const string Limits="-protocol_whitelist file -format_whitelist mov,matroska,webm,mov,mp4,m4a,3gp,3g2,mj2,avi,flv,mpegts,mpeg,asf,ogg";
  static string Quote(string s){if(s.IndexOf('"')>=0)throw new ArgumentException("文件路径无效。");return "\""+s+"\"";}
  static void Progress(Action<string> cb,string s){if(cb!=null)cb(s);}
  static string Digest(Stream f){
   using(var sha=SHA256.Create()){return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
  }
  static string FileDigest(string p){using(var f=File.OpenRead(p))return Digest(f);}
  static string Json(string s){
   var r=new StringBuilder("\"");
   foreach(char c in s)if(c=='"'||c=='\\'||c<32||c=='\u2028'||c=='\u2029')r.Append("\\u"+((int)c).ToString("x4"));else r.Append(c);
   return r.Append('"').ToString();
  }
  static void CheckTree(string dir){
   for(DirectoryInfo d=new DirectoryInfo(dir);d!=null;d=d.Parent)
    if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("本地壁纸位置包含重定向目录，已停止写入。");
  }
  static string Run(bool probe,string args,int seconds){
   string exe=Tools+(probe?"ffprobe.exe":"ffmpeg.exe");
   if(!File.Exists(exe))throw new FileNotFoundException("请先恢复视频处理工具。找不到 "+exe);
   var result=new StringBuilder();var error=new StringBuilder();
   using(var p=new Process()){
    p.StartInfo=new ProcessStartInfo(exe,(probe?"-v error ":"-hide_banner -nostdin -n -loglevel error ")+args){
     CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
     StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Root
    };
    p.OutputDataReceived+=(o,e)=>{if(e.Data!=null&&result.Length<16384)result.AppendLine(e.Data);};
    p.ErrorDataReceived+=(o,e)=>{if(e.Data!=null&&error.Length<1500)error.AppendLine(e.Data);};
    p.Start();p.BeginErrorReadLine();p.BeginOutputReadLine();
    if(!p.WaitForExit(seconds*1000)){
     try{p.Kill();p.WaitForExit(5000);}catch(InvalidOperationException){}
     throw new IOException("处理视频超时，原文件未改动。");
    }
    p.WaitForExit();
    if(p.ExitCode!=0)throw new InvalidDataException("视频读取或转换失败，请使用完整的本地视频文件。\n"+error.ToString().Trim());
   }
   return result.ToString().Trim();
  }
  sealed class Media{
   public string Codec,Audio;
   public double Duration;
   public bool IsMp4;
  }
  static Media Inspect(string f){
   var data=Run(true,Limits+" -select_streams V:0 -show_entries stream=codec_name,width,height:format=format_name,duration -of default=nw=1 -i "+Quote(f),60);
   Media m=new Media();int w=0,h=0;
   foreach(var line in data.Split('\n')){
    var kv=line.Trim().Split('=');if(kv.Length!=2)continue;
    switch(kv[0]){
     case "codec_name":m.Codec=kv[1];break;
     case "width":int.TryParse(kv[1],out w);break;
     case "height":int.TryParse(kv[1],out h);break;
     case "format_name":m.IsMp4=kv[1].Split(',').Contains("mp4");break;
     case "duration":double.TryParse(kv[1],NumberStyles.Float,CultureInfo.InvariantCulture,out m.Duration);break;
    }
   }
   if(w<=0||h<=0||String.IsNullOrEmpty(m.Codec))throw new InvalidDataException("没有可播放的视频画面，音频或封面图片不能单独作为视频桌面。");
   m.Audio=Run(true,Limits+" -select_streams a:0 -show_entries stream=codec_name -of default=nw=1:nk=1 -i "+Quote(f),60);
   return m;
  }
  static void CheckCover(string path){
   using(var s=File.OpenRead(path)){
    var dec=BitmapDecoder.Create(s,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
    if(dec.Frames.Count==0||dec.Frames[0].PixelWidth<1||dec.Frames[0].PixelHeight<1)throw new InvalidDataException("封面无法读取。");
   }
  }
  static void RenderCover(string video,string cover,double position){
   string seek=position>0?"-ss "+position.ToString("0.###",CultureInfo.InvariantCulture)+" ":"";
   Run(false,Limits+" "+seek+"-i "+Quote(video)+" -map 0:V:0 -an -frames:v 1 -vf \"scale=800:800:force_original_aspect_ratio=decrease\" -q:v 2 -update 1 "+Quote(cover),90);
  }
  static string Metadata(string title){
   return "{\r\n  \"AppVersion\": \"2.0.7.0\",\r\n  \"Title\": "+Json(title)+",\r\n  \"Thumbnail\": \"cover.jpg\",\r\n  \"Preview\": null,\r\n  \"Desc\": \"本地视频壁纸\",\r\n  \"Author\": \"本机导入\",\r\n  \"License\": null,\r\n  \"Contact\": null,\r\n  \"Type\": 7,\r\n  \"FileName\": \"wallpaper.mp4\",\r\n  \"Arguments\": \"--mute=yes\",\r\n  \"Tags\": [],\r\n  \"IsAbsolutePath\": false\r\n}\r\n";
  }
  static bool Reuse(string dir,string hash,bool audio){
   if(!Directory.Exists(dir))return false;
   CheckTree(dir);
   foreach(string file in new[]{"wallpaper.mp4","cover.jpg","has-audio.txt","LivelyInfo.json","source.sha256","wallpaper.sha256"}){
    var f=new FileInfo(Path.Combine(dir,file));
    if(!f.Exists||(f.Attributes&FileAttributes.ReparsePoint)!=0||f.Length<=0||(file!="wallpaper.mp4"&&f.Length>8388608))throw new IOException("同名目录存在，但不是完整的导入记录。已保留原目录。");
   }
   if(File.ReadAllText(Path.Combine(dir,"source.sha256")).Trim()!=hash||
      File.ReadAllText(Path.Combine(dir,"wallpaper.sha256")).Trim()!=FileDigest(Path.Combine(dir,"wallpaper.mp4"))||
      File.ReadAllText(Path.Combine(dir,"has-audio.txt")).Trim()!=(audio?"1":"0"))throw new IOException("壁纸副本与导入记录不符，已保留原目录。");
   CheckCover(Path.Combine(dir,"cover.jpg"));return true;
  }
  static readonly string Removed=Path.Combine(Path.GetDirectoryName(Root),"已删除视频");
  static readonly string[] ClipFiles={"wallpaper.mp4","cover.jpg","source.sha256","wallpaper.sha256","LivelyInfo.json","has-audio.txt"};
  static void CheckFiles(string dir){
   CheckTree(dir);
   if(!Directory.Exists(dir))throw new IOException("找不到这个视频，请重新打开视频列表。");
   foreach(string f in Directory.GetFileSystemEntries(dir)){
    var name=Path.GetFileName(f);
    if((name!="sound.on"&&!ClipFiles.Contains(name))||
       (File.GetAttributes(f)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
     throw new IOException("视频目录中有其他文件或链接，已停止删除。");
    long size=new FileInfo(f).Length;
    if(size==0||(name!="wallpaper.mp4"&&size>8388608))throw new IOException("视频记录异常，已停止删除。");
   }
   if(ClipFiles.Any(f=>!File.Exists(Path.Combine(dir,f))))throw new IOException("导入记录不完整，已保留现有文件。");
  }
  static void VerifyClip(string key,string dir,bool remove){
   CheckFiles(dir);
   string hash=File.ReadAllText(Path.Combine(dir,"source.sha256")).Trim();
   string audio=File.ReadAllText(Path.Combine(dir,"has-audio.txt")).Trim();
   if(!System.Text.RegularExpressions.Regex.IsMatch(hash,@"\A[a-f0-9]{64}\z")||
      (key.StartsWith("season-",StringComparison.Ordinal)?File.ReadAllText(Path.Combine(dir,"wallpaper.sha256")).Trim()!=hash:"clip-"+hash.Substring(0,16)!=key)||(audio!="0"&&audio!="1"))
    throw new IOException("视频与导入记录不符，已停止删除。");
   if(!Reuse(dir,hash,audio=="1"))throw new IOException("找不到这个视频，请刷新列表。");
   try{
    var meta=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(File.ReadAllText(Path.Combine(dir,"LivelyInfo.json")));
    if(!Object.Equals(meta["FileName"],"wallpaper.mp4")||!Object.Equals(meta["Thumbnail"],"cover.jpg")||
       !Object.Equals(meta["IsAbsolutePath"],false)||!Object.Equals(meta["Type"],7))throw new InvalidDataException();
   }catch(Exception ex){throw new IOException("壁纸信息异常，已停止删除。",ex);}
   CheckFiles(dir);
   CheckTree(Removed);
   if(File.Exists(Removed))throw new IOException("“已删除视频”被同名文件占用，请检查存放位置。");
   SceneLink.CheckLink(key,false);
   if(remove)foreach(var f in Directory.GetFiles(dir))
    using(File.Open(f,FileMode.Open,FileAccess.Read,FileShare.None)){}
  }
  public static void CheckRemove(string key){RemoveCore(key,false);}
  public static void Remove(string key){RemoveCore(key,true);}
  static void RemoveCore(string key,bool remove){
   if(key==null||!System.Text.RegularExpressions.Regex.IsMatch(key,@"\A(?:clip-[a-f0-9]{16}|season-[1-4])\z"))throw new IOException("请选择已导入的视频。");
   if(!Monitor.TryEnter(Gate))throw new IOException("正在处理其他视频，请稍后再试。");
   try{
    string dir=Path.Combine(Root,key);
    VerifyClip(key,dir,remove);
    if(!remove)return;
    Directory.CreateDirectory(Removed);
    CheckTree(Removed);
    string archive=Path.Combine(Removed,DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+key+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
    bool detached=SceneLink.CheckLink(key,true);
    try{
     // One same-volume rename. Keep the complete imported copy available for recovery.
     Directory.Move(dir,archive);
    }catch{
     if(detached){
      try{SceneLink.Ensure(key);}
      catch(Exception ex){throw new IOException("已保留视频，但壁纸库入口恢复失败。请重新选择此视频。",ex);}
     }
     throw;
    }
   }catch(UnauthorizedAccessException ex){throw new IOException("没有权限处理此视频，请检查文件权限。",ex);}
   catch(IOException ex){
    int code=ex.HResult&65535;
    if(code==32||code==33)throw new IOException("视频仍被占用，请在播放器关闭后重试。",ex);
    throw;
   }
   finally{Monitor.Exit(Gate);}
  }
  public static string Import(string source,Action<string> progress){
   if(!Monitor.TryEnter(Gate))throw new IOException("上一个视频仍在导入，请稍后再试。");
   try{return ImportCore(source,progress);}
   catch(UnauthorizedAccessException ex){throw new IOException("当前账户不能读取视频或写入壁纸库。请检查文件权限。",ex);}
   finally{Monitor.Exit(Gate);}
  }
  static string ImportCore(string source,Action<string> progress){
   if(string.IsNullOrWhiteSpace(source)||source.Length<4||source[1]!=':'||source.Substring(2).Contains(":")||(source[2]!='\\'&&source[2]!='/'))throw new ArgumentException("请选择本地磁盘中的视频。");
   source=Path.GetFullPath(source);
   var src=new FileInfo(source);
   if(!src.Exists||src.Length==0)throw new FileNotFoundException("视频不存在、为空或仍在下载。",source);
   var drive=new DriveInfo(Path.GetPathRoot(source));
   if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)throw new IOException("请选择本地磁盘上的文件。");
   if((src.Attributes&FileAttributes.Offline)!=0)throw new IOException("请先将云端文件下载到本地。");
   CheckTree(Root);Directory.CreateDirectory(Root);CheckTree(Root);
   Progress(progress,"正在核对视频内容…");
   FileStream input;
   try{input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan);}
   catch(IOException ex){throw new IOException("视频暂时无法读取。请等下载完成或关闭正在写入它的程序。",ex);}
   using(input){
    var hash=Digest(input);string key="clip-"+hash.Substring(0,16);
    var dir=Path.Combine(Root,key);
    var m=Inspect(source);bool sound=m.Audio!="";
    if(Reuse(dir,hash,sound)){Progress(progress,"已找到相同视频，直接使用原壁纸。");return key;}
    string stage=Path.Combine(Root,".import-"+Guid.NewGuid().ToString("N"));
    if(Directory.Exists(stage)||File.Exists(stage))throw new IOException("临时目录占用，请重试。");
    Directory.CreateDirectory(stage);
    bool moved=false;
    try{
     CheckTree(stage);string video=Path.Combine(stage,"wallpaper.mp4"),cover=Path.Combine(stage,"cover.jpg");
     bool safe=m.Codec=="h264"&&(!sound||m.Audio=="aac");
     bool copy=safe&&m.IsMp4&&Path.GetExtension(source).Equals(".mp4",StringComparison.OrdinalIgnoreCase);
     if(copy){
      Progress(progress,"正在原样复制视频和音轨…");input.Position=0;
      using(var f=new FileStream(video,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(f,1024*1024);
     }else{
      Progress(progress,safe?"正在无损封装视频…":"正在转为兼容格式，保留完整时长…");
      string vc=m.Codec=="h264"?"-c:v copy":"-vf \"pad=ceil(iw/2)*2:ceil(ih/2)*2\" -c:v libx264 -preset fast -crf 18 -pix_fmt yuv420p -threads 6";
      string ac=!sound?"-an":m.Audio=="aac"?"-c:a copy":"-c:a aac -b:a 192k";
      Run(false,Limits+" -i "+Quote(source)+" -map 0:V:0 -map 0:a:0? -sn -dn "+vc+" "+ac+" -movflags +faststart "+Quote(video),21600);
     }
     if(!File.Exists(video)||new FileInfo(video).Length==0)throw new InvalidDataException("没有生成可用视频。");
     var saved=Inspect(video);
     if(saved.Codec!="h264"||saved.Audio!=(sound?"aac":"")||!saved.IsMp4||(m.Duration>0&&saved.Duration>0&&saved.Duration+0.5<m.Duration))throw new InvalidDataException("视频封装或时长校验失败。未替换任何壁纸。");
     Progress(progress,"正在提取真实画面并校验文件…");
     RenderCover(video,cover,Math.Min(2,m.Duration*0.15));
     if(!File.Exists(cover))RenderCover(video,cover,0);
     CheckCover(cover);
     string outputHash=FileDigest(video);
     if(copy&&outputHash!=hash)throw new IOException("复制校验未通过，请检查磁盘空间。");
     File.WriteAllText(Path.Combine(stage,"source.sha256"),hash,Utf);
     File.WriteAllText(Path.Combine(stage,"wallpaper.sha256"),outputHash,Utf);
     File.WriteAllText(Path.Combine(stage,"has-audio.txt"),sound?"1":"0",Utf);
     File.WriteAllText(Path.Combine(stage,"LivelyInfo.json"),Metadata(Path.GetFileNameWithoutExtension(source)),Utf);
     try{Directory.Move(stage,dir);moved=true;}
     catch(IOException){if(!Reuse(dir,hash,sound))throw;}
     Progress(progress,sound?"导入完成，已保留原视频的声音。":"导入完成，原视频没有音轨。");
     return key;
    }finally{
     if(!moved)try{
      CheckTree(stage);
      foreach(string name in new[]{"wallpaper.mp4","cover.jpg","source.sha256","wallpaper.sha256","has-audio.txt","LivelyInfo.json"}){
       string f=Path.Combine(stage,name);if(File.Exists(f))File.Delete(f);
      }
      Directory.Delete(stage,false);
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
   }
  }
 }
}

