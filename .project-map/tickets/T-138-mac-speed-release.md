---
id: T-138
title: 合并发布双端 0.5.0 并安装 Mac 日常版
type: build
status: open
blocked_by: [T-136, T-137]
claimed_by: codex
supersedes:
---

## What to build

从合并后的 main 打包，用同一个正式发布提供 Mac DMG 和 Windows ZIP，把图文说明交给已安装 0.4.8 的用户。保留历史发布及各端有效下载入口。

## Acceptance

- [x] 验证固定签名、双架构、包内版本、旧版更新器接受新包。标签指向打包提交。
- [x] 用 Windows 0.4.5 验证新 ZIP 和发布列表，核对 GitHub 最新正式发布、公开下载、性能图和安装说明。同步两份 README 和产品页。
- [ ] 从发布包安装并打开日常版，核对版本、原有数据路径与更新窗。关闭临时屏，核查本轮进程、临时目录与缓存。

## 候选验证

2026-12-13。两端以 [#214](https://github.com/a1024053774/EnCopy/pull/214) 合并后的 4de7d2d 为打包提交。先核对与冻结候选的产品代码、版本脚本和配图无差异。原始记录位于本机 evidence/T-138/。

- Mac 运行 scripts/make-dmg.sh，生成 4,111,995 字节的 EnCopy.dmg。只读挂载，核对 Applications 链接、app.encopy.EnCopy、0.5.0、macOS 14、arm64 与 x86_64。用 v0.4.8 的公开 DMG 和本机日常版各自的签名要求调用 Updater.verify，均接受新包并拒绝同版。旧版解析双附件时只选择 DMG，去掉 DMG 后无更新。见 pack.log、preflight.log、candidate-feed.log。构建后清理 489 MB SwiftPM 缓存。
- Windows 从 git archive 取同一提交，运行 windows/scripts/make-package.ps1 -UseExistingSigningIdentity，生成 81,883,951 字节的 x64 ZIP。用原安装 0.4.5 的 WindowsUpdater.ExtractPackage 和 VerifyPackage 在隔离目录验签、核对 0.5.0 版本并反证同版被拒。旧版能提取首段的两端数字，无图链。见 windows-build.sh、validate-win.ps1、zip-check.log。未对日常目录执行替换。
- [T-139](T-139-windows-045-upgrade.md) 记录旧更新器镜像行为及附件命名对照。候选验签与实际公开下载、安装、网站核对分开记录。

## 公开发布

2026-12-13，正式发布 [v0.5.0](https://github.com/a1024053774/EnCopy/releases/tag/v0.5.0)。标签指向打包提交 4de7d2d。[#215](https://github.com/a1024053774/EnCopy/pull/215) 在打包后只变更文档，补充登录项步骤和版本化下载链接。发布使用其[中英文说明](../release-0.5.0.md)。发布前对比产品代码、打包脚本及两张合成配图，均无差异。

- Windows 传输中断后，复用公开旧包中的相同压缩内容，另传新包变化部分。先后遇到路径分隔符不同及旧 LICENSE 长度不同，未通过的结果不上传。用当前提交的 LICENSE 还原后，整包与签名机上原包的 SHA-256 一致，避免再次传输 81.9 MB。逐项检查 481 个条目，确认 x64、0.5.0、WPF 和自带运行库。仅以还原后的原始 ZIP 交付。
- GitHub 首次上传返回 DMG 重名，核对草稿仅有完整 DMG。ZIP 传输数次断线，限速续办同一草稿。附件齐全后，逐一下载、与本机签名候选逐字节比较才一起公开。GitHub 最新正式版确认只有 EnCopy.dmg（4.1 MB）和 EnCopy-windows-x64-0.5.0.zip（81.9 MB）。从公开下载地址重新获取的包及两张图也全部一致。
- 用 v0.4.8 的 Updater.release 和 Updater.whatsNew 读取真实最新发布，确认选中 DMG，显示数字和分页上限，不混入链接。Windows 签名机从公开地址下载 ZIP，用原 0.4.5 的 WindowsUpdater.VerifyPackage 验签，拒绝同版。原版 ParseReleaseList 在真实列表中只选中 0.4.5，不提供自动替换。0.5.0 请手动解压至新目录。未更改 Windows 日常安装。
- 本机 evidence/T-138/ 的 delta.log、delta2.log、delta3.log、transfer-progress.log 保留还原过程，publish1.log、publish2.log、curl2.log、final-publish.log 记录上传。复验使用 bash verify-public.sh、bash feed.sh public 及原签名机上的 validate-win.ps1 public，结果为 public.log、live-mac-feed.log、win-public.log。验收用的实际屏幕和应用数据不公开。
