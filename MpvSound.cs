using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace FourScenes {
 // Only a verified Lively process playing a whitelisted local scene can be muted.
 // The caller schedules retries. No worker, volume change or persistent IPC connection.
 static class MpvSound {
  const string Family="12030rocksdanister.LivelyWallpaper_97hta09mmv6hy";
  static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly object Gate=new object();
  static readonly Stopwatch Clock=Stopwatch.StartNew();
  static readonly int Session=ThisSession();
  static Candidate cached;
  static string lastKey;
  static long nextScan;
  static int ThisSession(){using(var p=Process.GetCurrentProcess())return p.SessionId;}
  static bool ValidKey(string key){return key!=null && Regex.IsMatch(key,@"\A(?:redmoon|clip-[0-9a-f]{16}|season-[1-4])\z",RegexOptions.CultureInvariant);}
  static bool Wanted(string key,string path){
   if(!ValidKey(key)||String.IsNullOrEmpty(path))return false;
   string tail=@"\Lively Wallpaper\Library\wallpapers\GlassBoard-"+key+@"\wallpaper.mp4";
   return CI.Equals(path,Local+tail) ||
    CI.Equals(path,Local+@"\Packages\"+Family+@"\LocalCache\Local"+tail) ||
    CI.Equals(path,System.IO.Path.Combine(VideoImport.Root,key,"wallpaper.mp4"));
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
  static extern int GetPackageFamilyName(IntPtr process,ref int size,StringBuilder name);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool QueryFullProcessImageNameW(IntPtr process,int flags,StringBuilder image,ref int size);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);
  static string Image(Process p){
   if(p.SessionId!=Session||p.HasExited)throw new IOException("播放器会话已变化");
   int n=256;var text=new StringBuilder(n);
   if(GetPackageFamilyName(p.Handle,ref n,text)!=0||!CI.Equals(text.ToString(),Family))
    throw new IOException("不是指定的 Lively 应用包");
   n=1024;text=new StringBuilder(n);
   if(!QueryFullProcessImageNameW(p.Handle,0,text,ref n))throw new IOException("无法核对播放器路径");
   return text.ToString();
  }
  sealed class Candidate {
   internal string Key,Pipe;
   internal int Pid,Parent;
   internal long Start,ParentStart;
   internal bool Check(bool first){
    try {
     using(var p=Process.GetProcessById(Pid))
     using(var parent=Process.GetProcessById(Parent)){
      long start=p.StartTime.ToUniversalTime().Ticks, parentStart=parent.StartTime.ToUniversalTime().Ticks;
      if(parentStart>start||(!first&&(Start!=start||ParentStart!=parentStart)))return false;
      string parentExe=Image(parent), image=Image(p);
      string programFiles=Environment.GetEnvironmentVariable("ProgramW6432");
      if(String.IsNullOrEmpty(programFiles))programFiles=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
      string prefix=programFiles+@"\WindowsApps\12030rocksdanister.LivelyWallpaper_";
      if(!Regex.IsMatch(parentExe,@"\A"+Regex.Escape(prefix)+@"[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+_(?:x64|x86|arm64)__97hta09mmv6hy\\Build\\Lively\.exe\z",
         RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return false;
      if(!CI.Equals(image,Path.Combine(Path.GetDirectoryName(parentExe),@"plugins\mpv\mpv.exe")))return false;
      if(first){Start=start;ParentStart=parentStart;}
      return !p.HasExited&&!parent.HasExited;
     }
    }catch{return false;}
   }
  }
  static Candidate Find(string key){
   if(cached!=null && cached.Key==key && cached.Check(false))return cached;
   if(cached!=null){cached=null;nextScan=0;}
   if(lastKey==key && Clock.ElapsedMilliseconds<nextScan)return null;
   lastKey=key;nextScan=Clock.ElapsedMilliseconds+1250;
   // No polling WMI loop. Positive entries remain cached for this exact PID and
   // creation time, negative entries expire so a newly started scene can attach.
   string q="SELECT ProcessId,ParentProcessId,CommandLine FROM Win32_Process WHERE Name='mpv.exe' AND SessionId="+Session.ToString(CultureInfo.InvariantCulture);
   using(var query=new ManagementObjectSearcher(q)){
    query.Options.Timeout=TimeSpan.FromMilliseconds(650);
    query.Options.ReturnImmediately=true;
    query.Options.Rewindable=false;
    using(var results=query.Get())foreach(ManagementObject row in results)using(row){
     string args=row["CommandLine"] as string;
     if(String.IsNullOrEmpty(args))continue;
     var file=Regex.Match(args,@"\s(?:""(?<file>[^""]+)""|(?<file>[^\s""]+))\s*\z",RegexOptions.CultureInvariant);
     if(!file.Success||!Wanted(key,file.Groups["file"].Value))continue;
     var pipes=Regex.Matches(args,@"(?:^|\s)--input-ipc-server=(mpvsocket[a-zA-Z0-9._-]{1,80})(?=\s|$)",RegexOptions.CultureInvariant);
     if(pipes.Count!=1)continue;
     var candidate=new Candidate{Key=key,Pid=Convert.ToInt32(row["ProcessId"]),Parent=Convert.ToInt32(row["ParentProcessId"]),Pipe=pipes[0].Groups[1].Value};
     if(candidate.Check(true)){cached=candidate;return candidate;}
    }
   }
   return null;
  }

  [DataContract] sealed class Answer {
   [DataMember(Name="request_id")]public int Id{get;set;}
   [DataMember(Name="error")]public string Error{get;set;}
   [DataMember(Name="data")]public object Data{get;set;}
  }
  sealed class Ipc : IDisposable {
   readonly NamedPipeClientStream pipe;
   readonly StreamReader reader;
   readonly long deadline;
   readonly DataContractJsonSerializer json=new DataContractJsonSerializer(typeof(Answer));
   int id;
   int Remaining(){
    long n=deadline-Clock.ElapsedMilliseconds;
    if(n<=0)throw new TimeoutException("mpv 通信超时");
    return (int)n;
   }
   internal Ipc(Candidate candidate,bool status){
    deadline=Clock.ElapsedMilliseconds+(status?1500:900);
    pipe=new NamedPipeClientStream(".",candidate.Pipe,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification);
    try {
     pipe.Connect(225);
     uint server;
     if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out server)||server!=(uint)candidate.Pid||!candidate.Check(false))
      throw new IOException("管道与播放器进程不匹配");
     reader=new StreamReader(pipe,new UTF8Encoding(false,true),false,4096,true);
    } catch{pipe.Dispose();throw;}
   }
   // The only write command permitted here is the Boolean mute property.
   internal object Get(string property){return Send("\"get_property\",\""+property+"\"");}
   internal void Mute(bool value){Send("\"set_property\",\"mute\","+(value?"true":"false"));}
   object Send(string command){
    int request=++id;
    byte[] line=Encoding.UTF8.GetBytes("{\"command\":["+command+"],\"request_id\":"+request.ToString(CultureInfo.InvariantCulture)+"}\n");
    int ms=Remaining();
    if(!pipe.WriteAsync(line,0,line.Length).Wait(ms))throw new TimeoutException("mpv 写入超时");
    for(int skipped=0;skipped<24;skipped++){
     ms=Remaining();
     var read=reader.ReadLineAsync();
     if(!read.Wait(ms))throw new TimeoutException("mpv 读取超时");
     string text=read.Result;
     if(String.IsNullOrEmpty(text)||text.Length>16384)throw new IOException("mpv 响应异常");
     if(text.IndexOf("\"request_id\"",StringComparison.Ordinal)<0)continue;
     Answer a;
     using(var input=new MemoryStream(Encoding.UTF8.GetBytes(text),false))a=(Answer)json.ReadObject(input);
     if(a==null||a.Id!=request)continue;
     if(a.Error!="success")throw new IOException("mpv 返回 "+a.Error);
     return a.Data;
    }
    throw new IOException("未匹配到 mpv 响应");
   }
   public void Dispose(){pipe.Dispose();reader.Dispose();}
  }

  public static bool Set(string key,bool sound){
   if(!ValidKey(key)||!Monitor.TryEnter(Gate,75))return false;
   try {
    Candidate c=Find(key);
    if(c==null)return false;
    using(var ipc=new Ipc(c,false)){
     object current=ipc.Get("mute");
     if(!(current is bool)||!Wanted(key,ipc.Get("path") as string))return false;
     if((bool)current==sound)ipc.Mute(!sound);
     object check=ipc.Get("mute");
     return check is bool && (bool)check==!sound && Wanted(key,ipc.Get("path") as string);
    }
   } catch{return false;}
   finally{Monitor.Exit(Gate);}
  }
  public static string Status(string key){
   if(!ValidKey(key))return "invalid-key";
   if(!Monitor.TryEnter(Gate,75))return "busy";
   try {
    Candidate c=Find(key);
    if(c==null)return "no-matching-player";
    using(var ipc=new Ipc(c,true)){
     string path=ipc.Get("path") as string;
     if(!Wanted(key,path))return "path-mismatch";
     var result=new StringBuilder("pid="+c.Pid+"\npath="+path);
     foreach(string name in new[]{"duration","time-pos","estimated-frame-number","loop-file","pause","core-idle","eof-reached","mute","volume","aid"}){
      object data=ipc.Get(name);
      result.Append('\n').Append(name).Append('=').Append(Convert.ToString(data,CultureInfo.InvariantCulture));
     }
     if(!Wanted(key,ipc.Get("path") as string))return "path-mismatch";
     return result.ToString();
    }
   } catch(Exception ex){return "error="+ex.GetBaseException().Message;}
   finally{Monitor.Exit(Gate);}
  }
 }
}
