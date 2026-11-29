---
id: T-076
title: Windows Alt+C 叫出来的绳子上悬停也放大
type: build
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-069](T-069-zoom-while-summoned.md)（提交 `724e960`）：开着「悬停时放大」时，不论绳子是顶边路过放下来的，还是 `Alt+C` 叫出来的，指针停在图片/截图卡片上都放大。搜索框拿到键盘不应被误判成「别的 EnCopy 窗口在前面」。篮子列表展开时不放大，避免盖住列表。

## Acceptance

- [x] 真机：`Alt+C` 叫出绳子，指针停在截图上放大出现；Esc 收起后再叫出仍放大。留截图。
- [x] 真机：顶边路过放下来的绳子，悬停放大照旧。
- [x] 真机：篮子列表展开时悬停不放大。
- [x] 本地检查覆盖 summon/hover/basket 三种状态的放大许可判断。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

2026-11-29 完成。实现侧把放大许可集中为 `HoverZoomController.CanOpen(isSummoned, zoomOnHoverEnabled, interactionHoldActive, basketOpen)`，`LinePanel` 轮询只走这一个判断：只有绳子处于交互 summon 状态、设置打开、没有拿在手上/长按交互且篮子未展开时才允许悬停放大。这样 `Alt+C` 叫出来的绳子与顶边放下来的绳子走同一路径，搜索框键盘焦点不会被当成“别的 EnCopy 窗口”。

契约补在 `HeldZoomDragAndTakeDownNeighbours`：分别覆盖 summoned、未 summon、设置关闭、交互 hold、篮子展开五种许可状态。`windows/scripts/check.ps1` 全绿（`evidence/T-076/check-final.log`）。

真机走查：`Alt+C` 叫出绳子后图片卡悬停约 350ms 出现放大卡（`zoom-summoned.png`）；Esc 后再次叫出仍出现（`zoom-resummoned.png`）；从顶边放下也出现（`zoom-topedge.png`）； overflow 数据下按 ↓ 打开篮子 18 件，悬停绳上卡片没有放大窗，避免盖列表（`basket-open-overflow.png`、`basket-no-zoom-overflow.png`）。
