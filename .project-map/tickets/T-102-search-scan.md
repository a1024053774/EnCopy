---
id: T-102
title: 降低大历史搜索逐行路径计算成本
type: build
status: done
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

实现：`History.Search` 先用聚合查询得到有限页搜索总数，再按 `used DESC, id DESC` keyset pagination 只取需要检查的行；纯短词查询通过新增 `item_used` 索引强制按 recency 扫描。绳上路径先解析为数据库行并逐行验证同一搜索条件，随后按行号排除；无限页搜索不跑重复计数查询，仍单次扫描并直接计数。

验证（同一台机器、同一批 `t102fair` 5 万条开发版数据，`EnCopy.Perf search --repeats 7`；前后条目数和匹配数一致）：

| 查询 | 前 ms | 后 ms | 变化 |
| --- | ---: | ---: | ---: |
| `performance` | 39.423 | 25.768 | -34.6% |
| `晾衣绳` | 14.723 | 9.712 | -34.0% |
| `发票` | 30.242 | 29.247 | -3.3% |
| `br` | 34.379 | 26.100 | -24.1% |
| `a` | 71.816 | 22.793 | -68.3% |
| `https` | 10.894 | 10.750 | -1.3% |
| `csharp` | 11.153 | 11.271 | +1.1%（噪声范围） |
| `zxq` | 0.050 | 0.056 | +0.006 ms（无匹配，绝对值噪声） |

证据：`evidence/T-102-search-before-fair.json`、`evidence/T-102-search-after-fair.json`、`evidence/T-102-seed-fair.json`。`item_used` 索引写入成本用同一数据库两个副本各 1000 行重复 3 轮插入对比，未观察到超过噪声的开销（`evidence/T-102-index-write-without.sqlite`、命令输出在会话日志）。

检查：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过，最后一行 `[check] PASS`（`evidence/T-102-check-final2.log`）。

提交号：f80a3fd。
