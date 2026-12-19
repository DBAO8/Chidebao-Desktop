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
  static readonly Regex Stamp=new Regex(@"\[([0-9]{1,4}):([0-5][0-9])(?:[.:]([0-9]{1,3}))?\]",RegexOptions.CultureInvariant);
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
   if(string.IsNullOrWhiteSpace(s)||s.Length>140||Regex.IsMatch(s,@"[\p{Cc}\p{Cf}]"))return false;
   var t=s.Normalize(NormalizationForm.FormKC).Trim();
   return !Unsafe.IsMatch(t)&&!Regex.IsMatch(t,@"^(?:\d{8,}|未知(?:歌手|艺术家)?|系统播放器|本地音乐|等待音乐|Unknown(?: Artist)?)$",RegexOptions.IgnoreCase);
  }
  static string Download(string url,bool china,CancellationToken token){
   token.ThrowIfCancellationRequested();
   var req=(HttpWebRequest)WebRequest.Create(url);
   req.UserAgent="ChidebaoDesktop/"+ReleaseVersion.Display; req.Accept="application/json";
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
  static string Field(IDictionary<string,object> r,string k){
   object value;return r!=null&&r.TryGetValue(k,out value)?value as string:null;
  }
  static readonly Regex LiveEnding=new Regex(@"\s*(?:[\[(]\s*(?:LIVE|现场(?:版)?)\s*[\])]|[-–—]\s*(?:LIVE|现场(?:版)?))\s*$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex Concert=new Regex(@"演唱会|音乐会|演出|音乐节|现场|(?<![A-Z])(?:LIVE|CONCERT)(?![A-Z])",RegexOptions.CultureInvariant);
  static readonly Regex ArtistSeparator=new Regex(@"\s*(?:[、;/&]|(?<=[\u3400-\u9fff]),(?=\s*[\u3400-\u9fff])|(?<=\s)(?:FEAT\.?|FT\.?)(?=\s))\s*",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex Tag=new Regex(@"\[(ti|ar|length|duration):\s*([^\]\r\n]{1,256})\]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static string Artist(string name){
   string[] artist=ArtistSeparator.Split(Normalize(name));
   if(artist.Length>16||Array.IndexOf(artist,"")>=0)return "";
   Array.Sort(artist,StringComparer.Ordinal);
   return string.Join("\n",artist);
  }
  static string Title(string name){
   return LiveEnding.Replace(Regex.Replace(Normalize(name),@"[·・.]{3,}$","...")," (LIVE)");
  }
  static readonly Regex LanguageEnding=new Regex(@"\s*[\[(]\s*(国(?:语)?|普通话|粤(?:语)?|广东话)版?\s*[\])](?=(?: \(LIVE\))?$)",RegexOptions.CultureInvariant);
  static int Language(string name,string album){
   Match m=LanguageEnding.Match(name);
   if(m.Success)return m.Groups[1].Value.StartsWith("粤")||m.Groups[1].Value=="广东话"?2:1;
   bool mandarin=Regex.IsMatch(album,"国语|普通话"),cantonese=Regex.IsMatch(album,"粤语|广东话");
   return mandarin==cantonese?0:mandarin?1:2;
  }
  static string BaseTitle(string name){
   return LanguageEnding.Replace(name,"").Trim();
  }
  static string Album(string name){
   return string.IsNullOrWhiteSpace(name)||name.Length>400?"":Normalize(name);
  }
  // A recording variant sometimes appears only in the album field. Do not
  // strip arbitrary qualifiers from titles or confuse an acoustic take with a remix.
  static int Variant(string title,string album){
   string text=title+" "+album;
   int flags=LiveEnding.IsMatch(title)||Concert.IsMatch(album)?1:0;
   if(Regex.IsMatch(text,@"伴奏|纯音乐|\b(?:INSTRUMENTAL|KARAOKE)\b"))flags|=2;
   if(Regex.IsMatch(text,@"混音|重混|\b(?:REMIX|MASHUP)\b"))flags|=4;
   if(Regex.IsMatch(text,@"不插电|原声吉他|\b(?:ACOUSTIC|UNPLUGGED)\b"))flags|=8;
   if(Regex.IsMatch(text,@"加速版|慢速版|降调版|\b(?:SPED UP|SLOWED)\b"))flags|=16;
   return flags;
  }
  sealed class Recording {
   internal readonly string title,artist,album;
   internal readonly double seconds;
   readonly int variant,language;
   int languages;
   internal bool ConflictingLanguages {get{return languages==3;}}
   internal Recording(string t,string a,double d,string record){
    album=Album(record);language=Language(Title(t),album);
    title=BaseTitle(Title(t));artist=Artist(a);seconds=d;variant=Variant(title,album);
   }
   // Return 0 for an unsafe association, 1 for an exact recording without
   // a corroborating album, 2 for an exact recording and album match.
   internal int Rank(string candidate,string performer,double d,string record){
    if(string.IsNullOrWhiteSpace(candidate)||candidate.Length>400||string.IsNullOrWhiteSpace(performer)||
       performer.Length>400||artist.Length==0||Artist(performer)!=artist)return 0;
    string full=Title(candidate),t=BaseTitle(full),al=Album(record);
    bool sameAlbum=album.Length!=0&&album==al;
    double delta=Math.Abs(seconds-d);
    if(!(delta<=1.1)||Variant(t,al)!=variant)return 0;
    if(t!=title){
     if((variant&1)==0||delta>.8||LiveEnding.Replace(title,"")!=LiveEnding.Replace(t,""))return 0;
    }
    // A similarly named concert in a different album is not necessarily the same performance.
    if((variant&1)!=0&&Concert.IsMatch(album)&&Concert.IsMatch(al)&&!sameAlbum)return 0;
    int lang=Language(full,al);
    if(language!=0&&lang!=language)return 0;
    languages|=lang;
    return sameAlbum?2:1;
   }
   internal bool Labels(string lrc){
    foreach(Match m in Tag.Matches(lrc)){
     string v=m.Groups[2].Value.Trim();if(v=="")continue;
     switch(m.Groups[1].Value.ToLowerInvariant()){
      case "ti":
       int l=Language(Title(v),"");
       if(l!=0&&((language!=0&&l!=language)||(languages!=0&&(languages&l)==0)))return false;
       string t=BaseTitle(Title(v));
       if(t!=title&&((variant&1)==0||LiveEnding.Replace(title,"")!=LiveEnding.Replace(t,"")))return false;
       break;
      case "ar":if(Artist(v)!=artist)return false;break;
      case "duration":
      case "length":
       double d=0,part;string[] pieces=v.Split(':');
       if(pieces.Length>3)return false;
       foreach(string s in pieces){
        if(!double.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out part))return false;
        d=d*60+part;
       }
       if(d>14400&&pieces.Length==1)d/=1000;
       if(d>0&&Math.Abs(seconds-d)>1.5)return false;
       break;
     }
    }
    return true;
   }
  }
  // Compare both the words and their actual presentation times. The same
  // lyric sheet is frequently reused with a different intro or a shifted offset.
  sealed class Timeline {
   internal string words,text;
   internal List<int> times=new List<int>();
   internal bool SameAs(Timeline other){
    if(words!=other.words||times.Count!=other.times.Count)return false;
    for(int i=0;i<times.Count;i++)if(Math.Abs(times[i]-other.times[i])>220)return false;
    return true;
   }
  }
  static Timeline Validate(string lrc,Recording track){
   if(string.IsNullOrWhiteSpace(lrc)||lrc.Length>MaxLyrics||lrc.IndexOf('\0')>=0||!track.Labels(lrc))return null;
   var timeline=new Timeline{text=lrc};var words=new StringBuilder();
   var shifts=Regex.Matches(lrc,@"\[offset:\s*([^\]\r\n]*)\]",RegexOptions.IgnoreCase);
   int offset=0;
   if(shifts.Count>1||(shifts.Count==1&&(!int.TryParse(shifts[0].Groups[1].Value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out offset)||offset< -5000||offset>5000)))return null;
   var stamps=new HashSet<int>();
   foreach(string line in lrc.Split('\n')){
    if(line.Length>1024)return null;
    var times=Stamp.Matches(line);
    if(times.Count==0)continue;
    string body=Stamp.Replace(line,"").Trim();
    foreach(Match m in times){
     int at=1000*(60*int.Parse(m.Groups[1].Value)+int.Parse(m.Groups[2].Value))
        +int.Parse(m.Groups[3].Value.PadRight(3,'0'))-offset;
     if(at>(track.seconds+1.5)*1000||timeline.times.Count>=6000)return null;
     if(body.Length>0){timeline.times.Add(at);stamps.Add(at);}
    }
    if(body.Length!=0){
     foreach(char c in body)if(char.IsLetterOrDigit(c))words.Append(c);
     words.Append('|');
    }
   }
   if(stamps.Count<3||words.ToString().Replace("|","").Length<6)return null;
   timeline.words=Normalize(words.ToString());return timeline;
  }
  // Some players have no album information. Apply the same matching rules to them.
  static string Match(string json,string title,string artist,double duration,CancellationToken token,out bool ambiguous){
   return MatchRecord(json,title,artist,duration,null,token,out ambiguous);
  }
  static string MatchRecord(string json,string title,string artist,double duration,string album,CancellationToken token,out bool ambiguous){
   ambiguous=false;
   if(string.IsNullOrEmpty(json)||json.Length>MaxBody||!(duration>0&&duration<=14400))return null;
   var reader=new JavaScriptSerializer {MaxJsonLength=MaxBody,RecursionLimit=8};
   var rows=reader.DeserializeObject(json) as object[];
   if(rows==null||rows.Length>50)return null;
   var track=new Recording(title,artist,duration,album);
   int highest=0;Timeline best=null;double closest=double.MaxValue;
   foreach(var item in rows){
    token.ThrowIfCancellationRequested();
    var row=item as IDictionary<string,object>;
    if(row==null||true.Equals(Item(row,"instrumental")))continue;
    object raw;double d;
    if(!row.TryGetValue("duration",out raw)||!double.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out d)||!(d>0&&d<=14400))continue;
    int rank=track.Rank(Field(row,"trackName"),Field(row,"artistName"),d,Field(row,"albumName"));
    if(rank==0||rank<highest)continue;
    Timeline candidate=Validate(Field(row,"syncedLyrics"),track);
    if(candidate==null)continue;
    double delta=Math.Abs(d-duration);
    if(rank>highest){highest=rank;best=candidate;closest=delta;ambiguous=false;continue;}
    if(!best.SameAs(candidate)){ambiguous=true;continue;}
    if(delta<closest){best=candidate;closest=delta;}
   }
   if(track.ConflictingLanguages)ambiguous=true;
   if(best==null||ambiguous)return null;
   // Some catalogues copy a single LRC onto different recordings. Check the
   // rejected lengths as well, without making any additional network requests.
   foreach(var item in rows){
    token.ThrowIfCancellationRequested();
    var row=item as IDictionary<string,object>;double d;
    if(row==null||Field(row,"syncedLyrics")!=best.text)continue;
    if(!double.TryParse(Convert.ToString(Item(row,"duration"),CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out d)||
       !(d>0&&d<=14400)||Math.Abs(d-duration)<=2.5)continue;
    string name=Field(row,"trackName"),singer=Field(row,"artistName"),record=Album(Field(row,"albumName"));
    if(name==null||name.Length>400||singer==null||singer.Length>400||BaseTitle(Title(name))!=track.title||Artist(singer)!=track.artist)continue;
    if(Variant(Title(name),record)!=Variant(track.title,track.album))continue;
    ambiguous=true;return null;
   }
   return best.text;
  }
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
  static List<long> FindRecords(string json,Recording track,CancellationToken token,out bool languageConflict){
   var chosen=new List<long>();languageConflict=false;
   var result=Item(Response(json),"result") as IDictionary<string,object>;
   var songs=Item(result,"songs") as object[];
   if(songs==null||songs.Length>10||!(track.seconds>0&&track.seconds<=14400))return chosen;
   int highest=0;
   foreach(var raw in songs){
    token.ThrowIfCancellationRequested();
    var row=raw as IDictionary<string,object>;
    var artists=Item(row,"artists") as object[];
    var album=Item(row,"album") as IDictionary<string,object>;
    if(artists==null||artists.Length==0||artists.Length>16||album==null||Numeric(album,"id")<=0)continue;
    string recordName=Field(album,"name");
    long id=Numeric(row,"id"),length=Numeric(row,"duration");
    if(id<=0||length<=0||length>14400000||string.IsNullOrWhiteSpace(recordName)||recordName.Length>400)continue;
    var names=new List<string>();
    foreach(object entry in artists){
     string value=Field(entry as IDictionary<string,object>,"name");
     if(string.IsNullOrWhiteSpace(value)||value.Length>400)break;
     names.Add(value);
    }
    if(names.Count!=artists.Length)continue;
    int rank=track.Rank(Field(row,"name"),string.Join(";",names),length/1000.0,recordName);
    if(rank==0||rank<highest)continue;
    if(rank>highest){highest=rank;chosen.Clear();}
    if(!chosen.Contains(id))chosen.Add(id);
   }
   languageConflict=track.ConflictingLanguages;
   return chosen;
  }
  static string ChineseSong(string title,string artist,double duration,string album,CancellationToken token,out bool conflict){
   conflict=false;
   string query=LiveEnding.Replace(BaseTitle(title.Normalize(NormalizationForm.FormKC)),"").Trim();
   if(!Allowed(query))return null;
   const string host="https://music.163.com/api/";
   string url=host+"search/get?s="+Uri.EscapeDataString(query+" "+ArtistSeparator.Replace(artist," "))+"&type=1&offset=0&limit=10";
   var track=new Recording(title,artist,duration,album);
   var ids=FindRecords(Download(url,true,token),track,token,out conflict);
   if(conflict||ids.Count==0||ids.Count>3)return null;
   Timeline confirmed=null;
   foreach(long id in ids){
    token.ThrowIfCancellationRequested();
    var data=Response(Download(host+"song/lyric?id="+id.ToString(CultureInfo.InvariantCulture)+"&lv=1&kv=-1&tv=-1",true,token));
    var lrc=Item(data,"lrc") as IDictionary<string,object>;
    Timeline candidate=Validate(Item(lrc,"lyric") as string,track);
    if(candidate==null||(confirmed!=null&&!confirmed.SameAs(candidate)))return null;
    confirmed=candidate;
   }
   return confirmed.text;
  }
  static string Library(string title,string artist,double duration,string album,CancellationToken token,out bool ambiguous){
   ambiguous=false;
   string url="https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(title)+"&artist_name="+Uri.EscapeDataString(ArtistSeparator.Split(artist)[0]);
   string json=Download(url,false,token);
   return string.IsNullOrWhiteSpace(album)?Match(json,title,artist,duration,token,out ambiguous):
    MatchRecord(json,title,artist,duration,album,token,out ambiguous);
  }
  internal static string Fetch(string title,string artist,double duration,CancellationToken stop){
   return Fetch(title,artist,duration,null,stop);
  }
  internal static string Fetch(string title,string artist,double duration,string album,CancellationToken stop){
   return Search(title,artist,duration,album,stop,false);
  }
  internal static string FetchAlternate(string title,string artist,double duration,string album,CancellationToken stop){
   return Search(title,artist,duration,album,stop,true);
  }
  // Some players append a translated Chinese title to Japanese metadata.
  // Only strip a plain translation, never a version, language or performance qualifier.
  static string SearchName(string title){
   if(!Regex.IsMatch(title,@"[\u3041-\u3096\u30a1-\u30fa]"))return title;
   var suffix=Regex.Match(title,@"\s*[（(]([\u3400-\u9fff]{3,18})[）)]$");
   if(!suffix.Success||Regex.IsMatch(Normalize(suffix.Groups[1].Value),
       "版|翻唱|现场|演唱|音乐会|混音|重制|配音|伴奏|纯音|原声|不插电|加速|慢速|串烧|语|调|剪辑|合唱|独唱|普通话|广东话"))return title;
   return title.Substring(0,suffix.Index).Trim();
  }
  static string Search(string title,string artist,double duration,string album,CancellationToken stop,bool alternate){
   try{
    if(stop.IsCancellationRequested||!Allowed(title)||!Allowed(artist)||!(duration>0&&duration<=14400))return null;
    title=SearchName(title.Trim());artist=artist.Trim();
    if(Artist(artist)=="")return null;
    using(var budget=CancellationTokenSource.CreateLinkedTokenSource(stop)){
     budget.CancelAfter(10400);
     var token=budget.Token;
     bool chinese=Regex.IsMatch(title+artist,@"[\u3400-\u9fff]");
     if(chinese!=alternate){
      using(var first=CancellationTokenSource.CreateLinkedTokenSource(token)){
       first.CancelAfter(5100);
       try{
        bool conflict;
        string found=ChineseSong(Regex.IsMatch(title,@"[\u3040-\u30ff]")?title:Han(title,false),Han(artist,false),duration,album,first.Token,out conflict);
        if(conflict)return null;
        if(found!=null&&!first.IsCancellationRequested)return found;
       }catch(Exception){if(token.IsCancellationRequested)return null;}
      }
      if(alternate)return null;
     }
     token.ThrowIfCancellationRequested();
     bool ambiguous;
     string result=Library(title,artist,duration,album,token,out ambiguous);
     if(token.IsCancellationRequested||ambiguous)return null;
     if(result!=null)return result;
     string t=Han(title,false),a=Han(artist,false);
     if(title==t&&artist==a){t=Han(title,true);a=Han(artist,true);}
     if(title==t&&artist==a)return null;
     result=Library(t,a,duration,album,token,out ambiguous);
     return token.IsCancellationRequested||ambiguous?null:result;
    }
   }catch(Exception){return null;}
  }
 }
}

