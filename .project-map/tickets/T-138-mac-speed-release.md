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
