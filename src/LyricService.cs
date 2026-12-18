// Opt-in timed lyric search. Chinese metadata uses NetEase first, then LRCLIB.
// Call only after opt-in, on a worker thread. No network or persistent state outside Fetch.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace GlassBoard {
 internal static class LyricService {
  const int MaxBody=1024*1024, MaxLyrics=120000;
  static readonly Regex Stamp=new Regex(@"\[(\d{1,4}):([0-5]\d)(?:[.:]\d{1,3})?\]",RegexOptions.CultureInvariant);
  static readonly Regex Unsafe=new Regex(@"[\\/@\p{Cc}\p{Cf}]|[a-z]:|://|www\.|\.(?:mp3|mp4|wav|flac|ape|wma|acc|aac|alac|ogg|m4a|opus|webm|lrc|qmc\w*|mflac\w*|mgg\w*|exe|json|txt|url|lnk|cue|mkv)(?:$|[?#\s])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int LCMapStringEx(string locale,uint flags,string source,int length,StringBuilder dest,int capacity,IntPtr version,IntPtr reserved,IntPtr sort);
  static string Han(string s,bool traditional){
   if(!Regex.IsMatch(s,@"[\u3400-\u9fff]"))return s;
   var b=new StringBuilder(s.Length*2+8);
   int n=LCMapStringEx("zh-CN",traditional?0x04000000U:0x02000000U,s,-1,b,b.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
   return n>1&&n-1<=b.Length?b.ToString(0,n-1):s;
  }
  static string Normalize(string value){
   return Regex.Replace(Han(value.Normalize(NormalizationForm.FormKC),false),@"\s+"," ").Trim().ToUpperInvariant();
  }
  static bool Allowed(string s){
   if(string.IsNullOrWhiteSpace(s)||s.Length>140)return false;
   var t=s.Normalize(NormalizationForm.FormKC).Trim();
   return !Unsafe.IsMatch(t)&&!Regex.IsMatch(t,@"^(?:\d{8,}|未知(?:歌手|艺术家)?|系统播放器|本地音乐|等待音乐|Unknown(?: Artist)?)$",RegexOptions.IgnoreCase);
  }
  static string Download(string url,bool china,CancellationToken token){
   token.ThrowIfCancellationRequested();
   var req=(HttpWebRequest)WebRequest.Create(url);
   req.UserAgent="ChidebaoDesktop/0.20.2"; req.Accept="application/json";
   req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;req.Credentials=null;
   req.PreAuthenticate=false;req.CookieContainer=null;req.Proxy=null;
   req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
   req.Timeout=4600;req.ReadWriteTimeout=3000;req.MaximumResponseHeadersLength=32;
   req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
   using(token.Register(()=>req.Abort())){
    var pending=req.GetResponseAsync();
    pending.Wait(token);
    using(var reply=(HttpWebResponse)pending.Result){
     string mime=(reply.ContentType??"").Split(';')[0].Trim().ToLowerInvariant();
     if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength>MaxBody||
        (mime!="application/json"&&!(china&&mime=="text/plain")))return null;
     using(var input=reply.GetResponseStream())using(var buf=new MemoryStream()){
      byte[] chunk=new byte[8192];
      for(;;){
       token.ThrowIfCancellationRequested();
       int n=input.Read(chunk,0,chunk.Length);
       if(n==0)break;
       if(buf.Length+n>MaxBody)return null;
       buf.Write(chunk,0,n);
      }
      return new UTF8Encoding(false,true).GetString(buf.GetBuffer(),0,(int)buf.Length);
     }
    }
   }
  }
  sealed class Group {
   internal int count;
   internal double gap=double.MaxValue;
   internal string text;
  }
  static string Field(IDictionary<string,object> r,string k){
   object value;return r.TryGetValue(k,out value)?value as string:null;
  }
  static string Fingerprint(string lrc,double seconds){
   if(string.IsNullOrWhiteSpace(lrc)||lrc.Length>MaxLyrics||lrc.IndexOf('\0')>=0)return null;
   var stamps=new HashSet<int>();var words=new StringBuilder();
   foreach(string line in lrc.Split('\n')){
    if(line.Length>1024)return null;
    var m=Stamp.Match(line);if(!m.Success)continue;
    int at=60*int.Parse(m.Groups[1].Value)+int.Parse(m.Groups[2].Value);
    if(at>seconds+5)return null;
    string body=Stamp.Replace(line,"").Trim();
    if(body.Length==0)continue;
    stamps.Add(at);foreach(char c in body)if(char.IsLetterOrDigit(c))words.Append(c);
   }
   return stamps.Count<3||words.Length<6?null:Normalize(words.ToString());
  }
  static string Match(string json,string title,string artist,double duration,CancellationToken token,out bool ambiguous){
   ambiguous=false;
   if(string.IsNullOrEmpty(json)||json.Length>MaxBody)return null;
   var reader=new JavaScriptSerializer {MaxJsonLength=MaxBody,RecursionLimit=8};
   var rows=reader.DeserializeObject(json) as object[];
   if(rows==null||rows.Length>50)return null;
   string t=Normalize(title),a=Normalize(artist);
   var groups=new Dictionary<string,Group>(StringComparer.Ordinal);
   int total=0;Group best=null;
   foreach(var item in rows){
    token.ThrowIfCancellationRequested();
    var row=item as IDictionary<string,object>;
    if(row==null)continue;
    string rt=Field(row,"trackName"),ra=Field(row,"artistName");
    if(string.IsNullOrEmpty(rt)||rt.Length>400||string.IsNullOrEmpty(ra)||ra.Length>400||Normalize(rt)!=t||Normalize(ra)!=a)continue;
    object raw;double d;
    if(!row.TryGetValue("duration",out raw)||!double.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out d)||!(d>0&&d<=14400))continue;
    double gap=duration>0?Math.Abs(duration-d):0;
    if(gap>2.0)continue;
    string lrc=Field(row,"syncedLyrics"),key=Fingerprint(lrc,d);
    if(key==null)continue;
    Group group;
    if(!groups.TryGetValue(key,out group))groups[key]=group=new Group();
    total++;group.count++;
    if(gap<group.gap){group.gap=gap;group.text=lrc;}
    if(best==null||group.count>best.count)best=group;
   }
   if(best==null)return null;
   // Same song may appear on multiple records. Require strong agreement when timed versions conflict.
   if(groups.Count>1&&(duration<=0||best.count<3||best.count*3<2*total)){ambiguous=true;return null;}
   return best.text;
  }
  static readonly Regex LiveEnding=new Regex(@"\s*\(\s*LIVE\s*\)\s*$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex Concert=new Regex(@"演唱会|音乐会|演出|音乐节|现场|\b(?:LIVE|CONCERT)\b",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static object Item(IDictionary<string,object> data,string key){
   object value;return data!=null&&data.TryGetValue(key,out value)?value:null;
  }
  static long Numeric(IDictionary<string,object> data,string key){
   object value=Item(data,key);
   return value is int?(int)value:value is long?(long)value:0;
  }
  static IDictionary<string,object> Response(string json){
   if(string.IsNullOrWhiteSpace(json)||json.Length>MaxBody||!json.TrimStart().StartsWith("{",StringComparison.Ordinal))return null;
   var reader=new JavaScriptSerializer {MaxJsonLength=MaxBody,RecursionLimit=14};
   var root=reader.DeserializeObject(json) as IDictionary<string,object>;
   return Numeric(root,"code")==200?root:null;
  }
  static long FindSong(string json,string title,string artist,double duration,CancellationToken token){
   var result=Item(Response(json),"result") as IDictionary<string,object>;
   var songs=Item(result,"songs") as object[];
   if(songs==null||songs.Length>10||!(duration>0&&duration<=14400))return 0;
   string name=Normalize(title),shortName=LiveEnding.Replace(name,""),singer=Normalize(artist);
   long chosen=0;
   foreach(var raw in songs){
    token.ThrowIfCancellationRequested();
    var row=raw as IDictionary<string,object>;
    var artists=Item(row,"artists") as object[];
    var album=Item(row,"album") as IDictionary<string,object>;
    if(artists==null||artists.Length!=1||album==null||Numeric(album,"id")<=0)continue;
    string albumTitle=Item(album,"name") as string;
    string candidate=Item(row,"name") as string;
    string performer=Item(artists[0] as IDictionary<string,object>,"name") as string;
    long id=Numeric(row,"id"),length=Numeric(row,"duration");
    if(id<=0||length<=0||length>14400000||string.IsNullOrWhiteSpace(albumTitle)||albumTitle.Length>400||
      string.IsNullOrWhiteSpace(candidate)||candidate.Length>400||string.IsNullOrWhiteSpace(performer)||performer.Length>400)continue;
    double gap=Math.Abs(length-duration*1000);
    if(gap>2000||Normalize(performer)!=singer)continue;
    string track=Normalize(candidate);
    if(track!=name&&(shortName==name||track!=shortName||gap>800||!Concert.IsMatch(Normalize(albumTitle))))continue;
    if(chosen!=0&&chosen!=id)return 0;
    chosen=id;
   }
   return chosen;
  }
  static string ChineseSong(string title,string artist,double duration,CancellationToken token){
   string query=LiveEnding.Replace(title.Normalize(NormalizationForm.FormKC),"").Trim();
   if(!Allowed(query))return null;
   const string host="https://music.163.com/api/";
   string url=host+"search/get/web?s="+Uri.EscapeDataString(query+" "+artist)+"&type=1&offset=0&limit=10";
   long id=FindSong(Download(url,true,token),title,artist,duration,token);
   if(id<=0)return null;
   token.ThrowIfCancellationRequested();
   var data=Response(Download(host+"song/lyric?id="+id.ToString(CultureInfo.InvariantCulture)+"&lv=1&kv=-1&tv=-1",true,token));
   var lrc=Item(data,"lrc") as IDictionary<string,object>;
   var lyrics=Item(lrc,"lyric") as string;
   return Fingerprint(lyrics,duration)==null?null:lyrics;
  }
  static string Library(string title,string artist,double duration,CancellationToken token,out bool ambiguous){
   ambiguous=false;
   string url="https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(title)+"&artist_name="+Uri.EscapeDataString(artist);
   return Match(Download(url,false,token),title,artist,duration,token,out ambiguous);
  }
  internal static string Fetch(string title,string artist,double duration,CancellationToken stop){
   try{
    if(stop.IsCancellationRequested||!Allowed(title)||!Allowed(artist)||!(duration>0&&duration<=14400))return null;
    title=title.Trim();artist=artist.Trim();
    using(var budget=CancellationTokenSource.CreateLinkedTokenSource(stop)){
     budget.CancelAfter(10400);
     var token=budget.Token;
     if(Regex.IsMatch(title+artist,@"[\u3400-\u9fff]")){
      using(var first=CancellationTokenSource.CreateLinkedTokenSource(token)){
       first.CancelAfter(5100);
       try{
        string found=ChineseSong(Han(title,false),Han(artist,false),duration,first.Token);
        if(found!=null&&!first.IsCancellationRequested)return found;
       }catch(Exception){if(token.IsCancellationRequested)return null;}
      }
     }
     token.ThrowIfCancellationRequested();
     bool ambiguous;
     string result=Library(title,artist,duration,token,out ambiguous);
     if(token.IsCancellationRequested||ambiguous)return null;
     if(result!=null)return result;
     string t=Han(title,false),a=Han(artist,false);
     if(title==t&&artist==a){t=Han(title,true);a=Han(artist,true);}
     if(title==t&&artist==a)return null;
     result=Library(t,a,duration,token,out ambiguous);
     return token.IsCancellationRequested||ambiguous?null:result;
    }
   }catch(Exception){return null;}
  }
 }
}

