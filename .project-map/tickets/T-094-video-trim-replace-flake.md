---
id: T-094
title: Windows 视频裁剪替换原文件偶发拒绝访问
type: build
status: in-progress
blocked_by: [T-091]
claimed_by: devin
supersedes:
---

## What to build

T-092 基线验证时发现 `VideoTrimBoundaryExportAndHiddenTemp` 在干净 Windows 上偶发失败：裁剪渲染已经完成后，`File.Move(tempPath, full, overwrite: true)` 抛 `UnauthorizedAccessException`，失败率约 2/5。用户真正裁剪录屏时会看到裁剪失败，且隐藏临时文件清理依赖异常路径。

修真实原因：WinRT `MediaClip`/`MediaComposition`/渲染管线可能在 `RenderToFileAsync` 返回后仍短暂持有源 MP4。替换原文件前必须确定释放输入资源；如果平台关闭句柄有短暂尾延迟，用有界重试等它落下，不能无限等，也不能吞掉失败。输出仍用同目录点开头隐藏临时文件，失败时清理，成功后恢复普通属性。

不放宽现有检查，不改用户可见的裁剪边界和结果。

## Acceptance

- [ ] 用隔离检查聚焦 `VideoTrimBoundaryExportAndHiddenTemp` 连续跑至少 10 次全绿；修复前保留失败证据。
- [ ] 全套 `windows/scripts/check.ps1` 全绿。
- [ ] 裁剪成功后时长和隐藏临时文件断言不变；失败路径不留下 `.trimming-*`。
- [ ] PR 说明根因、修复方式和有界重试的上限。

## Resolution

修复前证据：`evidence/T-093/check-before-pr.log` 中 `[FAIL] VideoTrimBoundaryExportAndHiddenTemp ... UnauthorizedAccessException`；同一版本聚焦跑 5 次，0/2/4 通过、1/3 失败（`evidence/T-093/video-focused-*.log`）。

实现：`VideoTrimExporter` 现在持有并释放 WinRT `StorageFile`、`MediaClip`、`MediaComposition`（按它们是否公开 `IDisposable` 做兼容关闭），生成纯色测试视频和读取时长路径也一起释放。渲染返回后替换原文件走有界重试：最多 20 次、每次间隔 50 ms（约 1 秒），只在 `IOException`/`UnauthorizedAccessException` 时等待平台句柄尾延迟，最后一次失败仍抛出；隐藏临时文件仍由原有 `finally` 清理。

验证：修复后 `evidence/T-094/video-focused-fixed-0.log` 到 `video-focused-fixed-9.log` 连续 10 次 `[PASS] VideoTrimBoundaryExportAndHiddenTemp`；全套检查 `evidence/T-094-fixbuild-check.log` 末尾 `[check] PASS`。
