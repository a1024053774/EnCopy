---
id: T-137
title: Windows 更新提示展示搜索和清理预览的实测改进
type: build
status: closed
blocked_by: [T-135]
claimed_by: codex
supersedes:
---

## What to build

为 Windows 0.5.0 准备图文更新说明，使用 Windows 自己的同机对照。保持更新器、签名和 Mac 正式下载入口不变。

## Acceptance

- [x] 从 0.4.5 升级能看到新版介绍和两项性能对照图。新装、同版、降级不提示，老版本提示不变。
- [x] 中英文都区分分页搜索、清理预览与实际删除。图中时间与 T-102、T-105 一致，说明数据规模。
- [x] 在 Windows 原环境完成反证、windows/scripts/check.ps1、签名开发版走查及复核，确认升级路径后合入。
- [x] 记录验收证据，清理本轮开发缓存。由 T-138 负责从 main 打包、原证书验签、共同发布及验证旧版更新入口。

## Resolution

2026-12-13，[PR #214](https://github.com/a1024053774/EnCopy/pull/214) 合入 4de7d2d。6d05729 添加升级对照，a4e87fe 标明分页和上限。旧版原地更新的风险在 [T-139](T-139-windows-045-upgrade.md) 单独重现。

- 按 [T-135](T-135-performance-release-evidence.md) 的原始中位数计算百分比，再把毫秒显示为整数。5 万条历史下，分页搜索 a（最多 200 条）减少 45%，清理预览减少 40%。对照中英文离屏图和[发布配图](../../promo/windows-0.5.0.png)，预览与实际删除分开标明。初次复核指出漏写分页。以同一断言读取签名开发版两次的控件树，早期版本缺限定词，修正后通过。独立复核通过（same-model review）。
- 用缺少 0.5.0 条目的旧实现跑新断言，在从 0.4.5 升级时失败。SSH 的非交互会话中窗口可见性测试失败。改用 Windows 独立桌面原样执行 windows/scripts/check.ps1，35 组通过。单独再跑更新窗用例生成图。曾在增量构建中看到过期百分比，改用全新目录构建，核对两张图为 45% 和 40%。
- 记录日常进程和输入空闲状态。用一次性任务在交互桌面启动签名开发版，隔离历史，设置 0.4.5 已读。通过 UI Automation 核实两项名称、四个时间、两个降幅和关闭按钮。关闭后重启静默。桌面忙的一次在退出日常版前停止。最终走查系统剪贴板计数不变，原 0.4.5 日常进程恢复，原库在用，临时库已释放。
- 首轮恢复时日常进程继承了暂停记录的测试环境，约四分钟可能漏记。发现临时库仍占用即停止清理，清除该进程的测试环境后恢复原库，临时库为零条。最终走查只对子进程设置环境，明确指定日常版工作目录，增加对两个库是否占用的检查。
- 本机 evidence/T-137/ 下保留 red.ssh、incremental.log、third/report/check4.log、render4/、walk1/、walk3/、recover1.log 和 verify-label.log。复现用隔离环境里的 third/private-run.ps1、third/live.ps1 和 python3 evidence/T-137/verify-label.py。仅组件渲染图进入仓库。收集日志后将三次构建的独立工作目录移至回收站，核实残留空目录已回收、一次性任务为零，日常版及原库未清理。
