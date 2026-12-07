---
id: T-114
title: 三项热点先测量，超过门槛才改
type: build
status: open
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

待收尾。
