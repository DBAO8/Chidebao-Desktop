using System;using System.Windows;using System.Windows.Controls;using System.Windows.Media;
namespace GlassBoard {
    public partial class Controller {
        internal static void OpenQuickStart(){
            var guide=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QUICKSTART.md");
            if(!System.IO.File.Exists(guide)){
                MessageBox.Show("找不到 QUICKSTART.md。请将下载包完整解压后再试。","迟德宝桌面");
                return;
            }
            StartPanel(System.IO.Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+guide+"\"");
        }
        void BuildManual(StackPanel panel){
            var tools=new WrapPanel();panel.Children.Add(tools);
            tools.Children.Add(FeatureUi.Button("使用指南",OpenQuickStart));
            tools.Children.Add(FeatureUi.Button("打开主题窗口",()=>StartPanel(System.Reflection.Assembly.GetExecutingAssembly().Location,"open")));
            tools.Children.Add(FeatureUi.Button("迟德宝 GitHub",OpenRepository));
            ManualGroup(panel,"常用操作");
            ManualItem(panel,"打开控制台与应用面板","双击迟德宝桌面打开总览，也可按 "+Shortcut(5)+" 打开总览。按 "+Shortcut(1)+" 打开或收起应用面板。");
            ManualItem(panel,"打开壁纸窗口","点击上方「打开主题窗口」或右键底栏，选择「切换桌面主题」。安装 Microsoft Store 版 Lively Wallpaper 并备好 FFmpeg 后，可以导入自己的本地视频。");
            ManualItem(panel,"添加视频和选择声音","打开「视频」页，点「添加视频」选本地文件。导入完成会自动切换。点「静音」或「原声」，白底表示选中，每段视频单独记忆。显示「无音轨」时没有声音。下次点击预览或「设为桌面」即可。");
            ManualItem(panel,"删除一张主题或一段视频","点卡片上的「删除」，核对名称后点「确认删除」或「取消」。删除正在播放的壁纸时，先切到剩余编号最小的主题。没有主题时使用其他本地视频，全部为空才回到原壁纸。其余主题保留编号。");
            ManualItem(panel,"重新使用已删除的视频","壁纸副本移到 程序目录下的 data → 已删除视频。导入时选的原文件会保留。可从「添加视频」选择原文件或备份目录里的 wallpaper.mp4。重新添加的内容会显示在「我的视频」，不会恢复四季编号。");
            ManualItem(panel,"让 MineRadio 或其他播放器带动频谱","在「桌面组件」打开「桌面歌词与频谱」，回到桌面就能在底栏上方看到 26 根频谱柱。它跟随默认扬声器或耳机的混合声音，音乐卡片可以关闭。若没有起伏，检查播放器和 Windows 默认输出是否一致。不会使用麦克风或保存声音。");
            ManualItem(panel,"直接跟随 QQ 音乐和 MineRadio","到「组件」打开「桌面歌词与频谱」，音乐卡片可以关着。在原播放器中播放、暂停、切歌或拖动进度。若两个播放器同时打开，在「跟随播放器与歌词设置」里指定来源。自动模式优先播放中的音乐。");
            ManualItem(panel,"这首歌词慢了或配错了","展开「跟随播放器与歌词设置」。有时间轴时，默认提前 0.2 秒显示。歌声先到就按「提前 0.2 秒」，歌词先到就按「延后 0.2 秒」，只调整当前版本。整首歌词不对时点「换一版」，也可直接关联对应的 LRC。「重新匹配」恢复自动选择。播放器仅提供单行文字时无法预知下一句，可关联 LRC 校准。");
            ManualItem(panel,"没显示歌词怎么办","展开「跟随播放器与歌词设置」查看状态。可开启「自动联网补全缺失歌词」，只发送歌名与歌手给网易云音乐或 LRCLIB。未匹配时，先选好歌，点「关联 LRC」选择带时间标签的本地歌词。下次自动使用，不复制歌曲。也可设置歌词目录或全局微调。无时间轴的播放器只能显示歌名和频谱。");
            ManualItem(panel,"完全离线听歌","如需独立播放，在「组件」开启音乐卡片，选择本地音乐并添加歌曲。同目录放一份与歌曲文件同名的 .lrc 即可同步。关闭联网补词后仍可读取本地歌词。");
            ManualItem(panel,"找回切换壁纸的入口","右键底栏空白处选「切换桌面主题」。齿轮被隐藏时，在右键菜单选「恢复设置齿轮」。");
            ManualItem(panel,"用底栏切换窗口和打开系统工具","设置 → 底栏 → 任务栏模式。左侧打开开始菜单或切换常用与运行中的窗口，右侧进入托盘、控制中心、日历与通知。点最右侧竖线显示桌面。空间不足时可在菜单中找到这些操作。");
            ManualItem(panel,"隐藏或恢复 Windows 任务栏","在「底栏」勾选「替代 Windows 任务栏」。软件窗口与底栏相交时，底栏会自动让开。将鼠标移到底栏所在位置的屏幕最下沿，停留约 0.35 秒即可临时唤出。移开后自动收起。右键底栏选「恢复 Windows 任务栏」可关闭替代。重启后记住选择，退出程序会还原系统栏。按 "+Shortcut(6)+" 可同时显示任务栏和桌面图标。");
            ManualItem(panel,"管理应用和分类","从总览进入应用面板，添加软件或文件并管理分组。只整理入口时注意区分移出分组和删除原始文件。");
            ManualItem(panel,"恢复原桌面或重新启用美化","在总览点击壁纸图，再点右下角「恢复原桌面」。重新打开迟德宝桌面可回到上次选中的主题。只想显示图标和任务栏，可以按 "+Shortcut(6)+"。");
            ManualGroup(panel,"布局和外观");
            ManualItem(panel,"调整应用面板、底栏和动效","左侧选择「应用面板」调整玻璃和透明度。选择「底栏」修改图标大小、间距、位置和自动隐藏。在「动效」里可分别调整展开、悬停和翻页，或一次关闭过渡动画。");
            ManualItem(panel,"统一桌面层开关","应用面板 → 所有组件置于桌面层。开启后统一覆盖 Dock、大面板、小球和组件的置顶偏好。关闭后恢复各自设置。设置窗口与系统原生菜单正常弹出。");
            ManualItem(panel,"小球独立栏目与原生开始菜单","右键小球 → 小球设置，可分别显示控制中心、系统托盘与开始菜单入口。开始菜单调用 Windows 系统自带菜单。系统托盘入口直接打开 Windows 原生隐藏图标面板，在系统面板中单击、双击或右键原图标。");
            ManualItem(panel,"添加软件、文件和文件夹","把软件快捷方式、文件或文件夹拖入大面板，或使用添加按钮。导入开始菜单可以批量添加软件。普通入口右键支持打开位置、文件属性、改名称与图标。移除入口只影响玻璃板，原文件仍在磁盘上。");
            ManualItem(panel,"在大玻璃板中新建文件","在大面板空白处右键，或打开更多菜单 → 新建文件或文件夹。支持 TXT、Markdown、Word、Excel 和文件夹。选择保存位置后，入口会加入当前分组。在全部视图中新建则加入未分组。");
            ManualItem(panel,"分组、批量整理和删除分组","上方文件夹条可以切换分组。将图标拖到分组可整理。全部视图拖到分组会保留入口，组间拖动则移动该组归属。同一入口可以属于多个分组。删除分组保留软件入口并移到未分组，若仍属于其他组则保留其他归属。编辑模式支持批量选择，Ctrl+Z 撤销、Ctrl+Y 重做。");
            ManualItem(panel,"Dock 固定、排序与正在运行","图标右键 → 固定到 Dock，也可拖到 Dock 空隙。按住图标可拖动排序。Dock 上滚回常用入口，下滚查看正在运行的窗口。点击运行中的图标可切回，右键可选择窗口或发送关闭请求。关闭仍由目标软件处理，编辑器可能提示保存。");
            ManualItem(panel,"文件夹与回收站","Dock 的正在运行页会列出资源管理器窗口。点击切回已打开窗口。已固定文件夹会尝试按当前文件夹路径匹配现有窗口，Windows 11 非当前标签可能需要在资源管理器中切换。回收站开关在 底栏 中，开启后点击进入系统回收站。");
            ManualItem(panel,"组件开启、融合、边框与位置","在桌面组件栏分别开启时钟、天气、音乐、便签。组件的更多菜单可分离或融合到 A–D 面板。默认有框，可在外观 DIY 中选择无框。无框后右键可恢复边框。拖动标题或把手移动、拖动右下角调整尺寸。锁定后不能拖动，右键菜单仍可操作。");
            ManualItem(panel,"开机启动和备份","在「通用设置」选择开机启动与时机。导出完整备份可保存布局、分组、快捷键和组件等设置，视频和软件请另行保留。");
            ManualGroup(panel,"常见问题与排查");
            ManualItem(panel,"重启后组件没有显示","先看桌面组件中的开关是否开启，检查是否进入游戏模式。游戏模式会暂时隐藏。可从系统托盘选择「恢复并开启全部组件」。该操作保留便签内容和布局。仍有问题时使用收集诊断，提供版本、开关状态和重启前后的录屏。请勿删除配置文件来尝试恢复。");
            ManualItem(panel,"Dock、小球或组件盖住其他软件","非任务栏模式可在「底栏」关闭「Dock 置顶」。自动隐藏与置顶已分开。小球设置和桌面组件各有独立置顶开关。默认让出全屏应用，Dock 可单独关闭此行为。需要全屏时隐藏所有玻璃窗口可启用自动游戏模式，或从托盘手动进入游戏模式。");
            ManualItem(panel,"展开卡顿、图标文字重影","优先选择轻柔淡入，或单独关闭展开动画。悬停可以继续开启。大面板已取消屏幕截图底纹与逐图标入场，玻璃底板保持静止。若仍有残影，请提供显卡、Windows 版本、缩放比例，以及系统录屏和手机视频，便于区分实际绘制与拍摄拖影。");
            ManualItem(panel,"修改控制小球后其他组件不能点击","先关闭小球外观设置窗口，再尝试解锁组件位置。新版使用稳定的设置窗口所有者，并在退出设置时释放鼠标捕获。仍出现时可从系统托盘重新开启组件。请说明是否关闭了小球、切换过无框或使用过多屏。");
            ManualItem(panel,"音乐没有封面、曲名或控制无效","先在播放器中播放歌曲，启用播放器的系统媒体控制，然后选择系统音乐模式。不是所有播放器都提供完整封面与进度。本地模式需先添加音频。右键音乐 → 查看音乐读取状态，检查当前后端。可用通用设置或音乐菜单中的文件兼容检查，检测两个固定组件文件的完整性与下载阻止标记，只对本版校验通过的文件解除阻止。它不能解决播放器未提供媒体会话的问题。");
            ManualItem(panel,"天气一直无法读取","检查城市填写，也可填写纬度,经度。天气连接默认跟随 Windows 系统代理，可在桌面组件里手动改为直接连接。新版天气请求不复用旧连接，区分主服务与备用服务错误，并保留两条诊断。单靠 CloseWait 状态无法判断 API 或 JSON 被破坏。仍失败请发 error.log 中 WeatherClient / WeatherTransport 的完整错误，保留系统证书校验。");
            ManualItem(panel,"Wi-Fi / 蓝牙读取受限或没有适配器","读取受限与没有硬件会分别显示。确认系统中存在网卡或蓝牙适配器、驱动正常，Wi-Fi WLAN AutoConfig 服务已运行。部分 Windows 版本需要允许位置或无线权限。可从展开列表进入系统设置。企业网络、WPA3 与设备配对交给系统界面处理。不要为此关闭系统安全功能。");
            ManualItem(panel,"系统托盘图标与系统通知","单击桌面小球，再点「系统托盘」，打开 Windows 原生隐藏图标区。图标与右键菜单由 Windows 和原软件提供，已撤下小球内部的复制图标界面。手动隐藏系统任务栏时，请先恢复任务栏显示。该功能不读取其他应用内的消息，也不替换 Windows 通知中心。");
            ManualItem(panel,"删除分组后上方仍残留文件夹","新版会同步分组选择器与文件夹条，并清理拖拽预览。可先切换到全部，再重新打开面板。若仍存在，请提供分组名与拖拽 / 删除步骤。保留原配置，避免丢失定位线索。");
            ManualItem(panel,"怎样让 AI 帮我排查或修改","音乐和天气的右键菜单、控制中心及通用设置提供 AI 排查信息入口。失败后先打开它，查看版本、环境和具体错误，补上复现步骤和已尝试操作，再点复制。将内容粘贴到你使用的 AI，让它先解释原因并逐步核实。需要改代码时，请使用对应版本源码，要求给出最小补丁、构建与回退步骤。修改前导出完整备份，逐项验证。界面会打开可编辑文本，由你决定分享什么信息。");
        }
        static void ManualGroup(StackPanel panel,string title){panel.Children.Add(new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,16,0,10)});}
        static void ManualItem(StackPanel panel,string title,string text){
            panel.Children.Add(new Expander{Header=title,IsExpanded=false,Foreground=Brushes.White,Margin=new Thickness(0,0,0,10),Padding=new Thickness(8),Content=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightGray,LineHeight=24,Margin=new Thickness(6,10,6,10)}});
        }
    }
}
