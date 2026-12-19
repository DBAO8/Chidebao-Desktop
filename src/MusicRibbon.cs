using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace GlassBoard {
 public partial class WidgetOptions {
  [DataMember(EmitDefaultValue=false)] public bool DesktopMusicRibbon;
 }

 // Recognize timestamped sidecars for local tracks. Do not follow links, mapped
 // network drives or cloud placeholders, and never ask a lyrics service.
 internal sealed class TimedLines {
  static readonly Regex stamp=new Regex(@"\[([0-9]{1,4}):([0-5][0-9])(?:[.:]([0-9]{1,3}))?\]",RegexOptions.CultureInvariant);
  readonly SortedList<int,string> rows=new SortedList<int,string>();
  int shift;
  internal int Count{get{return rows.Count;}}
  internal static TimedLines Parse(string text){
   var result=new TimedLines();
   if(string.IsNullOrEmpty(text))return result;
   var offset=Regex.Match(text,@"\[offset:\s*([+-]?[0-9]{1,7})\]",RegexOptions.IgnoreCase);
   if(offset.Success)int.TryParse(offset.Groups[1].Value,out result.shift);
   foreach(string row in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n')){
    string line=row.Trim();if(line.Length>1024||line.Length<7)continue;
    var times=stamp.Matches(line);
    if(times.Count==0)continue;
    // Enhanced LRC may carry word-level timestamps alongside the line.
    string words=Regex.Replace(stamp.Replace(line,""),@"<[0-9]{1,4}:[0-5][0-9](?:[.:][0-9]{1,3})?>","").Trim();
    foreach(Match m in times){
     int at=(60*int.Parse(m.Groups[1].Value)+int.Parse(m.Groups[2].Value))*1000+int.Parse(m.Groups[3].Value.PadRight(3,'0'));
     string primary;
     if(!result.rows.TryGetValue(at,out primary)||primary.Length==0)result.rows[at]=words;
     if(result.rows.Count>=6000)return result;
    }
   }
   return result;
  }
  internal static TimedLines Load(string path){
   string value=ReadText(path);
   return value==null?null:Parse(value);
  }
  internal static string ReadText(string path){
   try{
    if(string.IsNullOrWhiteSpace(path)||!Regex.IsMatch(path,@"^[a-zA-Z]:\\")||path.IndexOf(':',2)>=0)return null;
    string file=Path.ChangeExtension(Path.GetFullPath(path),".lrc");
    var drive=new DriveInfo(Path.GetPathRoot(file));
    if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)return null;
    string folder=drive.RootDirectory.FullName;
    foreach(string part in file.Substring(folder.Length).Split('\\')){
     folder=Path.Combine(folder,part);
     if((File.GetAttributes(folder)&LyricFiles.Skip)!=0)return null;
    }
    using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(input.Length>524288)return null;
     var data=new BinaryReader(input).ReadBytes((int)input.Length);
     using(var raw=new MemoryStream(data))using(var reader=new StreamReader(raw,new UTF8Encoding(false,true),true)){
      try{return reader.ReadToEnd();}
      catch(DecoderFallbackException){return Encoding.GetEncoding(54936).GetString(data);}
     }
    }
   }catch(Exception){return null;}
  }
  internal string Marker(){
   // Only used on a manual rejection. Never store or transmit the raw text.
   var b=new StringBuilder();
   foreach(var row in rows)b.Append(row.Key-shift).Append(':').Append(row.Value).Append('\n');
   return LyricFiles.Key("lrc-v1",b.ToString());
  }
  internal string At(double seconds,int correction){
   double now=seconds*1000+shift+correction;
   int lo=0,hi=rows.Count;
   while(lo<hi){int mid=(lo+hi)/2;if(rows.Keys[mid]<=now)lo=mid+1;else hi=mid;}
   return lo==0?"":rows.Values[lo-1];
  }
 }
 // Real FFT of the most recent output samples, logarithmically spaced bands.
 internal sealed class RibbonFFT {
  const int Size=2048;
  internal const int Bands=26;
  readonly double[] real=new double[Size],imag=new double[Size],ring=new double[Size],hann=new double[Size];
  int write;
  internal RibbonFFT(){for(int i=0;i<Size;i++)hann[i]=.5-.5*Math.Cos(2*Math.PI*i/(Size-1));}
  internal void Push(double x){ring[write]=x>=-1&&x<=1?x:0;write=(write+1)&(Size-1);}
  internal void Compute(double[] result,int rate){
   Array.Clear(imag,0,Size);
   for(int i=0,j=0;i<Size;i++){
    real[j]=ring[(i+write)&(Size-1)]*hann[i];
    int bit=Size>>1;while(bit!=0&&(j&bit)!=0){j^=bit;bit>>=1;}j|=bit;
   }
   for(int width=2;width<=Size;width<<=1){
    double phase=-2*Math.PI/width,stepR=Math.Cos(phase),stepI=Math.Sin(phase);
    for(int k=0;k<Size;k+=width){
     double wr=1,wi=0;
     for(int i=k;i<k+width/2;i++){
      int j=i+width/2;
      double r=wr*real[j]-wi*imag[j],v=wi*real[j]+wr*imag[j];
      real[j]=real[i]-r;imag[j]=imag[i]-v;real[i]+=r;imag[i]+=v;
      double next=wr*stepR-wi*stepI;wi=wr*stepI+wi*stepR;wr=next;
     }
    }
   }
   int low=1;
   for(int b=0;b<Bands;b++){
    double hz=65*Math.Pow(170,(b+1.0)/Bands);
    int high=Math.Min(Size/2,Math.Max(low+1,(int)Math.Round(hz*Size/rate)));
    double power=0;
    for(int k=low;k<high;k++)power=Math.Max(power,real[k]*real[k]+imag[k]*imag[k]);
    double db=10*Math.Log10(1e-14+power*16/(Size*Size));
    result[b]=Math.Min(1,Math.Max(0,(db+68+b*.29)/61));
    low=high;
   }
  }
 }

 // WASAPI shared loopback. Only the default multimedia render endpoint is
 // opened. The worker never writes to disk, changes volume, or opens an input.
 internal sealed class SpeakerBands : IDisposable {
  [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Devices{}
  [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface DeviceList{
   [PreserveSig]int EnumAudioEndpoints(int flow,uint mask,out IntPtr ptr);
   [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out Device endpoint);
  }
  [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Device{
   [PreserveSig]int Activate(ref Guid guid,uint context,IntPtr init,[MarshalAs(UnmanagedType.IUnknown)]out object result);
   [PreserveSig]int OpenPropertyStore(uint mode,out IntPtr store);
   [PreserveSig]int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
  }
  [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Client{
   [PreserveSig]int Initialize(int mode,uint flags,long length,long period,IntPtr format,IntPtr session);
   [PreserveSig]int GetBufferSize(out uint frames);
   [PreserveSig]int GetStreamLatency(out long delay);
   [PreserveSig]int GetCurrentPadding(out uint frames);
   [PreserveSig]int IsFormatSupported(int mode,IntPtr request,out IntPtr actual);
   [PreserveSig]int GetMixFormat(out IntPtr ptr);
   [PreserveSig]int GetDevicePeriod(out long normal,out long minimum);
   [PreserveSig]int Start();
   [PreserveSig]int Stop();
   [PreserveSig]int Reset();
   [PreserveSig]int SetEventHandle(IntPtr signal);
   [PreserveSig]int GetService(ref Guid guid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
  }
  [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Packets{
   [PreserveSig]int GetBuffer(out IntPtr ptr,out uint count,out uint flags,IntPtr position,IntPtr stamp);
   [PreserveSig]int ReleaseBuffer(uint count);
   [PreserveSig]int GetNextPacketSize(out uint count);
  }
  readonly double[] bands=new double[RibbonFFT.Bands];
  readonly Thread worker;
  volatile bool stopped;
  internal volatile string Issue;
  static void Free(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
  static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
  internal SpeakerBands(){
   worker=new Thread(Loop){IsBackground=true,Name="GlassBoard output spectrum"};
   worker.SetApartmentState(ApartmentState.MTA);worker.Start();
  }
  internal void Copy(double[] dest){lock(bands)Array.Copy(bands,dest,bands.Length);}
  public void Dispose(){stopped=true;worker.Join(350);}
  void Loop(){
   while(!stopped){
    try{Run();}
    catch(Exception){
     lock(bands)Array.Clear(bands,0,bands.Length);
     Issue="未获得默认输出设备的声音，正在重试";
     for(int i=0;i<60&&!stopped;i++)Thread.Sleep(50);
    }
   }
  }
  void Run(){
   DeviceList devices=null;Device output=null;Client audio=null;Packets stream=null;IntPtr fmt=IntPtr.Zero;bool running=false;
   try{
    devices=(DeviceList)new Devices();
    Check(devices.GetDefaultAudioEndpoint(0,1,out output)); // eRender, eMultimedia
    string id;Check(output.GetId(out id));
    Guid guid=typeof(Client).GUID;object obj;Check(output.Activate(ref guid,23,IntPtr.Zero,out obj));audio=(Client)obj;
    Check(audio.GetMixFormat(out fmt));
    int type=Marshal.ReadInt16(fmt,0)&65535,channels=Marshal.ReadInt16(fmt,2),rate=Marshal.ReadInt32(fmt,4),stride=Marshal.ReadInt16(fmt,12),bits=Marshal.ReadInt16(fmt,14);
    if(type==65534&&Marshal.ReadInt16(fmt,16)>=22)type=Marshal.ReadInt32(fmt,24);
    if(channels<1||channels>32||stride!=channels*bits/8||rate<8000||rate>384000||!(type==3&&bits==32||type==1&&(bits==16||bits==24||bits==32)))throw new NotSupportedException();
    Check(audio.Initialize(0,0x20000,1000000,0,fmt,IntPtr.Zero)); // shared, LOOPBACK
    guid=typeof(Packets).GUID;Check(audio.GetService(ref guid,out obj));stream=(Packets)obj;
    var fft=new RibbonFFT();
    byte[] buf=new byte[8192];var target=new double[RibbonFFT.Bands];
    Check(audio.Start());running=true;Issue=null;
    int ticks=0,quiet=0;
    while(!stopped){
     Thread.Sleep(quiet>=3?68:32);
     if(++ticks%100==0){
      Device current=null;
      try{string next;Check(devices.GetDefaultAudioEndpoint(0,1,out current));Check(current.GetId(out next));if(next!=id)return;}
      finally{Free(current);}
     }
     uint size;bool samples=false;int batch=0;
     while(!stopped&&batch++<32){
      Check(stream.GetNextPacketSize(out size));if(size==0)break;
      IntPtr ptr;uint count,flags;
      Check(stream.GetBuffer(out ptr,out count,out flags,IntPtr.Zero,IntPtr.Zero));
      if(count==0)break;
      bool silent=(flags&2)!=0;
      try{
       int n=checked((int)count*stride);
       if(n>buf.Length)buf=new byte[n];
       if(!silent)Marshal.Copy(ptr,buf,0,n);
      }finally{Check(stream.ReleaseBuffer(count));}
      for(int i=0;i<count;i++){
       double x=0;
       if(!silent)for(int j=0;j<channels;j++){
        int k=i*stride+j*(bits/8);
        x+=type==3?BitConverter.ToSingle(buf,k):bits==16?BitConverter.ToInt16(buf,k)/32768.0:bits==24?
          ((buf[k+2]<<24)|(buf[k+1]<<16)|(buf[k]<<8))/2147483648.0:BitConverter.ToInt32(buf,k)/2147483648.0;
       }
       fft.Push(x/channels);
      }
      if(!silent)samples=true;
     }
     if(samples){quiet=0;fft.Compute(target,rate);}
     else if(++quiet==3){Array.Clear(target,0,target.Length);fft=new RibbonFFT();}
     lock(bands)Array.Copy(target,bands,bands.Length);
    }
   }finally{
    if(running)audio.Stop();
    if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);
    Free(stream);Free(audio);Free(output);Free(devices);
   }
  }
 }

 internal sealed class RibbonArt:FrameworkElement {
  readonly double[] levels=new double[RibbonFFT.Bands];
  static readonly Typeface font=new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
  static readonly SolidColorBrush shadow=new SolidColorBrush(Color.FromArgb(174,10,10,18));
  static readonly Pen edge=new Pen(shadow,4.2){LineJoin=PenLineJoin.Round};
  static readonly Pen fine=new Pen(shadow,3.4){LineJoin=PenLineJoin.Round};
  Geometry song,verse;
  string previous,previousLine;
  double textWidth,pixels;
  Geometry Make(string value,double size,double top){
   if(string.IsNullOrWhiteSpace(value))return null;
   string clean=value.Replace('\n',' ').Replace('\r',' ').Trim();
   if(clean.Length>192)clean=clean.Substring(0,191)+"…";
   var text=new FormattedText(clean,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,font,size,Brushes.White,pixels);
   text.MaxTextWidth=Math.Max(20,ActualWidth-24);text.MaxLineCount=1;text.Trimming=TextTrimming.CharacterEllipsis;
   var result=text.BuildGeometry(new Point((ActualWidth-text.Width)/2,top));result.Freeze();return result;
  }
  internal void Set(string caption,string line,double[] samples){
   double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
   bool dirty=previous!=caption||line!=previousLine||textWidth!=ActualWidth||dpi!=pixels;
   if(dirty){
    previous=caption;previousLine=line;textWidth=ActualWidth;pixels=dpi;
    verse=Make(line,27,29);
    song=Make(caption,verse==null?24:18,verse==null?31:2);
   }
   for(int i=0;i<levels.Length;i++){
    double next=levels[i]+(samples[i]-levels[i])*(samples[i]>levels[i]?.72:.26);
    if(Math.Abs(next-levels[i])>.001){levels[i]=next;dirty=true;}
   }
   if(dirty)InvalidateVisual();
  }
  protected override void OnRender(DrawingContext d){
   if(song!=null){d.DrawGeometry(null,fine,song);d.DrawGeometry(Brushes.White,null,song);}
   if(verse!=null){d.DrawGeometry(null,edge,verse);d.DrawGeometry(Brushes.White,null,verse);}
   for(int i=0;i<levels.Length;i++){
    double h=4.5+levels[i]*27,x=ActualWidth*.5+(i-(levels.Length-1)*.5)*Math.Min(10.0,(ActualWidth-8)/levels.Length);
    d.DrawRoundedRectangle(shadow,null,new Rect(x-3.6,105-h,7.2,h+2),3.6,3.6);
    d.DrawRoundedRectangle(Brushes.White,null,new Rect(x-2.55,106-h,5.1,h),2.55,2.55);
   }
  }
 }

 internal sealed partial class MusicRibbon:Window{
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder cls,int n);
  [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr handle,uint op);
  [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
  [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int ExStyle(IntPtr hwnd,int index);
  [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int ChangeStyle(IntPtr hwnd,int index,int style);
  readonly RibbonArt art=new RibbonArt();
  readonly WidgetManager manager;
  readonly DispatcherTimer frame=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(34)};
  readonly double[] samples=new double[RibbonFFT.Bands];
  SpeakerBands source;
  TimedLines lyrics;
  
  int quietFrames;
  bool disposed;
  internal MusicRibbon(WidgetManager owner){
   manager=owner;
   WindowStyle=WindowStyle.None;WindowStartupLocation=WindowStartupLocation.Manual;
   ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
   ShowInTaskbar=false;ShowActivated=false;IsHitTestVisible=false;Focusable=false;Topmost=false;
   Content=art;Height=112;Title="迟德宝桌面 · 桌面歌词与频谱";
   SourceInitialized+=(s,e)=>{
    var h=new WindowInteropHelper(this).Handle;
    ChangeStyle(h,-20,DesktopWindowPolicy.ToolStyle(ExStyle(h,-20))|0x08000020);
   };
   Closed+=(s,e)=>{disposed=true;StopOutput();};
   frame.Tick+=(s,e)=>Refresh();
  }
  internal string Issue {get{return source==null?null:source.Issue??Details;}}
  void StopOutput(){
   frame.Stop();ResetFollow();
   if(source!=null){source.Dispose();source=null;}
  }
  internal void SetActive(bool active){
   if(!active){StopOutput();Hide();return;}
   if(disposed||source!=null)return;
   Place();Show();DesktopPersistence.Attach(this);Place();
   source=new SpeakerBands();frame.Start();
  }
  void Place(){
   var dock=manager.C.Dock;
   var area=DesktopWindowPolicy.WorkArea(dock);
   Width=Math.Max(120,Math.Min(1060,area.Width-32));
   double cx=dock.Left+dock.ActualWidth*.5;
   if(double.IsNaN(cx)||cx<area.Left||cx>area.Right)cx=area.Left+area.Width*.5;
   Left=Math.Min(area.Right-Width,Math.Max(area.Left,cx-Width*.5));
   double y=dock.RestingTop;
   if(double.IsNaN(y)||y<area.Top+Height+8||y>area.Bottom)y=area.Bottom-86;
   Top=y-Height-7;
   if(!IsVisible)return;
   IntPtr h=new WindowInteropHelper(this).Handle,shell=GetShellWindow();
   if(shell==IntPtr.Zero)return;
   var prev=GetWindow(shell,3);
   for(int i=0;i<96&&prev!=IntPtr.Zero;i++){
    if(prev==h)return;
    var cls=new StringBuilder(48);GetClassName(prev,cls,48);
    if(cls.ToString()!="WorkerW"&&cls.ToString()!="Progman")break;
    prev=GetWindow(prev,3);
   }
   if(prev!=h&&prev!=IntPtr.Zero)SetWindowPos(h,prev,0,0,0,0,0x213);
  }
  internal static string Caption(string title,string artist,string lyric){
   if(!string.IsNullOrWhiteSpace(lyric))return lyric;
   if(string.IsNullOrWhiteSpace(title))return "";
   return string.IsNullOrWhiteSpace(artist)||artist=="本地音乐"||artist=="系统播放器"?title:title+" · "+artist;
  }
  void Refresh(){
   if(disposed||source==null)return;
   var now=DateTime.UtcNow;
   if(now>=nextPlace){Place();nextPlace=now.AddSeconds(1.2);}
   if(now>=nextUI){Follow(now);nextUI=now.AddMilliseconds(95);}
   else if(lyrics!=null&&current!=null&&current.Playing&&(current==mine||current==native))PaintWords(now);
   source.Copy(samples);
   bool audible=false;
   for(int i=0;i<samples.Length;i++)if(samples[i]>.001){audible=true;break;}
   if(audible){
    if(quietFrames>=20)frame.Interval=TimeSpan.FromMilliseconds(34);
    quietFrames=0;
   }else if(quietFrames<20&&++quietFrames==20)frame.Interval=TimeSpan.FromMilliseconds(156);
   art.Set(caption,line,samples);Confirm(now,audible);
  }
 }
}
