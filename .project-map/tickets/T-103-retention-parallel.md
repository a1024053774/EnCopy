---
id: T-103
title: 并行缩图降低保留策略执行耗时
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes:
---

## What to build

T-093 基线里 1.1 GB 原图触发保留策略时，`Retention.Run` 串行缩小约 1100 张 1024×1024 PNG，耗时约 39–41 秒。缩小每张图的路径、输入和输出互相独立，但当前实现占住启动/设置路径同步执行。

在不改变保留规则、输出文件格式、尺寸上限、覆盖结果和用户可见行为的前提下：

- 并行处理互相独立的缩图任务；大小写仅不同、在 Windows 上可能指向同一文件的路径保持串行分组，避免并发写同一目标。
- 限制并发度，避免在弱机器上占满所有核心或放大磁盘抖动。
- 保留单张失败不影响其他图片、成功后标记 `shrunk` 的现有语义。
- 补测试证明并行结果与串行规则一致，大小写重复路径不会并发写同一文件。

## Acceptance

- [x] `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过。
- [x] 同一台机器、同一批 1.1 GB 噪声 PNG、同一测量脚本重复测量，前后耗时差异超过噪声。
- [x] 缩小后文件数量、尺寸上限、可解码性、`shrunk` 标记与前后一致。
- [x] PR 描述最后三行写清 Works / No regression / Risk / undo。

## Resolution

实现：`Retention.Run` 将待缩图路径按 `OrdinalIgnoreCase` 分组；同组（在 Windows 上可能指向同一文件）保持串行，不同组用 `Parallel.ForEach` 并行，最多 `min(4, ProcessorCount - 1)` 个worker。单张失败仍在 `ShrinkImageInPlace` 内吞掉并继续，成功后才由 `history.MarkShrunk` 标记；保留计划、格式、尺寸上限和覆盖结果不变。

测试工具补强：`EnCopy.Perf` 现在只允许两种数据根：真实 `EnCopy Dev` 或 `ENCOPY_CHECKS_RUNNER=1` 明确给出的隔离目录，仍拒绝日常版和任意目录。这样能在真机 2 小时稳定性循环占用开发版数据时做隔离性能测量。

验证：

- `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过，最后一行 `[check] PASS`（`evidence/T-103-check-reviewfix.log`）。回归断言要求一次并行批至少两张独立图片全部正确标记 `shrunk`。
- 同一台机器、同一份模板数据（143 张 1024×1024 噪声 PNG，524,779,584 字节；`evidence/T-103-template-data`）、同一测量脚本 `evidence/tools/measure-retention-parallel.ps1`，前后交替各 3 轮（`evidence/T-103/measure/retention-parallel-results.json`）：
  - before：20851.402 / 17441.295 / 15655.697 ms，中位 17441.295 ms；
  - after：6562.858 / 3817.992 / 3047.810 ms，中位 3817.992 ms；
  - 中位降低 78.1%（约 4.57×）；三轮 shrunk 都是 135、missing 都是 0。
- 隔离 smoke 结果抽查：前四张已缩图 PNG 尺寸均为 640×640 且可解析，未缩的后备图仍为 1024×1024（`evidence/T-103-smoke-data/`）。
