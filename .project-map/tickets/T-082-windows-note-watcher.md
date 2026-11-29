---
id: T-082
title: Windows 笔记文件被外部编辑后即时刷新卡片与索引
type: build
status: open
blocked_by: []
claimed_by:
supersedes:
---

## What to build

对照 Mac 版 `Sources/EnCopy/NoteSheet.swift` 的 `NoteWatcher`：Windows 版目前把文本/代码/链接放在自己的 `Notes` 文件夹，用户可以用「打开」在外部编辑器改它，但改完没有监听，绳上卡片、快速查看和搜索索引不会即时更新。补齐与 Mac 一致的目录监听与防抖刷新：外部修改、重命名、删除笔记后，卡片标题/正文/代码/Markdown 判断和全文索引跟着刷新；正在绳上或篮子里的项目不丢选中状态。

## Acceptance

- [ ] 本地检查：模拟外部修改 `.txt` / `.md` 笔记，300–500ms 防抖后 `Note.Load`、绳子数据和搜索索引看到新内容；删除后按缺失/取下规则处理。
- [ ] 真机：用记事本打开一件文字笔记，改标题保存，绳上卡片和搜索结果不用重启就更新。留截图。
- [ ] `windows/scripts/check.ps1` 全绿。

## Resolution
