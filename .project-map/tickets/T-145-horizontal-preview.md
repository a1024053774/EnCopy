---
id: T-145
title: Mac 快速查看左右浏览保留贴回目标
type: build
status: closed
blocked_by: [T-142]
claimed_by: codex
supersedes:
---

## What to build

T-143 在 Windows 上复现 ←→ 单纯浏览改变原贴回目标。复查 Mac 同一路径。恢复原有 ←→ 浏览语义，允许 ↑↓ 从当前预览位置继续选文件。保留按需读取和原生快速查看，不改变搜索、贴回和存储。

## Acceptance

- [x] ←→ 连续浏览图片、笔记、文件叠时，关闭后仍选中原件。随后按 ↑↓ 才同步文件选择。每次重新打开从选中件开始。
- [x] 用旧实现反证。记录定向、全套检查、真机预览、回到原应用和缓存核对。

## Resolution

T-143 的反例在 Mac 一样成立。预览图片后用 → 查看笔记，之前会把贴回目标改成这张笔记。现在保留独立的临时浏览位置，←→ 可以在笔记、图片和多文件之间连续看，↑↓ 从正在看的位置开始查找下一个文件并更新选择。再次打开时从选中件开始，关闭篮子后清掉临时位置。

- 在 0aa5d92 的 `checkBasketPreview` 增加相邻行检查，临时副本只跑该组。red.log 在横向浏览后选中图发生变化处失败。green.log 同组 30 项通过。继续进入文件叠并往下选第二个文件，再向左浏览，重开仍选第二个文件。
- `ENCOPY_CHECKS_SCREEN="EnCopy walk screen" scripts/check.sh` 通过 696 项。随后 `scripts/build-app.sh` 用固定本地签名生成开发版。定向脚本用临时 home、私有剪贴板测试，记录在本地 evidence/T-145。
- 真机用 `bash evidence/T-145/try.sh 1 walk1` 在临时显示器上呼出签名开发版。Paste Target 前台，⌥C、↓、空格，原生预览为 Paper.png。按 → 见 Neon.png，关闭后再按空格仍从 Paper.png 开始。继续 ↓ 进入第二张和文件叠，↑ 回上一张，空格和 Esc 收起。辅助功能树和截图见 walk1 的 ql1、horizontal、reopened、stack1、stack2、back。未改剪贴板。还原日常版，核对原库和开发数据，关闭虚拟屏，清理约 354 MiB 开发副本和缓存。随 T-144 从公开 DMG 安装。
