---
id: T-080
title: Windows 纸以外主题里文件卡写文件名
type: build
status: open
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-073](T-073-themed-file-card.md)（提交 `d32baa2`）：纸以外的主题里，文件卡不写 EnCopy 自己清单文件的名字，而写一个文件时的文件名和所在文件夹；一次复制多个文件时写「N 个文件」和前几个名字；文件挪走后使用清单里记的名字。不是文件清单的普通文件照旧写自己的名字。

## Acceptance

- [x] 本地检查：单文件清单显示文件名、文件夹和正确图标；三个文件显示「3 files/3 个文件」和前几个名字；非清单文件照旧。检查在旧写法上失败。
- [x] 真机：像素或圣诞季主题下复制一个文件和一次复制三个文件，卡片分别写文件名和「3 个文件」。留截图。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

2026-11-29，devin。

### 做了什么

- `FileList.Summarize` 单文件清单的 footer 改成所在文件夹名，不再写完整路径；图标目标取第一个仍存在的复制目标，全部移走时回退到清单自身。
- 纸以外主题共用的文件夹卡（`BuildManilaContent`）改用清单摘要取图标；多文件清单也显示第一个文件的真实图标，不再只显示数量徽标。
- 文件全部移走后卡片仍显示清单里记下的文件名/前几个名字；灰化、禁止贴出和 Quick Look 的「已移走」状态不变。
- 非清单普通文件仍按原逻辑写自己的名字和所在文件夹。

### 红灯证据

先加入 `ThemedFileCardNamesAndIcons` 契约测试，不改实现。聚焦运行失败：

`Single-file themed card footer is the containing folder name, got 'C:\Users\10240\AppData\Local\Temp\...\HolidayFolder'`

同一测试还覆盖三文件清单的数量与前几个名字、多文件真实图标、全部移走后仍用清单记名、非清单普通文件照旧。

### 绿灯证据

- 聚焦：`[PASS] ThemedFileCardNamesAndIcons`。
- 全量：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 输出 `[check] PASS`，29 项检查全过；日志 `evidence/T-080-check.log`。

### 真机走查

走查状态写入 `evidence/T-080/walk-state.json`：日常版走查前在跑，先退出；开发版首次引导取消「登录时打开」再点「好」。为验收把开发版测试设置切成像素主题后重启开发版。

1. 用 `walk.exe clip-set-files` 复制 `evidence/T-080/fixtures/HolidayFolder/alpha one.txt`，按 `Alt+C` 呼出绳子。截图显示像素主题文件卡使用真实文件图标，标题是 `alpha one.txt`，下面是 `HolidayFolder`：`evidence/T-080/single-file-pixel.png`，细节 `single-file-pixel-crop.png`。
2. 再一次复制 `alpha one.txt`、`beta two.pdf`、`gamma three.csv`。截图显示新卡使用真实文件图标，标题是 `3 个文件`，下面写前几个名字：`evidence/T-080/three-files-pixel.png`，细节 `three-files-pixel-crop.png`。
3. 发键前后确认前台，`walk.exe mods` 均为 `ModsDown=0 (clean)`；走查结束关闭绳子。日常版在收尾后恢复运行。

工具：`evidence/tools/walk.exe` 的 `clip-set-files/key/shot/fg/mods/uia/click`。源码在 `evidence/tools/walk-src`，可按原方式用 .NET 10 重建。
