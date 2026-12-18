using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using GlassBoard;
using P=System.IO.Path;
namespace FourScenes {
 partial class Scenes {
  static string First { get { return knownVideos==null ? null : knownVideos.FirstOrDefault(); } }
  static bool IsClip(string s){return s!=null&&Regex.IsMatch(s,@"^(?:clip-[a-f0-9]{16}|season-[1-4])\z");}
  static bool Sound(string k){return IsClip(k)&&File.Exists(P.Combine(Root,k,"sound.on"));}
  static bool HasAudio(string k){return IsClip(k)&&File.Exists(P.Combine(Root,k,"has-audio.txt"))&&File.ReadAllText(P.Combine(Root,k,"has-audio.txt")).Trim()=="1";}
  static int workingSound;static DateTime nextSound=DateTime.MinValue;static int revision=0;static bool requested;static int retries;
  static void SyncSound(bool force=false){
   if(!IsClip(current)||active!=current||(!force&&DateTime.UtcNow<nextSound))return;
   if(Interlocked.CompareExchange(ref workingSound,1,0)!=0)return;
   string key=current;bool want=requested;int rev=revision;
   var disp=Application.Current.Dispatcher;
   nextSound=DateTime.UtcNow.AddMilliseconds(380);
   Task.Run(()=>MpvSound.Set(key,want)).ContinueWith(t=>{
    Interlocked.Exchange(ref workingSound,0);
    if(disp.HasShutdownStarted)return;
    disp.BeginInvoke(new Action(()=>{
     if(rev!=revision||current!=key)return;
     if(t.Status==TaskStatus.RanToCompletion&&t.Result){
      if(retries>0)Log("Video sound "+(want?"on":"off")+" confirmed");
      retries=0;nextSound=DateTime.UtcNow.AddSeconds(6);
     }else{
      if(--retries==0){Log("Player not ready; will retry");if(picker!=null)Tip("播放器尚未就绪，正在重试。");}
      nextSound=DateTime.UtcNow.AddMilliseconds(retries>0?370:3500);
     }
    }));
   });
  }
  static void PrepareSound(string key){
   revision++;requested=Sound(key);retries=24;nextSound=DateTime.MinValue;
   if(IsClip(key)&&Application.Current!=null)SyncSound(true);
  }
  static bool importing;
  static StackPanel collection;static TextBlock hint;static ScrollViewer list;static Button import;
  static void Tip(string s){if(hint!=null)hint.Text=s;}
  static string ClipName(string key){

   try{
    var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(P.Combine(Root,key,"LivelyInfo.json")));
    return (string)data["Title"];
   }catch{return "本地视频";}
  }
  static string[] Videos(){
   if(!Directory.Exists(Root))return new string[0];
   return Directory.GetDirectories(Root,"clip-*").Where(x=>IsClip(P.GetFileName(x))&&File.Exists(x+@"\wallpaper.mp4")&&File.Exists(x+@"\cover.jpg")&&File.Exists(x+@"\LivelyInfo.json")).OrderByDescending(x=>Directory.GetCreationTimeUtc(x)).Select(x=>P.GetFileName(x)).OrderByDescending(k=>k==current).ToArray();
  }
  static Border Picture(string path,int width){
   var pic=new Border{Background=Col("474440"),CornerRadius=new CornerRadius(9)};
   try{
    var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;using(var stream=File.OpenRead(path)){img.StreamSource=stream;img.DecodePixelWidth=width;img.EndInit();img.Freeze();}
    pic.Background=new ImageBrush(img){Stretch=Stretch.UniformToFill};RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);
   }catch{}
   return pic;
  }
  static async void Pick(string key){
   if(importing||removing)return;
   if(switching){pendingKey=key;return;}
   if(confirmKey!=null)Confirm(null);
   try{
    do{
     pendingKey=null;
     Tip("正在切换壁纸…");
     await SwitchTo(key);
     key=pendingKey;
    }while(key!=null);
    if(picker!=null)picker.Close();
   }catch(Exception e){pendingKey=null;Tip("切换未完成，请重试。");Error(e);}
  }
  static string confirmKey;
  static TextBlock hotkeys;
  static void UpdateKeys(){
   if(hotkeys==null)return;
   var numbers=Enumerable.Range(0,4).Where(i=>Available(Keys[i])).Select(i=>(i+1).ToString()).ToArray();
   string keys=numbers.Length==4?"1–4":String.Join("、",numbers);
   hotkeys.Text=(numbers.Length>0?"按 "+keys+" 切换主题":"")+(knownVideos.Contains(First)?"   按 5 打开列表首项":"");
  }
  static void Confirm(string key){
   if(Busy)return;
   var old=confirmKey;confirmKey=key;
   if(old!=null)ReplaceRow(old);
   if(key!=null)ReplaceRow(key);
  }
  static void ReplaceRow(string key){
   if(Keys.Contains(key)){RefreshThemes();return;}
   int i=Array.IndexOf(knownVideos,key);
   if(i<0)return;
   collection.Children.RemoveAt(i);collection.Children.Insert(i,VideoCard(key));
  }
  static async void DeleteVideo(string key){
   if(Busy||key!=confirmKey||!IsClip(key))return;
   removing=true;import.IsEnabled=false;collection.IsEnabled=false;
   try{
    Tip("正在核对壁纸副本…");
    if(key==current||key==active||Matches(key)){
     await Task.Run(()=>VideoImport.CheckRemove(key));
     string next=Fallback(key);
     Tip(next=="orig"?"正在切换到原壁纸…":"正在切换到其他壁纸…");
     await SwitchTo(next);
    }
    if(key==current||key==active||Matches(key))throw new IOException("视频仍在播放，请稍后重试。");
    await Task.Run(()=>VideoImport.Remove(key));
    Log("Removed from library "+key);
    Tip("已移到“已删除视频”，可从该目录恢复。");
   }catch(Exception ex){Tip("未删除视频。");Error(ex);}
   finally{
    confirmKey=null;removing=false;
    if(picker!=null){collection.IsEnabled=true;import.IsEnabled=true;DrawVideoList();RefreshThemes();FitHeight();}
   }
  }
  static Border Confirmation(string key,string name,bool selected){
   var row=new DockPanel();
   var picture=Picture(P.Combine(Root,key,"cover.jpg"),280);picture.Width=118;DockItem(row,picture,Dock.Left,13);
   var confirm=Capsule("","确认删除","FFB9B4","FF9998","591E20",(s,e)=>DeleteVideo(key),35,12);
   confirm.ToolTip="移到已删除视频，保留导入时的原文件";
   var cancel=Capsule("","取消",Ivory,"E6E1D9",Dark,(s,e)=>Confirm(null),35,13);
   DockItem(row,cancel,Dock.Right,9);DockItem(row,confirm,Dock.Right,9);
   var msg=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var t=Txt("删除「"+name+"」？",15,Ivory,true);t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=name;msg.Children.Add(t);
   var n=Txt(selected?"先切换壁纸，再移除副本，保留原文件。":"仅移除壁纸副本，保留原文件。",12,"FFE0DB");
   n.TextWrapping=TextWrapping.Wrap;n.Margin=new Thickness(0,5,0,0);msg.Children.Add(n);row.Children.Add(msg);
   var box=new Border{Background=Col("DC502E32"),CornerRadius=new CornerRadius(17),BorderBrush=Col("BAFFB9B4"),BorderThickness=new Thickness(1),Padding=new Thickness(6,6,12,6),Margin=new Thickness(0,0,0,7),Height=90,Child=row};
   cancel.Loaded+=(s,e)=>cancel.Focus();return box;
  }
  const string Ivory="FAF9F5",Lime="CCFD43",Violet="B6A4FA",Coffee="474440",Dark="2D2B28";
  static StackPanel movieSection,themeSection;
  static Border[] navTabs;
  static TextBlock[] navWords;
  static int page;
  static string[] knownVideos=new string[0];
  static Button ActionButton(FrameworkElement el,string title,RoutedEventHandler fn){
   var b=Bare(el);b.ToolTip=title;b.Click+=fn;
   System.Windows.Automation.AutomationProperties.SetName(b,title);
   b.IsEnabledChanged+=(o,e)=>b.Opacity=b.IsEnabled?1:.52;
   return b;
  }
  static StackPanel Line(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};}
  static FrameworkElement Mark(string code,string ink,int size=14){
   return new TextBlock{Text=code,Foreground=Col(ink),FontSize=size,FontFamily=new FontFamily("Segoe MDL2 Assets"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextAlignment=TextAlignment.Center};
  }
  static Button Capsule(string glyph,string text,string bg,string hover,string ink,RoutedEventHandler fn,int height=32,int side=13){
   var l=Line();
   if(glyph.Length>0)l.Children.Add(Mark(glyph,ink,14));
   if(text.Length>0){var t=Txt(text,13,ink,true);if(glyph.Length>0)t.Margin=new Thickness(6,0,0,0);l.Children.Add(t);}
   var z=new Border{Background=Col(bg),CornerRadius=new CornerRadius(height*.5),Height=height,Padding=new Thickness(side,0,side,0),Child=l};
   var b=ActionButton(z,text,fn);
   b.MouseEnter+=(s,e)=>z.Background=Col(hover);b.MouseLeave+=(s,e)=>z.Background=Col(bg);return b;
  }
  static void DockItem(DockPanel parent,FrameworkElement child,Dock side,double gap=0){
   if(gap>0)child.Margin=side==Dock.Right?new Thickness(gap,0,0,0):new Thickness(0,0,gap,0);
   DockPanel.SetDock(child,side);parent.Children.Add(child);
  }
  static Border NumberPill(int number){
   var n=Txt(number.ToString(),12,Ivory,true);n.HorizontalAlignment=HorizontalAlignment.Center;
   return new Border{Background=Col("B1252421"),CornerRadius=new CornerRadius(12),Width=23,Height=23,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(7),Child=n};
  }
  static Border StatusPill(){
   var l=Line();l.Children.Add(Mark("\uE73E",Dark,12));var t=Txt("使用中",12,Dark,true);t.Margin=new Thickness(4,0,0,0);l.Children.Add(t);
   return new Border{Child=l,Background=Col(Lime),CornerRadius=new CornerRadius(14),Padding=new Thickness(10,0,10,0),Height=25,VerticalAlignment=VerticalAlignment.Center};
  }
  static Border ThemeCard(string key,int i){
   bool sel=key==current,confirm=key==confirmKey;
   string bg=confirm?"FF562E32":sel?Violet:Ivory;
   var box=new Border{Background=Col(bg),CornerRadius=new CornerRadius(17),Padding=new Thickness(6),Margin=new Thickness(5)};
   if(confirm){
    var ask=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)};
    ask.Children.Add(Txt("删除「"+Names[i]+"」？",16,Ivory,true));
    var note=Txt(sel?"先切换壁纸，再移到“已删除视频”。":"移到“已删除视频”，其他编号保持不变。",12,"FFE0DB");
    note.Margin=new Thickness(0,6,0,14);ask.Children.Add(note);
    var line=Line();
    var ok=Capsule("","确认删除","FFB9B4","FF9998","591E20",(s,e)=>DeleteVideo(key),32,14);
    var cancel=Capsule("","取消",Ivory,"E6E1D9",Dark,(s,e)=>Confirm(null),32,14);
    cancel.Margin=new Thickness(10,0,0,0);line.Children.Add(ok);line.Children.Add(cancel);
    cancel.Loaded+=(s,e)=>cancel.Focus();ask.Children.Add(line);box.Child=ask;return box;
   }
   var panel=new DockPanel();box.Child=panel;
   var title=new DockPanel{Margin=new Thickness(5,5,1,0),Height=29};
   DockItem(panel,title,Dock.Bottom);
   var del=Capsule("\uE74D","删除",sel?"3AFFFFFF":"FFE4DF","FFC6BA","75212A",(s,e)=>Confirm(key),28,10);
   del.ToolTip="删除主题「"+Names[i]+"」，保留可恢复副本";
   System.Windows.Automation.AutomationProperties.SetName(del,"删除主题 "+Names[i]);
   DockItem(title,del,Dock.Right,7);
   if(sel)DockItem(title,StatusPill(),Dock.Right);
   var text=Txt(Names[i],14,Dark,true);
   title.Children.Add(ActionButton(text,Names[i],(s,e)=>Pick(key)));
   var pic=Picture(P.Combine(Root,key,"cover.jpg"),650);pic.CornerRadius=new CornerRadius(11);pic.Child=NumberPill(i+1);
   var activate=ActionButton(pic,Names[i]+"  ·  "+(sel?"正在使用":"设为桌面")+"  ("+(i+1)+")",(s,e)=>Pick(key));
   activate.MouseEnter+=(s,e)=>box.Background=Col(sel?"C8BCFF":"DDD4FF");
   activate.MouseLeave+=(s,e)=>box.Background=Col(bg);
   panel.Children.Add(activate);
   return box;
  }
  static void ChooseSound(string key,bool enabled){
   if(Busy)return;
   try{
    if(!HasAudio(key))return;
    string loc=P.Combine(Root,key,"sound.on");if(enabled)File.WriteAllText(loc,"1");else if(File.Exists(loc))File.Delete(loc);
    if(key==current){PrepareSound(key);Tip(enabled?"已选原声，回到桌面即可听到。":"已选静音，仅关闭这张壁纸的声音。");}
    else Tip("已保存声音选择。点击“设为桌面”即可使用。");
    int index=Array.IndexOf(knownVideos,key);if(index>=0){collection.Children.RemoveAt(index);collection.Children.Insert(index,VideoCard(key));}
   }catch(Exception e){Error(e);}
  }
  static Border VideoCard(string key){
   bool sel=key==current;bool available=HasAudio(key);bool on=Sound(key);
   if(key==confirmKey)return Confirmation(key,ClipName(key),sel);
   var row=new DockPanel();string fg=sel?Dark:Ivory;
   var frame=new Border{Background=Col(sel?Violet:"64403B35"),CornerRadius=new CornerRadius(17),Padding=new Thickness(7),Margin=new Thickness(0,0,0,7),Height=90,Child=row};
   var img=Picture(P.Combine(Root,key,"cover.jpg"),300);img.Width=122;img.CornerRadius=new CornerRadius(12);
   if(key==First)img.Child=NumberPill(5);
   string name=ClipName(key);
   var preview=ActionButton(img,name+" · 设为桌面",(s,e)=>Pick(key));DockItem(row,preview,Dock.Left,11);
   var right=Line();right.Margin=new Thickness(7,0,4,0);DockItem(row,right,Dock.Right);
   if(available){
    var opts=Line();
    foreach(bool yes in new[]{false,true}){
     bool choice=yes;string ink=on==yes?Dark:sel?"372E53":Ivory;
     var btn=Capsule(yes?"\uE767":"\uE74F",yes?"原声":"静音",on==yes?Ivory:"00FFFFFF",on==yes?Ivory:"36FFFFFF",ink,(s,e)=>ChooseSound(key,choice),29,8);
     btn.ToolTip=yes?"播放这段视频的原声":"仅将这段视频静音";
     System.Windows.Automation.AutomationProperties.SetName(btn,(yes?"原声":"静音")+(on==yes?"，已选":""));opts.Children.Add(btn);
    }
    right.Children.Add(new Border{Background=Col(sel?"28282148":"4D292622"),CornerRadius=new CornerRadius(18),Padding=new Thickness(3),Child=opts});
   }else right.Children.Add(Txt("无音轨",12,fg));
   var set=Capsule(sel?"\uE73E":"",sel?"使用中":"设为桌面",sel?Lime:Ivory,sel?"DEFF83":"DCD3FF",Dark,(s,e)=>Pick(key),35,11);
   set.Margin=new Thickness(9,0,0,0);set.ToolTip=sel?"这段视频正在使用，点击返回桌面":"使用这段视频作为桌面壁纸";right.Children.Add(set);
   var del=Capsule("\uE74D","删除",sel?"26FFFFFF":"23FFB9B4",sel?"FFD2CD":"4EFF9F97",sel?"531A36":"FFFFDEDC",(s,e)=>Confirm(key),35,10);
   del.Margin=new Thickness(8,0,0,0);del.ToolTip="从我的视频删除「"+name+"」，保留原文件";
   System.Windows.Automation.AutomationProperties.SetName(del,"删除视频 "+name);right.Children.Add(del);
   var desc=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   var title=Txt(name,17,fg,true);title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=name;desc.Children.Add(title);
   var note=Txt("本地视频   ·   循环播放",12,sel?"44386B":"E6E1D9");note.TextTrimming=TextTrimming.CharacterEllipsis;note.Margin=new Thickness(0,5,0,0);desc.Children.Add(note);row.Children.Add(desc);
   return frame;
  }
  static void DrawVideoList(){
   collection.Children.Clear();knownVideos=Videos();UpdateKeys();
   foreach(string k in knownVideos)collection.Children.Add(VideoCard(k));
   if(knownVideos.Length==0){
    var empty=Txt("选择本地视频，即可设为动态壁纸。",14,Ivory);empty.Margin=new Thickness(0,8,0,15);collection.Children.Add(empty);
   }
  }
  static async void AddVideo(){
   if(Busy)return;if(confirmKey!=null)Confirm(null);var win=picker;
   var dlg=new Microsoft.Win32.OpenFileDialog{Title="添加视频 · 选择后自动设为桌面",Filter="本地视频|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.m4v;*.flv;*.ts;*.wmv;*.mpg;*.mpeg|所有文件|*.*",Multiselect=false};
   if(dlg.ShowDialog(win)!=true)return;
   string source=dlg.FileName;importing=true;import.IsEnabled=false;Tip("正在读取视频…");
   try{
    var key=await Task.Run(()=>VideoImport.Import(source,s=>win.Dispatcher.BeginInvoke(new Action(()=>Tip(s)))));
    if(win!=picker)return;
    Tip("正在切换壁纸…");await SwitchTo(key);DrawVideoList();RefreshThemes();SelectPage(page==2?0:page);
    Tip(HasAudio(key)?"已设为桌面。选择“静音”或“原声”后即可关闭窗口。":"已设为桌面。该视频没有音轨。");
   }catch(Exception ex){Tip("导入未完成，原文件已保留。");Error(ex);}
   finally{importing=false;import.IsEnabled=true;}
  }
  static UniformGrid themes;
  static void RefreshThemes(){
   themes.Children.Clear();
   for(int j=0;j<4;j++)if(Available(Keys[j]))themes.Children.Add(ThemeCard(Keys[j],j));
   int count=themes.Children.Count;
   themes.Rows=count>2?2:1;themes.Columns=count==0?1:2;
   themes.Height=count==0?58:themes.Rows*150;
   if(count==0){
    var empty=Txt("暂无四季视频。可在“视频”页添加本地视频。",14,Ivory);
    empty.Margin=new Thickness(5,0,0,0);themes.Children.Add(empty);
   }
   UpdateKeys();
  }
  static void FitHeight(){
   double target=page==0?606:page==2?167+themes.Height:178+Math.Max(1,knownVideos.Length)*97;
   var area=SystemParameters.WorkArea;
   picker.Height=Math.Min(Math.Min(606,target),area.Height-22);
   if(picker.IsLoaded&&picker.Top>=area.Top&&picker.Top<area.Bottom&&picker.Top+picker.Height>area.Bottom)
    picker.Top=Math.Max(area.Top,area.Bottom-picker.Height-10);
  }
  static void SelectPage(int p){
   if(confirmKey!=null&&page!=p)Confirm(null);
   page=p;
   movieSection.Visibility=p==2?Visibility.Collapsed:Visibility.Visible;
   themeSection.Visibility=p==1?Visibility.Collapsed:Visibility.Visible;
   for(int i=0;i<3;i++){
    navTabs[i].Background=Col(i==p?Ivory:"00FFFFFF");
    navWords[i].Foreground=Col(i==p?Dark:Ivory);
   }
   FitHeight();list.ScrollToTop();
  }
  static Border Navigation(){
   var strip=Line();navTabs=new Border[3];navWords=new TextBlock[3];
   string[] labels={"全部","视频","主题"};
   for(int j=0;j<3;j++){
    int idx=j;var txt=navWords[j]=Txt(labels[j],13,Ivory,true);txt.HorizontalAlignment=HorizontalAlignment.Center;
    var z=navTabs[j]=new Border{Width=57,Height=28,CornerRadius=new CornerRadius(14),Child=txt};
    var b=ActionButton(z,labels[j],(s,e)=>SelectPage(idx));strip.Children.Add(b);
    b.MouseEnter+=(s,e)=>{if(idx!=page)z.Background=Col("2BFFFFFF");};
    b.MouseLeave+=(s,e)=>{if(idx!=page)z.Background=Col("00FFFFFF");};
   }
   return new Border{Background=Col("49302A23"),BorderBrush=Col("36FFFFFF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(19),Padding=new Thickness(3),Child=strip,VerticalAlignment=VerticalAlignment.Center};
  }
  static void OpenGuide(Window win,bool fullGuide){
   if(Busy)return;
   try{string path=Data+@"\添加视频和切换声音.png";if(fullGuide||!File.Exists(path)){
     path=P.Combine(AppDomain.CurrentDomain.BaseDirectory,"迟德宝桌面使用指南.html");
     if(!File.Exists(path))path=P.Combine(AppDomain.CurrentDomain.BaseDirectory,"README.md");
    }
    Process.Start(new ProcessStartInfo(path){UseShellExecute=true});win.Close();
   }catch(Exception ex){Error(ex);}
  }
  static Button WindowButton(string icon,string title,RoutedEventHandler fn){
   var b=Capsule(icon,"","22FFFFFF","48FFFFFF",Ivory,fn,31,0);b.Width=31;b.ToolTip=title;
   System.Windows.Automation.AutomationProperties.SetName(b,title);return b;
  }
  static FrameworkElement Brand(){
   var g=new Grid{Width=27,Height=27,VerticalAlignment=VerticalAlignment.Center};
   g.Children.Add(new System.Windows.Shapes.Path{Stroke=Col(Lime),StrokeThickness=3.3,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Data=Geometry.Parse("M 23,13 A 10,10 0 1 0 13,23 M 13,13 L 22,22")});
   g.Children.Add(new System.Windows.Shapes.Ellipse{Width=4,Height=4,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Fill=Col(Lime)});
   return g;
  }
  static Brush Tint(){
   var b=new LinearGradientBrush{StartPoint=new Point(.05,0),EndPoint=new Point(.85,1)};
   b.GradientStops.Add(new GradientStop(Col("E269635D").Color,0));
   b.GradientStops.Add(new GradientStop(Col("CE5F5952").Color,.45));
   b.GradientStops.Add(new GradientStop(Col("E0474440").Color,1));
   b.Freeze();return b;
  }
  // Native blur only while this popup is on-screen. No screenshot or refresh loop.
  [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
  struct Accent { public int State,Flags; public uint TintColor; public int Animation; }
  [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
  struct AttributeData { public int Id; public IntPtr Data; public int Size; }
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr hwnd,ref AttributeData attr);
  [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x,int y,int w,int h,int ew,int eh);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
  [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
  static void Frost(Window win,Border surface){
   if(SystemParameters.HighContrast||SystemParameters.IsRemoteSession){surface.Background=Col(Coffee);return;}
   IntPtr mem=IntPtr.Zero;
   try{
    var hwnd=new System.Windows.Interop.WindowInteropHelper(win).Handle;
    var a=new Accent{State=3,TintColor=0x145D6369};
    int size=System.Runtime.InteropServices.Marshal.SizeOf(a);mem=System.Runtime.InteropServices.Marshal.AllocHGlobal(size);
    System.Runtime.InteropServices.Marshal.StructureToPtr(a,mem,false);
    var attr=new AttributeData{Id=19,Data=mem,Size=size};
    if(SetWindowCompositionAttribute(hwnd,ref attr)==0){surface.Background=Col("F255514D");return;}
    var source=PresentationSource.FromVisual(win);if(source==null)return;
    Matrix dpi=source.CompositionTarget.TransformToDevice;
    int radius=(int)Math.Round(56*dpi.M11);
    var r=CreateRoundRectRgn(0,0,(int)Math.Round(win.ActualWidth*dpi.M11)+1,(int)Math.Round(win.ActualHeight*dpi.M22)+1,radius,radius);
    if(r!=IntPtr.Zero&&SetWindowRgn(hwnd,r,true)==0)DeleteObject(r);
   }catch(Exception){surface.Background=Col("F255514D");}
   finally{if(mem!=IntPtr.Zero)System.Runtime.InteropServices.Marshal.FreeHGlobal(mem);}
  }
  static Window Make(){
   var win=picker=new Window{
    Title="迟德宝桌面",Width=Math.Min(694,SystemParameters.WorkArea.Width-24),Height=Math.Min(606,SystemParameters.WorkArea.Height-22),
    WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.CanMinimize,WindowStyle=WindowStyle.None,
    AllowsTransparency=true,Background=Brushes.Transparent,FontFamily=new FontFamily("Microsoft YaHei UI"),UseLayoutRounding=true,SnapsToDevicePixels=true,Topmost=true};
   win.Closing+=(s,e)=>{if(Busy){e.Cancel=true;Tip("正在处理，请稍候。");}};
   win.Closed+=(s,e)=>{picker=null;confirmKey=null;hotkeys=null;hint=null;import=null;list=null;collection=null;movieSection=null;themeSection=null;navWords=null;navTabs=null;knownVideos=null;themes=null;};
   win.KeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(confirmKey!=null)Confirm(null);else win.Close();e.Handled=true;return;}int i=(int)e.Key-(int)Key.D1;if(i>=0&&i<Keys.Length){if(Available(Keys[i]))Pick(Keys[i]);else Tip("该编号的主题已移除。");}else if(e.Key==Key.D5&&knownVideos.Contains(First))Pick(First);};
   var root=new DockPanel();
   var surface=new Border{Background=Tint(),BorderBrush=Col("65FFFFFF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(28),Child=root,Padding=new Thickness(21,17,21,15)};
   win.Content=surface;win.Loaded+=(s,e)=>Frost(win,surface);win.SizeChanged+=(s,e)=>{if(win.IsLoaded&&win.WindowState==WindowState.Normal)Frost(win,surface);};
   var head=new DockPanel{Height=37,Margin=new Thickness(0,0,0,13),Background=Brushes.Transparent};
   head.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
   DockItem(root,head,Dock.Top);
   DockItem(head,WindowButton("\uE8BB","关闭",(s,e)=>win.Close()),Dock.Right,7);
   DockItem(head,WindowButton("\uE921","最小化",(s,e)=>win.WindowState=WindowState.Minimized),Dock.Right,16);
   DockItem(head,Navigation(),Dock.Right);
   DockItem(head,Brand(),Dock.Left,10);head.Children.Add(Txt("迟德宝桌面",22,Ivory,true));
   var actions=new DockPanel{Margin=new Thickness(0,9,0,0)};DockItem(root,actions,Dock.Bottom);
   var back=Capsule("\uE7A7","恢复原桌面","4D24211E","7824211E",Ivory,(s,e)=>{if(!Busy)controller.Quit();},33,12);DockItem(actions,back,Dock.Right,9);
   var help=Capsule("\uE8B9","视频图解","1DFFFFFF","3DFFFFFF",Ivory,(s,e)=>OpenGuide(win,false),33,12);DockItem(actions,help,Dock.Right,7);
   var manual=Capsule("\uE82D","使用指南","1DFFFFFF","3DFFFFFF",Ivory,(s,e)=>OpenGuide(win,true),33,12);DockItem(actions,manual,Dock.Right,7);
   hint=Txt("点击预览切换桌面，声音偏好自动保存。",12,Ivory);
   hint.TextWrapping=TextWrapping.Wrap;actions.Children.Add(hint);
   var main=new StackPanel();list=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=main};root.Children.Add(list);
   movieSection=new StackPanel();themeSection=new StackPanel();main.Children.Add(movieSection);main.Children.Add(themeSection);
   var videosHead=new DockPanel{Height=35,Margin=new Thickness(0,0,0,7)};movieSection.Children.Add(videosHead);
   import=Capsule("\uE710","添加视频",Lime,"E1FF89",Dark,(s,e)=>AddVideo());import.ToolTip="选择本地视频，导入后自动设为桌面";DockItem(videosHead,import,Dock.Right);
   videosHead.Children.Add(Txt("我的视频",16,Ivory,true));
   collection=new StackPanel();movieSection.Children.Add(collection);DrawVideoList();
   var cap=new DockPanel{Height=30,Margin=new Thickness(0,1,0,2)};themeSection.Children.Add(cap);
   hotkeys=Txt("",12,Ivory);UpdateKeys();DockItem(cap,hotkeys,Dock.Right);cap.Children.Add(Txt("四季桌面",16,Ivory,true));
   themes=new UniformGrid{Rows=2,Columns=2,Height=300,Margin=new Thickness(-5,0,-5,-5)};themeSection.Children.Add(themes);
   RefreshThemes();
   SelectPage(0);return win;
  }
  static void Show(){
   if(controller.Board.IsVisible)controller.Board.CollapseSmooth();
   if(picker!=null){picker.WindowState=WindowState.Normal;picker.Activate();return;}
   var win=Make();win.Show();win.Activate();
  }
 }
}




