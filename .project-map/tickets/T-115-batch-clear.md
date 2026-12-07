---
id: T-115
title: 清理 500 行不再逐行查文字和逐行开事务
type: build
status: closed
blocked_by: [T-114]
claimed_by: devin
supersedes:
---

## What to build

T-114 量出 10,000 行里一次清 500 行要约 1.0 秒，在主线程超过 50 ms。清理时每行一次 `words(of:)`、每行一个删除事务。批量取文字；移动文件后先写 batch manifest，再在一个 SQLite 事务里删除本批行。中途失败不能丢文件，也不能丢记录。

## Acceptance

- [ ] 批量删除有检查；检查在改前失败、改后通过。
- [ ] 同样 10,000 行清 500 行比 T-114 的 1033.6 ms 降至少 50%。
- [ ] 清理/放回现有检查不改不删，`scripts/check.sh` 通过。

## Resolution

完成。清理预览/执行批量取 `keptWords()`；成功移动的文件先写 `batch.json`，manifest 写成功后才用一个 SQLite 事务删除本批历史行。manifest 写失败时行不删并返回 nil，不会文件和记录都丢。

新增批量删除检查改前编译失败（`evidence/T-115/check-red.log`），改后 `scripts/check.sh` 561 项通过。同一虚拟机同一 harness：10,000 行清 500 行 1033.6→217.0 ms，降 79%。证据 `evidence/T-115/hotspots.txt`。未做真机走查。
