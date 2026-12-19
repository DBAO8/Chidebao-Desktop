using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace GlassBoard {
    // The player reports only whole seconds. Keep the possible sub-second
    // range implied by consecutive samples, not a fresh floor at every poll.
    internal sealed class MineClock {
        string key="",previousLine="",blockedLine="";
        long sampled,lastMove;
        int previous;
        double low,high,estimate;
        bool moving;
        internal void Reset(){key=previousLine=blockedLine="";moving=false;}
        internal void Update(MediaSnapshot s,long now){
            int pos=(int)s.Position;
            double dt=(now-sampled)*.001;
            int delta=pos-previous;
            bool changed=key!=s.Key;
            bool seek=!changed&&(dt<0||dt>3||delta<0||delta>dt+1.18);
            bool start=changed||seek;
            string raw=(s.DirectLine??"").Trim();
            if(start){
                moving=false;low=estimate=pos;high=pos+1;
                // Overlay and controls repaint independently. Never carry
                // the previous song's line across a change, even via blanks.
                blockedLine=previousLine;
                previousLine="";
                if(raw.Length>0)previousLine=raw;
                if(key.Length>0)raw="";
            }else{
                if(delta>0){
                    lastMove=now;
                    if(!moving){low=previous;high=previous+1;}
                    moving=true;
                }
                if(moving){
                    // Allow small drift from UI paint jitter. When stalled,
                    // freeze within this second instead of jumping backward.
                    double lo=Math.Max(pos,low+dt-.012);
                    double hi=Math.Min(pos+1,high+dt+.012);
                    if(lo>hi){
                        if(delta==0)lo=hi=pos+1;
                        else {lo=pos;hi=pos+Math.Min(1,dt);}
                    }
                    low=lo;high=hi;
                    estimate=Math.Min(pos+.999,Math.Max(estimate,(lo+hi)*.5));
                    if(delta==0&&now-lastMove>=1490)moving=false;
                }
                if(raw.Length>0){
                    if(raw==blockedLine)raw="";
                    else {blockedLine="";previousLine=raw;}
                }
            }
            sampled=now;previous=pos;key=s.Key;
            s.Playing=moving&&pos<s.Duration;
            s.Position=Math.Min(s.Duration,estimate);
            s.DirectLine=raw;
        }
    }
    // Poll from a single background thread. No input, playback calls or disk history.
    internal sealed class MineReader {
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr param);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int n);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        const TreeScope Desc=TreeScope.Descendants;
        static readonly Condition Text=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text);
        static readonly Regex Timing=new Regex(@"^\s*(\d{1,3}):([0-5]\d)(?::([0-5]\d))?\s*/\s*(\d{1,3}):([0-5]\d)(?::([0-5]\d))?\s*$",RegexOptions.CultureInvariant);
        readonly Stopwatch clock=Stopwatch.StartNew();
        IntPtr main,overlay;
        long scanAt;
        readonly MineClock playback=new MineClock();
        AutomationElement title,artist,progress,progressParent,line;
        static AutomationElement ById(AutomationElement root,string id){
            return root==null?null:root.FindFirst(Desc,new PropertyCondition(AutomationElement.AutomationIdProperty,id));
        }
        static AutomationElement ChildText(AutomationElement el){
            if(el==null)return null;
            if(el.Current.ControlType==ControlType.Text)return el;
            return el.FindFirst(Desc,Text);
        }
        // Some MineRadio builds expose each byte of UTF-8 with bit 7
        // cleared. Decode before trimming: a final low byte can be a tab.
        // Require a complete run of CJK triples with control-byte evidence;
        // punctuation in a normal ASCII name is never enough on its own.
        static readonly Regex PathLike=new Regex(@"[\\@]|://|[a-z]:/|(?:^|[\s(])(?:/|~\/|\.\.?/)|www\.|\.[a-z0-9]{2,8}(?:$|[?#\s])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static bool MaskedHan(string s,int i,out char han){
            han='\0';
            if(i+2>=s.Length||s[i]<'c'||s[i]>'i'||s[i+1]>63||s[i+2]>63)return false;
            // Inverted UTF-8 E3..E9 80..BF 80..BF, limited to Han.
            int cp=((s[i]&15)<<12)|(s[i+1]<<6)|s[i+2];
            if(!(cp>=0x3400&&cp<=0x4DBF||cp>=0x4E00&&cp<=0x9FFF))return false;
            han=(char)cp;return true;
        }
        internal static string RestoreLabel(string raw){
            if(string.IsNullOrEmpty(raw)||raw.Length<6||raw.Length>1080)return raw;
            bool control=false;
            foreach(char ch in raw){
                if(ch>=127)return raw;
                if(ch<32)control=true;
            }
            if(!control||PathLike.IsMatch(raw))return raw;
            var text=new StringBuilder(raw.Length);
            bool recovered=false;
            for(int i=0;i<raw.Length;){
                int start=i;char c;
                bool marked=false;
                while(MaskedHan(raw,i,out c)){
                    marked|=raw[i+1]<32||raw[i+2]<32;
                    i+=3;
                }
                if(i==start){
                    if(raw[i]<32||raw[i]=='/')return raw;
                    text.Append(raw[i++]);continue;
                }
                if(!marked){text.Append(raw,start,i-start);continue;}
                if(i-start<6)return raw;
                for(int j=start;j<i;j+=3){MaskedHan(raw,j,out c);text.Append(c);}
                recovered=true;
            }
            return recovered?text.ToString():raw;
        }
        static string Label(AutomationElement el){
            if(el==null)return "";
            string value=RestoreLabel(el.Current.Name??"");
            foreach(char c in value)if(Char.IsControl(c))return value;
            return value.Trim();
        }
        static int Seconds(GroupCollection g,int i){
            int first=int.Parse(g[i].Value),second=int.Parse(g[i+1].Value);
            return g[i+2].Success?first*3600+second*60+int.Parse(g[i+2].Value):first*60+second;
        }
        static bool Times(string value,out int pos,out int total){
            pos=total=0;var m=Timing.Match(value??"");if(!m.Success)return false;
            pos=Seconds(m.Groups,1);total=Seconds(m.Groups,4);return total>0&&pos<=total;
        }
        void Discover(){
            var ids=new HashSet<uint>();
            foreach(var p in Process.GetProcessesByName("Mineradio"))using(p)ids.Add((uint)p.Id);
            IntPtr found=IntPtr.Zero,lyricHandle=IntPtr.Zero;
            if(ids.Count>0)EnumWindows((h,p)=>{
                uint pid;GetWindowThreadProcessId(h,out pid);if(!ids.Contains(pid))return true;
                var s=new StringBuilder(96);GetClassName(h,s,s.Capacity);
                if(!s.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return true;
                s.Clear();GetWindowText(h,s,s.Capacity);string caption=s.ToString();
                if(caption=="Mineradio Desktop Lyrics"&&IsWindowVisible(h))lyricHandle=h;
                if(caption=="Mineradio"&&(found==IntPtr.Zero||main==h))found=h;
                return true;
            },IntPtr.Zero);
            if(main!=found){title=artist=progress=progressParent=line=null;main=found;playback.Reset();}
            if(overlay!=lyricHandle){overlay=lyricHandle;line=null;}
            scanAt=clock.ElapsedMilliseconds+(main==IntPtr.Zero?1600:2300);
        }
        void Bind(){
            var root=AutomationElement.FromHandle(main);
            var scope=ById(root,"controls");
            var song=ById(scope??root,"control-title");
            title=ChildText(song);
            if(title==null)return;
            if(scope==null){
                scope=song;
                for(int i=0;i<4;i++){
                    var ancestor=TreeWalker.RawViewWalker.GetParent(scope);
                    if(ancestor==null||ancestor.Current.ControlType==ControlType.Document||ancestor.Current.ControlType==ControlType.Window)break;
                    scope=ancestor;
                }
            }
            artist=ChildText(ById(scope,"control-artist"));
            progressParent=scope;
            progress=ChildText(ById(scope,"time-display"));
        }
        bool ReadProgress(out int pos,out int total){
            // The text node can be recreated on every second. Rebind only
            // this node before falling back to a scan of the player controls.
            try{if(Times(Label(progress),out pos,out total))return true;}
            catch(ElementNotAvailableException){ }
            catch(COMException){ }
            pos=total=0;
            if(progressParent==null)return false;
            var request=new CacheRequest();request.Add(AutomationElement.NameProperty);
            using(request.Activate()){
                foreach(AutomationElement e in progressParent.FindAll(Desc,Text)){
                    if(Times(e.Cached.Name,out pos,out total)){progress=e;return true;}
                }
            }
            return false;
        }
        string Lyric(){
            if(overlay==IntPtr.Zero||!IsWindowVisible(overlay))return "";
            for(int i=0;i<2;i++)try{
                if(line==null)line=ChildText(ById(AutomationElement.FromHandle(overlay),"line"));
                string value=Label(line);
                return value=="Mineradio"||value.Length>360?"":value;
            }catch(ElementNotAvailableException){line=null;}
            catch{line=null;break;}
            return "";
        }
        internal MediaSnapshot Read(){
            var empty=new MediaSnapshot();
            try{
                if(clock.ElapsedMilliseconds>=scanAt)Discover();
                if(main==IntPtr.Zero)return empty;
                for(int pass=0;pass<2;pass++){
                    try {
                        if(title==null||progress==null)Bind();
                        int pos,total;string name=Label(title),singer=Label(artist);
                        if(name.Length==0||!ReadProgress(out pos,out total)){
                            title=artist=progress=progressParent=null;continue;
                        }
                        string key="Mineradio.exe|"+name+"|"+singer+"|"+total;
                        var result=new MediaSnapshot {Available=true,
                            Title=name,Artist=singer,Source="Mineradio.exe",Key=key,
                            Position=pos,Duration=total,Rate=1,DirectLine=Lyric(),
                            Backend="Mineradio UIA",Status="OK"};
                        if(name!=Label(title)||singer!=Label(artist)){
                            title=artist=progress=progressParent=null;continue;
                        }
                        playback.Update(result,clock.ElapsedMilliseconds);
                        return result;
                    }catch(ElementNotAvailableException){title=artist=progress=progressParent=null;}
                    catch(COMException){title=artist=progress=progressParent=null;if(pass==1)scanAt=0;}
                }
            }catch{title=artist=progress=progressParent=null;scanAt=0;}
            return empty;
        }
    }
}

