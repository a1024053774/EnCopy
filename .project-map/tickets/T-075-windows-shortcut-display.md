---
id: T-075
title: Windows 改完快捷键，设置里马上显示新的
type: build
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-068](T-068-shortcut-display.md)（提交 `9df9e79`）：Windows 设置「通用」页点「更改快捷键…」并录完新快捷键后，「快捷键」那一行立即显示新的快捷键；按删除键移除时显示「无」；Esc 取消或新快捷键被占用时，显示仍然生效的那个。不要在关闭设置重开之后才刷新。

## Acceptance

- [x] 真机：开发版设置里把 `Alt+C` 改成另一个快捷键，录完后该行立刻显示新的；新快捷键能叫出绳子。留截图。
- [x] 真机：再改回 `Alt+C`，显示跟着变回来。
- [x] 本地检查覆盖录制完成/取消/失败后设置显示状态刷新的逻辑。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

2026-11-29 验收完成。现有实现已经满足行为：`SettingsWindow` 的「更改快捷键…」把 `Rebuild` 作为录制结束回调交给 `App.OpenShortcutRecorder`，提交或删除快捷键后立即重建设置页，取消/占用失败则恢复录制前快捷键并仍刷新当前生效值；无需重开设置。

本轮补齐行为契约：在 `ShortcutRecorderAndPersistence` 中真实点击设置页按钮，确认录制流程收到刷新回调；模拟提交、删除、取消后分别断言界面立即显示 `Ctrl+Shift+空格`、`无` 与保持当前生效值。`windows/scripts/check.ps1` 全绿（`evidence/T-075/check-final.log`）。

真机走查：开发版设置页录为 `Ctrl+Shift+空格` 后立即显示；该快捷键能呼出绳子；改回 `Alt+C` 后立即显示；重新打开录制框按 Esc 取消后仍为 `Alt+C`。证据在 `evidence/T-075/`（`settings-after-change.png`、`uia-hotkey.txt`、`uia-after-revert.txt`、`uia-after-cancel.txt`）。
