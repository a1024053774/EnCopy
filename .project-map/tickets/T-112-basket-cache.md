---
id: T-112
title: 篮子列表不再每次重算同样的行
type: build
status: closed
blocked_by: [T-111]
claimed_by: devin
supersedes:
---

## What to build

T-111 之后重新采样。`NSDataDetector` 不再每个候选新建；篮子列表的行在历史没变、绳上集合没变时复用。任何相关历史变化都要让缓存作废：新复制、清理、放回、过期、识图结果到达、外部改动笔记。不能只为达标把打开或输入改成异步。

## Acceptance

- [ ] 10,000 件合成历史：open basket list 和 type in basket 都比 T-108 基线降至少 60%；达不到就标 INCOMPLETE。
- [ ] 同样数据改前改后的 `OUT` 逐行相同。
- [ ] 缓存在新复制、清理/放回和识图结果到达后作废，有检查。
- [ ] `scripts/check.sh` 通过。

## Resolution

完成。`History.revision` 在每次成功写入后递增；篮子行、文字和类型按 `revision + 绳上路径集合` 缓存。每次打开/输入仍检查文件是否存在，搜索结果和绳上行仍当次计算；新复制、删除/放回、识图写回等历史写入都会失效。没有改成异步。

`scripts/check.sh` 558 项通过；缓存复用/失效有检查，改前编译失败证据 `evidence/T-112/check-red.log`。同一批 10,000 件合成历史 OUT 与基线逐行相同。中位数：open basket 576.6→67.2 ms（-88%），type a 750.6→101.6 ms（-86%），type 发票 489.8→49.5 ms（-90%），type performance 482.8→52.5 ms（-89%）。证据 `evidence/T-112/db-10000.txt`、`out-10000.txt`。未做真机走查。
