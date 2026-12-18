<div align="center">

# 迟德宝桌面
**Chidebao Desktop · Windows 10 / 11**

常用应用留在底栏，偶尔用的按组收好。听歌时，桌面自动跟着播放器走。

[下载便携版](https://github.com/DBAO8/Chidebao-Desktop/releases/latest/download/Chidebao-Desktop-Windows.zip)　·　[观看 20 秒演示](https://github.com/DBAO8/Chidebao-Desktop/releases/latest/download/demo.mp4)　·　[使用指南](QUICKSTART.md)　·　[报告问题](https://github.com/DBAO8/Chidebao-Desktop/issues)

[![应用面板和底栏预览，点击查看演示](docs/preview.png)](https://github.com/DBAO8/Chidebao-Desktop/releases/latest/download/demo.mp4)

</div>

## 从一个干净的桌面开始

记得应用名，按 **Ctrl + Alt + 空格** 直接搜。只记得它是用来剪视频的，就打开自己建的「剪辑」分组。每天都要用的应用，可以从面板拖到底栏。

| 功能 | 你可以这样用 |
| --- | --- |
| 应用面板 | 拖入快捷方式、文件或文件夹，按用途分组。右键入口可以定位原文件。 |
| Dock 底栏 | 固定常用应用、切换窗口、调节音量。需要时可替代 Windows 任务栏。 |
| 音乐桌面 | 继续用 QQ 音乐或 MineRadio 播放。桌面显示歌名、逐句歌词和 26 段频谱。 |
| 桌面组件 | 把时间、天气、音乐和便笺放进同一个面板，或分开放在不同位置。 |
| 视频壁纸 | 接入 Lively Wallpaper 后，导入自己的视频，分别设置原声或静音。 |

演示采用程序界面、示例分组和模拟音乐信号。下载包不含演示视频、壁纸或歌曲，首次启动的内容取决于本机安装的应用。

## 三步上手

1. 从 [Releases](https://github.com/DBAO8/Chidebao-Desktop/releases) 下载 **Chidebao-Desktop-Windows.zip**。使用 Windows 10 或 11，需 .NET Framework 4.8。
2. 将整个文件夹解压到可写目录。若已打开 GlassBoard 或另一个迟德宝桌面实例，请先退出，再双击 **迟德宝桌面.exe**。
3. 按 **Ctrl + Alt + S** 打开设置。在「桌面组件」开启「桌面歌词与频谱」，然后在原播放器中播放一首歌。

> [!IMPORTANT]
> 首次运行会隐藏原桌面图标，并读取开始菜单中的应用入口。原来的文件仍在原处。默认保留 Windows 任务栏。按 **Ctrl + Alt + R** 可恢复任务栏和桌面图标，也可以从托盘菜单退出。

## 常见问题

<details>
<summary>只有歌名，没有歌词怎么办？</summary>

打开「桌面组件 → 跟随播放器与歌词设置」，先确认选中了正在播放的播放器。点「关联 LRC」选择带时间标签的歌词，或开启「自动联网补全缺失歌词」。没有时间轴、缺少歌手信息或版本无法确认时，自动匹配可能不可用。若歌词慢半秒，把「歌词提前量」设为 500 毫秒。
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
<summary>为什么视频页里没有素材？</summary>

需要自行准备本地视频、Microsoft Store 版 [Lively Wallpaper](https://github.com/lively-community/lively) 和 [FFmpeg](https://ffmpeg.org/download.html)。[查看视频壁纸设置](QUICKSTART.md#视频壁纸)。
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
