---
id: T-076
title: Windows Alt+C 叫出来的绳子上悬停也放大
type: build
status: open
blocked_by: []
claimed_by:
supersedes:
---

## What to build

对齐 Mac 版 [T-069](T-069-zoom-while-summoned.md)（提交 `724e960`）：开着「悬停时放大」时，不论绳子是顶边路过放下来的，还是 `Alt+C` 叫出来的，指针停在图片/截图卡片上都放大。搜索框拿到键盘不应被误判成「别的 EnCopy 窗口在前面」。篮子列表展开时不放大，避免盖住列表。

## Acceptance

- [ ] 真机：`Alt+C` 叫出绳子，指针停在截图上放大出现；Esc 收起后再叫出仍放大。留截图。
- [ ] 真机：顶边路过放下来的绳子，悬停放大照旧。
- [ ] 真机：篮子列表展开时悬停不放大。
- [ ] 本地检查覆盖 summon/hover/basket 三种状态的放大许可判断。
- [ ] `windows/scripts/check.ps1` 全绿。

## Resolution
