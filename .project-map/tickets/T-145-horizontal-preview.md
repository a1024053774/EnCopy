---
id: T-145
title: Mac 快速查看左右浏览保留贴回目标
type: build
status: open
blocked_by: [T-142]
claimed_by: codex
supersedes:
---

## What to build

T-143 在 Windows 上复现 ←→ 单纯浏览改变原贴回目标。复查 Mac 同一路径。恢复原有 ←→ 浏览语义，允许 ↑↓ 从当前预览位置继续选文件。保留按需读取和原生快速查看，不改变搜索、贴回和存储。

## Acceptance

- [ ] ←→ 连续浏览图片、笔记、文件叠时，关闭后仍选中原件。随后按 ↑↓ 才同步文件选择。每次重新打开从选中件开始。
- [ ] 用旧实现反证。记录定向、全套检查、真机预览、回到原应用和缓存核对。
