---
id: T-077
title: Windows 搜索框里光标不在末尾时 ← → 移光标
type: build
status: open
blocked_by: []
claimed_by:
supersedes:
---

## What to build

对齐 Mac 版 [T-070](T-070-search-caret.md)（提交 `becec6e`）：`Alt+C` 后打字搜索，光标在末尾（空搜索时总在末尾）时 ← → 照旧挑件；光标不在末尾时 ← → 只移动光标，→ 回到末尾后再挑件。Mac 的 `⌥←` / `⌘←` 在 Windows 对应 `Ctrl+←` / `Home`。篮子列表里 ← → 跳组遵守同一条规则。

## Acceptance

- [ ] 本地检查：光标在字中间时 ← → 不挑件；回到末尾后 → 挑件；↓ 照旧开篮子列表；检查在去掉这条规则的版本上失败。
- [ ] 真机：打字后 ← → 挑件；`Ctrl+←` 或点进字中间后 ← → 移光标并能插字；→ 回到末尾后再按 → 挑件。留截图。
- [ ] `windows/scripts/check.ps1` 全绿。

## Resolution
