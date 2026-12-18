using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
namespace GlassBoard {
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
        long scanAt,lastMove;
        string previousKey="";
        int previousPosition=-1;
        AutomationElement title,artist,progress,line;
        static AutomationElement ById(AutomationElement root,string id){
            return root==null?null:root.FindFirst(Desc,new PropertyCondition(AutomationElement.AutomationIdProperty,id));
        }
        static AutomationElement ChildText(AutomationElement el){
            if(el==null)return null;
            if(el.Current.ControlType==ControlType.Text)return el;
            return el.FindFirst(Desc,Text);
        }
        static string Label(AutomationElement el){
            return el==null?"":(el.Current.Name??"").Trim();
        }
        static int Seconds(GroupCollection g,int i){
            int first=int.Parse(g[i].Value),second=int.Parse(g[i+1].Value);
            return g[i+2].Success?first*3600+second*60+int.Parse(g[i+2].Value):first*60+second;
        }
        static bool Times(AutomationElement el,out int pos,out int total){
            pos=total=0;var m=Timing.Match(Label(el));if(!m.Success)return false;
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
            if(main!=found){title=artist=progress=null;main=found;previousKey="";}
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
            progress=ChildText(ById(scope,"time-display"));
            if(progress==null){
                int pos,total;
                foreach(AutomationElement e in scope.FindAll(Desc,Text))if(Times(e,out pos,out total)){progress=e;break;}
            }
        }
        string Lyric(){
            if(overlay==IntPtr.Zero||!IsWindowVisible(overlay))return "";
            try{
                if(line==null)line=ChildText(ById(AutomationElement.FromHandle(overlay),"line"));
                string value=Label(line);
                return value=="Mineradio"||value.Length>360?"":value;
            }catch{line=null;return "";}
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
                        if(name.Length==0||!Times(progress,out pos,out total))return empty;
                        string key="Mineradio.exe|"+name+"|"+singer+"|"+total;
                        long now=clock.ElapsedMilliseconds;
                        if(key!=previousKey||pos<previousPosition)lastMove=-10000;
                        else if(pos>previousPosition&&pos-previousPosition<=4)lastMove=now;
                        else if(pos!=previousPosition)lastMove=-10000;
                        previousKey=key;previousPosition=pos;
                        return new MediaSnapshot {Available=true,Playing=pos<total&&now-lastMove<1850,
                            Title=name,Artist=singer,Source="Mineradio.exe",Key=key,
                            Position=pos,Duration=total,Rate=1,DirectLine=Lyric(),
                            Backend="Mineradio UIA",Status="OK"};
                    }catch(ElementNotAvailableException){title=artist=progress=null;}
                }
            }catch{title=artist=progress=null;scanAt=0;}
            return empty;
        }
    }
}

