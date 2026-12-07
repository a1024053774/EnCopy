---
id: T-105
title: 降低清理预览重复文件统计
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes:
---

## What to build

T-093 基线里 5 万条历史的清理预览约 1.1–1.8 秒。预览逐项判断文件是否存在时，对同一个私有文件最多重复 `File.Exists` 三次，再由 `SafeFileLength` 读取长度；50k 行会放大成十万次重复文件系统查询。`DataFolder.Contains` 也对每一行重复规范化同一个数据根目录。

在不改变候选、过期行清理、释放空间估算和用户可见行为的前提下：

- 每个文件只做一次存在性判断，并复用该结果区分文件/目录；
- 私有文件存在时直接读取一次长度，保留文件竞态消失时按 0 字节处理的语义；
- 数据根目录前缀在批量统计前只规范化一次；
- 沿用现有清理预览候选与字节数回归。

## Acceptance

- [x] `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过。
- [x] 同一台机器、同一份 50k 数据、同一脚本交替测量，前后差异超过噪声。
- [x] 候选数量和估算字节数前后完全一致。
- [x] PR 描述最后三行写清 Works / No regression / Risk / undo。

## Resolution

实现提交：`da65d4b`（`perf(T-105): 降低清理预览重复文件统计`）。

- `Line.PreviewCleanup` 批量统计时复用一次 `File.Exists` 结果区分文件/目录；私有文件直接读取一次 `FileInfo.Length`，文件在竞态中消失或不可读仍按 0 字节处理；新增 `DataFolder.RootPrefix` 让根目录规范化逻辑仍只有一份，并在批量循环外只算一次。
- 回归：现有 `FilesImagesAppRulesAndRetentionContract` 的清理预览候选/估算字节断言继续通过；50k 测量前后候选都是 48,916，估算字节都是 9,460,212。
- 检查：2026-12-07 在 `C:\Users\Administrator\repos\EnCopy-t105` 运行 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`，PASS；日志 `evidence/T-105-check-final.log`。
- 测量：同一 Windows Server 2022 机器、同一份 50,000 条 isolated fixture（`evidence/T-105/template-50k`）、同一 `cleanup-preview` 命令，前后交替各 5 次。before `1041.208/990.165/1247.047/1007.438/970.468 ms`，中位 `1007.438 ms`；after `587.974/601.043/612.420/625.536/591.009 ms`，中位 `601.043 ms`，降低 `40.34%`。原始数据：`evidence/T-105-cleanup-results.json`。
- 行为边界：候选集合、过期行修剪、估算字节、清理执行和用户可见行为不变；只减少重复文件系统查询。
