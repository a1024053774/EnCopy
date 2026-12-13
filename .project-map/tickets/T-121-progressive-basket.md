---
id: T-121
title: 篮子列表先出首屏，其余后台补齐
type: build
status: closed
blocked_by: [T-120]
claimed_by: devin
supersedes:
---

## What to build

长历史下按 ↓ 打开篮子列表时，先同步算出足够首屏展示的最新一批行并立刻显示；完整列表、分组和种类计数随后按代际失效规则补齐。补齐期间 UI 不用假数字充当精确结果；小历史维持原来的同步完整行为。任何查询、种类筛选、绳上集合、历史版本或关闭/重开变化，都让未完成的补齐结果失效，不能把旧结果写回新状态。

## Acceptance

- [x] 改前证据：同一批 10,000 和 50,000 件合成历史的 `scripts/perf.sh db` 结果留在工单。
- [x] 新增检查先在改前失败、改后通过：超过门槛的历史打开篮子后先只有首屏批次并处于补齐状态，跑过主循环后完整分组、总数和种类计数与原先完全一致。
- [x] 代际失效有检查：补齐未完成时打字、改 Tab 或关闭列表，旧补齐不写回。
- [x] 改后 50,000 件合成历史的 open basket list 首屏成本比 T-121 基线降至少 80%，同时记录完整补齐成本；OUT 最终内容逐行相同。
- [x] `scripts/check.sh` 通过。

## Resolution

完成。

- 基线：`evidence/T-121/db-main-10000.txt` 中 10,000 件 `open basket list` 中位 67.6 ms；`evidence/T-121/db-main-50000.txt` 中 50,000 件中位 420.2 ms、最大 438.6 ms。
- red：`evidence/T-121/check-red.log`/`check-red.status`，新增检查在实现前因 `Line` 没有 `basketFilling` 编译失败，未通过。
- green：`evidence/T-121/check-green.log`/`check-green.status`，601 checks passed。前两次运行分别暴露迁移顺序和月底日期夹具问题，留在 `check-green-try1/try2`；最终运行通过。
- 50,000 件后：`evidence/T-121/db-new-50000.txt` 中首屏 `open basket first screen` 中位 3.6 ms、最大 3.9 ms，比 420.2 ms 基线低 99.1%；完整补齐 `open basket list complete` 中位 403.6 ms。OUT 与改前逐行相同：`out-main-50000.txt` 与 `out-new-50000.txt` 的 `cmp` 结果为 0。
- 行为边界：超过 500 件且无搜索、无种类筛选时才先出首屏；小历史仍同步完整加载。补齐期间种类计数显示省略号而不是假精确数；打字、切 Tab、关闭或重开都会让旧补齐失效。
