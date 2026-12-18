using System;using System.Linq;using System.Runtime.Serialization;using System.Windows;using System.Windows.Controls;using System.Windows.Controls.Primitives;using System.Windows.Input;using System.Windows.Media;using System.Windows.Media.Animation;using System.Windows.Threading;using System.Diagnostics;
namespace GlassBoard {
    [DataContract]public sealed class ControlCenterOptions {
        [DataMember]public bool Enabled=true,Locked,Topmost,Motion=true;
        [DataMember]public bool ShowControl=true,ShowTray=true,ShowStart=true;
        [DataMember]public double? Left,Top;
        [DataMember]public double Size=54,Opacity=80,IconSize=26,PanelIconSize=24;
        [DataMember]public string IconStyle="switches";
        [DataMember]public string Color="#A9C9FF";
        [OnDeserializing]void Defaults(StreamingContext context){Enabled=true;Motion=true;ShowControl=ShowTray=ShowStart=true;Size=54;Opacity=80;IconSize=26;PanelIconSize=24;IconStyle="switches";Color="#A9C9FF";}
        public void Normalize(){IconSize=LayoutRules.Clamp(IconSize,12,72,26);PanelIconSize=LayoutRules.Clamp(PanelIconSize,12,36,24);IconStyle=ControlIconRules.Style(IconStyle);Size=LayoutRules.Clamp(Size,36,100,54);Opacity=LayoutRules.Clamp(Opacity,15,100,80);if(Left.HasValue&&(double.IsNaN(Left.Value)||double.IsInfinity(Left.Value)))Left=null;if(Top.HasValue&&(double.IsNaN(Top.Value)||double.IsInfinity(Top.Value)))Top=null;string color=WidgetStyle.Color(Color);Color=string.IsNullOrEmpty(color)?"#A9C9FF":color;}
    }
    public static class ControlIconRules {
        public static readonly string[] Styles={"switches","tiles","spark"};
        public static readonly string[] Names={"圆角双拨杆","四格面板","四瓣星芒"};
        public static string Style(string value){return Array.IndexOf(Styles,value)<0?Styles[0]:value;}
        public static double OrbGlyphSize(ControlCenterOptions options){return Math.Min(options.IconSize,options.Size-12);}
    }
    public partial class Controller {
        public readonly SystemBridge Systems=new SystemBridge();ControlOrbWindow controlOrb;
        public void RefreshControlCenter(){if(ShuttingDown)return;var o=Prefs.ControlCenter;o.Normalize();if(!o.Enabled){if(controlOrb!=null){controlOrb.Close();controlOrb=null;}return;}if(controlOrb==null)controlOrb=new ControlOrbWindow(this);controlOrb.Sync();if(GlassSuppressed)controlOrb.HideAll();else if(!controlOrb.IsVisible)controlOrb.Show();}
        public void OpenControlCenter(){Prefs.ControlCenter.Enabled=true;RefreshControlCenter();Save();if(controlOrb!=null&&!GlassSuppressed)controlOrb.OpenPanel("control");}
        void CloseControlCenter(){if(controlOrb!=null){controlOrb.Close();controlOrb=null;}Systems.Dispose();}
        void ControlCenterVisibility(bool visible){if(controlOrb==null)return;if(visible&&Prefs.ControlCenter.Enabled)controlOrb.Show();else controlOrb.HideAll();}
        public void ControlCenterSettings(Window owner){bool previous=Board.ModalBusy;Board.ModalBusy=true;try{if(controlOrb!=null)controlOrb.HidePanel();var w=FeatureUi.Dialog("控制中心 · 小球外观",Dock,460,700);var root=new StackPanel{Margin=new Thickness(24)};w.Content=new ScrollViewer{Content=root};var o=Prefs.ControlCenter;
            Action apply=()=>{o.Normalize();RefreshControlCenter();Save();};
            Action<string,bool,Action<bool>> check=(name,value,set)=>{var b=new CheckBox{Content=name,IsChecked=value,Margin=new Thickness(0,8,0,8)};root.Children.Add(b);b.Click+=(s,e)=>{set(b.IsChecked==true);apply();};};
            check("开启控制中心小球",o.Enabled,v=>o.Enabled=v);check("锁定小球位置",o.Locked,v=>o.Locked=v);check("始终悬浮在其他软件上方",o.Topmost,v=>o.Topmost=v);check("展开动画",o.Motion,v=>o.Motion=v);check("栏目 · 控制中心",o.ShowControl,v=>o.ShowControl=v);check("入口 · 系统原生托盘",o.ShowTray,v=>o.ShowTray=v);check("入口 · Windows 原生开始菜单",o.ShowStart,v=>o.ShowStart=v);
            Action<string,double,double,double,Action<double>> range=(name,min,max,value,set)=>{var valueLabel=new TextBlock{Text=name+" · "+value.ToString("0"),Margin=new Thickness(0,12,0,7)};root.Children.Add(valueLabel);var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true};root.Children.Add(slider);slider.ValueChanged+=(s,e)=>{valueLabel.Text=name+" · "+slider.Value.ToString("0");set(slider.Value);apply();};};
            range("悬浮小球大小",36,100,o.Size,v=>o.Size=v);
            range("球内图标大小（受小球边界限制）",12,72,o.IconSize,v=>o.IconSize=v);range("面板图标大小",12,36,o.PanelIconSize,v=>o.PanelIconSize=v);
            root.Children.Add(new TextBlock{Text="悬浮图标样式",Margin=new Thickness(0,12,0,7)});var iconStyle=new ComboBox{ItemsSource=ControlIconRules.Names,SelectedIndex=Array.IndexOf(ControlIconRules.Styles,ControlIconRules.Style(o.IconStyle)),MinHeight=36};root.Children.Add(iconStyle);iconStyle.SelectionChanged+=(s,e)=>{if(iconStyle.SelectedIndex>=0){o.IconStyle=ControlIconRules.Styles[iconStyle.SelectedIndex];apply();}};
            range("玻璃不透明度",15,100,o.Opacity,v=>o.Opacity=v);
            root.Children.Add(new TextBlock{Text="点缀颜色（例如 #A9C9FF）",Margin=new Thickness(0,16,0,8)});var color=new TextBox{Text=o.Color,MinHeight=34};root.Children.Add(color);root.Children.Add(FeatureUi.Button("应用颜色",()=>{try{if(string.IsNullOrEmpty(WidgetStyle.Color(color.Text)))throw new ArgumentException();o.Color=WidgetStyle.Color(color.Text);apply();}catch{MessageBox.Show(w,"请输入有效颜色，例如 #A9C9FF。");}}));
            root.Children.Add(FeatureUi.Button("恢复默认位置",()=>{o.Left=o.Top=null;apply();}));root.Children.Add(new TextBlock{Text="单击展开后，在顶部打开控制中心或 Windows 原生系统托盘；拖动小球移动，右键打开设置。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,0)});w.ShowDialog();}finally{Board.ModalBusy=previous;System.Windows.Input.Mouse.Capture(null);}
        }
    }
    public sealed class ControlOrbWindow:GlassWindow {
        public override bool WantsTopmost{get{return C!=null&&C.Prefs.ControlCenter.Topmost;}}
        readonly Controller C;ControlCenterWindow panel;bool moved,panelWasOpen;Point down;
        public ControlOrbWindow(Controller c):base(999){C=c;Title="迟德宝桌面 · 小球";ShowActivated=false;Root.Margin=new Thickness(14);ContentGrid.Cursor=Cursors.Hand;ContentGrid.Background=Brushes.Transparent;
            ContentGrid.ToolTip="桌面小球 · 控制中心 / 系统托盘；单击展开，拖动移动";
            ContentGrid.MouseLeftButtonDown+=(s,e)=>{down=e.GetPosition(this);moved=false;panelWasOpen=panel!=null&&panel.IsVisible;};
            ContentGrid.MouseMove+=(s,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||C.Prefs.ControlCenter.Locked||moved)return;var p=e.GetPosition(this);if(Math.Abs(p.X-down.X)+Math.Abs(p.Y-down.Y)<8)return;moved=true;HidePanel();try{DragMove();var area=DesktopWindowPolicy.WorkArea(this,true);Left=FeatureRules.Position(Left,area.Left,area.Width,Width);Top=FeatureRules.Position(Top,area.Top,area.Height,Height);C.Prefs.ControlCenter.Left=Left;C.Prefs.ControlCenter.Top=Top;C.Save();}catch(InvalidOperationException){}};
            ContentGrid.MouseLeftButtonUp+=(s,e)=>{if(!moved){if(panelWasOpen)HidePanel();else OpenPanel();}e.Handled=true;};
            ContextMenuOpening+=(s,e)=>{var menu=MenuTheme.Create(C.Prefs.Light);var control=new MenuItem{Header="打开控制中心"};control.Click+=(ss,ee)=>OpenPanel("control");if(C.Prefs.ControlCenter.ShowControl)menu.Items.Add(control);var tray=new MenuItem{Header="打开系统托盘"};tray.Click+=(ss,ee)=>OpenPanel("tray");if(C.Prefs.ControlCenter.ShowTray)menu.Items.Add(tray);if(C.Prefs.ControlCenter.ShowStart){var start=new MenuItem{Header="Windows 原生开始菜单"};start.Click+=(ss,ee)=>{HidePanel();NativeStartMenu.Open();};menu.Items.Add(start);}menu.Items.Add(new Separator());var settings=new MenuItem{Header="小球设置"};settings.Click+=(ss,ee)=>{HidePanel();C.ControlCenterSettings(this);};menu.Items.Add(settings);var close=new MenuItem{Header="关闭小球（可从托盘恢复）"};close.Click+=(ss,ee)=>{C.Prefs.ControlCenter.Enabled=false;C.RefreshControlCenter();C.Save();};menu.Items.Add(close);ContextMenu=menu;};ContextMenu=MenuTheme.Create(false);
            Closed+=(s,e)=>{if(panel!=null){panel.Close();panel=null;}};Sync();
        }
        public void Sync(){var o=C.Prefs.ControlCenter;LightTheme=C.Prefs.Light;MotionEnabled=o.Motion&&C.Prefs.Dock.OpenMotion;OpenStyle=C.Prefs.Dock.OpenAnimationStyle;RefreshLayer();Width=Height=o.Size+28;GlassPercent=o.Opacity;ConfigureGlass(C.Prefs.Dock);var area=DesktopWindowPolicy.WorkArea(this);Left=FeatureRules.Position(o.Left??(area.Right-Width-24),area.Left,area.Width,Width);Top=FeatureRules.Position(o.Top??(area.Bottom-Height-104),area.Top,area.Height,Height);ContentGrid.Children.Clear();ContentGrid.Children.Add(ControlIcons.Create(o.IconStyle,(Brush)new BrushConverter().ConvertFromString(o.Color),ControlIconRules.OrbGlyphSize(o)));Backdrop(LightTheme);if(panel!=null){panel.RefreshIconSizes();panel.RefreshSections();}}
        public void OpenPanel(string section=null){if(panel==null)panel=new ControlCenterWindow(C,this);panel.OpenNear(section);}
        public void HidePanel(){if(panel!=null)panel.Collapse();}
        public void HideAll(){if(panel!=null)panel.Collapse(true);Hide();}
    }
    public sealed partial class ControlCenterWindow:GlassWindow {
        public override bool WantsTopmost{get{return true;}}
        readonly Controller C;readonly ControlOrbWindow orb;readonly StackPanel body=new StackPanel();readonly TextBlock status=new TextBlock();readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        SystemSnapshot snapshot;bool reading,command,modal,stopped,collapsing;string page="home";Slider volume,brightness;Button mute;bool updating;DateTime lastVolume=DateTime.MinValue,lastBrightness=DateTime.MinValue;
        readonly DispatcherTimer volumeDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)},brightnessDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
        const double PanelW=388,PanelH=442,TrayH=352;
        TextBlock volumeReadout,brightnessReadout;
        ScrollViewer viewport;
        static Brush Cream {get{return Polish.Color("#FAF9F5");}}
        static Brush Ink {get{return Polish.Color("#35322F");}}
        static Brush Lilac {get{return Polish.Color("#B6A4FA");}}
        static Brush Lime {get{return Polish.Color("#CCFD43");}}
        static Brush Pale {get{return Polish.Color("#DEDAD3");}}
        public ControlCenterWindow(Controller c,ControlOrbWindow anchor):base(27){
            C=c;orb=anchor;Title="迟德宝桌面 · 控制中心";Width=PanelW;Height=PanelH;Topmost=true;ShowActivated=true;
            Root.Margin=new Thickness(14);ContentGrid.Margin=new Thickness(16,14,16,14);
            FontFamily=new FontFamily("Microsoft YaHei UI,Segoe UI");FontSize=12;
            Root.Children.Insert(1,new Border{CornerRadius=new CornerRadius(27),Margin=new Thickness(1),
              Background=new LinearGradientBrush(Color.FromArgb(207,91,86,81),Color.FromArgb(211,63,60,56),62),IsHitTestVisible=false});
            var root=new DockPanel();ContentGrid.Children.Add(root);
            var header=new Grid{Margin=new Thickness(4,0,0,9),Height=32};
            header.Children.Add(new TextBlock{Text="控制中心",FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=Cream,VerticalAlignment=VerticalAlignment.Center});
            var battery=System.Windows.Forms.SystemInformation.PowerStatus;
            bool hasBattery=battery.BatteryLifePercent>=0&&battery.BatteryLifePercent<=1&&(battery.BatteryChargeStatus&System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)==0;
            var powerState=new TextBlock{Text=hasBattery?"电池  "+(battery.BatteryLifePercent*100).ToString("0")+"%":"交流电源",Foreground=Pale,FontSize=11.5,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,43,0)};
            header.Children.Add(powerState);
            var close=Button("",(s,e)=>Collapse(),30);close.Height=30;close.Margin=new Thickness(0);close.Padding=new Thickness(0);close.Content=PanelIcon("close",.75);close.ToolTip="收起控制中心  Esc";close.HorizontalAlignment=HorizontalAlignment.Right;header.Children.Add(close);DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
            BuildSectionNavigation(root);
            var footer=new UniformGrid{Rows=1,Margin=new Thickness(-2,8,-2,0)};
            Action<string,string,string,Action> tool=(glyph,caption,tip,click)=>{
                var b=IconAction(glyph,caption,click,double.NaN);b.Height=36;b.HorizontalAlignment=HorizontalAlignment.Stretch;b.Margin=new Thickness(2,0,2,0);
                b.Padding=new Thickness(1);b.ToolTip=tip;footer.Children.Add(b);
            };
            tool("settings","设置","Windows 设置",()=>Settings("ms-settings:"));
            tool("switches","外观","小球外观",()=>{modal=true;try{C.ControlCenterSettings(this);}finally{modal=false;}});
            tool("spark","排查","复制 AI 排查信息",()=>{modal=true;try{C.ShowAiHelp(this,"控制中心",status.Text);}finally{modal=false;}});
            Button power=null;tool("power","电源","睡眠、重启或关机",()=>PowerMenu(power));power=(Button)footer.Children[3];
            header.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("Text"){Source=status});
            DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
            viewport=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};
            root.Children.Add(viewport);
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){Collapse();e.Handled=true;}};Deactivated+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{if(!modal&&!IsActive&&IsVisible)Collapse();}));IsVisibleChanged+=(s,e)=>{if(IsVisible){timer.Start();if(page=="home")RefreshState();}else{timer.Stop();volumeDelay.Stop();brightnessDelay.Stop();}};
            timer.Tick+=(s,e)=>{if(page=="home")RefreshState();};Closed+=(s,e)=>{stopped=true;timer.Stop();volumeDelay.Stop();brightnessDelay.Stop();};
            volumeDelay.Tick+=(s,e)=>{if(command)return;volumeDelay.Stop();if(volume!=null){lastVolume=DateTime.UtcNow;Run(new BridgeRequest{Action="volume",Value=volume.Value/100});}};
            brightnessDelay.Tick+=(s,e)=>{if(command)return;brightnessDelay.Stop();if(brightness!=null){lastBrightness=DateTime.UtcNow;Run(new BridgeRequest{Action="brightness",Value=brightness.Value});}};
        }
        public void OpenNear(string section=null){var o=C.Prefs.ControlCenter;RefreshIconSizes();MotionEnabled=o.Motion&&C.Prefs.Dock.OpenMotion;OpenStyle=C.Prefs.Dock.OpenAnimationStyle;LightTheme=false;GlassPercent=o.Opacity;ConfigureGlass(C.Prefs.Dock);RefreshLayer();RefreshSections();var a=DesktopWindowPolicy.WorkArea(orb);Width=Math.Min(PanelW,a.Width-12);Height=Math.Min((section=="tray"||!o.ShowControl)&&o.ShowTray?TrayH:PanelH,a.Height-12);Left=Math.Max(a.Left,Math.Min(a.Right-Width,orb.Left+orb.Width/2-Width/2));double above=orb.Top-Height+8;Top=above>=a.Top?above:Math.Min(a.Bottom-Height,orb.Top+orb.Height-8);SelectSection(section??"control");Backdrop(LightTheme);Show();Activate();AnimatePanel();if(section=="tray"&&page=="tray")OpenNativeTray();else if(page=="home")RefreshState();}
        void AnimatePanel(){collapsing=false;AnimateOpen();}
        public void Collapse(bool immediate=false){if(!IsVisible)return;if(immediate||!MotionEnabled){collapsing=false;BeginAnimation(OpacityProperty,null);base.Hide();return;}if(collapsing)return;collapsing=true;var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(120));fade.Completed+=(s,e)=>{if(collapsing){base.Hide();collapsing=false;BeginAnimation(OpacityProperty,null);Opacity=1;}};BeginAnimation(OpacityProperty,fade);}
        void Label(string text){body.Children.Add(new TextBlock{Text=text,Foreground=Cream,FontWeight=FontWeights.SemiBold,FontSize=14,Margin=new Thickness(5,8,0,6),TextWrapping=TextWrapping.Wrap});}
        Button ActionButton(string text,Action action,double width=145){
            var b=Button(text,(s,e)=>action(),width);
            if(width>=280){b.Width=double.NaN;b.HorizontalAlignment=HorizontalAlignment.Stretch;}
            if(text.Length>17){b.ToolTip=text;b.Content=new TextBlock{Text=text,TextTrimming=TextTrimming.CharacterEllipsis};b.HorizontalContentAlignment=HorizontalAlignment.Stretch;}
            return b;
        }
        static readonly ControlTemplate LevelTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Slider'>
            <Grid Background='Transparent'>
             <Border Height='6' Background='#38FAF9F5' CornerRadius='3' />
             <Track Name='PART_Track' Height='20' VerticalAlignment='Center'>
              <Track.DecreaseRepeatButton>
               <RepeatButton Command='Slider.DecreaseLarge' Focusable='False' Background='{TemplateBinding Foreground}'>
                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'><Border Height='6' Margin='0,0,-8,0' CornerRadius='3' Background='{TemplateBinding Background}'/></Grid></ControlTemplate></RepeatButton.Template>
               </RepeatButton>
              </Track.DecreaseRepeatButton>
              <Track.Thumb>
               <Thumb Width='16' Height='16' Focusable='False'><Thumb.Template>
                <ControlTemplate TargetType='Thumb'><Border CornerRadius='8' Background='#FAF9F5' BorderBrush='#30000000' BorderThickness='1'/></ControlTemplate>
               </Thumb.Template></Thumb>
              </Track.Thumb>
              <Track.IncreaseRepeatButton>
               <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton>
              </Track.IncreaseRepeatButton>
             </Track>
            </Grid>
            <ControlTemplate.Triggers>
             <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>");
        Border Card(UIElement child,double bottom){
            return new Border{Child=child,CornerRadius=new CornerRadius(18),Background=Polish.Color("#7969635D"),BorderBrush=Polish.Color("#21FAF9F5"),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,bottom)};
        }
        Border Disc(string icon,Brush color){
            return new Border{Height=33,Width=33,Background=color,CornerRadius=new CornerRadius(17),Child=PanelIcon(icon,.77,Ink),VerticalAlignment=VerticalAlignment.Center};
        }
        void Level(bool audio){
            var grid=new Grid{Height=57,Margin=new Thickness(10,0,9,0)};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(43)});grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(65)});
            var color=audio?Lilac:Lime;
            if(audio){
                mute=ActionButton("",()=>{if(snapshot!=null&&snapshot.Audio!=null)Run(new BridgeRequest{Action="mute",Enabled=!snapshot.Audio.Muted});},33);
                mute.Content=PanelIcon("speaker",.77,Ink);mute.Height=33;mute.Margin=new Thickness(0);mute.Padding=new Thickness(0);mute.HorizontalAlignment=HorizontalAlignment.Left;
                mute.ToolTip="静音";mute.Background=color;mute.IsEnabled=false;grid.Children.Add(mute);
            }else grid.Children.Add(new Border{Child=Disc("brightness",color),HorizontalAlignment=HorizontalAlignment.Left});
            var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,2,10,0)};Grid.SetColumn(stack,1);grid.Children.Add(stack);
            var caption=new Grid();caption.Children.Add(new TextBlock{Text=audio?"音量":"屏幕亮度",FontSize=12.5,Foreground=Cream,FontWeight=FontWeights.SemiBold});
            var readout=new TextBlock{Text="—",FontSize=12,Foreground=Pale,HorizontalAlignment=HorizontalAlignment.Right};caption.Children.Add(readout);stack.Children.Add(caption);
            var slider=new Slider{Minimum=0,Maximum=100,IsEnabled=false,Foreground=color,Height=22,IsMoveToPointEnabled=true,Template=LevelTemplate,Cursor=Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(slider,audio?"音量":"屏幕亮度");
            if(audio){volume=slider;volumeReadout=readout;}else{brightness=slider;brightnessReadout=readout;}
            slider.ValueChanged+=(s,e)=>{readout.Text=slider.Value.ToString("0")+"%";if(updating)return;var delay=audio?volumeDelay:brightnessDelay;delay.Stop();delay.Start();};
            stack.Children.Add(slider);
            var link=ActionButton(audio?"输出  ›":"显示  ↗",()=>{if(audio)Outputs();else Settings("ms-settings:display");},63);
            link.Height=30;link.Margin=new Thickness(0);link.Padding=new Thickness(1);link.ToolTip=audio?"选择音频输出设备":"打开 Windows 显示设置";
            Grid.SetColumn(link,2);grid.Children.Add(link);body.Children.Add(Card(grid,audio?6:0));
        }
        void BuildHome(){
            SetSectionSize(false);MarkSection("control");page="home";body.Children.Clear();viewport.ScrollToTop();BuildWirelessCards();
            Level(true);Level(false);brightness.ToolTip="屏幕支持系统亮度接口时可直接调节，外接屏可打开显示设置。";UpdateHome();
        }
        void UpdateHome(){
            if(page!="home"||snapshot==null)return;updating=true;
            try{
                UpdateWirelessCards();
                volume.IsEnabled=mute.IsEnabled=snapshot.Audio!=null;
                if(snapshot.Audio!=null){
                    if(!volume.IsMouseCaptureWithin&&!volumeDelay.IsEnabled&&(DateTime.UtcNow-lastVolume).TotalSeconds>1)volume.Value=snapshot.Audio.Volume*100;
                    bool muted=snapshot.Audio.Muted;
                    if(!(mute.Tag is bool)||(bool)mute.Tag!=muted){
                        mute.Tag=muted;mute.Content=PanelIcon(muted?"muted":"speaker",.77,Ink);mute.Background=muted?Cream:Lilac;
                        mute.ToolTip=muted?"取消静音":"静音";System.Windows.Automation.AutomationProperties.SetName(mute,(string)mute.ToolTip);
                    }
                    volumeReadout.Text=muted?"已静音":volume.Value.ToString("0")+"%";
                }else{volume.Value=0;volumeReadout.Text="不可用";}
                brightness.IsEnabled=snapshot.Brightness.HasValue;if(!brightness.IsEnabled)brightness.Value=0;
                if(snapshot.Brightness.HasValue&&!brightness.IsMouseCaptureWithin&&!brightnessDelay.IsEnabled&&(DateTime.UtcNow-lastBrightness).TotalSeconds>1)brightness.Value=snapshot.Brightness.Value;
                brightnessReadout.Text=snapshot.Brightness.HasValue?brightness.Value.ToString("0")+"%":"系统管理";
            }finally{updating=false;}
        }
        async void RefreshState(){if(reading||command||stopped||!IsVisible||page!="home")return;reading=true;try{var r=await C.Systems.Send(new BridgeRequest{Action="state"});if(stopped)return;snapshot=r.System;UpdateHome();if(snapshot!=null){string errors=string.Join("\n",snapshot.Errors??new System.Collections.Generic.List<string>());if(errors.Length>0&&status.Text!=errors)Store.Trace("Control center: "+errors);status.Text=errors;}}catch(Exception ex){if(!stopped){status.Text=ex.Message;Store.Trace("Control center: "+ex.Message);}}finally{reading=false;}}
        async void Run(BridgeRequest request,Action<BridgeResult> completed=null){if(command||stopped)return;command=true;status.Text="正在操作…";body.IsEnabled=false;try{var r=await C.Systems.Send(request);if(stopped)return;status.Text="已提交系统，状态将在刷新后更新。";if(completed!=null)completed(r);}catch(Exception ex){if(!stopped){status.Text=ex.Message;Store.Trace("Control center: "+ex.Message);}}finally{command=false;if(!stopped){body.IsEnabled=true;if(page=="home")RefreshState();}}}
        void ToggleRadio(string kind){if(snapshot==null)return;var radios=(snapshot.Radios??new System.Collections.Generic.List<RadioSnapshot>()).Where(r=>r.Kind==kind).ToList();if(radios.Count==0)return;Run(new BridgeRequest{Action="radio",Text=kind,Enabled=!radios.Any(r=>r.Enabled)},r=>QueueWirelessRefresh(kind));}
        void Back(string title){body.Children.Clear();viewport.ScrollToTop();body.Children.Add(ActionButton("‹ 返回控制中心",()=>{BuildHome();RefreshState();},300));Label(title);}
        void Connect(WifiNetwork n){if(n.Connected){Run(new BridgeRequest{Action="disconnect",Adapter=n.Adapter},r=>QueueWirelessRefresh("WiFi"));return;}string password="";if(string.IsNullOrEmpty(n.Profile)&&n.Secure){modal=true;try{var w=FeatureUi.Dialog("连接 "+n.Name,this,360,215);var root=new StackPanel{Margin=new Thickness(20)};w.Content=root;root.Children.Add(new TextBlock{Text="Wi-Fi 密码",Foreground=Brushes.White,Margin=new Thickness(0,0,0,8)});var box=new PasswordBox{MinHeight=34};root.Children.Add(box);root.Children.Add(FeatureUi.Button("连接",()=>{password=box.Password;w.DialogResult=true;}));if(w.ShowDialog()!=true)return;}finally{modal=false;}}Run(new BridgeRequest{Action="connect",Text=n.Name,Adapter=n.Adapter,Profile=n.Profile,Password=password,Auth=n.Auth,Cipher=n.Cipher},r=>QueueWirelessRefresh("WiFi"));}
        void Outputs(){page="audio";Back("音频输出设备");foreach(var output in snapshot!=null&&snapshot.Audio!=null?snapshot.Audio.Outputs??new System.Collections.Generic.List<AudioOutput>():new System.Collections.Generic.List<AudioOutput>()){var item=output;body.Children.Add(ActionButton((output.Selected?"✓ ":"")+output.Name,()=>Run(new BridgeRequest{Action="output",Key=item.Id}),300));}body.Children.Add(ActionButton("更多声音设置  ↗",()=>Settings("ms-settings:sound"),300));}
        void Settings(string uri){Collapse(true);try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"无法打开系统设置");}}
        void PowerMenu(Button button){var menu=MenuTheme.Create(C.Prefs.Light);foreach(string name in new[]{"睡眠","重启","关机"}){string action=name;var item=new MenuItem{Header=name};item.Click+=(s,e)=>{modal=true;try{if(MessageBox.Show(this,"确定要"+action+"电脑吗？请先保存正在编辑的内容。","电源",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;if(action=="睡眠")System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend,false,false);else Process.Start(new ProcessStartInfo("shutdown.exe",action=="重启"?"/r /t 0":"/s /t 0"){UseShellExecute=false,CreateNoWindow=true});}catch(Exception ex){status.Text=ex.Message;}finally{modal=false;}};menu.Items.Add(item);}button.ContextMenu=menu;menu.PlacementTarget=button;menu.IsOpen=true;}
    }
}
