---
id: T-108
title: 性能测量程序进仓库
type: build
status: closed
blocked_by: [T-107]
claimed_by: devin
supersedes:
---

## What to build

把主人性能工具包里的测量程序收进仓库：`scripts/perf.swift` 量合成历史的 countBasket、搜索、打开篮子列表、在篮子里输入、清理预览、七个主题收起后的闲置 CPU、鼠标计时器 CPU；`scripts/perf.sh` 在当前代码上构建一个隔离的测量 App。它在自己的临时 home 和私有剪贴板里跑，结束删干净，不碰日常数据。AGENTS.md 的命令表补一行。

## Acceptance

- [x] 1,000 / 10,000 / 50,000 件合成历史都能量，输出名字和顺序固定。
- [x] `OUT` 写出的找到行可用于逐行比对。
- [x] 闲置测量覆盖 paper、pixel、skeuo、minimal、neon、washi、christmas；鼠标计时器覆盖 every / skip-still / none。
- [x] 测量结束后临时 home 和私有剪贴板都清掉。
- [x] 改任何性能代码之前，在这台虚拟机上留下基线。
- [x] `scripts/check.sh` 通过。

## Resolution

完成，2026-12-07。新增 `scripts/perf.swift` 和 `scripts/perf.sh`；测量 App 在 `build/perf/` 缓存，源码变新才重编。每次测量用新的临时 home 和私有剪贴板，结束删除；`OUT` 会把临时 home 前缀规范化掉，改前改后能逐行 diff。`idle-all` 覆盖七个主题，`tick` 覆盖 none/every/skip-still。AGENTS.md 命令表已补行。

验证：`scripts/perf.sh db 1000`、`db 10000`、`db 50000` 都输出固定行；同一个版本连续两次 `db 1000` 的 `OUT` diff 为空（`evidence/T-108/repeat-out.diff`）。`idle christmas` 和 `tick every` 跑通。基线在 `evidence/T-108/`：10,000 件时 countBasket 124.3 ms、search a 127.7 ms、open basket 617.8 ms、type in basket a 762.7 ms、cleanup 157.9/456.1 ms；50,000 件分别为 611.6/650.9/3459.4/4004.2/782.6/2142.0 ms。

`scripts/check.sh`：`546 checks passed`。
