## 改动摘要

<!-- 这个 PR 解决什么问题？为何采用当前方案？ -->

## 用户可见变化

<!-- 新播放器、平台、格式、界面或文案变化；没有则写“无”。 -->

## 验证

请只勾选实际执行过的项目，并补充结果摘要：

- [ ] `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1`（离线必需）
- [ ] `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -IncludeUi`（Windows 桌面环境）
- [ ] `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\verify.ps1 -Online`（可能受第三方接口影响）
- [ ] `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1` 并运行发布文件
- [ ] 其他：

## 检查清单

- [ ] 改动聚焦在当前问题，未格式化无关代码或提交生成产物。
- [ ] 首选来源、手动覆盖、回退与跨平台补全的语义没有被无意改变；如有变化，已更新测试和文档。
- [ ] 新增测试资产为合成或已脱敏的小样例，不含音频、整首歌词、账号凭据或私人数据。
- [ ] 新依赖/资源有兼容许可证，并已更新 `docs/ThirdPartyNotices.txt`。
- [ ] 需要时已更新 `README.md`、`docs/`、`CHANGELOG.md`。
- [ ] 界面变化已附脱敏截图；安全漏洞未在公开 PR 中披露。
