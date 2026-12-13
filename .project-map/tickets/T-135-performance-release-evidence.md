---
id: T-135
title: 核实两端更新的性能口径与已有发布
type: research
status: closed
blocked_by: []
claimed_by: codex
supersedes:
---

## What to establish

两端分别有哪些已经交付的改进？哪些既有测量可用于更新说明？不把处理时间当成用户可见的时间，不把历次优化当成本次新增提速。

Codex 对照 GitHub 正式发布与预发布、Windows 更新器筛选逻辑及 T-102、T-105、T-131、T-132 记录。Mac 要求两个场景各有三次有效记录，Windows 要求各场景有同机前后对照。遇到证据缺失的场景则不展示数字。Windows 交付仍需原签名的构建环境。

## Resolution

2026-12-13，PASS。GitHub 上 Mac 最新正式版为 v0.4.8，Windows 最新为 v0.4.5-windows 预发布。WindowsUpdater.ParseReleaseList 按包名找 ZIP，从标签读取版本。按用户决定，两端都用 0.5.0，待两包都通过验收后一起发布。原 Windows 构建机具备 .NET 10 和既有签名身份。能否被旧版接受以打包后的实际验证为准。

- Mac 用 [T-131 基线](../reviews/T-131/baseline.log) 与 [T-132 定稿](../reviews/T-132/verified.log) 的 display 列，各取三次中位。5 万条合成笔记、纸主题、同机虚拟屏，从 ↓ 和数字 3 的按键到对应首行到位分别为 292.79 → 92.77 ms、339.10 → 71.58 ms。减少 68.3% 和 78.9%。比较起点是 725d8a2，这些改动在 0.4.8 已交付。不是 ⌥C 时延、完整加载时长或本次再提速。
- Windows 同机 5 万条测试历史，[T-102](T-102-search-scan.md) 搜索 a 的分页查询 71.816 → 39.704 ms（减少 44.7%），[T-105](T-105-cleanup-preview-stat.md) 清理预览 1007.438 → 601.043 ms（减少 40.3%）。各自与该项优化前比较。没有测显示和实际删除。
- 复核命令为 gh release list、python3 .project-map/reviews/T-132/positions.py verified，另分别检查两组日志的 1–3 次 open/query 均齐全，按场景重算中位数。本地 evidence/T-135/medians.log 记录结果。
