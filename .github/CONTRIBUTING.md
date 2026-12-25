# 贡献指南

感谢你愿意改进浮光。提交 Issue、修复 Bug、补充歌词来源或改进文档都很有价值。参与本项目即表示你同意遵守 [行为准则](CODE_OF_CONDUCT.md)。

## 开发环境

- Windows 10 19041 或更高版本、Windows 11，x64。
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。程序是 WPF 桌面应用，不能在 Linux 或 macOS 上构建运行。
- PowerShell 7（推荐）或 Windows PowerShell 5.1，用于仓库脚本。
- 可选：Visual Studio 2022 或 JetBrains Rider，能够打开根目录的 `LyricGlow.sln`。

```powershell
dotnet restore
dotnet build -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -IncludeUi
```

本工作区自带的 `.dotnet/` SDK 不会进入版本库；脚本会优先使用 PATH 中的 `dotnet`，找不到时再使用仓库内 SDK。

## 代码地图

先阅读 [架构说明](../docs/ARCHITECTURE.md)。应用源码位于 `src/LyricGlow/`，以下为几个常用入口：

| 想修改的内容 | 起点 |
| --- | --- |
| 播放器识别、平台优先级 | `Platforms.cs`、`Player.cs` |
| 歌词平台调度、回退与补全 | `LyricsHub.cs` |
| QQ 加密 QRC 与在线接口 | `QqLyrics.cs`、`Lyrics.cs` |
| 网易云、酷狗、汽水、LRCLIB | 对应的 `*Lyrics.cs` / `LrclibSource.cs` |
| KRC 解密、KRC/QRC 解析适配 | `LyricifyCodec.cs`、`Timing.cs` |
| 多语言字体、塑形与译文配对 | `Typography.cs`、`Surface.cs`、`Bilingual.cs` |
| 本地文件与目录匹配 | `LocalLyrics.cs`、`Lyrics.Load` |
| WPF 界面 | `MainWindow.*`、`Flyout.*`、`Surface.cs` |
| 验证入口 | `Checks.cs`、`scripts/verify.ps1` |

## 修改准则

- 保持 `LyricsPlatform` 已有数值不变；新来源只追加在末尾，因为设置文件按数值序列化。
- 自动模式必须先使用当前播放器的原生来源；手动平台只调整优先级。改变回退、补全或原文保留语义时，同时更新测试和 README。
- 首选平台已有完整原生逐字时间时，不为了“更多来源”覆盖它。跨平台结果只有在歌名、艺人、版本、时长、专辑与逐句文本通过校验后才能合并。
- 新增歌词格式时保留停顿、绝对时间和原文空白；无法确定的时间宁可不标为逐字，也不要伪造精确度。
- 新增文字系统时要同时提供字体回退、正确阅读方向和整句塑形路径；不能用逐字拆画破坏阿拉伯文连写或印地文连字。
- 解密只处理公开歌词文本格式；不要提交音频、登录凭据、账号 Cookie、付费接口绕过或其他人的私有数据。
- 保持现有 UI 的中文文案、紧凑风格和键盘行为。新增资源必须在 `LyricGlow.csproj` 中声明，并验证单文件发布。
- 引入新依赖前先确认许可证、维护状态和包体积，并把许可证补到 `docs/ThirdPartyNotices.txt`。不要移除现有第三方声明。

## 测试与验证

提交前至少运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1
```

涉及界面、焦点、锁定、布局或渲染时再运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -IncludeUi
```

- `--offline-check` 是必需门槛，不访问网络。它覆盖时间轴、加密夹具、本地文件、播放器映射、来源优先级、手动覆盖与回退。
- `--ui-check` 需要可用的 Windows 桌面会话，生成临时截图并验证设置控件。
- `--source-check` 和 `--check` 依赖第三方公开接口，可能因网络、地区、接口变化或没有正在播放的会话而失败。它们适合手工冒烟测试，不作为普通 PR 的必需条件。

增加解析支持时优先使用**独立构造的小型合成夹具**。不要为了测试提交整首歌词、音频或真实用户截图。测试临时文件应写入系统临时目录并在结束后清理。

## 提交 Pull Request

1. 从 `main` 创建主题分支，一个 PR 聚焦一个问题。
2. 保持改动可审查，不顺手格式化无关文件；不要提交 `bin/`、`obj/`、`release/`、验证输出或本地设置。
3. 说明问题、实现方式、用户可见变化和实际执行过的测试。界面变化请附脱敏截图。
4. 若接口或行为变化会影响用户，更新 `README.md`、`docs/` 和 `CHANGELOG.md` 的 `Unreleased` 部分。
5. 确认所有提交都由你有权提交，并且没有混入不兼容许可的代码。

评审关注正确性、失败回退、线程与取消、可访问性、隐私和可维护性。维护者可能请求拆分提交或补充边界测试。

## 许可证

除明确标注的第三方组件外，本项目自有代码与文档以 [MIT License](../LICENSE) 授权。提交贡献即表示你同意按同一许可证提供该贡献，并确认它不侵犯他人权利。第三方依赖、字体和原样保留的源码继续遵守各自许可证，见 [ThirdPartyNotices.txt](../docs/ThirdPartyNotices.txt)。

## 报告问题

- 普通缺陷和功能建议使用仓库的 Issue 模板。
- 安全漏洞不要公开提交 Issue，请按 [安全策略](SECURITY.md) 私下报告。
