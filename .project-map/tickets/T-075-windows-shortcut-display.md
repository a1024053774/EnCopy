---
id: T-075
title: Windows 改完快捷键，设置里马上显示新的
type: build
status: open
blocked_by: []
claimed_by:
supersedes:
---

## What to build

对齐 Mac 版 [T-068](T-068-shortcut-display.md)（提交 `9df9e79`）：Windows 设置「通用」页点「更改快捷键…」并录完新快捷键后，「快捷键」那一行立即显示新的快捷键；按删除键移除时显示「无」；Esc 取消或新快捷键被占用时，显示仍然生效的那个。不要在关闭设置重开之后才刷新。

## Acceptance

- [ ] 真机：开发版设置里把 `Alt+C` 改成另一个快捷键，录完后该行立刻显示新的；新快捷键能叫出绳子。留截图。
- [ ] 真机：再改回 `Alt+C`，显示跟着变回来。
- [ ] 本地检查覆盖录制完成/取消/失败后设置显示状态刷新的逻辑。
- [ ] `windows/scripts/check.ps1` 全绿。

## Resolution
