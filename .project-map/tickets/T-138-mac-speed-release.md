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

- [ ] 验证固定签名、双架构、包内版本、旧版更新器接受新包。标签指向打包提交。
- [ ] 用 Windows 0.4.5 验证新 ZIP 和发布列表，核对 GitHub 最新正式发布、公开下载、性能图和安装说明。同步两份 README 和产品页。
- [ ] 从发布包安装并打开日常版，核对版本、原有数据路径与更新窗。关闭临时屏，核查本轮进程、临时目录与缓存。

## 候选验证

2026-12-13。两端以 [#214](https://github.com/a1024053774/EnCopy/pull/214) 合并后的 4de7d2d 为打包提交。先核对与冻结候选的产品代码、版本脚本和配图无差异。原始记录位于本机 evidence/T-138/。

- Mac 运行 scripts/make-dmg.sh，生成 4,111,995 字节的 EnCopy.dmg。只读挂载，核对 Applications 链接、app.encopy.EnCopy、0.5.0、macOS 14、arm64 与 x86_64。用 v0.4.8 的公开 DMG 和本机日常版各自的签名要求调用 Updater.verify，均接受新包并拒绝同版。旧版解析双附件时只选择 DMG，去掉 DMG 后无更新。见 pack.log、preflight.log、candidate-feed.log。构建后清理 489 MB SwiftPM 缓存。
- Windows 从 git archive 取同一提交，运行 windows/scripts/make-package.ps1 -UseExistingSigningIdentity，生成 81,883,951 字节的 x64 ZIP。用原安装 0.4.5 的 WindowsUpdater.ExtractPackage 和 VerifyPackage 在隔离目录验签、核对 0.5.0 版本并反证同版被拒。旧版能提取首段的两端数字，无图链。见 windows-build.sh、validate-win.ps1、zip-check.log。未对日常目录执行替换。
- [T-139](T-139-windows-045-upgrade.md) 记录旧更新器镜像行为及附件命名对照。候选验签与实际公开下载、安装、网站核对分开记录。
