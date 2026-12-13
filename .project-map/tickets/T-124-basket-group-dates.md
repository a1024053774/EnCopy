---
id: T-124
title: 篮子分组不再逐行重算日期
type: build
status: closed
blocked_by: [T-123]
claimed_by: devin
supersedes:
---

## What to build

篮子列表分组时，`Today`/`Yesterday`/`This week` 的当天起点现在每一行都重新算一次，老行的月份也每一行都重新格式化。改成一次分组只算一次当天起点，并缓存本次分组里的月份标题。分组标题、顺序、行内容和跨午夜行为完全不变；这是缩短首屏之后补齐阶段的同步阻塞，不改变渐进加载本身。

## Acceptance

- [x] 改前证据：50,000 件合成历史的 `open basket list complete` 成本留在工单。
- [x] 新增边界检查先在改前失败、改后通过：同一个当天起点下今天、昨天、本周和月份的标题与原来一致。
- [x] 改后 50,000 件合成历史的 `open basket list complete` 比 T-124 基线降至少 15%；OUT 最终内容逐行相同。
- [x] `scripts/check.sh` 通过。

## Resolution

完成。

- 基线：`evidence/T-123/db-new-50000.txt` 中 50,000 件 `open basket list complete` 中位 410.0 ms、最大 418.1 ms。
- red：`evidence/T-124/check-red.log`/`check-red.status`，新增检查在实现前编译失败，因为共享当天起点的 `Line.basketTitle(_:startOfDay:monthTitle:)` 尚不存在。
- green：`evidence/T-124/check-green.log`/`check-green.status`，620 checks passed。边界检查覆盖当天起点、昨天前一秒、六天前和一周以前。
- 改后：`evidence/T-124/db-new-50000.txt` 中 `open basket list complete` 中位 306.8 ms、最大 313.7 ms，比 410.0 ms 基线低 25.2%；`type in basket performance complete` 也从 447.5 ms 到 399.2 ms。OUT 与基线逐行相同：`evidence/T-121/out-main-50000.txt` 与 `evidence/T-124/out-new-50000.txt` 的 `cmp` 结果为 0。
- 行为不变：一次分组只算一次当天起点，月份标题按年月缓存；标题、顺序和行内容不变。补齐仍在首屏之后发生，只是把同步补齐本身做短。
