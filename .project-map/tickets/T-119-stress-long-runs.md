---
id: T-119
title: 压力与长时间运行测量
type: build
status: closed
blocked_by: [T-118]
claimed_by: devin
supersedes:
---

## What to build

全部用合成数据、隔离 home 和私有剪贴板：

1. 固定种子生成 500 组随机操作序列，每组几十步，混合复制、挂上、掉落、清理、放回、编辑备注、改保留时间、搜索、Tab；每步后篮子缓存算出的分组、计数和类型计数必须与不用缓存重算完全一致。
2. 10k 和 50k 条历史各跑 `scripts/perf.sh db`，与 T-108 before 数据并排放。
3. 每个主题收起 10 分钟记 CPU，圣诞主题单独列出。
4. 200 张合成图识图压力，第 50 张永远不返回；确认后面 150 张全部识别、无残留 `--encopy-ocr`、RSS 不一直上涨，并每分钟记 RSS。
5. 一次清理 5000 行再整批放回，数量、文字、类型保留，「最近清掉」无孤儿文件。
6. 合成旧结构数据库迁移：有带字图片、空白图片、文件、文件列表、录屏；第一次只补该补的，第二次不补。

## Acceptance

- [x] 每一项命令、结果和证据文件名写进工单。
- [x] 发现的问题有 red/green 证据并修复。
- [x] `scripts/check.sh` 通过。

## Resolution

完成。全部测量只在这台虚拟机上用合成数据、隔离 home 和私有剪贴板；没有碰真实数据。

## 发现并修复的问题

旧结构数据库里的普通文件（例如 PDF）没有 `ocr_modified`，迁移后会被 `unreadImages()` 当成待识图图片；它们不是图片，永远不会得到识图完成标记，所以每次启动都会重复排队。`unreadImages()` 现在排除 `isFile` 的普通文件；文件列表、录屏和文字本来就已经排除。

- red：`evidence/T-119/migrate-red.log`，第一次启动后仍剩 1 个 unread（`Old manual.pdf`）；`evidence/T-119/check-red.log` 失败在「Old documents are not waiting for picture recognition」。
- green：`evidence/T-119/migrate-green.log`，第一次只补 `Old blank.png`，第一次后 unread 为 0，第二次识别调用为 0；`evidence/T-119/check-green.log`，583 checks passed。

## 命令、结果和证据

### 篮子缓存不变量

命令：`scripts/perf.sh stress-cache`，证据 `evidence/T-119/stress-cache.log`。

固定种子 `0x5eed5eed5eed5eed`，500 组序列 × 24 步，混合复制文字/文件、挂上、掉落、清理、放回、编辑备注、改保留时间、搜索和 Tab。每步比较缓存结果与清掉缓存重算结果，12000 次分组、计数、匹配数和类型计数全部相同。

### 10k / 50k 规模

命令：`OUT=/Users/devin/repos/EnCopy/evidence/T-119/out-10000.txt scripts/perf.sh db 10000`、`OUT=/Users/devin/repos/EnCopy/evidence/T-119/out-50000.txt scripts/perf.sh db 50000`。时间结果在 `evidence/T-119/db-10000.log`、`db-50000.log`，并排表在 `evidence/T-119/db-comparison.md`。两个 `out-*.txt` 和 T-108 的 before 输出逐字节相同（同种子、同结果）。

10000 条，median / max ms：

| 测量 | before | after |
| --- | ---: | ---: |
| come down: countBasket | 116.3 / 129.7 | 0.0 / 0.0 |
| search a | 114.9 / 129.5 | 6.3 / 7.0 |
| search 发票 | 58.1 / 63.7 | 5.2 / 7.8 |
| search performance | 62.1 / 71.2 | 9.4 / 11.5 |
| search zxqv | 0.0 / 0.0 | 0.0 / 0.0 |
| open basket list | 576.6 / 644.3 | 84.2 / 110.6 |
| type in basket a | 750.6 / 776.8 | 112.9 / 117.2 |
| type in basket 发票 | 489.8 / 556.3 | 56.4 / 63.2 |
| type in basket performance | 482.8 / 512.7 | 56.9 / 70.3 |
| cleanup preview, >30 days | 161.7 / 188.4 | 55.0 / 58.9 |
| cleanup preview, >30 days + text | 480.1 / 560.5 | 257.2 / 273.5 |

50000 条，median / max ms：

| 测量 | before | after |
| --- | ---: | ---: |
| come down: countBasket | 554.0 / 582.3 | 0.0 / 0.0 |
| search a | 620.1 / 662.2 | 74.5 / 92.8 |
| search 发票 | 279.8 / 311.6 | 34.1 / 59.2 |
| search performance | 316.2 / 335.2 | 60.7 / 83.8 |
| search zxqv | 0.0 / 0.0 | 0.0 / 0.0 |
| open basket list | 3176.6 / 3360.0 | 431.6 / 444.9 |
| type in basket a | 3957.8 / 4063.8 | 621.6 / 625.9 |
| type in basket 发票 | 2376.4 / 2488.4 | 277.9 / 299.3 |
| type in basket performance | 2399.1 / 2402.9 | 285.0 / 296.6 |
| cleanup preview, >30 days | 777.4 / 850.9 | 303.0 / 308.8 |
| cleanup preview, >30 days + text | 2238.8 / 2417.1 | 1211.3 / 1233.6 |

### 每个主题收起 10 分钟

命令：每个主题分别 `scripts/perf.sh idle <theme> 600`，证据 `evidence/T-119/idle-<theme>.log`。窗口最终不可见。

| 主题 | 600 秒 CPU | CPU 占比 |
| --- | ---: | ---: |
| paper | 0.005 s | 0.001% |
| pixel | 0.005 s | 0.001% |
| skeuo | 0.005 s | 0.001% |
| minimal | 0.005 s | 0.001% |
| neon | 0.005 s | 0.001% |
| washi | 0.005 s | 0.001% |
| christmas | 0.005 s | 0.001% |

### 识图压力

命令：`scripts/perf.sh stress-ocr`，证据 `evidence/T-119/stress-ocr.log`。

200 张合成文字图，第 50 张注入为永不返回。结果：正常图片识别 199/199，卡住图后面的图片识别 150/150，卡住图没有答案，结束时残留 `--encopy-ocr` 进程 0。识别在 204 秒完成，随后继续观察 3 分钟，总 wall 384.7 秒。

RSS 每分钟：325599232、326238208、326270976、326451200、242499584、242499584、242499584 bytes。识图结果填入索引时有小幅增长；完成后 RSS 回落并在第 4、5、6 分钟保持完全相同，不是一直上涨。

### 清理 5000 行再整批放回

命令：`scripts/perf.sh clear5000`，证据 `evidence/T-119/clear5000.log`。

结果：清掉 5000、放回 5000；文字完全相同，类型完全相同，批次目录孤儿文件 0，「Recently Cleared」目录剩余项 0。wall：清理 0.94 s、放回 16.06 s，总 CPU 7.21 s。

### 旧数据库迁移

命令：`scripts/perf.sh migrate-stress`，证据 `evidence/T-119/migrate-green.log`。

合成旧表里有带字图片、空白图片、普通 PDF、文件列表和录屏。第一次启动只调用识别 `Old blank.png`，之后 unread 为 0；第二次启动识别调用为 0。

### 本地检查

命令：`scripts/check.sh`，证据 `evidence/T-119/check-green.log`：583 checks passed。

