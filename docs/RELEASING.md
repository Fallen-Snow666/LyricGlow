# 发布清单

发布由维护者手工完成。版本号遵循语义化版本，正式版本在 `src/LyricGlow/LyricGlow.csproj`、`CHANGELOG.md` 与 Git 标签中保持一致。

## 发布前

1. 确认 `main` 工作区干净，目标提交已经通过 CI。
2. 更新 `CHANGELOG.md`，把 `Unreleased` 内容整理到新版本标题和日期下。
3. 修改 `Version`、`AssemblyVersion`、`FileVersion`、`InformationalVersion`。
4. 检查新增依赖、字体、图片、测试夹具的许可证，并更新 `docs/ThirdPartyNotices.txt`。
5. 运行离线与界面检查；联网变化时再运行在线冒烟：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -IncludeUi
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -Online
```

排查播放器识别或来源回退时，可先运行构建产物的 `--sessions`，检查 `sessions.txt` 中的 AUMID、播放状态与时间轴；不要把它与某个用户的完整诊断文件直接附到公开 Issue。

## 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
Get-ChildItem .\release
Get-FileHash .\release\QQMusicLyricGlow.exe -Algorithm SHA256
```

发布目录应只有 `QQMusicLyricGlow.exe` 和 `ThirdPartyNotices.txt`。`release/` 是本地及 CI 产物，不提交到源码历史；单文件包含开源依赖时仍须随发布附上第三方声明。

## 标签与附件

1. 创建签名标签，例如 `git tag -a v1.0.0 -m "LyricGlow 1.0.0"`，推送标签到项目远程。
2. 在 GitHub Releases 基于该标签创建正式版本，标题使用 `浮光 1.0.0`，正文来自 `CHANGELOG.md`。
3. 上传 `release/QQMusicLyricGlow.exe`、`release/ThirdPartyNotices.txt`（由 `docs/ThirdPartyNotices.txt` 发布复制），并附上 SHA-256。
4. 不把 `bin/`、`obj/`、本地设置、调试截图或任何凭据作为发布附件。
5. 发布后从干净目录下载附件，核对哈希并启动一次，确认界面和版本。

CI 每次提交都会重新构建并上传临时工作流产物，用于验证源码；正式用户下载入口仍应是带版本号的 GitHub Release。
