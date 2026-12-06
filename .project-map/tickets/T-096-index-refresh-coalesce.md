---
id: T-096
title: 合并并跳过隐藏状态的 OCR 索引刷新
type: build
status: in-progress
blocked_by: [T-093, T-095]
claimed_by: devin
supersedes: []
---

# T-096 合并并跳过隐藏状态的 OCR 索引刷新

## What to build

T-095 后扫描本身不再反复重跑未变化的图片，但每张图片完成 OCR 后都会马上触发一次 `Line.RefreshAfterIndexUpdate()`。该刷新会重新读取全部历史并重建当前视图；批量补索引时，绳面板即使处于隐藏状态也会连续执行整表刷新。性能采样显示 90 秒内 `Line.RefreshCurrentView()` 是主要 EnCopy 托管热点，并由 OCR 索引回调驱动。

在不改变可见行为的前提下：

- 绳面板隐藏时不执行 OCR 完成后的视图刷新；隐藏时搜索词、筛选和篮子都已复位，下一次召唤会读取当前历史状态。
- 面板可见时合并短时间内的 OCR 完成通知，避免批量补索引时每张图片都整表刷新一次。
- 不改变 OCR 识别、扫描去重、缓存指纹、搜索结果或面板可见时的最终内容。

## Acceptance

- [x] `windows/scripts/check.ps1` 全套检查通过。
- [x] 同一台机器、同一测量脚本、同一轮数记录优化前后隐藏批量索引 CPU，改善超过运行噪声。
- [x] OCR 搜索与「图中文字」标记既有检查保持通过。
- [x] 面板可见时 OCR 完成后仍会刷新；面板隐藏时不做整表刷新。
- [x] Resolution 记录测量命令、前后数值、证据文件和提交号。

## Resolution

实现：`App` 用 250 ms 单发计时器合并 OCR 完成通知；计时器触发时和入队时都要求绳面板仍处于召唤状态。面板隐藏时不执行 `RefreshAfterIndexUpdate()`；隐藏时搜索词、筛选和篮子已复位，因此下一次召唤不依赖这次刷新。

验证：

```powershell
powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1
# [check] PASS，证据 evidence/T-096/check-indexrefresh.log

powershell -ExecutionPolicy Bypass -File evidence/tools/measure-index-refresh.ps1 `
  -OutputFile evidence/T-096/indexrefresh-before.json -ItemCount 10000 -Seconds 90
powershell -ExecutionPolicy Bypass -File evidence/tools/measure-index-refresh.ps1 `
  -OutputFile evidence/T-096/indexrefresh-after.json -ItemCount 10000 -Seconds 90
powershell -ExecutionPolicy Bypass -File evidence/tools/measure-index-refresh.ps1 `
  -OutputFile evidence/T-096/indexrefresh-after-repeat.json -ItemCount 10000 -Seconds 90
```

结果（同一台 Windows Server 2022 VM、同一脚本、同样 10000 条种子数据和 90 秒窗口）：

| 轮次 | 90 秒进程 CPU |
| --- | ---: |
| 优化前 | 26953.125 ms |
| 优化后 | 4671.875 ms |
| 优化后复测 | 6093.750 ms |

隐藏批量索引 CPU 降低约 77%–83%，远超复测噪声。实现提交：`4d25366`。
