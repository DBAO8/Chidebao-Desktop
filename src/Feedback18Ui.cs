using System;using System.IO;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Windows.Interop;using System.Windows.Media;using System.Windows.Media.Imaging;
namespace GlassBoard {
    public partial class Controller {
        void BuildHomePage(StackPanel panel,Window owner){
            panel.Children.Add(Studio.T("迟德宝桌面",22,Studio.White,true));
            panel.Children.Add(FeatureUi.Button("迟德宝 GitHub",OpenRepository));
        }
        public void MusicFileCheck(Window owner){
            bool busy=Board.ModalBusy;Board.ModalBusy=true;
            try{
                var files=ComponentFiles.Inspect(AppDomain.CurrentDomain.BaseDirectory);var w=FeatureUi.Dialog("音乐组件 · 文件兼容检查",owner,580,450);var panel=new StackPanel{Margin=new Thickness(22)};w.Content=new ScrollViewer{Content=panel};
                panel.Children.Add(new TextBlock{Text=string.Join("\n",files.Select(f=>f.Name+"："+f.Status)),TextWrapping=TextWrapping.Wrap,LineHeight=24});
                panel.Children.Add(new TextBlock{Text="文件阻止只是可能原因之一。也请确认播放器正在播放，并已允许系统媒体控制。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,14,0,12)});
                var repair=FeatureUi.Button("解除已校验组件文件的阻止",()=>{try{int count=ComponentFiles.Repair(files);MessageBox.Show(w,"已处理 "+count+" 个已校验文件。请重新打开音乐组件。","兼容检查");w.Close();ReopenWidgets();}catch(Exception ex){MessageBox.Show(w,ex.Message,"未完成");}});repair.IsEnabled=files.Any(f=>f.Valid&&f.Blocked);panel.Children.Add(repair);
                panel.Children.Add(FeatureUi.Button("打开配置与日志文件夹",()=>{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Store.Folder){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(w,ex.Message);}}));w.ShowDialog();
            }catch(Exception ex){Store.Log(ex);MessageBox.Show(owner,ex.Message,"兼容检查");}finally{Board.ModalBusy=busy;}
        }
    }
    public partial class BoardWindow {public override bool WantsTopmost{get{return C!=null&&C.Prefs.BoardAlwaysOnTop;}}}
    public partial class DockWindow {
        public override bool WantsTopmost{get{return C!=null&&(TaskbarPeek||InteractionRules.DockTopmost(C.Prefs.Dock,boardPinDragging));}}
        public override bool YieldToFullscreen{get{return C==null||C.Prefs.Dock.RespectFullscreen&&(!C.Prefs.Dock.TaskbarMode||!IsZoomed(GetForegroundWindow()));}}
        void ForceHideForFullscreen(){if(!C.Prefs.Dock.AutoHide)return;bool first=!renderedHidden;renderedHidden=true;hidePolicy=new AutoHidePolicy();if(first){double target=dockScreenArea.Bottom-20;AnimateDockVisibility(true,target);}}
    }
    public sealed partial class WidgetWindow {public override bool WantsTopmost{get{return M!=null&&M.C.Prefs.Widgets.Topmost;}}}
}
