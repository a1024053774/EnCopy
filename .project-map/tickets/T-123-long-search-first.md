---
id: T-123
title: 长搜索词也先出首屏
type: build
status: closed
blocked_by: [T-122]
claimed_by: devin
supersedes:
---

## What to build

长历史篮子里输入长搜索词时，也先用 FTS 按 recency 顺序取出足够首屏展示的最新一批匹配并立刻显示；完整匹配、分组和种类计数随后按 T-122 的代际失效规则补齐。长词首屏仍用 SQLite FTS5 的精确匹配语义，只是把取结果限制在首屏批次。混合长短短语和种类筛选维持原同步行为。

## Acceptance

- [x] 改前证据：50,000 件合成历史的 `type in basket performance` 成本留在工单。
- [x] 新增检查先在改前失败、改后通过：长历史篮子里输入常见长词后先只有首屏批次并处于补齐状态，跑过主循环后完整列表、总数和种类计数与同步答案一致。
- [x] 代际失效有检查：补齐未完成时继续输入或关闭列表，旧补齐不写回。
- [x] 改后 50,000 件合成历史的 `type in basket performance` 首屏成本比 T-123 基线降至少 80%；OUT 最终内容逐行相同。
- [x] `scripts/check.sh` 通过。

## Resolution

完成。

- 基线：`evidence/T-122/db-new-50000.txt` 中 50,000 件 `type in basket performance first screen` 中位 309.7 ms、最大 323.2 ms；当时长词仍走同步完整路径。
- red：`evidence/T-123/check-red.log`/`check-red.status`，新增检查在实现前停在「A frequent long search starts filling beyond its first screen」。
- green：`evidence/T-123/check-green.log`/`check-green.status`，616 checks passed。长词首屏也覆盖了匹配项挂在绳上时仍出现在 `On the line` 且不进篮子重复行；首屏批次必须是完整答案的前缀。
- 改后：`evidence/T-123/db-new-50000.txt` 中 `type in basket performance first screen` 中位 12.6 ms、最大 16.0 ms，比 309.7 ms 基线低 95.9%；完整补齐中位 447.5 ms，其中包含 150 ms 的输入合并等待。OUT 与改前逐行相同：`evidence/T-121/out-main-50000.txt` 与 `evidence/T-123/out-new-50000.txt` 的 `cmp` 结果为 0。
- 实现中推翻了一版错误推测：按 recency 逐行做关联 FTS `EXISTS` 在随机使用时间里要 164 ms，比直接 FTS 查询更慢；最终用精确 FTS MATCH + recency 排序 + 首屏 LIMIT，不引入近似结果。
- 行为边界：纯长词先出首屏；混合长短短语、种类筛选和小历史仍同步完整加载。继续输入、关闭或重开都会让旧补齐失效。
