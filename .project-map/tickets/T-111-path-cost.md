---
id: T-111
title: 历史行不再逐行拼 URL 和查文字
type: build
status: closed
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

完成。数据文件夹路径只规范化一次；`Kept` 直接带完整路径字符串；在线比较和清理匹配用字符串；文件存在改用 `access`；清理预览的文字一次批量取出；链接检测器复用。`FileList` 补丁残留文件已删除。

`scripts/check.sh` 555 项通过（`evidence/T-111/check-green.log`；改前新增检查编译失败在 `check-red.log`）。同一虚拟机、同一批 10,000 件合成历史，OUT 与 T-108 基线逐行相同（diff 为空）。耗时中位数：

| 测量 | before ms | after ms | 降幅 |
| --- | ---: | ---: | ---: |
| countBasket | 116.3 | 13.9 | 88% |
| search a | 114.9 | 5.6 | 95% |
| cleanup >30 days | 161.7 | 47.4 | 71% |
| cleanup >30 days + text | 480.1 | 219.6 | 54% |

证据：`evidence/T-111/db-10000.txt`、`out-10000.txt` 对照 `evidence/T-108/base-*`。未做真机走查。
