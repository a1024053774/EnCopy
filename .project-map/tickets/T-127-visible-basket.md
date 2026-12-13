---
id: T-127
title: 测量篮子首条内容真正出现的时间
type: research
status: open
blocked_by: [T-125]
claimed_by: codex
supersedes:
---

## Question

T-125 冷打开 SwiftUI 位图 166.87 ms。窗口布局、渲染、合成和采集各自如何影响实际首帧？

在虚拟屏上用 5 万条合成记录，从输入事件到首个包含预期行的屏幕样本计时。区分冷开、重开、改词、加载占位和采集误差。保留样本，比较改前改后和最终内容，不能把位图拷贝、空框或模型返回当成首帧。

以 8d8e27d 为起点。由 codex 记录命令、失败与对照到本地 evidence/T-127/，公开只保留脱敏的合成数据。环境不满足前置条件立即停止该次采样。无证据不改交互，不动 Windows、权限或数据库结构。

## Resolution
