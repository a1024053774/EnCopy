---
id: T-086
title: 再打开一次 EnCopy 就弹设置；⌘W 能关窗口
type: build
status: closed
blocked_by: []
claimed_by:
supersedes:
issue: 122
---

## What to build

[#122](https://github.com/a1024053774/EnCopy/issues/122)：菜单栏图标多了，EnCopy 的图标被挤出去或被刘海挡住，就找不到设置了；另外 ⌘W 关不掉窗口。

用户 2026-11-29 定的规则：

- EnCopy 已经在运行时，从访达、聚焦或启动台再打开一次 EnCopy，就弹出设置窗口。
- 绳子打开时（⌥C 后）按 ⌘, 收起绳子并打开设置，和菜单里「设置…」标的键一样。
- 设置、清理历史、「新东西」这些 EnCopy 自己带标题栏的窗口，按 ⌘W 关掉。
- 绳子打开时按 ⌘W 收起绳子，和 Esc 一样。

## Acceptance

- [x] 本地检查：绳子打开时 ⌘W 收起绳子、⌘, 打开设置；⌘W 关得掉带关闭按钮的窗口，碰不到没有关闭按钮的面板，⇧⌘W 和不带 ⌘ 的 W 不算。检查在去掉这些键的版本上失败。
- [x] 真机：开发版运行时再 `open` 一次，设置窗口弹出来；⌘W 关掉它；⌥C 后 ⌘, 打开设置；⌥C 后 ⌘W 收起绳子。留截图。
- [x] 本地检查通过。

## Resolution

2026-11-29。`AppDelegate.applicationShouldHandleReopen` 打开设置；搜索框把 ⌘W 当 Esc、⌘, 收起绳子打开设置；一个本地按键监视器让 ⌘W 关掉带关闭按钮的窗口（`CommandW.closes`），无边框面板不碰。

- 本地检查：新加 6 条（⌘W 收起绳子、⌘, 打开设置、⇧⌘W 和不带 ⌘ 的 W 不拿；⌘W 关有关闭按钮的窗口、不碰面板、没有窗口时不动）。`scripts/check.sh`：495 checks passed。去掉 ⌘W 的改坏版本在「⌘W while the line is down tucks it away」上失败。
- 真机（开发版，内建屏）：开发版运行时再 `open` 一次，设置窗口弹出（`evidence/T-086/w-01-reopen-settings.png`），⌘W 后窗口没了；⌥C 后 ⌘, 收起绳子并打开设置（`w-02-cmd-comma-settings.png`），⌘W 关掉；⌥C 后 ⌘W，搜索框和绳子都收起（`w-03-line-down.png`、`w-04-after-cmd-w.png`）。
- 提交 f6eaea6，PR #145 合并为 e86b469。
