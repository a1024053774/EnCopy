---
id: T-122
title: 篮子搜索先出首屏，总数后台补齐
type: build
status: closed
blocked_by: [T-121]
claimed_by: devin
supersedes:
---

## What to build

长历史的篮子列表已经打开时，输入短搜索词先按 recency 顺序找出足够首屏展示的最新一批匹配并立刻显示；完整匹配、分组和种类计数随后按代际失效规则补齐。补齐期间 UI 不用假数字充当精确结果。继续输入、切 Tab、关闭或重开都让未完成的旧结果失效。小历史、长搜索词和种类筛选维持原来的同步完整行为。

## Acceptance

- [x] 改前证据：50,000 件合成历史的 `type in basket a` 成本留在工单。
- [x] 新增检查先在改前失败、改后通过：长历史篮子里输入短词后先只有首屏批次并处于补齐状态，跑过主循环后完整列表、总数和种类计数与同步答案一致。
- [x] 代际失效有检查：补齐未完成时继续输入或关闭列表，旧补齐不写回。
- [x] 改后 50,000 件合成历史的 `type in basket a` 首屏成本比 T-122 基线降至少 80%，同时记录完整补齐成本；OUT 最终内容逐行相同。
- [x] `scripts/check.sh` 通过。

## Resolution

完成。

- 基线：`evidence/T-121/db-main-50000.txt` 中 50,000 件 `type in basket a` 中位 648.1 ms、最大 1253.0 ms。
- red：`evidence/T-122/check-red.log`/`check-red.status`，新增检查在实现前停在「A short search in a long basket starts filling beyond its first screen」。
- green：`evidence/T-122/check-green.log`/`check-green.status`，608 checks passed。
- 改后：`evidence/T-122/db-new-50000.txt` 中 `type in basket a first screen` 中位 3.5 ms、最大 4.6 ms，比 648.1 ms 基线低 99.5%；`发票` 首屏中位 4.9 ms。完整补齐 `a` 中位 762.9 ms，其中包含 150 ms 的输入合并等待；长词 `performance` 仍走原来的同步 FTS 路径。
- OUT 与改前逐行相同：`evidence/T-121/out-main-50000.txt` 与 `evidence/T-122/out-new-50000.txt` 的 `cmp` 结果为 0。
- 行为边界：只在长历史、篮子打开、无种类筛选且所有搜索词都短于 3 个 Unicode scalar 时先出首屏；小历史、长词和种类筛选仍同步完整加载。补齐期间所有种类计数显示省略号；继续输入、关闭或重开都会让旧补齐失效。
