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
  [DataMember(EmitDefaultValue=false)] public Dictionary<string,int> TrackOffsets;
  [DataMember(EmitDefaultValue=false)] public Dictionary<string,string> SkippedLyrics;
  [DataMember(EmitDefaultValue=false)] public string LyricFolder;
  [DataMember(EmitDefaultValue=false)] public int RibbonSource;
  [DataMember(EmitDefaultValue=false)] public Dictionary<string,string> RibbonLyrics;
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
  bool awaitingPlay;
  string legacyKey,skipped;
  DateTime resolveAt,directUntil;
  readonly SessionClock windowsTime=new SessionClock();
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
    DateTime sampled=DateTime.MinValue;
    var s=await Task.Run(()=>{
     var sample=isMine?mineReader.Read():systemReader.Read(qq);
     sampled=DateTime.UtcNow;
     return sample;
    });
    if(stamp!=generation||disposed||source==null)return;
    var now=DateTime.UtcNow;
    if(isMine){
     nextMine=now.AddMilliseconds(!Valid(s)?(Valid(mine)?250:2250):s.Playing?365:680);
     if(Valid(s)||(now-mineAt).TotalSeconds>2.4){mine=s;mineAt=sampled;nextUI=DateTime.MinValue;}
    }else{
     nextNative=now.AddMilliseconds(!Valid(s)?(Valid(native)?260:1800):s.Playing?450:920);
     if(Valid(s)||(now-nativeAt).TotalSeconds>2.4){windowsTime.Accept(s,sampled);native=s;nativeAt=sampled;nextUI=DateTime.MinValue;}
    }
   }catch{if(isMine)nextMine=DateTime.UtcNow.AddSeconds(4);else nextNative=DateTime.UtcNow.AddSeconds(4);}
   finally{if(isMine)pollingMine=false;else pollingNative=false;}
  }
  void CancelLyrics(){
   var prior=cancel;cancel=null;if(prior!=null){prior.Cancel();prior.Dispose();}
   lyrics=null;lyricState="";awaitingPlay=false;line="";resolveAt=DateTime.MaxValue;
  }
  internal void ResetFollow(){
   generation++;CancelLyrics();current=mine=native=null;lastActive=null;
   caption=report="";mode=-1;bindingKey=identity=legacyKey=skipped=null;windowsTime.Reset();
   nextNative=nextMine=nextUI=DateTime.MinValue;
  }
  internal void ReloadLyrics(){CancelLyrics();identity=null;nextUI=DateTime.MinValue;}
  internal void Associate(Window owner,bool remove){
   if(current==null||string.IsNullOrEmpty(bindingKey)){MessageBox.Show(owner,"请先在播放器中选一首歌。","桌面歌词");return;}
   string key=bindingKey;
   var o=manager.C.Prefs.Widgets;
   if(remove){
    if(o.RibbonLyrics==null||(!o.RibbonLyrics.Remove(key)&&!o.RibbonLyrics.Remove(legacyKey))){MessageBox.Show(owner,"这首歌没有手动关联的歌词。","桌面歌词");return;}
   }else{
    var pick=new Microsoft.Win32.OpenFileDialog{Title="为「"+caption+"」关联同步歌词",Filter="带时间轴的歌词 (*.lrc)|*.lrc",Multiselect=false,CheckFileExists=true};
    if(pick.ShowDialog(owner)!=true)return;
    var parsed=TimedLines.Load(pick.FileName);
    if(parsed==null||parsed.Count==0){MessageBox.Show(owner,"请选本机含时间标签的 LRC 文件，例如 [00:08.50] 歌词。","未找到时间轴");return;}
    if(key!=bindingKey){MessageBox.Show(owner,"歌曲已切换，请重新关联。","桌面歌词");return;}
    if(o.RibbonLyrics==null)o.RibbonLyrics=new Dictionary<string,string>();
    o.RibbonLyrics[key]=pick.FileName;
    if(o.SkippedLyrics!=null)o.SkippedLyrics.Remove(key);
   }
   manager.C.Save();ReloadLyrics();
  }
  internal static string VersionKey(MediaSnapshot s,string path){
   // Bind manual files and corrections to a recording. Do not save player metadata in clear.
   return "v2:"+LyricFiles.Key(s.Title,s.Artist+"\n"+s.Album+"\n"+s.Source+"\n"+
     Math.Round(s.Duration,1).ToString("F1",CultureInfo.InvariantCulture)+"\n"+path);
  }
  static int Offset(WidgetOptions o,string key){
   int ms;
   return key!=null&&o.TrackOffsets!=null&&o.TrackOffsets.TryGetValue(key,out ms)?Math.Max(-10000,Math.Min(10000,ms)):0;
  }
  internal string TrackStatus{
   get{
    if(current==null||bindingKey==null)return "选歌后可为当前版本单独校准";
    if(lyrics==null)return string.IsNullOrEmpty(current.DirectLine)?"等待匹配带时间轴的歌词":"播放器仅提供当前行，关联 LRC 后可校准";
    int delta=Offset(manager.C.Prefs.Widgets,bindingKey);
    return "本曲微调  "+(delta>0?"+":"")+delta+" 毫秒";
   }
  }
  internal bool CanAdjust{get{return bindingKey!=null&&lyrics!=null&&current!=null&&current.Duration>0;}}
  internal void Nudge(int ms){
   if(!CanAdjust)return;
   var o=manager.C.Prefs.Widgets;
   if(o.TrackOffsets==null)o.TrackOffsets=new Dictionary<string,int>();
   int value=ms==0?0:Math.Max(-10000,Math.Min(10000,Offset(o,bindingKey)+ms));
   if(value==0)o.TrackOffsets.Remove(bindingKey);else o.TrackOffsets[bindingKey]=value;
   PaintWords(DateTime.UtcNow);manager.C.Save();
  }
  internal void Reject(){
   if(!CanAdjust)return;
   var o=manager.C.Prefs.Widgets;
   if(o.SkippedLyrics==null)o.SkippedLyrics=new Dictionary<string,string>();
   var markers=(skipped??"").Split(';').Where(x=>x.Length==44).Take(5).ToList();
   markers.Insert(0,lyrics.Marker());
   o.SkippedLyrics[bindingKey]=string.Join(";",markers.Distinct());
   if(o.TrackOffsets!=null)o.TrackOffsets.Remove(bindingKey);
   manager.C.Save();ReloadLyrics();
  }
  internal void Retry(){
   var o=manager.C.Prefs.Widgets;
   if(bindingKey!=null&&o.SkippedLyrics!=null&&o.SkippedLyrics.Remove(bindingKey))manager.C.Save();
   ReloadLyrics();
  }
  static bool Accept(TimedLines x,string ignored){
   return x!=null&&x.Count>0&&(string.IsNullOrEmpty(ignored)||!ignored.Split(';').Contains(x.Marker()));
  }
  async void Resolve(MediaSnapshot snapshot,string path){
   CancelLyrics();
   var s=snapshot.Copy();
   var o=manager.C.Prefs.Widgets;
   string manual=null,folder=o.LyricFolder,ignored=skipped;
   bool legacy=false;
   if(o.RibbonLyrics!=null&&!o.RibbonLyrics.TryGetValue(bindingKey,out manual))legacy=o.RibbonLyrics.TryGetValue(legacyKey,out manual);
   bool online=o.OnlineLyrics&&!string.IsNullOrWhiteSpace(s.Artist)&&s.Artist!="本地音乐"&&s.Duration>0;
   if(path.Length>0&&string.Equals(s.Title,Path.GetFileNameWithoutExtension(path),StringComparison.OrdinalIgnoreCase))online=false;
   var ticket=cancel=new CancellationTokenSource();var token=ticket.Token;
   lyricState="查找本地歌词";
   try{
    string status="手动关联";
    TimedLines found=await Task.Run(()=>{
     TimedLines x=legacy?LyricFiles.Legacy(manual,s.Title,s.Artist,s.Duration):TimedLines.Load(manual);
     if(Accept(x,ignored))return x;
     token.ThrowIfCancellationRequested();
     x=LyricFiles.Sidecar(path,s.Title,s.Artist,s.Duration);
     if(Accept(x,ignored)){status="同名歌词";return x;}
     token.ThrowIfCancellationRequested();
     if(s.Source=="Mineradio.exe"){
      var lrc=MineLyrics.Read(s.Title,s.Artist,s.Duration);
      if(!string.IsNullOrEmpty(lrc)){
       x=TimedLines.Parse(lrc);if(Accept(x,ignored)){status="MineRadio 缓存";return x;}
      }
     }
     status="歌词目录";
     x=LyricFiles.Find(folder,s.Title,s.Artist,s.Duration,token);
     return Accept(x,ignored)?x:null;
    });
    if(cancel!=ticket)return;
    if(found!=null){lyrics=found;lyricState=status;nextUI=DateTime.MinValue;return;}
    if(!string.IsNullOrWhiteSpace(current.DirectLine)&&string.IsNullOrEmpty(ignored)){
     lyricState="播放器歌词";directUntil=DateTime.UtcNow.AddSeconds(2.5);return;
    }
    if(!online||!o.OnlineLyrics){lyricState=!o.OnlineLyrics?"仅本地 · 未找到歌词":"曲目信息不足，可关联 LRC";return;}
    if(!s.Playing){awaitingPlay=true;lyricState="播放后自动补词";return;}
    lyricState="在线匹配中";
    var synced=await Task.Run(()=>{
     var value=LyricService.Fetch(s.Title,s.Artist,s.Duration,s.Album,token);
     token.ThrowIfCancellationRequested();
     var x=string.IsNullOrEmpty(value)?null:TimedLines.Parse(value);
     if(Accept(x,ignored))return x;
     if(string.IsNullOrEmpty(ignored)&&(!string.IsNullOrEmpty(value)||Regex.IsMatch(s.Title+s.Artist,@"[\u3400-\u9fff]")))return null;
     var alternate=LyricService.FetchAlternate(s.Title,s.Artist,s.Duration,s.Album,token);
     token.ThrowIfCancellationRequested();
     x=string.IsNullOrEmpty(alternate)?null:TimedLines.Parse(alternate);
     return Accept(x,ignored)?x:null;
    });
    if(cancel!=ticket||!o.OnlineLyrics)return;
    lyrics=synced;nextUI=DateTime.MinValue;
    lyricState=lyrics!=null?"在线同步":!string.IsNullOrEmpty(ignored)?"已跳过错词，暂无其他版本，可关联 LRC":"未确认版本，可关联 LRC";
   }catch(OperationCanceledException){if(cancel==ticket)lyricState="匹配已取消";}
   catch{if(cancel==ticket)lyricState="未匹配，可关联 LRC";}
  }
  void PaintWords(DateTime now){
   var s=current;
   if(s==null){line="";return;}
   if(lyrics==null||s.Duration<=0){
    line=string.IsNullOrEmpty(skipped)?(s.DirectLine??"").Trim():"";
    return;
   }
   double elapsed=s==mine?(now-mineAt).TotalSeconds:s==native?(now-nativeAt).TotalSeconds:0;
   var position=MediaTimeline.Position(s.Position,s.Duration,s.Playing,s.Rate,s.Age+Math.Max(0,Math.Min(2.4,elapsed)));
   var o=manager.C.Prefs.Widgets;
   int shift=200+o.LyricOffset+Offset(o,bindingKey);
   line=lyrics.At(position,shift);
  }
  void Follow(DateTime now){
   var o=manager.C.Prefs.Widgets;
   if(mode!=o.RibbonSource){ResetFollow();mode=o.RibbonSource;}
   if(mode!=3&&mode!=2&&now>=nextNative&&!pollingNative)Poll(false);
   if((mode==0||mode==2)&&now>=nextMine&&!pollingMine)Poll(true);
   var engine=manager.Music;MediaSnapshot local=null;string path="";
   if((mode==0||mode==3)&&engine!=null&&engine.Local&&o.TrackIndex>=0&&o.TrackIndex<o.Playlist.Count){
    path=o.Playlist[o.TrackIndex];
    local=new MediaSnapshot{Available=true,Playing=engine.Playing,Title=engine.Title,Artist=engine.Artist,Album=engine.Album,Source="本地音乐",Position=engine.Position,Duration=engine.Duration};
   }
   var s=Choose(mode,native,mine,local,lastActive);
   if(s==null){
    if(identity!=null)ReloadLyrics();
    current=null;bindingKey=null;caption=line="";report=mode==3?"请先在音乐卡片选择本地歌曲":"等待播放器 · 可关闭音乐卡片，直接在播放器中选歌";
    return;
   }
   if(s.Playing)lastActive=s.Source;current=s;if(s!=local)path="";
   string key=s.Source+"\n"+s.Title+"\n"+s.Artist+"\n"+s.Album+"\n"+Math.Round(s.Duration,1)+"\n"+path;
   if(identity!=key){
    CancelLyrics();identity=key;bindingKey=VersionKey(s,path);legacyKey=LyricFiles.Key(s.Title,s.Artist);
    skipped=null;if(o.SkippedLyrics!=null)o.SkippedLyrics.TryGetValue(bindingKey,out skipped);
    caption=Caption(s.Title,s.Artist,"");
    // Coalesce half-updated metadata and quick skips before reading caches or making a request.
    resolveAt=now.AddMilliseconds(s==local?0:120);
    lyricState="确认曲目";
   }
   if(lyricState=="播放器歌词"&&lyrics==null){
    if(!string.IsNullOrWhiteSpace(s.DirectLine))directUntil=now.AddSeconds(2.5);
    else if(now>=directUntil&&s.Playing)resolveAt=now;
   }
   if(now>=resolveAt||(awaitingPlay&&s.Playing))Resolve(s,path);
   PaintWords(now);
   string src=s==local?"本地音乐":s==mine?"MineRadio":SystemReader.Recognized(s.Source,true)?"QQ 音乐":"系统音乐";
   string state=lyrics==null&&line.Length>0?"播放器当前行":s.Duration>0?lyricState:"播放器未提供时间轴";
   report=src+" · "+caption+" · "+(s.Playing?"播放中":"已暂停")+" · "+state;
  }
 }
 // A Windows player may reuse an old LastUpdatedTime on resume or omit it.
 // Anchor each fresh timeline once and extrapolate only during playback.
 internal sealed class SessionClock {
  string key;
  bool playing;
  double raw,estimate,rate,lastAge;
  DateTime last;
  internal void Reset(){key=null;playing=false;}
  internal void Accept(MediaSnapshot s,DateTime when){
   if(s==null||!s.Available||!(s.Duration>0)){Reset();return;}
   double dt=(when-last).TotalSeconds,pos=s.Position,age=s.Age;
   bool same=key!=null&&key==s.Key&&dt>=0&&dt<4;
   bool steady=same&&s.Playing&&playing;
   double expected=estimate+rate*dt;
   if(!s.Playing)age=0;
   else if(same&&!playing&&age>dt+.25)age=0;
   else if(!same&&age>s.Duration-pos+.5)age=0;
   else if(steady&&Math.Abs(raw-pos)<.0001&&Math.Abs(rate-s.Rate)<.001&&
      (age==0||age>=lastAge-.02))age=Math.Max(0,expected-pos)/Math.Max(.01,s.Rate);
   else if(steady&&Math.Abs(raw-pos)>.001&&age>dt+.35)age=0;
   double next=MediaTimeline.Position(pos,s.Duration,s.Playing,s.Rate,age);
   if(steady&&Math.Abs(next-expected)<.075)next=Math.Min(s.Duration,expected*.75+next*.25);
   key=s.Key;raw=pos;rate=s.Rate;playing=s.Playing;estimate=next;lastAge=s.Age;last=when;
   s.Position=next;s.Age=0;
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

