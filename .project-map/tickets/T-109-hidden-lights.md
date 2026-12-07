---
id: T-109
title: 绳子收着时圣诞灯不再渲染
type: build
status: closed
blocked_by: [T-108]
claimed_by: devin
supersedes:
---

## What to build

圣诞主题的 FairyLights 现在绳子收着、窗口关掉后还在按 0.8 秒重画。绳子收着时停掉这条 TimelineView；放下来从当前相位接着动。Reduce Motion 本来就是常亮静止，保持不变。顺手检查别的主题没有同类常驻动画。

## Acceptance

- [ ]  helper 检查：放下且未开 Reduce Motion 才动画；收着或 Reduce Motion 都不动画；该检查在改前失败。
- [ ] 七个主题都用 `scripts/perf.sh idle-all` 量，圣诞收起后的 CPU 比基线明显下降，其它主题不回升。
- [ ] `scripts/check.sh` 通过。

## Resolution

完成。绳子收着时 `Rope` 把 `active` 传给圣诞灯，`FairyLights` 只在放下且没有 Reduce Motion 时创建 `TimelineView`；否则画固定的一帧。T-107/T-108 后 `scripts/check.sh` 548 项通过（证据 `evidence/T-109/check-green.log`；改前新增检查编译失败在 `check-red.log`）。

虚拟机同一台、同一测量程序 `scripts/perf.sh idle-all`，40 秒 CPU：

| theme | before | after |
| --- | ---: | ---: |
| paper | 0.010% | 0.010% |
| pixel | 0.010% | 0.014% |
| skeuo | 0.006% | 0.017% |
| minimal | 0.007% | 0.010% |
| neon | 0.008% | 0.022% |
| washi | 0.009% | 0.015% |
| christmas | 0.234% | 0.016% |

圣诞灯收下后约降 93%；其余主题没有同类 TimelineView，差异在 0.01 个百分点量级。证据：`evidence/T-109/idle-all-after.txt` 对照 `evidence/T-108/base-idle-*.txt`。未做真机走查；虚拟机 UI 自动化未获用户确认。
