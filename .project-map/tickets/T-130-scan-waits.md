---
id: T-130
title: 核对长历史短词扫描的 SQLite 等待
type: research
status: closed
blocked_by: [T-126]
claimed_by: codex
supersedes:
---

## Question

6 轮分段追踪的最后一轮，空结果扫描一片墙钟 140.28 ms，线程 CPU 1.76 ms。最久间隔在 SQLite 取行。系统抢占或等待读页都有可能。比较同库默认页缓存和有限额的页缓存，交替顺序，记录短词命中和无匹配的缺页、总时长、最长片段和驻留代价。只有能降低超预算尖峰且内存代价可接受才调整默认值。不改 schema、事务和锁策略。由 codex 测合成库，结果不相同就停止。证据留在 evidence/T-130。

## Resolution

2026-12-13，暂不加大默认缓存。5 万条合成记录交替三轮。默认约 8.35 MiB，每次约 4.5 万次 SQLite 页缓存未命中。调至约 16.57 MiB 后降到 661–2,617 次。两组每 32 条最大间隔均未达到 50 ms，不能证明额外内存解决了交互尖峰。SQLite 页缓存未命中不等于物理磁盘读取。保留[对照](../reviews/T-126/cache.log)和[六轮追踪](../reviews/T-126/trace.log)。后续要区分调度、页等待与系统 I/O，需要同时采样线程状态和系统活动。
