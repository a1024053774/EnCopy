---
id: T-099
title: 降低清理预览的大历史文件扫描成本
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes: []
---

# T-099 降低清理预览的大历史文件扫描成本

## What to build

T-093 基线显示 5 万条历史下清理预览耗时 1853.394 ms、保留策略运行 37363.174 ms。`PreviewCleanup` 对将近 5 万个候选逐个做存在性和长度文件系统调用，串行系统调用是大历史预览的主要成本；`Retention.Plan` 还逐张重复查询 OCR 状态，虽然 `KeptEntries()` 已返回同一元数据。

优化要求：

- `PreviewCleanup` 先按数据库元数据做 cheap filter，再把候选文件存在性/长度统计并行化（最多 4 线程），最终结果仍按原顺序组装。
- `Retention.Plan` 直接使用 `KeptEntry.OcrIndexed` 判断 OCR 是否已写入，不再逐张查询数据库。
- 语义不变：候选集合、顺序、过期/缩略/保留/删除规则和估算释放字节不变。
- 用同一台机器、同一批 5 万条开发版数据对比 cleanup-preview 前后耗时。

## Acceptance

- [x] `windows/scripts/check.ps1` 全套检查通过。
- [x] 同一批 5 万条数据 cleanup-preview 前后数字记录，结果候选数/估算释放字节不变。
- [x] Resolution 记录命令、结果、证据文件和提交号。

## Resolution

完成。

实现：`PreviewCleanup` 先按数据库元数据过滤，再把候选存在性/长度统计用最多 4 线程并行处理，仍按原顺序组装候选、过期清理和估算字节；`Retention.Plan` 改用 `KeptEntry.OcrIndexed`，不再逐张重复查询 OCR 状态。

验证（同一台机器、同一批 `t099base` 5 万条开发版数据）：

- 优化前 `EnCopy.Perf cleanup-preview`：1842.239 ms，48916 candidates，9460212 bytes（`evidence/T-099/cleanup-preview-before.json`）。
- 优化后：1093.852 ms；复测 1112.317 / 1057.237 / 1028.968 ms，候选数和字节数均不变（`evidence/T-099/cleanup-preview-after-parallel.json`、`cleanup-preview-after-repeats.txt`），约快 40–44%。
- `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 第一次遇到既有 window-traits 断言偶发失败，重跑通过，最后一行 `[check] PASS`（`evidence/T-099/check-retry.log`）。

提交号：3c405ba。
