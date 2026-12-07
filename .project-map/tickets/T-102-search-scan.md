---
id: T-102
title: 降低大历史搜索逐行路径计算成本
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes: []
---

# T-102 降低大历史搜索逐行路径计算成本

## What to build

T-093 基线显示 5 万条历史里搜索短词成本最高：`a` 中位约 74 ms、`br` 约 38 ms、`performance` 约 38 ms（`evidence/T-093/baseline-final4/search-50k.json`）。`History.Search` 即使已经装满返回页，也会对每个匹配行执行 `AbsolutePath` 字符串拆分/拼接、`Path.GetFullPath` 和文件存在性检查；这在大结果集搜索时放大 CPU 与分配。

优化要求：

- 总数用聚合查询一次取得，返回页按 recency 分页取回；只有装入返回页或清理过期条目时才计算绝对路径和检查文件。
- 有限页查询用 keyset pagination 继续补 stale 行造成的空缺；无限页查询仍只扫描一次并直接计数。
- 绳上条目先按存储键解析成行并测试查询条件，再按行号排除；保留大小写不敏感、绳上去重和 stale 计数语义。
- 对纯短词查询增加 `(used DESC, id DESC)` 索引并强制按 recency 扫描，避免大结果集临时排序。
- 用同一台机器、同一批 5 万条开发版数据对比 search 前后耗时；不得改变搜索结果、排序、绳上去重、过期条目清理或计数语义。

## Acceptance

- [x] `windows/scripts/check.ps1` 全套检查通过。
- [x] 同一台机器、同一 `EnCopy.Perf search --repeats 7`、同一 5 万条数据前后对比，常见大结果集查询提升超过噪声。
- [x] 回归断言覆盖绳上条目仍不计入篮子结果、stale 行分页补齐和无限查询计数。
- [x] Resolution 记录命令、结果、证据文件和提交号。

## Resolution

完成。

实现：有限页搜索用一次原生聚合查询同时得到总数和所有匹配行的 `(id, used)`，在内存按 recency 排序后只批量取回需要检查的 rows；绳上路径通过 ordinal case-fold 后的 `path_key` 索引找到候选大小写变体行，再用 .NET `OrdinalIgnoreCase` 精确过滤后按行号排除，覆盖同一文件仅大小写不同留下的重复历史，同时不误并 `ſ`/`s` 这类大写键碰撞但产品语义不同的路径。无限页搜索保持原来的单次有序扫描，不重复取行，避免篮子搜索回退。

验证（同一台机器、同一批 `t102fair` 5 万条开发版数据，`EnCopy.Perf search --repeats 7`；前后条目数和匹配数一致）：

| 查询 | 前 ms | 后 ms | 变化 |
| --- | ---: | ---: | ---: |
| `performance` | 39.423 | 24.627 | -37.5% |
| `晾衣绳` | 14.723 | 11.086 | -24.7% |
| `发票` | 30.242 | 27.623 | -8.7% |
| `br` | 34.379 | 29.897 | -13.0% |
| `a` | 71.816 | 39.704 | -44.7% |
| `https` | 10.894 | 9.860 | -9.5% |
| `csharp` | 11.153 | 11.009 | -1.3% |
| `zxq` | 0.050 | 0.039 | -22.0%（无匹配，绝对值很小） |

证据：`evidence/T-102-search-before-fair.json`、`evidence/T-102-search-after-reviewfix.json`、`evidence/T-102-seed-fair.json`。`path_key` 索引写入成本用同一数据库两个副本各 1000 行重复 3 轮插入对比：带索引中位 188.877 ms、无索引 176.208 ms，绝对差约 12.7 µs/行且远小于本次搜索收益（证据数据库 `evidence/T-102-pathkey-write-without.sqlite`）。

检查：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过，最后一行 `[check] PASS`（`evidence/T-102-check-foldfix.log`）。

提交号：f80a3fd。
