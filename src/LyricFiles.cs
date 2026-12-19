using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
namespace GlassBoard {
 internal static class LyricFiles {
  internal static string Key(string title,string artist){
   using(var sha=System.Security.Cryptography.SHA256.Create())
    return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(((title??"").Trim()+"\n"+(artist??"").Trim()).ToUpperInvariant())));
  }
  internal const FileAttributes Skip=FileAttributes.Offline|FileAttributes.ReparsePoint|(FileAttributes)0x40000|(FileAttributes)0x400000;
  static readonly Regex Stamp=new Regex(@"\[([0-9]{1,4}):([0-5][0-9])(?:[.:]([0-9]{1,3}))?\]");
  static readonly Regex Tag=new Regex(@"\[(ti|ar|al|length|duration)\s*[:：]([^\]\r\n]*)\]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex Live=new Regex(@"演唱会|音乐会|音乐节|现场版|实况|(?:^|[ (\[])(?:LIVE|CONCERT)(?:$|[ )\]])");
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int LCMapStringEx(string locale,uint flags,string source,int length,StringBuilder dest,int capacity,IntPtr version,IntPtr reserved,IntPtr sort);
  // Keep version qualifiers and punctuation. A live recording is a distinct track.
  internal static string Canon(string text){
   string s=(text??"").Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant();
   if(Regex.IsMatch(s,@"[\u3400-\u9fff]")){
    var buf=new StringBuilder(s.Length*2+8);
    if(LCMapStringEx("zh-CN",0x02000000U,s,-1,buf,buf.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)>1)s=buf.ToString();
   }
   s=Regex.Replace(s,@"\s+"," ");
   return Regex.Replace(s,@"\s*[\(\[]\s*(?:LIVE|现场版|LIVE版)\s*[\)\]]$"," (LIVE)");
  }
  internal static string Singer(string value){
   return Regex.Replace(Canon(value),@"\s*[,、/;&]\s*","/");
  }
  static bool Known(string singer){
   return singer.Length>0&&!Regex.IsMatch(singer,@"^(?:本地音乐|未知(?:艺术家|歌手)?|系统播放器|UNKNOWN(?: ARTIST)?)$");
  }
  internal static bool Local(string path){
   try{
    if(string.IsNullOrWhiteSpace(path)||!Regex.IsMatch(path,@"^[a-zA-Z]:\\")||path.IndexOf(':',2)>=0)return false;
    path=Path.GetFullPath(path);string part=Path.GetPathRoot(path);
    var drive=new DriveInfo(part);
    if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)return false;
    foreach(string item in path.Substring(part.Length).Split('\\')){
     part=Path.Combine(part,item);
     if((File.GetAttributes(part)&Skip)!=0)return false;
    }
    return true;
   }catch{return false;}
  }

  internal static double Length(string text){
   double value=0;var parts=text.Trim().Split(':');
   if(parts.Length>3)return 0;
   for(int i=0;i<parts.Length;i++){
    double unit;
    if(!double.TryParse(parts[i],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out unit)||!(unit>=0)||i>0&&unit>=60)return 0;
    value=60*value+unit;
   }
   return value>14400&&parts.Length==1?value/1000:value;
  }

  // Return zero on contradictory metadata or a time axis incompatible with this recording.
  // Only a user binding or an audio file's own sidecar may lack artist evidence.
  internal static int Check(string text,string title,string artist,double duration,bool trusted,bool requireArtist,bool cache,double length){
   if(string.IsNullOrWhiteSpace(text)||text.IndexOf('\0')>=0)return 0;
   string t=Canon(title),a=Singer(artist);
   if(t.Length==0||length>0&&duration>0&&Math.Abs(length-duration)>2.05)return 0;
   bool known=Known(a),ti=false,ar=false,hasLength=length>0;
   foreach(Match tag in Tag.Matches(text)){
    string data=tag.Groups[2].Value.Trim();if(data.Length==0)continue;
    switch(tag.Groups[1].Value.ToLowerInvariant()){
     case "ti":
      string n=Canon(data);
      if(n!=t&&!(trusted&&!known&&(t.EndsWith(" - "+n,StringComparison.Ordinal)||t.StartsWith(n+" - ",StringComparison.Ordinal))))return 0;
      ti=true;break;
     case "ar":
      if(known&&Singer(data)!=a)return 0;
      ar=known;break;
     case "al":
      if(Live.IsMatch(Canon(data))&&!Live.IsMatch(t))return 0;
      break;
     default:
      double tagged=Length(data);
      if(tagged>0){
       if(duration>0&&Math.Abs(tagged-duration)>2.05||hasLength&&Math.Abs(tagged-length)>2.05)return 0;
       length=tagged;hasLength=true;
      }
      break;
    }
   }
   if(requireArtist&&!ar||cache&&!trusted&&(!ti||!ar))return 0;
   var times=new HashSet<int>();double last=0;
   foreach(string line in text.Split('\n')){
    if(line.Length>1024)return 0;
    var matches=Stamp.Matches(line);if(matches.Count==0)continue;
    bool vocal=Stamp.Replace(line,"").Trim().Length>0;
    foreach(Match m in matches){
     int ms=(60*int.Parse(m.Groups[1].Value)+int.Parse(m.Groups[2].Value))*1000+int.Parse(m.Groups[3].Value.PadRight(3,'0'));
     if(duration>0&&ms>duration*1000+2100||hasLength&&ms>length*1000+2100)return 0;
     if(vocal){times.Add(ms);last=Math.Max(last,ms*.001);}
    }
   }
   if(times.Count<(trusted&&!cache?1:3))return 0;
   if(!hasLength&&duration>0&&(!trusted||cache)&&duration-last>Math.Min(50,duration*.24))return 0;
   return 1+(hasLength?4:0)+(ti?1:0)+(ar?1:0);
  }

  internal static TimedLines Sidecar(string path,string title,string artist,double duration){
   if(string.IsNullOrWhiteSpace(path))return null;
   string text=TimedLines.ReadText(path);
   return Check(text,title,artist,duration,true,false,false,0)>0?TimedLines.Parse(text):null;
  }
  internal static TimedLines Legacy(string path,string title,string artist,double duration){
   return Sidecar(path,title,artist,duration);
  }

  // Do not collapse title and artist together: "AB - C" and "A - BC" must not collide.
  static int NameRank(string stem,string title,string artist){
   if(stem==title)return 1;
   if(!Known(artist))return 0;
   foreach(Match split in Regex.Matches(stem,@"[-_–—]")){
    string left=stem.Substring(0,split.Index).Trim(),right=stem.Substring(split.Index+1).Trim();
    if(Canon(left)==title&&Singer(right)==artist||Canon(right)==title&&Singer(left)==artist)return 2;
   }
   return 0;
  }
  internal static TimedLines Find(string folder,string title,string artist,CancellationToken token){
   return Find(folder,title,artist,0,token);
  }
  internal static TimedLines Find(string folder,string title,string artist,double duration,CancellationToken token){
   if(token.IsCancellationRequested||!Local(folder))return null;
   string t=Canon(title),a=Singer(artist);
   if(t.Length==0||!Known(a))return null;
   var queue=new Queue<Tuple<string,int>>();queue.Enqueue(Tuple.Create(folder,0));
   int budget=5000,candidates=24,best=0;string chosen=null;bool ambiguous=false;
   while(queue.Count>0){
    var here=queue.Dequeue();
    try{
     foreach(var item in new DirectoryInfo(here.Item1).EnumerateFileSystemInfos()){
      if(token.IsCancellationRequested||--budget<0)return null;
      if((item.Attributes&Skip)!=0)continue;
      if((item.Attributes&FileAttributes.Directory)!=0){
       if(here.Item2<3)queue.Enqueue(Tuple.Create(item.FullName,here.Item2+1));continue;
      }
      if(!item.Extension.Equals(".lrc",StringComparison.OrdinalIgnoreCase))continue;
      string stem=Canon(Path.GetFileNameWithoutExtension(item.Name));
      int rank=NameRank(stem,t,a);
      if(rank==0&&stem.Length>0&&char.IsDigit(stem[0]))
       rank=NameRank(Regex.Replace(stem,@"^\d{1,3}[.、]\s*",""),t,a);
      if(rank==0)continue;
      if(--candidates<0)return null;
      var text=TimedLines.ReadText(item.FullName);
      int quality=Check(text,t,a,duration,false,rank==1,false,0);
      if(quality==0)continue;
      if(quality>best){chosen=text;best=quality;ambiguous=false;}
      else if(quality==best&&chosen!=text)ambiguous=true;
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   return chosen!=null&&!ambiguous&&!token.IsCancellationRequested?TimedLines.Parse(chosen):null;
  }
 }
 internal static class MineLyrics {
  const int MaxFile=1024*1024;
  static readonly Regex CacheName=new Regex(@"\A[a-f0-9]{64}\.json\z",RegexOptions.IgnoreCase);
  static readonly Encoding Utf8=new UTF8Encoding(false,true);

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
  static string Check(string file,IDictionary<string,object> payload,string title,string artist,double duration){
   string lrc=Field(payload,"lyric");
   if(lrc.Length<16||lrc.Length>120000)return null;
   string track=Field(payload,"title"),singer=Field(payload,"artist");
   if(!string.IsNullOrWhiteSpace(track)&&LyricFiles.Canon(track)!=LyricFiles.Canon(title))return null;
   if(!string.IsNullOrWhiteSpace(singer)&&LyricFiles.Singer(singer)!=LyricFiles.Singer(artist))return null;
   double length=LyricFiles.Length(Field(payload,"duration"));
   bool named=Named(file,payload,title,artist);
   return LyricFiles.Check(lrc,title,artist,duration,named,false,true,length)>0?lrc:null;
  }
  static string InFolder(string dir,string title,string artist,double duration){
   string root=Path.GetPathRoot(dir);
   if(!Regex.IsMatch(root,@"^[A-Za-z]:\\$")||new DriveInfo(root).DriveType!=DriveType.Fixed)return null;
   string part=root;
   foreach(string seg in dir.Substring(root.Length).Split('\\')){
    part=Path.Combine(part,seg);
    if((File.GetAttributes(part)&LyricFiles.Skip)!=0)return null;
   }
   var reader=new JavaScriptSerializer{MaxJsonLength=MaxFile,RecursionLimit=10};
   int left=4*MaxFile;
   string best=null;
   var files=new DirectoryInfo(dir).EnumerateFiles("*.json",SearchOption.TopDirectoryOnly)
    .Take(4096).Where(f=>CacheName.IsMatch(f.Name)&&f.Length>0&&f.Length<=MaxFile)
    .OrderByDescending(f=>f.LastWriteTimeUtc).Take(96);
   foreach(var f in files){
    try{
     if(f.Length>left||(f.Attributes&LyricFiles.Skip)!=0)continue;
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
