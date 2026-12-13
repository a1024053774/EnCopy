---
id: T-137
title: Windows 更新提示展示搜索和清理预览的实测改进
type: build
status: open
blocked_by: [T-135]
claimed_by: codex
supersedes:
---

## What to build

为 Windows 0.5.0 准备图文更新说明，使用 Windows 自己的同机对照。保持更新器、签名和 Mac 正式下载入口不变。

## Acceptance

- [ ] 从 0.4.5 升级能看到新版介绍和两项性能对照图。新装、同版、降级不提示，老版本提示不变。
- [ ] 中英文都区分分页搜索、清理预览与实际删除。图中时间与 T-102、T-105 一致，说明数据规模。
- [ ] 在 Windows 原环境完成反证、windows/scripts/check.ps1、签名开发版走查及复核，确认升级路径后合入。
- [ ] 记录验收证据，清理本轮开发缓存。由 T-138 负责从 main 打包、原证书验签、共同发布及验证旧版更新入口。
