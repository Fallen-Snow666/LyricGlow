# 架构说明

浮光是面向 Windows 的 .NET 8 WPF 桌面应用。应用项目与源码位于 `src/LyricGlow/`，预览素材位于 `docs/assets/`，构建与验证脚本位于 `scripts/`。它只读取系统媒体会话的元数据与进度，以及公开歌词文本，不抓取音频、不登录播放器、不向播放器进程注入代码。

## 运行流程

```text
Windows SMTC 会话
    │  Player.Poll：选择正在播放的会话，跟踪歌名/歌手/时长/进度
    ▼
Player.Song（Track，含来源 AUMID）
    │  MainWindow.Follow
    ├─ 手动导入路径 → Lyrics.Load
    ├─ 本地目录     → LocalLyrics.FromFolder
    └─ 联网         → LyricsHub.Search
                          │ 按播放器或手动选择确定优先级
                          ├─ QQMusic   → Lyrics → QqLyrics + AMLL + WordSync
                          ├─ NetEase   → NeteaseLyrics
                          ├─ Kugou     → KugouLyrics
                          ├─ SodaMusic → SodaLyrics
                          └─ Lrclib    → LrclibSource
    ▼
Line[]（行起点、原文、译文、Cue[] 绝对毫秒字时标）
    │  MainWindow.Update：按当前进度定位、校时
    ▼
Surface.OnRender：绘制逐字渐变、上浮、双语和进度
```

## 目录与模块

| 模块 | 职责 |
| --- | --- |
| `App.xaml.cs` | 单实例激活、桌面与检查模式入口 |
| `MainWindow.*` | 会话跟随、请求取消、导入、菜单、设置持久化 |
| `Player.cs` | 枚举并稳定选择 Windows SMTC 会话，平滑推算进度 |
| `Platforms.cs` | 播放器识别、平台枚举、首选与回退顺序的纯逻辑 |
| `Settings.cs` | 位置、外观、联网、本地目录、平台与每曲校时 |
| `LyricsHub.cs` | 多来源调度、超时隔离、回退、原文保留、逐字/译文补全 |
| `Lyrics.cs` | `Track`、通用 LRC/增强 LRC/QRC/YRC 解析、QQ 搜索与 AMLL |
| `QqLyrics.cs` | QQ 加密容器、旧接口、本地加密 QRC 解密入口 |
| `LyricifyCodec.cs` | Lyricify KRC 解密结果、KRC 模型到 `Line/Cue` 的适配 |
| `NeteaseLyrics.cs` / `WordSync.cs` | 网易云原生 YRC/LRC、跨录制校验与只补缺字的合并 |
| `KugouLyrics.cs` / `SodaLyrics.cs` / `LrclibSource.cs` | 各公开平台的检索、匹配和结果转换 |
| `LocalLyrics.cs` | 限定在用户所选目录内的精确文件名匹配 |
| `Timing.cs` | 字素切分、绝对时间段、估算、起伏与上浮曲线 |
| `Bilingual.cs` | 同时间戳双语、译文对齐与重复段落匹配 |
| `Typography.cs` | 文字系统识别、按语言选择字体回退链、右到左与复杂文字塑形判定 |
| `Surface.cs` / `Flyout.*` / `FontLibrary.cs` | 渲染主体、设置面板、字体导入和多语言字形回退 |
| `Checks.cs` | 随程序运行的无网络回归、联网冒烟和 WPF 界面检查 |
| `ThirdParty/QQMusicDecoder/` | 原样保留的 MIT QRC 解密实现及许可证 |

## 数据模型

- `Track`：歌名、歌手、时长、专辑和 SMTC 来源。来源参与相等比较，所以同一首歌切换到另一播放器时会重新按对应平台匹配。
- `Line`：行起点 `At`、显示文本及可选 `Timings`。`Exact` 仅表示存在真实字时标，估算结果不会伪装成 `Exact`。
- `Cue`：一个显示字素的 `[Start, End)`，单位为秒，来自绝对毫秒时间。空白和标点可以占用零时长并保留在原文中。
- `LyricsAnswer`：最终歌词、实际来源、是否使用了跨平台补全、来源提供的曲目时长提示。界面显示实际来源而不只是请求的首选；SMTC 时长为 `0` 时，时长提示只用于带 `≈` 标识的估算时间轴。

## 来源优先级

`PlatformCatalog.Order(player, selected)` 是唯一的顺序来源。默认先选当前播放器对应的服务；手动选择只把该服务移到最前。某个来源完全没有结果才尝试下一个。已经得到歌词后，只有跨平台同步开启且首选缺逐字时间或非中文原文缺中文译文时，才继续请求其他服务。

QQ、网易云、酷狗、汽水的原生结果保持原文。`WordSync.Merge` 只把另一录制中经过严格校验的绝对时间段转移到缺少时标的行，并保留目标行空白；译文通过 `Bilingual.Copy` 对齐。原生完整逐字结果不会被“升级”覆盖。

查找当前播放器自己的歌词时，如果 SMTC 时长为 `0`，候选匹配允许跳过时长校验，但仍必须通过曲名、艺人、版本和专辑规则；这解决网易云 Windows 客户端只发布播放状态、不发布时间轴时的来源误回退。跨平台逐字补全仍要求已知时长，避免用未知进度的录制改写目标。`--sessions` 可输出每个 SMTC 会话的原始值用于排查。

## 多语言排版

`Typography.Classify` 从整行文字识别韩文、日文、中文、阿拉伯、希伯来、泰文、南亚及东南亚文字。默认字体按文字系统选择主字体，再附加 Windows 常见多语言字体作为字形回退；用户导入的字体仍为主字体，缺失字形时使用公共回退链。`FormattedText` 使用对应的 `CultureInfo` 与 `FlowDirection`。

韩文、日文、西里尔等不需要跨字连写的文字走逐字 `Cue` 路径。阿拉伯、希伯来、泰文、印地文等需要上下文塑形的文字走整句 `DrawShaped` 路径，按阅读方向连续扫亮；其进度仍来自原生或估算的字时标，但不拆分字形。译文判断 `Bilingual.Translatable` 对任何含字母且不是中文的原文开放，中文只作为译文的来源或目标句的下一行。

## 解码边界

- QQ 的十六进制密文由 `QQMusicDecoder.Decrypter.DecryptLyrics` 解码，输出可能是纯 QRC，也可能是 `LyricContent` XML。XML 由 `QqLyrics.Unwrap` 安全读取，禁用 DTD 和外部实体。
- Lyricify.Lyrics.Helper 提供 KRC 解密和 KRC/QRC 解析接口。`LyricifyCodec` 只把其行/音节模型转为浮光的 `Line/Cue`，不让第三方模型进入渲染层。
- 网络响应和本地文件都按不可信输入处理：设置大小上限、禁用 DTD、校验时间顺序/结束时间、取消后不写回当前歌曲。
- 隐藏的单元边界由 `Checks` 内的合成夹具验证。真实平台请求仅用于 `--source-check` / `--check` 冒烟，不是离线测试的依赖。

## 扩展方向

### 新播放器

在 `PlayerKind` 与 `PlatformCatalog.Detect` 中增加应用标识匹配，并把偏好平台指向已有来源；在 `Checks.CheckPlatforms` 补样例。只有新增原生歌词服务时才需要追加 `LyricsPlatform` 枚举值，且不能改动旧数值。

### 新歌词来源

实现 `Task<Line[]> Search(Track, CancellationToken)`，在 `LyricsHub.Fetch` 注册，并在 `PlatformCatalog`、UI 选项、隐私说明、离线假取词测试与可选的联网冒烟中补充。来源应返回普通 `Line[]`；确属逐字的格式才设置 `Timings`。

## 平台限制

Apple Music、Spotify 目前只作为 SMTC 播放来源，使用 LRCLIB 等公开歌词，不附带这些服务的账号 Token/Cookie。WPF 与 SMTC 仅支持 Windows；发布采用依赖系统 .NET 8 桌面运行时的 win-x64 单文件。
