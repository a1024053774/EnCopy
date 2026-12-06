---
id: T-092
title: Windows 版全面验证
type: build
status: in-progress
blocked_by: [T-091]
claimed_by: devin
supersedes:
---

## What to build

在一台干净 Windows 上把 Windows 版按真实使用全面走一遍，先确认行为，再为性能优化提供事实。发现问题不在这张票里顺手大改：每个确认的问题另开一张 build 工单、一个 PR；需要主人决定的行为另开 decide 工单。

验证环境记录：Windows 版本/build、CPU/内存、显示器/DPI、.NET SDK、输入法和 OCR 语言、基线提交、日常版是否在跑。证据放 `evidence/T-092/`，不进 git；可复用 helper 放 `evidence/tools/`，并在本票 Resolution 写怎么重建。

走查矩阵（每一项记录通过/失败/不适用和证据文件）：

1. 启动与安装：首次引导、登录项默认不勾选、开发/日常数据隔离、第二实例、锁定 `History.sqlite` 时的表现、安装脚本签名与安装位置、更新器只接受本机固定签名包；不建 GitHub Release、不打 tag。
2. 叫它来与贴回去：`Alt+C`、鼠标/键盘、Notepad、Windows Terminal、Chrome、管理员记事本、全屏窗口；修饰键清零；IME 中文组合串不被热键/搜索键破坏。
3. 五种纸与内容：文字、富文本/Markdown、链接、图片、文件/文件列表；来源 App 规则、验证码/一次性内容、5 MB 文本、8K PNG、1000 个文件、快速连按复制对（100/200/300 ms 各 20 对）。
4. 绳与篮子：收藏、取下/放回、撤销、多选、挂满后往后滑、挤着的纸、篮子分组/筛选/搜索（含绳上纸）、篮子列表、关闭/重开设置、`Ctrl+W`、绳上动作快捷键。
5. 视觉与交互：七个主题、圣诞主题、亮/暗、动画开/关与系统减弱动态效果、顶部路过、全屏避开、拖拽、拿在手上、缩放、分享、100/125/150/200% 缩放能测多少测多少。
6. 图片与媒体：OCR 中英文、截图接管、快速查看、图片标记写回与重新索引、视频裁剪和隐藏临时文件。
7. 设置与维护：历史保留、清掉/最近清掉、设置持久化、外部编辑笔记 watcher、what's new、快捷键冲突/录制。
8. 稳定性：2 小时循环（复制、叫来、搜索、贴回），每 5 分钟记录 CPU、内存、句柄、GDI、USER；结束前确认无泄漏趋势或另开问题票。

规则：先发按键前确认前台；合成按键抬起不带修饰键；鼠标点击按住 120 ms；只碰本轮自己创建的记事本标签、文件和截图；结束跑 `clean-dev.ps1` 并按 `walk-state.json` 恢复日常版。

## Acceptance

- [ ] 环境、工具、基线提交和日常版状态记录完整，helper 源码 zip 附到 PR 评论。
- [ ] 上述 8 组矩阵全部有结果；不能测的项写明原因，不伪装成通过。
- [ ] 每个确认的问题都有独立 build 工单/PR 链接；每个需要主人决定的行为都有 decide 工单。
- [ ] 快速复制、边界大对象和 2 小时稳定性有原始数据或截图。
- [ ] `windows/scripts/check.ps1` 全绿。
- [ ] 真机走查结束清理开发版数据并恢复日常版；证据文件名列进 Resolution。

## Resolution

进行中。已记录的基线环境：Windows Server 2022 Standard build 20348（10.0.20348），Intel Xeon Platinum 8559C 8 核、32 GB，单屏 1600×1200（IddSampleDriver），.NET SDK 10.0.404，WPF render tier 2.0；基线提交 `80fbb0f`。已安装 zh-CN 基本语言/OCR 和微软拼音；系统客户端区域动画已打开；本机固定自签名证书指纹 `E477E8088BDA13C66C3B392F71FCB1D6D4BC99B2`。
