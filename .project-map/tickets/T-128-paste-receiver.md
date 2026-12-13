---
id: T-128
title: 验证前台接收框自动贴回和焦点
type: research
status: closed
blocked_by: [T-125]
claimed_by: codex
supersedes:
---

## Question

T-125 两次剪贴板正确但接收框为空，点入后能贴回。是窗口焦点、按键送达还是接收方的问题？

开发版配隔离接收框，比较自动聚焦、点入、切换焦点和手动粘贴对照。记录前台、焦点、事件与接收内容，检查每次只贴一次且目标正确。若能稳定复现产品问题才修。不得强行聚焦其他窗口、重复发送或改动系统授权。

以 8d8e27d 为起点。由 codex 记录命令、失败与对照到本地 evidence/T-128/，公开只保留脱敏的合成数据。环境不满足前置条件立即停止该次采样。无证据不改交互，不动 Windows、权限或数据库结构。

## Resolution

2026-12-13，[前台与焦点对照](../reviews/T-131/README.md)。有文本焦点时自动 2/2、手动 1/1 各收到一次，无焦点时两种方式均收到按键但文字不变。不能认定早期失败有相同原因，不强制聚焦或重发。evidence/T-128/ 内 target.py 在独立接收框记录第一响应者和按键，send.sh 负责输入和核对。auto1、off1、offcontrol、clickfilter、clickcontrol 各有日志和屏幕样本。流程结束时剪贴板已恢复，无残留修饰键。
