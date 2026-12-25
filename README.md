# 浮光 LyricGlow · 多平台逐字桌面歌词

[![License: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)
[![.NET 8](https://img.shields.io/badge/.NET-8-512BD4.svg)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![Platform: Windows](https://img.shields.io/badge/platform-Windows%20x64-0078D4.svg)](#获取与运行)

浮光（LyricGlow）是一个开源的 Windows 桌面歌词应用。它跟随任意支持系统媒体控制（SMTC）的播放器，把歌词逐字渐亮、上浮，并支持多语言原文与中文译文、字体库和本地逐字歌词。QQ 音乐、网易云音乐、酷狗音乐和汽水音乐会自动优先使用各自的逐字时间轴；其他播放器也能跟随，并可使用任意受支持的歌词平台。无需登录播放器账号，不采集音频，也不改动播放器或它的设置。

![使用原创示例文字录制的无声预览](docs/assets/LyricGlow.gif)

## 获取与运行

- **正式版本**：从本仓库的 Releases 页面下载 `QQMusicLyricGlow.exe` 和 `ThirdPartyNotices.txt`，按发布说明核对 SHA-256。程序需要 Windows 10（19041+）/ Windows 11 x64 和 .NET 8 桌面运行时。
- **从源码运行**：按下文「构建与测试」生成，或执行 `dotnet run --project src\LyricGlow\LyricGlow.csproj`。
- 双击程序启动，打开播放器并播放歌曲。关掉播放器自带的「桌面歌词」即可避免重叠。已经启动时再次双击可解锁。

`浮光`、`LyricGlow` 是项目与产品名称；项目文件、命名空间和可执行文件保留 `QQMusicLyricGlow` 这一历史标识，以兼容已有设置、快捷方式和构建脚本。

## 外观与动效

唱到每个字时，该字轻轻上浮，保持在新的高度直到换句。暂停时保持当前位置，拖动播放进度时按时间轴重新定位。普通歌词文件缺少逐字时间戳，唱字进度会有偏差。

右键歌词或托盘图标打开设置。

- **显示** 可独立开关歌曲标题、歌手、播放动效、进度条、原文与译文、背景、唱到时上浮和换句波浪。高亮效果可选渐亮、柔光、划线。左上方指示条是播放状态动画，不采集音频。进度条用于显示，拖动播放进度请在播放器里操作。
- **字体** 可搜索、滚动和切换字体，选择是否加粗当前句。字体列表会列出内置字体、系统字体和已导入字体。选择后立即生效。
- **同步** 可查看当前歌词中有逐字时间的行数，切换歌词平台，选择本地歌词目录，开关联网匹配与跨平台逐字同步，校正时间、导入歌词或重新匹配。

![显示和字体设置](docs/assets/SettingsPreview.png)

## 多平台跟随与平台选择

浮光通过 Windows SMTC 读取歌名、歌手、专辑、时长、播放状态和进度，不再限定来源应用。多个播放器同时打开时，正在播放的会话优先；都处于暂停时保持当前来源，减少来回切换。

「同步 → 歌词平台」默认是 **自动**。自动模式先选择当前播放器对应的歌词服务：

| 当前播放器的 SMTC 来源 | 自动首选 | 首选没有结果时依次回退 |
| --- | --- | --- |
| QQ 音乐 | QQ 音乐 · QRC | 网易云 → 酷狗 → 汽水 → LRCLIB |
| 网易云音乐 | 网易云 · YRC（没有逐字时用它的 LRC） | QQ 音乐 → 酷狗 → 汽水 → LRCLIB |
| 酷狗音乐 | 酷狗 · KRC | QQ 音乐 → 网易云 → 汽水 → LRCLIB |
| 汽水音乐 | 汽水 · KRC | QQ 音乐 → 网易云 → 酷狗 → LRCLIB |
| Apple Music、Spotify | LRCLIB · LRC | QQ 音乐 → 网易云 → 酷狗 → 汽水 |
| 其他播放器 | LRCLIB · LRC | QQ 音乐 → 网易云 → 酷狗 → 汽水 |

可以在同一页手动选择 **QQ 音乐、网易云、酷狗、汽水或 LRCLIB**。手动选择只改变优先级：所选平台先查；它没有结果时，仍按上表回退。首选平台已经给出歌词时，会保留它的歌词文本和原生时间轴，不会仅仅因为别的平台有逐字时间就换掉首选结果。同步页会显示本次实际采用的来源、格式和逐字行数。

![歌词平台选择](docs/assets/PlatformsPreview.png)

Apple Music 和 Spotify 在这里是**播放来源**：浮光读取它们的 SMTC 播放信息，但不会使用 Apple Media User Token、Spotify Cookie 或账号凭据抓取这两家的原生歌词，只使用 LRCLIB、QQ 音乐等公开歌词服务。LRCLIB 提供逐行 LRC；开启跨平台逐字同步后，可能由其他平台补上逐字时间。

部分播放器（包括某些版本的网易云 Windows 客户端）会发布歌名、歌手和播放状态，却把 SMTC 时长与进度始终报告为 `0`。浮光仍会优先按标题、艺人和版本匹配该播放器对应的歌词，不会因此直接改用 QQ 音乐；跨平台补字仍要求时长已知。匹配到曲目后会用网易云返回的歌曲时长补出总时长和进度条，时间显示带 `≈`，同步页也会标注“时长/进度为估算”。播放位置只能从启动或切歌时推算，仍可能与实际演唱位置有偏差。可右键查看同步页的实际来源，或运行 `--sessions` 诊断当前会话。

## 多语言原文与中文译文

右键打开「显示 → 原文与译文」，默认开启。英文、韩文、日文、俄文、阿拉伯文、泰文、印地文等非中文原句显示在上方，中文译文在下面跟随当前句。英文长句按单词换行，韩文按音节、中文按字逐个上浮并渐亮。关闭双语、缺少译文或原句本身是中文时，第二行显示下一句。

![韩文原句与中文译文](docs/assets/LanguagesPreview.png)

默认「微软雅黑」及导入的自定义字体都带有 Windows 多语言回退链：简体与繁体中文、日文、韩文、拉丁、希腊、西里尔、阿拉伯、希伯来、泰文、南亚及东南亚文字会按字形可用性选用 Microsoft YaHei UI、Microsoft JhengHei UI、Yu Gothic UI、Malgun Gothic、Segoe UI、Leelawadee UI、Nirmala UI、Global User Interface 等字体。自定义字体缺少某个字形时不会显示成方块；也可以在字体页直接选择 Malgun Gothic、Yu Gothic UI 等字体。

阿拉伯文、希伯来文等从右到左文字，以及必须跨字连写的泰文、印地文等复杂文字使用整句塑形和按阅读方向的连续扫亮，不拆成孤立字形，避免连写被破坏或字母顺序反转。为保证塑形正确，这些文字不使用逐字上浮。韩文、日文、西里尔等无需跨字连写的文字继续使用逐字动画。

优先使用歌词自带的中文翻译。启用「同步 → 跨平台逐字同步」时，还会向其他平台补充非中文原句的中文译文，按原文和时间对齐。译文来自歌词提供方，可能与播放器客户端的译文不同。译文不改变原文的高亮时间。

本地双语 LRC 可将任意非中文原句和中文译文写在同一时间戳下的两行，先后顺序不限。拖入文件即可使用。

```text
[00:01.50]A quiet street
[00:01.50]一条安静的街
[00:04.50]블루밍
[00:04.50]绽放
```

![英文原句与中文译文](docs/assets/BilingualPreview.png)

## 逐字时间轴与解码

统一的逐字时间段按歌曲绝对毫秒保存。一个字的时间段含多个字时，在段内均分；停顿保留为空白，不把拖音拉满整个间隙。缺少某个字的时标时，只对缺字部分按字数估算。

### QQ 音乐

在线查询 QQ 歌曲时，先向 QQ 的 `lyric_download.fcg` 请求加密歌词容器，由 [QQMusicDecoder](https://github.com/WXRIW/QQMusicDecoder) 的 `Decrypter.DecryptLyrics` 完成十六进制 TripleDES 解密和 Inflate 解压，再用 [Lyricify.Lyrics.Helper](https://github.com/WXRIW/Lyricify-Lyrics-Helper) 的 `QrcParser` 解析每句的绝对字时标。加密容器不可用时，回退到旧的明文 QRC 接口和 AMLL YRC 库。歌词原文、译文和行间停顿都保留。

`QQMusicDecoder` 已并入 Lyricify 上游，但这里仍直接保留并使用 `QQMusicDecoder` 的 `Decrypter.cs`、`DESHelper.cs`，用于 QQ 的加密 QRC；Lyricify 负责统一歌词模型和 QRC/KRC 解析。依赖与许可见 [第三方声明](docs/ThirdPartyNotices.txt)。

右键浮光打开「同步」，拖入歌词文件，或点击「导入歌词」。支持：

- **加密 QRC**：QQ 导出的十六进制密文 `.qrc`，也支持 QQ 接口返回的加密歌词容器；解密得到的 XML 包装会自动展开。
- **明文 QRC**：带 `LyricContent` 的 QRC XML、逐字正文，也可以保存为 `.xml` 或 `.txt`。下例中第一句在 1 秒时出现，1.2 秒开始唱第一个字，1.5 秒唱完，停顿半秒后再唱第二个字。

```text
[1000,2400]甲(1200,300)乙(2000,1400)
[4000,1200]海风(4000,1200)
```

- **网易云 YRC**：带行时间、字相对起点和时长的逐字歌词。
- **酷狗 KRC**：把酷狗接口返回的 Base64 密文或本地 `.krc` 交给 Lyricify 的 KRC 解密与解析器；汽水的明文 KRC 行也走同一个解析适配层。
- **LRC / 增强 LRC**：普通逐行 LRC 使用估算字速；`<mm:ss.xx>` 形式的增强 LRC 使用逐字时标。

要在切歌时自动载入本地文件，点击「选择本地歌词目录」，将文件命名为 `歌手 - 歌名` 或 `歌名 - 歌手`，支持 `.qrc`、`.qrc.xml`、`.qrc.txt`、`.krc`、`.yrc` 和 `.lrc`。多位歌手之间的「 / 」换成「、」。只在所选目录内按文件名匹配，支持加密文件，关闭联网后仍可用。点击目录旁的「取消」可停止自动匹配，文件会保留。

手动导入的关联优先于目录匹配，其次才是联网查询。「重新匹配」会解除手动关联，本次按当前播放器和平台设置重新查询。播放中的歌曲会记住关联的文件路径。

### 其他平台

- **网易云音乐**：用歌名、歌手、时长和版本校验候选，优先取该曲目的 YRC 和对应中文翻译；没有 YRC 时取 LRC。
- **酷狗音乐**：公开目录搜索得到音频 Hash，再查询歌词候选，下载并解密 KRC。
- **汽水音乐**：搜索曲目 ID，读取详情中的明文 KRC；有中文翻译时附带。
- **LRCLIB**：按曲名、歌手、时长和专辑版本匹配公开同步歌词，作为通用回退。
- **跨平台逐字同步**：默认开启。首选结果的文字始终保留；它只有逐行时间或非中文原句缺少中文译文时，才继续查询其他平台。只有通过歌名、艺人、版本、时长、专辑和逐句文本校验的逐字时间才会补到缺少时标的行上，译文也只对齐到原文相同且时间接近的行。首选已有完整原生逐字时间时不再请求其他平台补全。关闭此开关后，不再向其他平台补字或补译文：首选服务有结果就直接使用；首选完全没有结果时仍按回退顺序取下一平台。QQ 自身的 AMLL 备用接口属于 QQ 来源内部回退。

## 字体库

内置 [站酷小薇](src/LyricGlow/Assets/ZCOOLXiaoWei/OFL.txt) 与 [Ma Shan Zheng](src/LyricGlow/Assets/MaShanZheng/OFL.txt)，均来自 Google Fonts，使用 SIL Open Font License 1.1 授权。原始字体文件和许可证已随程序嵌入。

可在「字体 → 导入字体」选择一个或多个 TTF、OTF、TTC 文件，也能把文件拖到未锁定的窗口。程序把副本保存到 %LocalAppData%\LyricGlow\Fonts，不改动系统字体。导入多份时应用第一款，其他字体可从列表选择。字体缺少特定字形时，Windows 会尝试回退到可用字体。请使用可信且有权使用的字体。

![站酷小薇与马善政毛笔楷书](docs/assets/FontPreview.png)

## 使用

- 按住歌词拖动窗口。滚轮调字号，悬停后拖右下角斜线调宽。退出时记住主屏内的位置、宽度、字号和配色。
- 鼠标移到窗口上，右上方依次是播放或暂停、切换配色、窗口置顶（图钉）、锁定穿透、更多、退出。配色有琥珀、暮紫、松石。
- 图钉按钮可随时切换窗口是否置顶：使用与其他工具栏图标相同的字号，未置顶时是斜放的描边图钉，置顶后旋转为竖直的描边图钉并使用当前主题强调色；取消置顶后会恢复斜放、变淡并提示“点击置顶”。该选择会保存并在下次启动、从托盘恢复时继续生效，平时独立于锁定穿透。
- 点击「锁定穿透」时会自动置顶并同步图钉状态、保存设置，提示“已置顶并穿透”。解锁后继续保持置顶，除非再点击图钉取消。
- 锁定后鼠标可直接操作下面的窗口。按 Ctrl + Alt + L、双击托盘波形图标，或再次打开程序，都能解锁。快捷键如被占用请用后两种方式。
- 右键窗口或托盘图标可恢复布局或退出程序。
- 匹配结果有误时可以拖入普通或增强 LRC、文本 YRC、明文/加密 KRC、明文/加密 QRC，或聚焦窗口后按 Ctrl + O。播放中的歌曲会记住关联的文件路径。
- 没有播放器时可用独立计时预览本地 LRC，按 Esc 返回跟随播放器。
- 如果歌词显示晚了，按 ] 提前 100 毫秒。显示早了按 [ 延后 100 毫秒。要先点一下歌词让它获得焦点。也可以在右键菜单调整和归零，每首歌单独记忆。
- 聚焦窗口后按空格控制播放与暂停。独立计时时按 Esc 返回跟随模式。

## 联网与隐私

浮光只请求公开的歌名、歌词和时间轴，不请求音频，不读取账号凭据，也不注入播放器进程。联网功能可整体关闭，只用自己选择的本地歌词。设置保存在 %LocalAppData%\LyricGlow\settings.json。

启用的公开服务如下，实际请求取决于播放器、所选平台、开关和回退情况：

- **QQ 音乐** `c.y.qq.com`：搜索歌曲候选，按歌曲 ID 请求加密逐字歌词，必要时回退到明文接口；`raw.githubusercontent.com` 的 AMLL 库按 QQ 歌曲 MID 查询备用 YRC。
- **网易云音乐** `music.163.com`：既是网易云播放器的首选来源，也用于 QQ 歌词缺少逐字时间或译文时的校验补全。
- **酷狗音乐** `mobilecdn.kugou.com`（公开目录搜索）、`lyrics.kugou.com`（歌词检索与 KRC 下载）。
- **汽水音乐** `api-vehicle.volcengine.com`（公开搜索）、`beta-luna.douyin.com`（曲目详情与歌词）。
- **LRCLIB** `lrclib.net`：通用同步歌词查询，也是 Apple Music、Spotify 和未知播放器的首选回退。

客户端不要求登录，不附带 Apple Music、Spotify、Musixmatch 等服务的账号 Cookie/Token。服务端接口、版权授权或地区可用性可能变化，部分歌曲可能没有逐字歌词或匹配到其他版本；首选无词时会回退，界面会标明实际来源。

使用逐字或逐词时标时，一个字段时间含多个字会均分该段。增强 LRC 末字无结束标记时估用 420 毫秒。普通 LRC 根据字数和行间距估计演唱时长，长间奏保持上一句亮起。拖音、快唱或句中停顿可能有偏差。同名同歌手的不同版本共享本地关联和校时。

## 构建与测试

需要 Windows 10/11 x64、.NET 8 SDK 和 PowerShell。Windows 自带的 PowerShell 5.1 或 PowerShell 7 均可使用仓库脚本；此工作区若能找到 `.dotnet/dotnet.exe`，脚本会在 PATH 没有 `dotnet` 时自动使用它。先退出正在运行的浮光。

```powershell
dotnet restore .\LyricGlow.sln
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -IncludeUi
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

`scripts/build.ps1` 等价于下面的手动发布命令，并会检查 `QQMusicLyricGlow.exe` 与 `ThirdPartyNotices.txt` 是否齐全：

```powershell
dotnet publish .\src\LyricGlow\LyricGlow.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=None -o .\release
```

发布采用依赖系统 .NET 8 桌面运行时的 win-x64 单文件。`release/`、`bin/`、`obj/` 和验证输出都是本地产物，不进入 Git。更多约定见 [贡献指南](.github/CONTRIBUTING.md) 和 [发布清单](docs/RELEASING.md)。

启动参数：

- `--offline-check`：离线检查 LRC、YRC、QRC/KRC 时间轴、QQMusicDecoder 加密 QRC 夹具、Lyricify KRC 解密/解析、本地加密文件与目录匹配、播放器映射、平台优先级、手动覆盖、回退、跨平台补全开关，在工作目录输出 `check.txt`。
- `--source-check`：实际查询 QQ 加密 QRC、网易云 YRC、酷狗 KRC、汽水 KRC、LRCLIB，输出 `source-check.txt`。需要联网，结果取决于服务可用性。
- `--check`：在联网检查之外，验证当前 SMTC 播放器会话和参考曲目的逐字时间，输出 `check.txt`。
- `--ui-check`：在隐藏窗口检查逐字停顿和定位、韩文/日文/俄文/阿拉伯文/希伯来文/泰文/印地文塑形与回退字体、歌词平台按钮、控件、字体、穿透和本地计时，输出 `ui-check.txt` 与界面截图。
- `--sessions`：列出当前 Windows SMTC 会话的 AUMID、识别结果、播放状态、曲目和原始时间轴，输出 `sessions.txt`，用于排查“为什么用了另一个播放器/来源”。
- `--preview`：将示例动画渲染到 `frames` 文件夹。
- `--taskbar`：启动时额外显示任务栏入口。

## 参与开源

- 架构、模块职责和扩展新播放器/歌词来源的方法见 [架构说明](docs/ARCHITECTURE.md)。
- 开发环境、测试要求和 PR 约定见 [贡献指南](.github/CONTRIBUTING.md)。
- 缺陷与功能建议使用 GitHub Issue 表单；界面变化可参考 [设置页截图](docs/assets/PlatformsPreview.png)。
- 安全漏洞请按 [安全策略](.github/SECURITY.md) 私下报告，不要公开贴出利用细节或账号数据。
- 版本变化记录在 [CHANGELOG.md](CHANGELOG.md)。

## 许可证

本项目自有的源码、文档和原创预览素材采用 [MIT License](LICENSE) 开源，版权归 LyricGlow contributors 所有。第三方组件、字体和原样保留的源码继续遵守其各自许可证；分发程序时请一并保留 [ThirdPartyNotices.txt](docs/ThirdPartyNotices.txt)。
