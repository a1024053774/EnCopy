---
id: T-086
title: 再打开一次 EnCopy 就弹设置；⌘W 能关窗口
type: build
status: open
blocked_by: []
claimed_by: claude-2026-11-29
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

- [ ] 本地检查：绳子打开时 ⌘W 收起绳子、⌘, 打开设置；⌘W 关得掉带关闭按钮的窗口，碰不到没有关闭按钮的面板，⇧⌘W 和不带 ⌘ 的 W 不算。检查在去掉这些键的版本上失败。
- [ ] 真机：开发版运行时再 `open` 一次，设置窗口弹出来；⌘W 关掉它；⌥C 后 ⌘, 打开设置；⌥C 后 ⌘W 收起绳子。留截图。
- [ ] 本地检查通过。

## Resolution
