---
id: T-110
title: 收起时静止指针不唤醒 30Hz 鼠标计时器
type: build
status: open
blocked_by: [T-109]
claimed_by: devin
supersedes:
---

## What to build

绳子收着时，30Hz 鼠标计时器每次都重读指针位置、屏幕和菜单栏区域。指针没动、没有等待中的菜单栏 reveal、没有没落完的缺口、屏幕/设置/绳上数量没变时，这一次直接睡过去。指针还在绳子上时 30Hz 行为不变；移进菜单栏中间后的 0.25 秒计时不变；菜单栏点击抑制和离开复位不变；屏幕或设置变了马上重算。

## Acceptance

- [ ] helper 检查覆盖静止可睡、第一次/移动/等待 reveal/有缺口不可睡；该检查在改前失败。
- [ ] `scripts/perf.sh tick every` 的 CPU 比 T-108 同机基线至少减半，revealed 路径代码不变。
- [ ] `scripts/check.sh` 通过。

## Resolution

待收尾。
