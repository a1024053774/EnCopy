---
id: T-112
title: 篮子列表不再每次重算同样的行
type: build
status: open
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

待收尾。
