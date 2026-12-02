---
id: T-020
title: 半秒内连着复制两次，两次都记下
type: build
status: closed
blocked_by: []
claimed_by: claude
supersedes:
---

## What to build

EnCopy 每半秒看一次系统剪贴板。两次复制落在同一个半秒里时，它只看到后一次，前一次就没记上。[T-013](T-013-text-history-basket.md) 的真机验收里遇到过一次：复制的 30 段里有一段和别的程序写剪贴板撞在同一个半秒里，没记上。连着快速复制两段文字时也会这样。

## Acceptance

- [x] 先量：隔 100、200、300 毫秒连着复制两段文字，各试 20 次，记下现在各丢几次。
- [x] 改完后同样的做法，隔 200 毫秒以上的两段都记下。
- [x] 改完后 EnCopy 空闲时的 CPU 占用和现在比没有看得出的增加，留下数字。
- [x] 自动检查通过，原有检查不改。

## Resolution

2026-12-01，Claude。修复和检查在 `cb7ff3b`，README 在 `abb74a8`。

原因：剪贴板没有变化通知，`ClipboardWatcher` 每 0.5 秒看一次变化计数。两次复制落在同一个 0.5 秒里时，前一次在被看到之前就被后一次盖掉了。

改法：

- 每 0.1 秒看一次（容差 20 毫秒）。看变化计数只是一次很轻的调用。
- App 复制是两步：先清空，再写进去。看得勤了，更容易正好看在两步中间。原来的写法这时把这次复制当成看过了，以后不再读，这次复制就丢了。现在看到剪贴板空着，就等它写完再读；空着超过 1 秒（10 次）才当成有意清空，不再每次都读。

先量、改后（`evidence/T-020/measure-before-after.txt`）。做法：私有剪贴板加真实计时器，每对写两段文字，起点随机，每种间隔 20 对。脚本是 `evidence/T-020/measure.sh` 和 `Measure.swift`，命令 `evidence/T-020/measure.sh <仓库路径>`，改前用 `main` 上的 `ClipboardWatcher.swift`，改后用工作区里的。

| 两段间隔 | 改前（每 0.5 秒看一次） | 改后（每 0.1 秒） |
| --- | --- | --- |
| 100 毫秒 | 20 对里 18 对丢了一段 | 0 对 |
| 200 毫秒 | 13 对 | 0 对 |
| 300 毫秒 | 7 对 | 0 对 |

CPU：同一个程序只开着监视、60 秒里什么都不复制。改前用了 0.010 秒 CPU（0.017%），改后 0.064 秒（0.107%），多出的 0.09 个百分点就是每秒多读几次变化计数。作为对照，日常版 0.4.5 整个 App 平时两分钟用了 1.43 秒（约 1.2%，`evidence/T-020/cpu-daily-0.4.5-baseline.txt`）。看不出增加。用户要先自己从 0.4.5 更新到 0.4.6 看更新后的小窗，所以这次合并后没有在 `main` 上跑 `install.sh`。用户在 App 里更新到 0.4.6 后（2026-12-01 22:40），用同样的办法量了整个 App：先等 60 秒让刚启动的事做完，再看 120 秒，期间用户照常在用这台 Mac，和量 0.4.5 时一样。0.4.6 用了 1.57 秒 CPU（约 1.3%），0.4.5 是 1.43 秒（约 1.2%），多 0.12 个百分点，和上面单独量监视多出的 0.09 个百分点对得上。在活动监视器里两者都显示 1% 左右，看不出差别（`evidence/T-020/cpu-daily-0.4.6-after.txt`，命令：`ps -o time= -p <EnCopy 的进程号>`，前后相隔 120 秒各读一次）。

检查（`scripts/checks.swift` 只加了一个检查函数，原有检查没改）：

- 真实计时器下，5 对相隔 200 毫秒的复制全部记下。原写法只记下 10 件里的 6 件：`evidence/T-020/check-red-before-fix.txt`。
- 在清空和写入之间看一次，照样记下。只改间隔、不加等待时这一条失败：`evidence/T-020/check-red-interval-only.txt`。
- 一直空着的剪贴板不会被反复读。
- 全部 534 条通过：`evidence/T-020/check-green.txt`。

真机（2026-12-01，开发版 0.4.6，由 `chore/release-0.4.6` 构建，跑在外接屏 2490W1 上）：

1. 退出日常版，用 `evidence/T-020/twocopies` 在系统剪贴板上写两段文字，相隔 204 毫秒。开发版的 Notes 里多了两个文件，各是一段。
2. 按 ⌥C，绳上两张都在：`evidence/T-020/walk-two-quick-copies-on-line.png`。
3. `scripts/clean-dev.sh` 清掉开发版，重新打开日常版 0.4.5。

工具：`evidence/T-020/twocopies.swift`（`swiftc -O twocopies.swift -o twocopies`）、`evidence/tools/key`、`evidence/tools/axdump`。
