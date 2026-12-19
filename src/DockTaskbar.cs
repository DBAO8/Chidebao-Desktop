using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GlassBoard {
    public partial class DockWindow {
        TextBlock dockTime, dockDate;
        DateTime dockMinute;
        bool trayPending;
        ContextMenu compactTools;
        [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        internal bool TaskbarPeek {get; private set;}
        readonly DockPeekPolicy peekPolicy=new DockPeekPolicy();
        readonly DockCoverage coverage=new DockCoverage();
        readonly Stopwatch dockClock=Stopwatch.StartNew();
        bool yielding;
        static double TaskbarWidth(DockOptions o,double available,int count){
            if(!o.TaskbarMode)return 0;
            int shown=Math.Max(1,o.VisiblePinned(available,count));
            double room=available-o.WidthFor(shown);
            if(room>=276)return 276;
            return available-o.WidthFor(1)>=44?44:0;
        }
        void SetTaskbarPeek(bool next){
            if(TaskbarPeek==next)return;
            TaskbarPeek=next;
            RefreshLayer();
            if(!next&&!Topmost)DesktopPersistence.LowerAfterPeek(this);
        }
        void SetAppYield(bool next){
            if(yielding==next)return;
            yielding=next;
            // Keep the host HWND and its hotkeys/owned dialogs alive. Never leave
            // a 20-pixel grab strip over software or slide onto the next screen.
            if(source!=null&&!source.IsDisposed)DockCoverage.ClickThrough(source.Handle,next);
            Root.IsHitTestVisible=!next;
            Root.Visibility=next?Visibility.Hidden:Visibility.Visible;
            revealSerial++;BeginAnimation(TopProperty,null);Top=shownTop;
            renderedHidden=false;hidePolicy=new AutoHidePolicy();
            if(next)ResetDockHover();
        }
        bool YieldToApps(Point pointer,bool over,bool interacting){
            if(!C.Prefs.Dock.TaskbarMode){
                peekPolicy.Reset();SetTaskbarPeek(false);SetAppYield(false);return false;
            }
            var transform=source.CompositionTarget.TransformToDevice;
            var dock=new Rect(transform.Transform(new Point(Left,shownTop)),transform.Transform(new Point(Left+Width,shownTop+Height)));
            var fg=GetForegroundWindow();
            long now=dockClock.ElapsedMilliseconds;
            bool covered=coverage.Covered(dock,fg,now);
            // Two physical pixels under the dock, never the whole chat input area.
            double distance=(dockScreenArea.Bottom-pointer.Y)*transform.M22;
            bool edge=distance>0&&distance<=2.1&&pointer.X>=Left&&pointer.X<Left+Width;
            bool down=System.Windows.Forms.Control.MouseButtons!=System.Windows.Forms.MouseButtons.None;
            bool next=peekPolicy.Tick(now,fg,DockCoverage.Own(fg),covered,edge,over&&!edge&&!yielding,interacting,down);
            SetTaskbarPeek(next);
            SetAppYield(covered&&!next&&!interacting);
            return yielding;
        }
        void RefreshTaskbarClock(){
            if(dockTime==null)return;
            var now=DateTime.Now;
            if(dockMinute.Date==now.Date&&dockMinute.Hour==now.Hour&&dockMinute.Minute==now.Minute)return;
            dockMinute=now;
            dockTime.Text=now.ToString("HH:mm");
            dockDate.Text=now.ToString("M月d日");
        }
        static TextBlock TaskGlyph(string symbol,double size){
            return new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),Text=symbol,Foreground=Brushes.White,FontSize=size,
                TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        }
        static Border TaskGroupShell(StackPanel panel){
            return new Border{Child=panel,VerticalAlignment=VerticalAlignment.Center,CornerRadius=new CornerRadius(15),Padding=new Thickness(3,0,3,0),
                Margin=new Thickness(3,0,3,0),Background=new SolidColorBrush(Color.FromArgb(137,25,34,44))};
        }
        static Button ToolButton(FrameworkElement visual,double width,string label,Action invoke){
            var shell=new Border{Child=visual,Width=width,Height=44,CornerRadius=new CornerRadius(12),Background=Brushes.Transparent};
            var b=Studio.Hit(shell,label,invoke);
            b.MouseEnter+=(s,e)=>shell.Background=new SolidColorBrush(Color.FromArgb(58,255,255,255));
            b.MouseLeave+=(s,e)=>shell.Background=Brushes.Transparent;
            ToolTipService.SetInitialShowDelay(b,240);return b;
        }
        void BuildTaskbar(double width){
            dockTime=null;dockDate=null;dockMinute=DateTime.MinValue;
            if(compactTools!=null)compactTools.IsOpen=false;compactTools=null;
            if(width<=0)return;
            var left=new StackPanel{Orientation=Orientation.Horizontal};
            var right=new StackPanel{Orientation=Orientation.Horizontal};
            if(width<276){
                var popup=MenuTheme.Create(C.Prefs.Light);
                compactTools=popup;AddTaskbarActions(popup);
                var b=ToolButton(TaskGlyph("\uE700",19),32,"任务栏快捷操作",()=>{popup.IsOpen=true;});
                popup.PlacementTarget=b;popup.Placement=PlacementMode.Top;right.Children.Add(b);
                Items.Children.Add(TaskGroupShell(right));return;
            }
            var start=new UniformGrid{Columns=2,Rows=2,Width=23,Height=23,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            for(int i=0;i<4;i++)start.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(113,211,255)),Margin=new Thickness(.8),CornerRadius=new CornerRadius(.9)});
            left.Children.Add(ToolButton(start,43,"Windows 开始菜单",NativeStartMenu.Open));
            var tasks=TaskGlyph("\uE7C4",21);
            if(taskWheel.Running)tasks.Foreground=new SolidColorBrush(Color.FromRgb(255,210,87));
            left.Children.Add(ToolButton(tasks,41,taskWheel.Running?"返回常用软件":"切换到正在运行的窗口",()=>SetTaskMode(!taskWheel.Running)));
            right.Children.Add(ToolButton(TaskGlyph("\uE70E",15),29,"打开系统托盘",OpenTaskbarTray));
            var links=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            links.Children.Add(TaskGlyph("\uE701",17));links.Children.Add(new Border{Width=6});links.Children.Add(TaskGlyph("\uE767",17));
            right.Children.Add(ToolButton(links,54,"控制中心 · 音量和网络 (Win+A)",()=>WindowsKey(0x41)));
            var clock=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            clock.Children.Add(dockTime=new TextBlock{Foreground=Brushes.White,TextAlignment=TextAlignment.Center,FontSize=14,FontWeight=FontWeights.SemiBold});
            clock.Children.Add(dockDate=new TextBlock{Foreground=Brushes.White,TextAlignment=TextAlignment.Center,FontSize=11});
            RefreshTaskbarClock();
            right.Children.Add(ToolButton(clock,66,"日历和通知 (Win+N)",()=>WindowsKey(0x4E)));
            right.Children.Add(ToolButton(new Border{Background=Brushes.White,Opacity=.7,Width=2,Height=23,CornerRadius=new CornerRadius(1)},19,"显示或还原桌面 (Win+D)",()=>WindowsKey(0x44)));
            Items.Children.Insert(0,TaskGroupShell(left));Items.Children.Add(TaskGroupShell(right));
        }
        static void TaskMenuItem(ItemsControl menu,string title,Action action){
            var item=new MenuItem{Header=title};
            item.Click+=(s,e)=>action();menu.Items.Add(item);
        }
        void AddTaskbarActions(ItemsControl menu){
            TaskMenuItem(menu,"Windows 开始菜单",NativeStartMenu.Open);
            TaskMenuItem(menu,"切换常用软件与正在运行的窗口",()=>SetTaskMode(!taskWheel.Running));
            TaskMenuItem(menu,"系统托盘",OpenTaskbarTray);
            TaskMenuItem(menu,"控制中心 · 音量和网络",()=>WindowsKey(0x41));
            TaskMenuItem(menu,"日历和通知",()=>WindowsKey(0x4E));
            TaskMenuItem(menu,"显示或还原桌面",()=>WindowsKey(0x44));
        }
        void AddTaskbarControls(ContextMenu menu){
            var tools=new MenuItem{Header="任务栏快捷操作"};AddTaskbarActions(tools);
            menu.Opened+=(s,e)=>tools.Visibility=C.Prefs.Dock.TaskbarMode?Visibility.Visible:Visibility.Collapsed;
            menu.Items.Add(tools);
            TaskMenuItem(menu,"任务栏模式设置…",()=>C.Settings(1));
            TaskMenuItem(menu,"恢复 Windows 任务栏",()=>RestoreTaskbar());
            TaskMenuItem(menu,"Windows 任务栏设置",OpenTaskbarSettings);
        }
        internal void TaskbarSettings(StackPanel page){
            page.Children.Add(new TextBlock{Text="任务栏模式下，软件窗口碰到底栏时，底栏会自动让开。需要使用时，将鼠标移到屏幕最下沿的底栏位置，停留约 0.35 秒。移开后自动收起。",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray,Margin=new Thickness(0,0,6,8)});
            var row=new WrapPanel();page.Children.Add(row);
            row.Children.Add(FeatureUi.Button("Windows 任务栏设置",OpenTaskbarSettings));
            row.Children.Add(FeatureUi.Button("恢复 Windows 任务栏",()=>RestoreTaskbar()));
            page.Children.Add(new TextBlock{Text="右键底栏选择「恢复 Windows 任务栏」可关闭替代。下次启动会记住选择，退出程序时会还原系统任务栏。",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray,Margin=new Thickness(0,0,6,8)});
        }
        static void OpenTaskbarSettings(){
            try{Process.Start(new ProcessStartInfo("ms-settings:taskbar"){UseShellExecute=true});}
            catch(Exception){MessageBox.Show("请在 Windows 设置中打开“个性化 → 任务栏”。","任务栏设置");}
        }
        bool RestoreTaskbar(){
            try{
                string report=C.SetTaskbarReplacement(false);
                ShowTaskHint(report);
                if(report.StartsWith("已请求"))return true;
                MessageBox.Show(report,"恢复 Windows 任务栏");return false;
            }catch(Exception ex){MessageBox.Show(ex.Message,"恢复 Windows 任务栏");return false;}
        }
        async void OpenTaskbarTray(){
            if(trayPending||C.ShuttingDown)return;trayPending=true;
            try{
                bool hidden=DesktopVisibility.DesiredHidden(true)||DesktopVisibility.IsHidden(true)==true;
                if(C.ShuttingDown)return;
                var launch=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,hidden?"--tray-only":"--open-native-tray"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory};
                int result=await BoundedProcess.RunAsync(launch,3000);
                if(C.ShuttingDown||NativeTrayLauncher.OverflowVisible())return;
                if(hidden){
                    if(result==0){await Task.Delay(350);if(C.ShuttingDown||NativeTrayLauncher.OverflowVisible())return;}
                    ShowTaskHint("系统托盘未响应。需要系统栏时，请右键底栏选择「恢复 Windows 任务栏」。");return;
                }
                if(result==0)return;
                if(MessageBox.Show("未能打开隐藏图标。是否打开 Windows 任务栏设置，检查系统托盘图标？","系统托盘",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)==MessageBoxResult.Yes)OpenTaskbarSettings();
            }catch(Exception ex){MessageBox.Show(ex.Message,"系统托盘");}
            finally{trayPending=false;}
        }
        [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
        static void WindowsKey(byte key){
            if(Keyboard.Modifiers!=ModifierKeys.None){MessageBox.Show("请松开 Ctrl、Alt、Shift 或 Windows 键后重试。","任务栏");return;}
            try{keybd_event(0x5B,0,1,UIntPtr.Zero);keybd_event(key,0,0,UIntPtr.Zero);}
            finally{keybd_event(key,0,2,UIntPtr.Zero);keybd_event(0x5B,0,3,UIntPtr.Zero);}
        }
    }
}
