using System;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Windows.Media.Animation;
namespace GlassBoard {
    public sealed partial class ControlCenterWindow {
        new Button Button(string label,RoutedEventHandler click,double width=80){
            var button=base.Button(label,click,width);button.Foreground=Cream;button.Background=Polish.Color("#22FAF9F5");button.BorderBrush=Polish.Color("#1BFAF9F5");button.Padding=new Thickness(7,2,7,2);button.Margin=new Thickness(0,2,0,2);button.Height=34;button.FontSize=12;
            var frame=new FrameworkElementFactory(typeof(Border));frame.Name="Frame";frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(20));frame.SetValue(Border.BorderThicknessProperty,new Thickness(1));
            foreach(var pair in new[]{new{Property=Border.BackgroundProperty,Name="Background"},new{Property=Border.BorderBrushProperty,Name="BorderBrush"},new{Property=Border.PaddingProperty,Name="Padding"}})frame.SetBinding(pair.Property,new System.Windows.Data.Binding(pair.Name){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetBinding(FrameworkElement.HorizontalAlignmentProperty,new System.Windows.Data.Binding("HorizontalContentAlignment"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(content);
            var template=new ControlTemplate(typeof(Button)){VisualTree=frame};var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,Lime,"Frame"));template.Triggers.Add(focus);var hover=new Trigger{Property=IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Border.BorderBrushProperty,Polish.Color("#A0FFFFFF"),"Frame"));template.Triggers.Add(hover);var disabled=new Trigger{Property=IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(OpacityProperty,.4,"Frame"));template.Triggers.Add(disabled);button.Template=template;return button;
        }
        public static readonly DependencyProperty PanelGlyphSizeProperty=DependencyProperty.Register("PanelGlyphSize",typeof(double),typeof(ControlCenterWindow),new PropertyMetadata(24.0));
        public double PanelGlyphSize{get{return (double)GetValue(PanelGlyphSizeProperty);}set{SetValue(PanelGlyphSizeProperty,value);}}
        sealed class IconScaleConverter:System.Windows.Data.IValueConverter {
            public object Convert(object value,Type target,object parameter,System.Globalization.CultureInfo culture){return (double)value*(double)parameter;}
            public object ConvertBack(object value,Type target,object parameter,System.Globalization.CultureInfo culture){return System.Windows.Data.Binding.DoNothing;}
        }
        static readonly IconScaleConverter iconScale=new IconScaleConverter();
        Viewbox PanelIcon(string kind,double scale=1,Brush color=null){var icon=ControlIcons.Create(kind,color??Cream,24);var size=new System.Windows.Data.Binding("PanelGlyphSize"){Source=this,Converter=iconScale,ConverterParameter=scale};icon.SetBinding(WidthProperty,size);icon.SetBinding(HeightProperty,size);return icon;}
        public void RefreshIconSizes(){PanelGlyphSize=C.Prefs.ControlCenter.PanelIconSize;}
        Button IconAction(string kind,string text,Action action,double width){var button=ActionButton("",action,width);var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(PanelIcon(kind,.65));row.Children.Add(new TextBlock{Text=text,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center});button.Content=row;return button;}
        sealed class WirelessCard {
            public Border Thumb;public string Kind;public Button Expand,Toggle;public TextBlock State;public FrameworkElement Arrow;public StackPanel List;public Border Details;public bool Open;public int Generation;
        }
        readonly List<WirelessCard> wirelessCards=new List<WirelessCard>();
        void BuildWirelessCards(){
            wirelessCards.Clear();
            AddWirelessCard("WiFi","Wi-Fi");AddWirelessCard("Bluetooth","蓝牙");
        }
        void AddWirelessCard(string kind,string title){
            var card=new WirelessCard{Kind=kind};wirelessCards.Add(card);
            var shell=new StackPanel();var row=new Grid{Height=49};row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(59)});
            var label=new Grid();label.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(43)});label.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(55)});label.ColumnDefinitions.Add(new ColumnDefinition());label.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(23)});
            var symbol=Disc(kind=="WiFi"?"wifi":"bluetooth",kind=="WiFi"?Lime:Lilac);symbol.HorizontalAlignment=HorizontalAlignment.Left;label.Children.Add(symbol);
            var name=new TextBlock{Text=title,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=Cream,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(name,1);label.Children.Add(name);
            card.State=new TextBlock{Text="读取中",VerticalAlignment=VerticalAlignment.Center,FontSize=11.5,Foreground=Pale,TextTrimming=TextTrimming.CharacterEllipsis};Grid.SetColumn(card.State,2);label.Children.Add(card.State);
            card.Arrow=PanelIcon("chevron",.62);card.Arrow.RenderTransformOrigin=new Point(.5,.5);card.Arrow.RenderTransform=new RotateTransform();Grid.SetColumn(card.Arrow,3);label.Children.Add(card.Arrow);
            card.Expand=Button("",(s,e)=>ExpandWireless(card),double.NaN);card.Expand.HorizontalAlignment=HorizontalAlignment.Stretch;card.Expand.Height=47;card.Expand.Content=label;card.Expand.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.Expand.Padding=new Thickness(9,0,4,0);card.Expand.Background=Brushes.Transparent;card.Expand.BorderBrush=Brushes.Transparent;card.Expand.ToolTip="展开"+title+"列表";card.Expand.Margin=new Thickness(0);row.Children.Add(card.Expand);
            card.Toggle=Button("",(s,e)=>ToggleRadio(kind),43);card.Toggle.Height=25;card.Toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.Toggle.Padding=new Thickness(3,0,3,0);card.Toggle.HorizontalAlignment=HorizontalAlignment.Left;card.Toggle.Margin=new Thickness(3,0,0,0);card.Toggle.VerticalAlignment=VerticalAlignment.Center;card.Toggle.ToolTip="开启或关闭"+title;card.Toggle.IsEnabled=false;
            card.Thumb=new Border{CornerRadius=new CornerRadius(9),Width=17,Height=17,Background=Cream,HorizontalAlignment=HorizontalAlignment.Left};card.Toggle.Content=card.Thumb;
            Grid.SetColumn(card.Toggle,1);row.Children.Add(card.Toggle);shell.Children.Add(row);
            card.List=new StackPanel{Margin=new Thickness(8,2,8,8)};card.Details=new Border{Child=card.List,Visibility=Visibility.Collapsed,BorderThickness=new Thickness(0,1,0,0),BorderBrush=Polish.Color("#26FFFFFF")};shell.Children.Add(card.Details);
            body.Children.Add(Card(shell,6));
        }
        void UpdateWirelessCards(){foreach(var card in wirelessCards){
            var radios=(snapshot.Radios??new List<RadioSnapshot>()).Where(r=>r.Kind==card.Kind).ToList();bool on=radios.Any(r=>r.Enabled);
            card.State.Text=InteractionRules.WirelessState(snapshot,card.Kind);card.State.ToolTip=card.State.Text+"\\n"+string.Join("\\n",snapshot.Errors??new List<string>());
            card.Thumb.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;card.Thumb.Background=on?Ink:Cream;
            card.Toggle.Background=on?(card.Kind=="WiFi"?Lime:Lilac):Polish.Color("#70000000");card.Toggle.IsEnabled=!command&&radios.Any(r=>r.Available);
            string title=card.Kind=="WiFi"?"Wi-Fi":"蓝牙";card.Toggle.ToolTip=(on?"关闭":"开启")+title;
            System.Windows.Automation.AutomationProperties.SetName(card.Toggle,(string)card.Toggle.ToolTip);
        }}
        void ExpandWireless(WirelessCard card){
            card.Open=!card.Open;card.Generation++;((RotateTransform)card.Arrow.RenderTransform).Angle=card.Open?180:0;card.Details.Visibility=card.Open?Visibility.Visible:Visibility.Collapsed;
            if(!card.Open)return;
            if(MotionEnabled)card.Details.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));
            LoadWireless(card);
        }
        TextBlock WirelessMessage(string text){return new TextBlock{Text=text,Foreground=Polish.Color("#D9FFFFFF"),FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,10,4,10)};}
        async void LoadWireless(WirelessCard card){
            int generation=++card.Generation;card.List.Children.Clear();card.List.Children.Add(WirelessMessage("正在查找…"));
            try{
                var result=await C.Systems.Send(new BridgeRequest{Action=card.Kind=="WiFi"?"networks":"bluetooth",Enabled=true});
                if(stopped||page!="home"||!card.Open||generation!=card.Generation||!wirelessCards.Contains(card))return;
                card.List.Children.Clear();if(!string.IsNullOrWhiteSpace(result.Warning))card.List.Children.Add(WirelessMessage(result.Warning));
                if(card.Kind=="WiFi"){
                    var networks=(result.Networks??new List<WifiNetwork>()).OrderByDescending(n=>n.Connected).ThenByDescending(n=>n.Signal).ToList();
                    foreach(var network in networks){var selected=network;string detail=network.Connected?"已连接 · 点击断开":(network.Secure?"安全网络":"开放网络")+" · 信号 "+network.Signal+"%";card.List.Children.Add(WirelessItem(network.Connected?"check":"wifi",network.Name,detail,()=>Connect(selected)));}
                    if(networks.Count==0)card.List.Children.Add(WirelessMessage("未发现网络，请开启 Wi-Fi 后刷新。"));
                }else{
                    var devices=(result.Devices??new List<BluetoothDevice>()).OrderByDescending(d=>d.Connected).ThenBy(d=>d.Name).ToList();
                    foreach(var device in devices){card.List.Children.Add(WirelessItem("bluetooth",device.Name,device.Connected?"已连接":"已配对 · 点击管理连接",()=>Settings("ms-settings:bluetooth")));}
                    if(devices.Count==0)card.List.Children.Add(WirelessMessage("暂无已配对设备"));
                }
                var actions=new Grid{Margin=new Thickness(0,8,0,0)};actions.ColumnDefinitions.Add(new ColumnDefinition());actions.ColumnDefinitions.Add(new ColumnDefinition());
                var refresh=IconAction("refresh","刷新",()=>LoadWireless(card),115);actions.Children.Add(refresh);
                var manage=IconAction(card.Kind=="WiFi"?"settings":"plus",card.Kind=="WiFi"?"网络设置":"添加设备",()=>Settings(card.Kind=="WiFi"?"ms-settings:network-wifi":"ms-settings:bluetooth"),135);Grid.SetColumn(manage,1);actions.Children.Add(manage);card.List.Children.Add(actions);
            }catch(Exception ex){if(stopped||!card.Open||generation!=card.Generation)return;Store.Trace("Control center wireless: "+ex.Message);card.List.Children.Clear();var message=WirelessMessage("读取受限："+ex.GetBaseException().Message);message.ToolTip=ex.Message;card.List.Children.Add(message);card.List.Children.Add(ActionButton("重试",()=>LoadWireless(card),120));card.List.Children.Add(ActionButton("复制 AI 排查信息",()=>{modal=true;try{C.ShowAiHelp(this,card.Kind,ex.ToString());}finally{modal=false;}},180));card.List.Children.Add(ActionButton("打开系统设置",()=>Settings(card.Kind=="WiFi"?"ms-settings:network-wifi":"ms-settings:bluetooth"),160));}
        }
        Button WirelessItem(string glyph,string name,string detail,Action action){
            var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});row.ColumnDefinitions.Add(new ColumnDefinition());
            var symbol=PanelIcon(glyph,.8);symbol.HorizontalAlignment=HorizontalAlignment.Left;row.Children.Add(symbol);
            var text=new StackPanel();text.Children.Add(new TextBlock{Text=name,FontSize=13,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis});text.Children.Add(new TextBlock{Text=detail,FontSize=10,Foreground=Polish.Color("#CCFFFFFF"),Margin=new Thickness(0,4,0,0),TextTrimming=TextTrimming.CharacterEllipsis});Grid.SetColumn(text,1);row.Children.Add(text);
            var button=ActionButton("",action);button.Width=double.NaN;button.HorizontalAlignment=HorizontalAlignment.Stretch;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Height=49;button.Padding=new Thickness(10,3,10,3);button.Content=row;button.ToolTip=name+"\n"+detail;return button;
        }
        void QueueWirelessRefresh(string kind){Dispatcher.BeginInvoke(new Action(()=>{foreach(var card in wirelessCards.Where(c=>c.Open&&c.Kind==kind))LoadWireless(card);}));}
    }
}
