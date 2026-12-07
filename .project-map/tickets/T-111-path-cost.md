---
id: T-111
title: 历史行不再逐行拼 URL 和查文字
type: build
status: open
blocked_by: [T-108]
claimed_by: devin
supersedes:
---

## What to build

`History.kept()` 每行都用 `appendingPathComponent` 拼 URL，之后每个调用点又一遍 `standardizedFileURL.path`；清理预览还逐行查文字。按主人原型：数据文件夹路径只规范化一次，行里直接带完整路径字符串；比较用字符串；只为返回的行做 URL；文件存在用 `access`；文字一次批量取出；`NSDataDetector` 复用。小心 `/tmp` 和 `/private/tmp` 的符号链接、目录尾斜杠、文件已经不在时的行为。

## Acceptance

- [ ] 10,000 件合成历史：search `a` 和 countBasket 都比 T-108 基线降至少 80%，cleanup preview 降至少 50%。
- [ ] 同样数据改前改后的 `OUT` 逐行相同。
- [ ] 现有检查不改不删，`scripts/check.sh` 通过。

## Resolution

待收尾。
