---
id: T-083
title: 研究 Windows 截图飞向绳子的起点能否还原
type: research
status: open
blocked_by: []
claimed_by:
supersedes:
---

## What to build

对照 Mac 版 `Sources/EnCopy/CaptureFlight.swift`：Mac 从截图文件的元数据读出框选区域，截图能从这个区域缩小飞向绳上卡片。Windows 版已有 `FlightOverlay` 的贴出飞行、取下坠落与 Held 飞回，但截图上绳时没有同样的起飞动画；`Win+Shift+S` / 截图工具写出的 PNG 通常不记录框选屏幕坐标。研究 Windows 11 截图工具、剪贴板、文件元数据、UIA/WinRT 是否有可靠来源能还原截图区域；有可实现来源则开 build 票，没有则记录平台边界并关闭。

## Resolution
