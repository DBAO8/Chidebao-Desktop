using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace GlassBoard {
    // Observe only top-level taskbar show notifications. Keep the existing
    // journal and low-frequency enumeration for monitor and Explorer changes.
    public static partial class DesktopVisibility {
        const uint ObjectShow=0x8002;
        delegate void ShellNotice(IntPtr hook,uint evt,IntPtr h,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,ShellNotice callback,uint pid,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr handle);
        static readonly ShellNotice taskbarCallback=OnTaskbarShown;
        static IntPtr taskbarHook;
        static bool replacing;
        static void OnTaskbarShown(IntPtr hook,uint evt,IntPtr h,int obj,int child,uint thread,uint time){
            if(!replacing || taskbarHidden!=true || obj!=0 || child!=0 || h==IntPtr.Zero || hook!=taskbarHook)return;
            try{
                string cls=Class(h);if(cls!="Shell_TrayWnd"&&cls!="Shell_SecondaryTrayWnd")return;
                if(!IsWindowVisible(h))return;
                Remember(new[]{h});
                ShowWindowAsync(h,0);
            }catch(Exception ex){Store.Log(ex);}
        }
        internal static void StopReplacement(){
            replacing=false;
            if(taskbarHook!=IntPtr.Zero){UnhookWinEvent(taskbarHook);taskbarHook=IntPtr.Zero;}
            taskbarHidden=null;
        }
        internal static void StartReplacement(){
            replacing=true;taskbarHidden=true;
            if(taskbarHook==IntPtr.Zero)taskbarHook=SetWinEventHook(ObjectShow,ObjectShow,IntPtr.Zero,taskbarCallback,0,0,2);
            maintenance.Start();
            if(FindWindow("Shell_TrayWnd",null)==IntPtr.Zero)return;
            // Release the work-area reservation before hiding the actual bars.
            try{TaskbarAutoHide.Set(true);}catch(Exception ex){Store.Log(ex);}
            SetHidden(true,true);
        }
        static void RememberTaskbarRecreation(){
            if(!replacing)return;
            var primary=FindWindow("Shell_TrayWnd",null);
            if(primary==IntPtr.Zero || primary==knownPrimary)return;
            knownPrimary=primary;
            try{TaskbarAutoHide.Set(true);}catch(Exception ex){Store.Log(ex);}
        }
        static IntPtr knownPrimary;
    }
    public partial class Controller {
        Action syncTaskbarPage;
        internal string SetTaskbarReplacement(bool enabled){
            string result=enabled?"已启用迟德宝底栏":"已请求恢复 Windows 任务栏";
            if(persistConfiguration){
                if(enabled){
                    TaskbarAutoHide.KeepVisible=false;
                    DesktopVisibility.StartReplacement();
                }else{
                    DesktopVisibility.StopReplacement();
                    TaskbarAutoHide.KeepVisible=true;
                    if(DesktopVisibility.IsHidden(true).HasValue){
                        result=DesktopVisibility.RestoreTaskbarOnly();
                        TaskbarAutoHide.ShowAndClear();
                    }
                }
            }
            Prefs.ReplaceWindowsTaskbar=enabled;
            if(enabled)Prefs.Dock.TaskbarMode=true;
            if(syncTaskbarPage!=null)syncTaskbarPage();
            Save();
            Dock.Refresh(false);
            if(persistConfiguration){
                Store.Trace("TASKBAR replacement="+enabled+" tools="+Prefs.Dock.TaskbarMode);
                var refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
                refresh.Tick+=(s,e)=>{refresh.Stop();if(!ShuttingDown&&Dock.IsVisible)Dock.Refresh(false);};
                refresh.Start();
            }
            return result;
        }
        void StartTaskbarPreference(){
            if(!persistConfiguration||!Prefs.ReplaceWindowsTaskbar)return;
            try{
                if(TaskbarAutoHide.KeepVisible){Prefs.ReplaceWindowsTaskbar=false;Save();return;}
                Prefs.Dock.TaskbarMode=true;
                DesktopVisibility.StartReplacement();
                Store.Trace("TASKBAR replacement started");
            }catch(Exception ex){
                Store.Log(ex);DesktopVisibility.StopReplacement();
                try{DesktopVisibility.RestoreTaskbarOnly();TaskbarAutoHide.Restore();}catch(Exception restore){Store.Log(restore);}
            }
        }
    }
}
