using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
namespace GlassBoard {
    // A covered dock can appear only after a fresh, deliberate edge dwell. Pointer
    // coordinates inside a hidden dock (e.g. a chat editor) never count as a hover.
    internal sealed class DockPeekPolicy {
        internal const int Dwell=350, Travel=600, Leave=180, Idle=1800;
        long touch=-1,expire,parked;
        bool armed,entered;
        IntPtr previous;
        internal bool Peeking { get; private set; }
        internal void Reset(){
            touch=-1;expire=0;armed=false;entered=false;Peeking=false;previous=IntPtr.Zero;
        }
        internal bool Tick(long now,IntPtr foreground,bool own,bool covered,bool edge,bool over,bool busy,bool down){
            bool switched=foreground!=IntPtr.Zero&&!own&&previous!=foreground;
            if(foreground!=IntPtr.Zero)previous=foreground;
            if(!covered||switched||(!busy&&down&&!over)){
                Peeking=false;touch=-1;armed=!edge;
            }
            if(!covered)return false;
            if(Peeking){
                if(busy||over){
                    entered=true;expire=now+Leave;
                }else if(now>=expire&&(entered||!edge||now>=parked)){
                    Peeking=false;touch=-1;armed=!edge;
                }
            }else if(!edge){
                armed=true;touch=-1;
            }else if(down||busy){
                armed=false;touch=-1;
            }else if(armed){
                if(touch<0)touch=now;
                if(now-touch>=Dwell){
                    Peeking=true;armed=false;entered=false;expire=now+Travel;parked=now+Idle;
                }
            }
            return Peeking;
        }
    }

    // All coordinates here are device pixels, including screens with negative origins.
    // Query the foreground each tick. Throttle the fallback scan for other open apps.
    internal sealed class DockCoverage {
        [StructLayout(LayoutKind.Sequential)]struct Bounds {public int Left,Top,Right,Bottom;}
        delegate bool Visit(IntPtr window,IntPtr state);
        [DllImport("user32.dll")]static extern bool EnumWindows(Visit inspect,IntPtr state);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("kernel32.dll")]static extern uint GetCurrentProcessId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder text,int size);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int Style(IntPtr hwnd,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int SetStyle(IntPtr hwnd,int index,int value);
        [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
        const int ExStyle=-20, Transparent=0x20, ToolWindow=0x80,NoActivate=0x08000000,AppWindow=0x40000;
        static readonly uint ownProcess=GetCurrentProcessId();
        readonly StringBuilder name=new StringBuilder(160);
        long nextScan; Rect area;IntPtr active;bool result;
        internal static bool Own(IntPtr hwnd){
            uint process;return hwnd!=IntPtr.Zero&&GetWindowThreadProcessId(hwnd,out process)!=0&&process==ownProcess;
        }
        internal static void ClickThrough(IntPtr hwnd,bool hidden){
            int style=Style(hwnd,ExStyle),next=hidden?style|Transparent:style&~Transparent;
            if(next!=style)SetStyle(hwnd,ExStyle,next);
        }
        internal static bool Intersects(Rect dock,int left,int top,int right,int bottom){
            return right>left&&bottom>top&&right>dock.Left&&bottom>dock.Top&&left<dock.Right&&top<dock.Bottom;
        }
        bool Obstructs(IntPtr window,bool foreground){
            if(window==IntPtr.Zero||!IsWindowVisible(window)||IsIconic(window)||Own(window))return false;
            Bounds r;
            if(!GetWindowRect(window,out r)||!Intersects(area,r.Left,r.Top,r.Right,r.Bottom))return false;
            int style=Style(window,ExStyle);
            if((style&Transparent)!=0||(!foreground&&(style&(NoActivate|ToolWindow))!=0&&(style&AppWindow)==0))return false;
            name.Clear();GetClassName(window,name,name.Capacity);
            switch(name.ToString()){
                case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
                case "Windows.UI.Core.CoreWindow.Thumbnail":case "tooltips_class32":case "#32768":return false;
            }
            int cloaked;
            return DwmGetWindowAttribute(window,14,out cloaked,4)!=0||cloaked==0;
        }
        bool VisitWindow(IntPtr hwnd,IntPtr value){
            if(hwnd!=active&&Obstructs(hwnd,false)){result=true;return false;}
            return true;
        }
        internal bool Covered(Rect dock,IntPtr foreground,long now){
            if(area!=dock||foreground!=active){nextScan=0;active=foreground;area=dock;}
            if(Obstructs(foreground,true)){nextScan=0;return true;}
            if(now>=nextScan){
                result=false;EnumWindows(VisitWindow,IntPtr.Zero);nextScan=now+200;
            }
            return result;
        }
    }
}
