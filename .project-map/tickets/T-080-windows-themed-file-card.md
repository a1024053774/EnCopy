---
id: T-080
title: Windows 纸以外主题里文件卡写文件名
type: build
status: open
blocked_by: []
claimed_by:
supersedes:
---

## What to build

对齐 Mac 版 [T-073](T-073-themed-file-card.md)（提交 `d32baa2`）：纸以外的主题里，文件卡不写 EnCopy 自己清单文件的名字，而写一个文件时的文件名和所在文件夹；一次复制多个文件时写「N 个文件」和前几个名字；文件挪走后使用清单里记的名字。不是文件清单的普通文件照旧写自己的名字。

## Acceptance

- [ ] 本地检查：单文件清单显示文件名、文件夹和正确图标；三个文件显示「3 files/3 个文件」和前几个名字；非清单文件照旧。检查在旧写法上失败。
- [ ] 真机：像素或圣诞季主题下复制一个文件和一次复制三个文件，卡片分别写文件名和「3 个文件」。留截图。
- [ ] `windows/scripts/check.ps1` 全绿。

## Resolution
