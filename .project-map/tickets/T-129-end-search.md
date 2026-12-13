---
id: T-129
title: 收起或贴回时不重搜即将清空的词
type: build
status: closed
blocked_by: [T-126]
claimed_by: codex
supersedes:
---

## What to build

退出整个搜索时立刻取消补齐并清空搜索，避免在贴回之前遍历全部历史。按 ↑ 回绳上时仍保留词和筛选。不改匹配、数据和系统按键发送方式。

## Acceptance

- [x] 在补齐期间退出，选择、过滤、计数和列表恢复到未搜索状态，之后不回写。退出时不能先生成旧查询的绳上结果。
- [x] ↑ 返回绳上时保留查询和类型，仍可选中匹配项。
- [x] 对照 5 万件三轮退出，无多余全量查询，目标为每轮低于 50 ms。记录其余尖峰和未证实项。
- [x] 独立 home 全套检查、开发版真机操作和回归证据。

## Resolution

2026-12-13，修复 725d8a2，[对照与复测脚本](../reviews/T-126/README.md) 1592257。退出清空查询、筛选和选中项，取消补齐。原版第九条定向检查捕获旧搜索结果发布，修复后 13 条通过。↑ 仍能选中 600 个匹配中的最新一件。5 万件三次退出不再调用全量搜索，耗时 0.99、0.45、0.40 ms。其余分片仍有长尾。

虚拟屏运行 ENCOPY_CHECKS_SCREEN="EnCopy walk screen" scripts/check.sh，661 项通过，scripts/build-app.sh 成功。开发版用 5 万条合成笔记，⌥C、↓、3、⌘W 三轮都能收起再开，未带回旧词。⌥C、↓、↓、回车把 00001 一次贴到有焦点的 Paste Target。本地 evidence/T-129/check1.log、T-127/baseline.log、T-128/auto1-selected.png 和 auto1-pasted.png。另测无文本焦点时失败，见 T-128。

合成库和手动对照的额外笔记已核对并清理。已恢复日常版。约 358 MB SwiftPM 缓存用于紧接的 T-131 构建，虚拟屏和接收框留到该轮结束。检查、基准和逐帧实验的临时编译目录已退出清理。
