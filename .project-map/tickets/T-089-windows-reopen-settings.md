---
id: T-089
title: Windows 再打开一次 EnCopy 就弹设置；Ctrl+W 能关窗口
type: build
status: open
blocked_by: []
claimed_by:
supersedes:
issue: 122
---

## What to build

对齐 Mac 版 [T-086](T-086-reopen-settings.md)（提交 `f6eaea6`，PR #145，来自 [#122](https://github.com/a1024053774/EnCopy/issues/122)）：托盘图标被收进 Windows 11 的「隐藏的图标」里或被挤掉后，找不到设置；`Ctrl+W` 也关不掉 EnCopy 自己的窗口。

规则：

- EnCopy 已经在运行时，从开始菜单、资源管理器或再双击 `EnCopy.exe` 打开一次，不再起第二个实例，而是让正在运行的那份弹出设置窗口（单实例互斥名照旧按日常版 / 开发版分开）。
- 绳子打开时（`Alt+C` 后）按 `Ctrl+,` 收起绳子并打开设置。
- 设置、清理历史、「新东西」这些 EnCopy 自己带标题栏的窗口，按 `Ctrl+W` 关掉；无边框的面板（绳子、搜索框、拿在手上的那张）不受影响。
- 绳子打开时按 `Ctrl+W` 收起绳子，和 Esc 一样。

## Acceptance

- [ ] 本地检查：绳子打开时 `Ctrl+W` 收起绳子、`Ctrl+,` 打开设置；`Ctrl+Shift+W` 和不带 Ctrl 的 W 不算；`Ctrl+W` 关得掉带标题栏的窗口、碰不到无边框面板；第二次启动把「弹设置」交给已经在运行的那份后自己退出。检查在去掉这些行为的版本上失败。
- [ ] 真机：开发版运行时再启动一次开发版，设置窗口弹出、任务管理器里只有一个开发版进程；`Ctrl+W` 关掉它；`Alt+C` 后 `Ctrl+,` 打开设置；`Alt+C` 后 `Ctrl+W` 收起绳子。留截图。
- [ ] `windows/scripts/check.ps1` 全绿。

## Resolution
