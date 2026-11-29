---
id: T-077
title: Windows 搜索框里光标不在末尾时 ← → 移光标
type: build
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-070](T-070-search-caret.md)（提交 `becec6e`）：`Alt+C` 后打字搜索，光标在末尾（空搜索时总在末尾）时 ← → 照旧挑件；光标不在末尾时 ← → 只移动光标，→ 回到末尾后再挑件。Mac 的 `⌥←` / `⌘←` 在 Windows 对应 `Ctrl+←` / `Home`。篮子列表里 ← → 跳组遵守同一条规则。

## Acceptance

- [x] 本地检查：光标在字中间时 ← → 不挑件；回到末尾后 → 挑件；↓ 照旧开篮子列表；检查在去掉这条规则的版本上失败。
- [x] 真机：打字后 ← → 挑件；`Ctrl+←` 或点进字中间后 ← → 移光标并能插字；→ 回到末尾后再按 → 挑件。留截图。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

2026-11-29 验收完成。现有路由已经满足行为，本轮把规则锁进契约：`LineKeyRouter` 在搜索框非空且光标不在末尾/有选区时让 ←/→ 归 WPF TextBox；`Ctrl+←` 与 `Home` 不进入卡片/组跳转路由；光标回到末尾后 → 恢复挑件；篮子打开时同一条规则也优先于左右跳组。`windows/scripts/check.ps1` 全绿（`evidence/T-077/check-final.log`）。

真机走查：输入 `T077` 后按 →，卡片选中移到中间项（`arrow-at-end.png`）；`Ctrl+←` 后输入 `X`，复制搜索框内容实测为 `XT077`（`query-after-ctrlleft2.txt`），证明按键用于移动光标而不是挑件；`Ctrl+→` 回到末尾后再按 → 恢复选中卡片（`arrow-after-return-end.png`）。本机 walk 工具尚无 Home 键 token，未把 Home 单列为真机证据；契约已覆盖其让渡。
