---
id: T-114
title: 三项热点先测量，超过门槛才改
type: build
status: closed
blocked_by: [T-113]
claimed_by: devin
supersedes:
---

## What to build

量三处只读过代码的路径：一张 8K 图复制时两遍 SHA-256；500 MB 图片后台缩图；10,000 行历史一次清 500 行。主线程超过 50 ms，或后台总时间明显可减半的，另开工单修；否则写下数字不改。测量只用合成数据。

## Acceptance

- [ ] 三项测量数字和命令写入证据/PR。
- [ ] 超过门槛的项目有后续工单；未超过的项目明确不改。
- [ ] `scripts/check.sh` 通过。

## Resolution

完成。`scripts/perf.sh hotspots`（合成数据、隔离 home）结果在 `evidence/T-114/hotspots.txt`：

| 测量 | 结果 | 处理 |
| --- | ---: | --- |
| 8K PNG（648,734 bytes）两遍 SHA-256 | 中位 0.4 ms | 低于 50 ms，不改 |
| 10,000 行一次清 500 行 | 1033.6 ms | 超过 50 ms，开 T-115 修 |
| 503,768,160 bytes 图片后台缩图 | wall 4889.3 ms，CPU 3946.3 ms | 主要是必然解码/编码；并行只降 wall 不降总 CPU，流式写只降内存不降总时间，未证明总时间可减半，不改 |

`scripts/check.sh` 560 项通过（`evidence/T-114/check-green.log`）。未做真机走查。
