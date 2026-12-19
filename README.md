<div align="center">

# 迟德宝桌面

**免费开源，解压即用。把常用软件留成一排，把桌面留给喜欢的画面。**

[![日落航班主题演示，在雨后的海港上看歌词与频谱，底部留一排常用应用](docs/desktop.webp)](https://github.com/DBAO8/Chidebao-Desktop/releases/download/v0.20.4/demo.mp4)

[**下载 Windows 便携版**](https://github.com/DBAO8/Chidebao-Desktop/releases/download/v0.20.4/Chidebao-Desktop-Windows.zip)　·　[**夸克网盘**](https://pan.quark.cn/s/d57dddd29173?pwd=1P9B)　·　[24 秒有声演示](https://github.com/DBAO8/Chidebao-Desktop/releases/download/v0.20.4/demo.mp4)　·　[上手图解](https://pan.quark.cn/s/4f93998a6466?pwd=1mMU)

Windows 10 / 11　·　v0.20.4　·　便携包约 358 KB

</div>

## 第一次用，先做这两步

1. **解压，双击。**  下载 Windows 便携版，选「全部解压」，打开 **迟德宝桌面.exe**。
2. **挑几个每天都用的。**  按 **Ctrl + Alt + 空格** 打开应用面板，把喜欢的软件拖到底栏。想换一排，随时可以改。

用剪映时搜「剪映」，做表格时搜「Excel」。习惯按用途找软件，就把剪映和 Photoshop 放进「创作」，把 Word、Excel 放进「办公」。

![用真实软件图标整齐排成两行，按创作、办公和音乐分组](docs/preview.png)

## 把喜欢的瞬间放到桌面上

- **换成自己的画面**　自备视频，或把手机里的动态照片导出为 MP4、MOV。按[图解第 3 页](https://pan.quark.cn/s/4f93998a6466?pwd=1mMU)完成首次设置，之后点「添加视频」即可设为桌面，每段都能单独选原声或静音。
- **边听歌，边看歌词**　在你常用的 QQ 音乐或 MineRadio 里播放。按 **Ctrl + Alt + S**，进入「桌面组件」，打开「桌面歌词与频谱」，原来的歌单照常用。
- **输入时，底栏自己让开**　在「底栏」里打开「任务栏模式」。窗口盖到底栏时，输入框可以直接点。鼠标贴住屏幕底边中央约 **0.35 秒**，底栏就会回来。

> [!TIP]
> **想换回原来的桌面？按 Ctrl + Alt + R。** 首次启动会隐藏桌面图标，从开始菜单读取应用，默认保留 Windows 任务栏。桌面上的文件仍在原处。

便携版需要 .NET Framework 4.8。升级前先退出旧版并备份程序旁的 \`data\` 文件夹。演示中的界面由程序渲染，使用示例分组、模拟歌词与频谱，写作窗口用于说明操作。画面、音乐和示例应用均未随包附送。

[三页图解](https://pan.quark.cn/s/4f93998a6466?pwd=1mMU) · [详细指南](QUICKSTART.md) · [更新与校验值](https://github.com/DBAO8/Chidebao-Desktop/releases/tag/v0.20.4) · [反馈问题](https://github.com/DBAO8/Chidebao-Desktop/issues)

## 常见问题

<details>
<summary>只有歌名，没有歌词怎么办？</summary>

打开「桌面组件 → 跟随播放器与歌词设置」，先确认选中了正在播放的播放器。点「关联 LRC」选择带时间标签的歌词，或开启「自动联网补全缺失歌词」。没有时间轴、缺少歌手信息或版本无法确认时，自动匹配可能不可用。歌词慢了点「提前 0.2 秒」，歌词快了点「延后 0.2 秒」。若歌词内容错误，点「换一版」跳过该版本。
</details>

<details>
<summary>需要常驻第二个播放器吗？</summary>

跟随外部播放器时，「音乐」卡片可以关着。频谱分析默认输出设备的混合声音，不使用麦克风。需要播放本地文件时，才打开音乐卡片并切到本地模式。
</details>

<details>
<summary>桌面会联网吗？</summary>

联网补词默认关闭。开启后，缺词时会用歌名和歌手查询网易云音乐或 LRCLIB，在本机核对时长。天气组件按所选地点查询预报。配置位于程序旁的 `data` 目录，提交问题前请隐去私人路径和账号。
</details>

<details>
<summary>怎么导入手机里的动态照片？</summary>

把动态照片存成 MP4 或 MOV，发到电脑。按[首次设置步骤](QUICKSTART.md#视频壁纸)准备好视频功能，导入这个文件。软件包不预装壁纸。
</details>

## 从源码构建

在 Windows 上下载并解压整个源码包，推荐使用 PowerShell 7。在仓库根目录执行以下命令。

```powershell
.\Build.cmd
```

编译结果位于 `build-output`。构建使用 .NET Framework 编译器和随仓库提供的两项依赖，无需在线还原包。运行时请保留完整目录。依赖来源见 [第三方说明](THIRD_PARTY_NOTICES.md)。

## 项目来源与许可

迟德宝桌面基于 [GlassBoard 0.20.2](https://github.com/SENLIN-SAMA/win-.-) 定制，扩展了应用整理、底栏、视频管理和播放器联动。感谢原作者森霖Sama 及第三方项目的贡献。上游代码的 MIT 许可及版权声明见 [LICENSE](LICENSE)，第三方组件保留各自许可。演示、预览图与赞赏码不包含在上游代码许可内。

## 关注与支持

**抖音 · 数码迟德宝**　抖音号 `70753843617`

### ☕ Buy me a coffee

如果这个小工具让你的桌面用起来更顺手，欢迎用微信请我喝杯咖啡。所有功能都可以免费使用。

<img src="docs/wechat.png" alt="迟德宝的微信赞赏码" width="196" />
