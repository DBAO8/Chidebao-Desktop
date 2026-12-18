using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
namespace GlassBoard {
 public partial class WidgetOptions {
  [DataMember(EmitDefaultValue=false)] public bool OnlineLyrics;
  [DataMember(EmitDefaultValue=false)] public string LyricFolder;
  [DataMember(EmitDefaultValue=false)] public int RibbonSource;
  [DataMember(EmitDefaultValue=false)] public Dictionary<string,string> RibbonLyrics;
 }
 internal static class LyricFiles {
  internal static string Key(string title,string artist){
   using(var sha=System.Security.Cryptography.SHA256.Create())
    return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(((title??"").Trim()+"\n"+(artist??"").Trim()).ToUpperInvariant())));
  }
  static string Fold(string value){
   return Regex.Replace((value??"").Normalize(NormalizationForm.FormKC).ToUpperInvariant(),@"[\s_\-·、]+","");
  }
  internal static bool Local(string path){
   try{
    if(string.IsNullOrWhiteSpace(path)||!Regex.IsMatch(path,@"^[a-zA-Z]:\\")||path.IndexOf(':',2)>=0)return false;
    path=Path.GetFullPath(path);string part=Path.GetPathRoot(path);
    var drive=new DriveInfo(part);
    if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)return false;
    foreach(string item in path.Substring(part.Length).Split('\\')){
     part=Path.Combine(part,item);
     if((File.GetAttributes(part)&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)return false;
    }
    return true;
   }catch{return false;}
  }
  internal static TimedLines Find(string folder,string title,string artist,CancellationToken token){
   if(!Local(folder))return null;
   var queue=new Queue<Tuple<string,int>>();queue.Enqueue(Tuple.Create(folder,0));
   int budget=5000,best=0,matches=0;string file=null,t=Fold(title),a=Fold(artist);
   if(t.Length==0)return null;
   while(queue.Count>0&&budget>0&&!token.IsCancellationRequested){
    var here=queue.Dequeue();
    try{
     foreach(var item in new DirectoryInfo(here.Item1).EnumerateFileSystemInfos()){
      if(token.IsCancellationRequested||--budget<0)break;
      if((item.Attributes&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)continue;
      if((item.Attributes&FileAttributes.Directory)!=0){
       if(here.Item2<3)queue.Enqueue(Tuple.Create(item.FullName,here.Item2+1));continue;
      }
      if(!item.Extension.Equals(".lrc",StringComparison.OrdinalIgnoreCase))continue;
      string stem=Path.GetFileNameWithoutExtension(item.Name);
      string n=Fold(stem),m=Fold(Regex.Replace(stem,@"^\d{1,3}[.、]\s*",""));
      int rank=a.Length>0&&(n==t+a||n==a+t||m==t+a||m==a+t)?2:n==t||m==t?1:0;
      if(rank>best){file=item.FullName;matches=1;best=rank;}else if(rank==best)matches++;
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   return file!=null&&matches==1&&!token.IsCancellationRequested?TimedLines.Load(file):null;
  }
 }
 internal sealed partial class MusicRibbon {
  readonly MineReader mineReader=new MineReader();
  readonly SystemReader systemReader=new SystemReader();
  MediaSnapshot native,mine,current;
  DateTime nativeAt,mineAt,nextNative,nextMine,nextUI,nextPlace;
  bool pollingNative,pollingMine;
  int generation,mode=-1;
  string bindingKey,identity,lastActive,caption="",line="",lyricState="",report="";
  CancellationTokenSource cancel;
  bool awaitingPlay,hadDirect;
  DateTime lastDirect;
  // Bounded, opt-in deployment check. No titles, paths, lyrics or audio are logged.
  readonly DateTime testUntil=Environment.GetEnvironmentVariable("CHIDEBAO_MUSIC_CHECK")=="1"?DateTime.UtcNow.AddMinutes(6):DateTime.MinValue;
  DateTime lastSample;
  void Confirm(DateTime now,bool audio){
   if(now>testUntil||(now-lastSample).TotalSeconds<2)return;
   lastSample=now;
   Store.Trace("RIBBON visible="+IsVisible+" role="+(current==null?"idle":current==mine?"radio":current==native?"system":"local")+
    " playing="+(current!=null&&current.Playing)+" title="+(caption.Length>0)+" stamps="+(lyrics==null?0:lyrics.Count)+
    " line="+(line.Length>0)+" signal="+audio+" attached="+(manager.Music!=null));
  }
  internal string Details{get{return report;}}
  static bool Valid(MediaSnapshot s){return s!=null&&s.Available&&!string.IsNullOrWhiteSpace(s.Title);}
  internal static MediaSnapshot Choose(int choice,MediaSnapshot sys,MediaSnapshot radio,MediaSnapshot local,string last){
   if(choice==1)return Valid(sys)&&SystemReader.Recognized(sys.Source,true)?sys:null;
   if(choice==2)return Valid(radio)?radio:null;
   if(choice==3)return Valid(local)?local:null;
   if(Valid(local)&&local.Playing)return local;
   if(Valid(sys)&&sys.Playing)return sys;
   if(Valid(radio)&&radio.Playing)return radio;
   if(Valid(radio)&&last==radio.Source)return radio;
   if(Valid(sys)&&last==sys.Source)return sys;
   if(Valid(local)&&last==local.Source)return local;
   if(Valid(sys)&&!string.IsNullOrWhiteSpace(sys.Artist))return sys;
   return Valid(radio)?radio:Valid(sys)?sys:Valid(local)?local:null;
  }
  async void Poll(bool isMine){
   if(isMine)pollingMine=true;else pollingNative=true;
   int stamp=generation;bool qq=mode==1;
   try{
    var s=await Task.Run(()=>isMine?mineReader.Read():systemReader.Read(qq));
    if(stamp!=generation||disposed||source==null)return;
    var now=DateTime.UtcNow;
    if(isMine){
     nextMine=now.AddMilliseconds(!Valid(s)?2250:s.Playing?570:930);
     if(Valid(s)||(now-mineAt).TotalSeconds>2.4){mine=s;mineAt=now;}
    }else{
     nextNative=now.AddMilliseconds(!Valid(s)?1800:s.Playing?750:1100);
     if(Valid(s)||(now-nativeAt).TotalSeconds>2.4){native=s;nativeAt=now;}
    }
   }catch{if(isMine)nextMine=DateTime.UtcNow.AddSeconds(4);else nextNative=DateTime.UtcNow.AddSeconds(4);}
   finally{if(isMine)pollingMine=false;else pollingNative=false;}
  }
  void CancelLyrics(){
   var prior=cancel;cancel=null;if(prior!=null){prior.Cancel();prior.Dispose();}
   lyrics=null;lyricState="";awaitingPlay=false;line="";
  }
  internal void ResetFollow(){
   generation++;CancelLyrics();current=mine=native=null;lastActive=null;
   caption=report="";mode=-1;bindingKey=identity=null;hadDirect=false;
   nextNative=nextMine=nextUI=DateTime.MinValue;
  }
  internal void ReloadLyrics(){CancelLyrics();identity=null;nextUI=DateTime.MinValue;}
  internal void Associate(Window owner,bool remove){
   if(current==null||string.IsNullOrEmpty(bindingKey)){MessageBox.Show(owner,"请先在播放器中选一首歌。","桌面歌词");return;}
   string key=bindingKey;
   var o=manager.C.Prefs.Widgets;
   if(remove){
    if(o.RibbonLyrics==null||!o.RibbonLyrics.Remove(key)){MessageBox.Show(owner,"这首歌没有手动关联的歌词。","桌面歌词");return;}
   }else{
    var pick=new Microsoft.Win32.OpenFileDialog{Title="为「"+caption+"」关联同步歌词",Filter="带时间轴的歌词 (*.lrc)|*.lrc",Multiselect=false,CheckFileExists=true};
    if(pick.ShowDialog(owner)!=true)return;
    var parsed=TimedLines.Load(pick.FileName);
    if(parsed==null||parsed.Count==0){MessageBox.Show(owner,"请选本机含时间标签的 LRC 文件，例如 [00:08.50] 歌词。","未找到时间轴");return;}
    if(key!=bindingKey){MessageBox.Show(owner,"歌曲已切换，请重新关联。","桌面歌词");return;}
    if(o.RibbonLyrics==null)o.RibbonLyrics=new Dictionary<string,string>();
    o.RibbonLyrics[key]=pick.FileName;
   }
   manager.C.Save();ReloadLyrics();
  }
  async void Resolve(MediaSnapshot s,string path){
   CancelLyrics();
   var o=manager.C.Prefs.Widgets;
   string manual=null,folder=o.LyricFolder;
   if(o.RibbonLyrics!=null)o.RibbonLyrics.TryGetValue(bindingKey,out manual);
   bool online=o.OnlineLyrics&&!string.IsNullOrWhiteSpace(s.Artist)&&s.Artist!="本地音乐"&&s.Duration>0;
   if(path.Length>0&&string.Equals(s.Title,Path.GetFileNameWithoutExtension(path),StringComparison.OrdinalIgnoreCase))online=false;
   var ticket=cancel=new CancellationTokenSource();var token=ticket.Token;
   lyricState="查找本地歌词";
   try{
    string status="手动关联";
    TimedLines found=await Task.Run(()=>{
     TimedLines x=TimedLines.Load(manual);if(x!=null&&x.Count>0)return x;
     if(token.IsCancellationRequested)return null;
     status="同名歌词";x=TimedLines.Load(path);if(x!=null&&x.Count>0)return x;
     if(token.IsCancellationRequested)return null;
     if(s.Source=="Mineradio.exe"){
      var lrc=MineLyrics.Read(s.Title,s.Artist,s.Duration);
      if(!string.IsNullOrEmpty(lrc)){x=TimedLines.Parse(lrc);if(x.Count>0){status="MineRadio 缓存";return x;}}
     }
     status="歌词目录";return LyricFiles.Find(folder,s.Title,s.Artist,token);
    });
    if(cancel!=ticket)return;
    if(found!=null&&found.Count>0){lyrics=found;lyricState=status;return;}
    if(!online){lyricState=!o.OnlineLyrics?"仅本地 · 未找到歌词":"曲目信息不足，可关联 LRC";return;}
    if(!s.Playing){awaitingPlay=true;lyricState="播放后自动补词";return;}
    lyricState="在线匹配中";
    var synced=await Task.Run(()=>{
     var value=LyricService.Fetch(s.Title,s.Artist,s.Duration,token);
     return string.IsNullOrEmpty(value)||token.IsCancellationRequested?null:TimedLines.Parse(value);
    });
    if(cancel!=ticket||!o.OnlineLyrics)return;
    lyrics=synced;lyricState=lyrics==null?"未匹配，可关联 LRC":"在线同步";
   }catch{if(cancel==ticket)lyricState="未匹配，可关联 LRC";}
  }
  void Follow(DateTime now){
   var o=manager.C.Prefs.Widgets;
   if(mode!=o.RibbonSource){ResetFollow();mode=o.RibbonSource;}
   if(mode!=3&&mode!=2&&now>=nextNative&&!pollingNative)Poll(false);
   if((mode==0||mode==2)&&now>=nextMine&&!pollingMine)Poll(true);
   var engine=manager.Music;MediaSnapshot local=null;string path="";
   if((mode==0||mode==3)&&engine!=null&&engine.Local&&o.TrackIndex>=0&&o.TrackIndex<o.Playlist.Count){
    path=o.Playlist[o.TrackIndex];
    local=new MediaSnapshot{Available=true,Playing=engine.Playing,Title=engine.Title,Artist=engine.Artist,Source="本地音乐",Position=engine.Position,Duration=engine.Duration};
   }
   var s=Choose(mode,native,mine,local,lastActive);
   if(s==null){
    if(identity!=null)ReloadLyrics();
    current=null;bindingKey=null;caption="";report=mode==3?"请先在音乐卡片选择本地歌曲":"等待播放器 · 可关闭音乐卡片，直接在播放器中选歌";
    return;
   }
   if(s.Playing)lastActive=s.Source;current=s;if(s!=local)path="";
   var key=s.Source+"\n"+s.Title+"\n"+s.Artist+"\n"+Math.Round(s.Duration)+"\n"+path;
   bool change=identity!=key;
   string direct=(s.DirectLine??"").Trim();
   if(change){
    CancelLyrics();identity=key;bindingKey=LyricFiles.Key(s.Title,s.Artist);
    caption=Caption(s.Title,s.Artist,"");hadDirect=false;
   }
   double elapsed=s==local?0:(now-(s==mine?mineAt:nativeAt)).TotalSeconds;
   double pos=s.Duration>0?MediaTimeline.Position(s.Position,s.Duration,s.Playing,s.Rate,s.Age+Math.Max(0,elapsed)):s.Position;
   bool manual=o.RibbonLyrics!=null&&o.RibbonLyrics.ContainsKey(bindingKey);
   if(!manual&&direct.Length>0){
    if(!hadDirect)CancelLyrics();
    lastDirect=now;hadDirect=true;line=direct;lyricState="播放器歌词";
   }else if(hadDirect&&(now-lastDirect).TotalSeconds<3){line="";}
   else{
    if(change||hadDirect||(awaitingPlay&&s.Playing)){hadDirect=false;Resolve(s,path);}
    line=lyrics!=null&&s.Duration>0?lyrics.At(pos,o.LyricOffset):"";
   }
   string src=s==local?"本地音乐":s==mine?"MineRadio":SystemReader.Recognized(s.Source,true)?"QQ 音乐":"系统音乐";
   report=src+" · "+caption+" · "+(s.Playing?"播放中":"已暂停")+" · "+(s.Duration>0?lyricState:"播放器未提供时间轴");
  }
 }
}

namespace GlassBoard {
// MineRadio v1 local, plain lyric cache only. No network, database or player interaction.
// Inputs use seconds. Run on a worker, once per track change (or a delayed retry after a miss).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;


 internal static class MineLyrics {
  const int MaxFile=1024*1024;
  static readonly Regex CacheName=new Regex(@"\A[a-f0-9]{64}\.json\z",RegexOptions.IgnoreCase);
  static readonly Regex Stamp=new Regex(@"\[(\d{1,4}):([0-5]\d)(?:[.:](\d{1,3}))?\]");
  static readonly Regex Tag=new Regex(@"\[(ti|ar|length|duration):\s*([^\]\r\n]{0,256})\]",RegexOptions.IgnoreCase);
  static readonly Encoding Utf8=new UTF8Encoding(false,true);

  static bool Local(string path){
   const FileAttributes skip=FileAttributes.Offline|FileAttributes.ReparsePoint|(FileAttributes)0x40000|(FileAttributes)0x400000;
   return (File.GetAttributes(path)&skip)==0;
  }
  static string Key(string text){
   var value=Regex.Replace(text.Normalize(NormalizationForm.FormKC),@"\s+"," ").Trim();
   return Regex.Replace(value,@"\s*[\(\[]\s*live\s*[\)\]]$"," (LIVE)",RegexOptions.IgnoreCase).ToUpperInvariant();
  }
  static string Field(IDictionary<string,object> payload,string name){
   object o;return payload.TryGetValue(name,out o)?Convert.ToString(o,CultureInfo.InvariantCulture):"";
  }
  // MineRadio's persistentLyricCacheKey includes the provider's track id, title and artist.
  // A named entry may omit LRC tags. Confirm the digest from that entry's own public track id.
  static bool Named(string file,IDictionary<string,object> payload,string title,string artist){
   string provider=Field(payload,"provider");
   if(provider!="qq")return false;
   using(var sha=SHA256.Create()){
    foreach(var k in new[]{"mid","id"}){
     string id=Field(payload,k);
     if(!Regex.IsMatch(id,@"\A[a-zA-Z0-9_-]{1,80}\z"))continue;
     string input="lyrics-v1|qq|"+id+"|"+title+"|"+artist;
     string digest=BitConverter.ToString(sha.ComputeHash(Utf8.GetBytes(input))).Replace("-","");
     if(String.Equals(Path.GetFileNameWithoutExtension(file),digest,StringComparison.OrdinalIgnoreCase))return true;
    }
   }
   return false;
  }
  static double Length(string text){
   double value=0;var parts=text.Split(':');
   if(parts.Length>3)return 0;
   foreach(string s in parts){
    double unit;
    if(!double.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out unit)||unit<0)return 0;
    value=60*value+unit;
   }
   return value>14400&&parts.Length==1?value/1000:value;
  }
  static string Check(string file,IDictionary<string,object> payload,string title,string artist,double duration){
   string lrc=Field(payload,"lyric");
   if(lrc.Length<16||lrc.Length>120000||lrc.IndexOf('\0')>=0)return null;
   string t=Key(title),a=Key(artist);
   bool ti=false,ar=false;
   double length=Length(Field(payload,"duration"));
   foreach(Match m in Tag.Matches(lrc)){
    string v=m.Groups[2].Value.Trim();
    if(v.Length==0)continue;
    switch(m.Groups[1].Value.ToLowerInvariant()){
     case "ti": if(Key(v)!=t)return null;ti=true;break;
     case "ar": if(Key(v)!=a)return null;ar=true;break;
     default: length=Length(v);break;
    }
   }
   if(length>0&&Math.Abs(length-duration)>2.05)return null;
   if(!(ti&&ar)&&!Named(file,payload,title,artist))return null;
   var times=new HashSet<int>();double last=0;
   foreach(string line in lrc.Split('\n')){
    if(line.Length>1024)return null;
    foreach(Match m in Stamp.Matches(line)){
     int at=60*int.Parse(m.Groups[1].Value)+int.Parse(m.Groups[2].Value);
     last=Math.Max(last,at+int.Parse(m.Groups[3].Value.PadRight(3,'0'))/1000.0);
     if(Stamp.Replace(line,"").Trim().Length>0)times.Add(at);
    }
   }
   // Most entries omit track length. An ending timestamp can exclude implausible
   // versions but is never used to identify the track on its own.
   if(times.Count<3||last>duration+2.1||(length==0&&duration-last>Math.Min(50,duration*.24)))return null;
   return lrc;
  }
  static string InFolder(string dir,string title,string artist,double duration){
   string root=Path.GetPathRoot(dir);
   if(!Regex.IsMatch(root,@"^[A-Za-z]:\\$")||new DriveInfo(root).DriveType!=DriveType.Fixed)return null;
   string part=root;
   foreach(string seg in dir.Substring(root.Length).Split('\\')){
    part=Path.Combine(part,seg);
    if(!Local(part))return null;
   }
   var reader=new JavaScriptSerializer{MaxJsonLength=MaxFile,RecursionLimit=10};
   int left=4*MaxFile;
   string best=null;
   var files=new DirectoryInfo(dir).EnumerateFiles("*.json",SearchOption.TopDirectoryOnly)
    .Take(4096).Where(f=>CacheName.IsMatch(f.Name)&&f.Length>0&&f.Length<=MaxFile)
    .OrderByDescending(f=>f.LastWriteTimeUtc).Take(96);
   foreach(var f in files){
    try{
     if(f.Length>left||!Local(f.FullName))continue;
     byte[] raw;
     using(var s=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
      if(s.Length!=f.Length||s.Length>MaxFile||s.Length>left)continue;
      left-=(int)s.Length;
      using(var input=new BinaryReader(s))raw=input.ReadBytes((int)s.Length);
     }
     var row=reader.DeserializeObject(Utf8.GetString(raw).TrimStart('\ufeff')) as IDictionary<string,object>;
     object entry;
     if(row==null||Field(row,"version")!="1"||!row.TryGetValue("payload",out entry))continue;
     var payload=entry as IDictionary<string,object>;if(payload==null)continue;
     var lrc=Check(f.Name,payload,title,artist,duration);
     if(lrc==null)continue;
     if(best!=null&&!String.Equals(best,lrc,StringComparison.Ordinal))return null;
     best=lrc;
    }catch(Exception){/* Ignore incomplete or malformed cache entries. */}
   }
   return best;
  }
  internal static string Read(string title,string artist,double duration){
   try{
    if(string.IsNullOrWhiteSpace(title)||string.IsNullOrWhiteSpace(artist)||title.Length>240||artist.Length>240||!(duration>0&&duration<=14400))return null;
    string dir=new DriveInfo("D").DriveType==DriveType.Fixed
     ?Path.Combine(@"D:\","MineradioCache","lyrics")
     :Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Mineradio","cache","lyrics");
    return InFolder(dir,title.Trim(),artist.Trim(),duration);
   }catch(Exception){return null;}
  }
 }
}

namespace GlassBoard {
using System;
using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;


    // One reader per polling worker. Standard Windows system media sessions only.
    internal sealed class SystemReader {
        const string Prefix="Windows.Media.Control.GlobalSystemMediaTransportControlsSession";
        readonly Stopwatch clock=Stopwatch.StartNew();
        object manager;
        MethodInfo request,managerTask,metadataTask;
        long retryAfter;
        Task<MediaSnapshot> pending;

        internal MediaSnapshot Read(bool qqOnly){
            // Keep at most one outstanding query even if a synchronous COM call stalls.
            if(pending!=null&&!pending.IsCompleted)return new MediaSnapshot();
            pending=Task.Run(()=>Sample(qqOnly));
            if(!pending.Wait(620))return new MediaSnapshot();
            var result=pending.Result;pending=null;return result;
        }

        static Type WinRT(string suffix){
            return Type.GetType(Prefix+suffix+", Windows.Media.Control, ContentType=WindowsRuntime",true);
        }
        void Init(){
            var m=WinRT("Manager");var p=WinRT("MediaProperties");
            var extensions=Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);
            foreach(var method in extensions.GetMethods(BindingFlags.Public|BindingFlags.Static)){
                if(method.Name!="AsTask"||!method.IsGenericMethodDefinition||method.GetGenericArguments().Length!=1)continue;
                var args=method.GetParameters();
                if(args.Length!=2||args[0].ParameterType.Name!="IAsyncOperation`1"||args[1].ParameterType!=typeof(CancellationToken))continue;
                managerTask=method.MakeGenericMethod(m);metadataTask=method.MakeGenericMethod(p);
                request=m.GetMethod("RequestAsync");return;
            }
            throw new NotSupportedException("No WinRT asynchronous projection");
        }
        static object Await(object op,MethodInfo method,int limit){
            using(var cts=new CancellationTokenSource(limit)){
                var task=(Task)method.Invoke(null,new object[]{op,cts.Token});
                if(!task.Wait(limit+25))throw new TimeoutException();
                return task.GetType().GetProperty("Result").GetValue(task,null);
            }
        }
        static object Get(object o,string property){
            return o.GetType().GetProperty(property).GetValue(o,null);
        }
        static object Call(object o,string method){
            return o.GetType().GetMethod(method,Type.EmptyTypes).Invoke(o,null);
        }
        static string Label(object obj,string prop){
            return (Get(obj,prop) as string??"").Trim();
        }
        internal static bool Recognized(string id,bool qqOnly){
            if(string.IsNullOrEmpty(id))return false;
            string name=id.Substring(1+Math.Max(id.LastIndexOf('\\'),id.LastIndexOf('/'))).ToLowerInvariant();
            if(name.Contains("browser")||name.Contains("chrome")||name.Contains("msedge")||name.Contains("firefox")||
               name.Contains("video")||name.Contains("movie")||name.Contains("webview"))return false;
            if(name.Contains("qqmusic")||name.Contains("qq.music"))return true;
            if(qqOnly)return false;
            return name.Contains("cloudmusic")||name.Contains("neteasemusic")||name.Contains("spotify")||
                   name.Contains("kugou")||name.Contains("kgmusic")||name.Contains("kuwo")||name.Contains("kwmusic")||
                   name.Contains("applemusic")||name.Contains("zunemusic")||name.Contains("foobar2000")||
                   name=="aimp.exe"||name=="musicbee.exe"||name=="sodamusic.exe"||name=="com.soda.music"||
                   name=="qishui.exe"||name=="tidal.exe"||name=="itunes.exe"||name=="lx-music-desktop.exe";
        }
        MediaSnapshot Sample(bool qqOnly){
            if(clock.ElapsedMilliseconds<retryAfter)return new MediaSnapshot();
            try{
                if(request==null)Init();
                if(manager==null)manager=Await(request.Invoke(null,null),managerTask,225);
                object best=null,playback=null;string source=null;int score=0;
                foreach(var s in (IEnumerable)Call(manager,"GetSessions")){
                    try{
                        string id=Label(s,"SourceAppUserModelId");
                        if(!Recognized(id,qqOnly))continue;
                        var p=Call(s,"GetPlaybackInfo");
                        var kind=Get(p,"PlaybackType");
                        if(kind!=null&&kind.ToString()=="Video")continue;
                        string state=Get(p,"PlaybackStatus").ToString();
                        int priority=state=="Playing"?3:state=="Paused"?2:state=="Stopped"?1:0;
                        if(priority<=score)continue;
                        best=s;playback=p;source=id;score=priority;
                        if(score==3)break;
                    }catch{ /* A closing player must not block the remaining sessions. */ }
                }
                if(best==null)return new MediaSnapshot();
                var metadata=Await(Call(best,"TryGetMediaPropertiesAsync"),metadataTask,285);
                string title=Label(metadata,"Title"),artist=Label(metadata,"Artist"),album=Label(metadata,"AlbumTitle");
                if(title.Length==0)return new MediaSnapshot();
                var value=new MediaSnapshot{Available=true,Playing=score==3,Source=source,Title=title,Artist=artist,
                    Album=album,Key=source+"|"+title+"|"+artist+"|"+album,Rate=1,Backend="GSMTC",Status="OK"};
                try{
                    object rate=Get(playback,"PlaybackRate");
                    if(rate is double&&(double)rate>0&&(double)rate<=16)value.Rate=(double)rate;
                }catch{}
                try{
                    var timeline=Call(best,"GetTimelineProperties");
                    var start=(TimeSpan)Get(timeline,"StartTime");
                    value.Duration=Math.Max(0,((TimeSpan)Get(timeline,"EndTime")-start).TotalSeconds);
                    value.Position=Math.Max(0,((TimeSpan)Get(timeline,"Position")-start).TotalSeconds);
                    if(value.Duration>0)value.Position=Math.Min(value.Duration,value.Position);
                    var stamp=(DateTimeOffset)Get(timeline,"LastUpdatedTime");
                    if(stamp.Year>2000)value.Age=Math.Max(0,Math.Min(86400,(DateTimeOffset.UtcNow-stamp).TotalSeconds));
                }catch{ /* Metadata remains useful without a timeline. */ }
                return value;
            }catch(Exception ex){
                manager=null;retryAfter=clock.ElapsedMilliseconds+(request==null?30000:1500);
                return new MediaSnapshot{Status=ex.GetBaseException().GetType().Name};
            }
        }
    }
}

