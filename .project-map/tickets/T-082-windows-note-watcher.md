---
id: T-082
title: Windows 笔记文件被外部编辑后即时刷新卡片与索引
type: build
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对照 Mac 版 `Sources/EnCopy/NoteSheet.swift` 的 `NoteWatcher`：Windows 版目前把文本/代码/链接放在自己的 `Notes` 文件夹，用户可以用「打开」在外部编辑器改它，但改完没有监听，绳上卡片、快速查看和搜索索引不会即时更新。补齐与 Mac 一致的目录监听与防抖刷新：外部修改、重命名、删除笔记后，卡片标题/正文/代码/Markdown 判断和全文索引跟着刷新；正在绳上或篮子里的项目不丢选中状态。

## Acceptance

- [x] 本地检查：模拟外部修改 `.txt` / `.md` 笔记，300–500ms 防抖后 `Note.Load`、绳子数据和搜索索引看到新内容；删除后按缺失/取下规则处理。
- [x] 真机：用记事本打开一件文字笔记，改标题保存，绳上卡片和搜索结果不用重启就更新。留截图。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

实现：`NoteWatcher` 监听开发版/日常版自己的 `Notes` 文件夹，创建、修改、重命名、删除和监听错误统一聚成一次变更，350ms 防抖后在 UI 线程刷新。刷新先把仍在磁盘上的文本、代码、链接笔记重新写入 `History`（只更新 hash、modified 与 FTS，不碰 used/app/ttl），再按原路径原位重载绳上的 `Note`；路径没变，所以选中、Pin、拿在手上和篮子分组状态不靠重建丢失。打开中的快速查看按路径替换 session 里的 Note 并重建预览；篮子里不在绳上的笔记同样重载，删除后篮子历史行一并清掉，正在看已删除纸条的快速查看会关闭。重命名按旧路径缺失处理，旧卡片与索引即时移除。

红灯证据：先写 `NotesExternalEditWatcherAndRefresh` 契约测试时编译失败，报没有 `NoteWatcher` 类型、`QuickLookSession` 没有 `ReplaceNote`；实现后该测试通过。测试覆盖 `.md` 改正文标题、`.txt` 改代码判断后 300–500ms 防抖刷新、删除后取下，以及快速查看同路径刷新。

本地检查：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 全绿，31 项 `[PASS]`，含 `NotesExternalEditWatcherAndRefresh`。

真机走查：先退出日常版并启动开发版；复制生成一件文字笔记，用记事本打开它在 `%LOCALAPPDATA%\EnCopy Dev\Notes` 下的文件，改成 `zzwatchlive` 并保存。保存后没有重启开发版：绳上卡片标题与正文立即变成 `zzwatchlive`，在绳子的搜索框输入 `zzwatchlive` 显示 `1 / 1`，说明全文索引也已重放。证据：`evidence/T-082/before-edit-line-crop.png`、`evidence/T-082/after-external-save-line-crop.png`、`evidence/T-082/search-zzwatchlive-unicode-crop.png`。走查用的记事本测试标签已关闭，用户原有 `WHEELINE 001` 未保存标签保持未触碰；修饰键检查干净。走查工具为 `evidence/tools/walk.exe`，源码在 `evidence/tools/walk-src`，可用 .NET 10 重建。

2026-11-29 后续修复：复审发现篮子打开且选中一件只在篮子里的笔记时，`LoadBasket` 每次重建行对象却仍保留旧的 `BasketPicked`；外部编辑后行内容已新，选中对象和后续动作仍可能读旧文本。先把篮子场景补进 `NotesExternalEditWatcherAndRefresh`，未修实现上聚焦检查按预期失败：`The picked basket note object refreshes instead of keeping stale text`。修复为每次重建篮子后按原路径换用新的行对象，路径消失才回退到第一件；测试里篮子有两行，选中非第一行，断言同一路径继续选中、`ResolveActiveBasketNote` 读到新文本。修复后同一聚焦检查 `[PASS]`，全量 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 输出 `[check] PASS`，31 项检查全过。

后续真机走查：退出日常版，开发版篮子里放两件受控文字笔记，选中非第一行 `T082BASKET01 rope item`；直接改写它在 `%LOCALAPPDATA%\EnCopy Dev\Notes` 下的 txt 文件为 `T082BASKET01 EDITED LIVE`。没有重启开发版，篮子行在原地变成新文字，橙色选中仍留在同一件上：`evidence/T-082/followup-basket-second-selected-crop.png`、`evidence/T-082/followup-basket-after-edit-crop.png`。随后在记事本 `Ctrl+N` 测试标签里按 ⏎ 贴出，贴进的是 `T082BASKET01 EDITED LIVE`：`evidence/T-082/followup-after-paste-crop.png`。贴完用 `Ctrl+Z` 撤掉并关闭测试标签，用户原有 `WHEELINE 001` 标签保持未触碰；修饰键检查干净。走查结束已清开发版并恢复日常版。
