---
id: T-092
title: Windows 版全面验证
type: build
status: closed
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

- [x] 环境、工具、基线提交和日常版状态记录完整，helper 源码 zip 附到 PR 评论。
- [x] 上述 8 组矩阵全部有结果；不能测的项写明原因，不伪装成通过。
- [x] 每个确认的问题都有独立 build 工单/PR 链接；每个需要主人决定的行为都有 decide 工单。
- [x] 快速复制、边界大对象和 2 小时稳定性有原始数据或截图。
- [x] `windows/scripts/check.ps1` 全绿。
- [x] 真机走查结束清理开发版数据并恢复日常版；证据文件名列进 Resolution。

## Resolution

完成。最终验证构建是集成分支 `fa23636`；没有合并到 `main`，没有建 GitHub Release 或 tag。

### 矩阵结果

完整矩阵在 `evidence/T-092/validation-matrix.md`。8 组结果：

1. 启动与安装通过：首次引导、登录项默认不勾选、开发/日常隔离、第二实例、安装脚本隔离与签名均由真机或自动检查覆盖；锁定 `History.sqlite` 原静默退出的问题由 T-101 修复。更新器在本地 HTTP feed/zip 模拟中从 0.4.5 自动下载、验签、robocopy 替换并重启为 0.4.6，二次启动只查 feed 不重复下载（`evidence/T-092/update-sim/update-sim-result.json`）；因禁止建 Release/tag，未做真实 GitHub Release 下载。
2. 叫它来与贴回通过：Alt+C、键盘/鼠标、Notepad、Chrome、便携 Windows Terminal、全屏 Terminal 都贴回成功；当前会话是 High Mandatory Level，Notepad 粘贴覆盖高完整性目标，UIPI fallback 由自动检查覆盖。微软拼音组合串问题由 T-098 修复并真机复测通过。
3. 五种纸与内容通过：文本、富文本/Markdown、链接、图片、文件/文件列表、来源 App 规则、验证码立即入库和 ttl=600 均有真机或自动检查证据。100/200/300 ms 快速复制各 20 对缺漏 0；5 MB 文本按既有 100k 上限正确忽略；1000 文件通过；8K 图片问题由 T-097 修复。
4. 绳与篮子通过：收藏、取下/放回、撤销、多选、挂满后往后滑、`Basket 7` 溢出、篮子分组/筛选/搜索、重开设置、`Ctrl+W`、绳上快捷键通过。
5. 视觉与交互通过/限制已写明：Neon/暗色、动画、顶部路过、全屏避开、拖出、held/Escape 放回、缩放 smoke 通过；七主题、圣诞主题和减弱动态由自动检查覆盖。本机只有单块 1600×1200 虚拟显示器，不能做真实多屏；DPI 100/125/150/200 未逐级改系统缩放，布局逻辑由自动检查覆盖。Server 无系统 Share 桌面能力，入口按 T-100 隐藏。
6. 图片与媒体通过：OCR 中英文、截图接管、快速查看、图片标记写回与重新索引、视频裁剪和隐藏临时文件通过；视频裁剪偶发替换失败由 T-094 修复。
7. 设置与维护通过：历史保留、清掉/最近清掉、设置持久化、外部编辑/删除笔记 watcher、what's new、快捷键冲突/录制由真机或自动检查覆盖。
8. 稳定性通过：2 小时循环 `evidence/T-092/stability/` 完成 1209 次迭代、0 错误、进程未退出。CPU 增长是持续主动负载累计值；工作集/GDI/USER 稳定。初查 handle 668→770 后，用最终构建做 20 分钟常量结果基数复核：109 次迭代、16 次合成写入竞争错误，handle 在 5.55/11.2/16.24/约 19 分钟为 694/694/696/695，线程 43/38/39/36，GDI/USER 基本稳定；`handle64` 类型分解显示 File/Key 稳定，Event/Thread 少量线程池波动。结论是主动负载/线程池预热，不是持续泄漏趋势，不另开 build 工单。

### 确认的问题与工单

- T-094 / PR #169：视频裁剪替换原文件偶发 `UnauthorizedAccessException`，已修并合入集成分支。
- T-097 / PR #174：8K 剪贴板图片因 DIB 原始字节误用 PNG 上限不入库，已修并合入集成分支。
- T-098 / PR #175：微软拼音组合串提前触发搜索/键路由，已修并合入集成分支。
- T-100 / PR #177：Windows Server SKU 桌面 Share interop 不可用，已隐藏入口并合入集成分支。
- T-101 / PR #178：锁定 `History.sqlite` 时静默退出，已改为明确错误提示并合入集成分支。
- 没有需要主人决定的行为，decide 工单为 0。

### 证据与工具

关键证据：`evidence/T-092/core-interactions/`、`paste-targets/`、`settings-content/`、`ocr-content/`、`media-interactions/`、`visual-interactions/`、`large-objects/`、`fast-copy-fixed/fast-copy-results.csv`、`stability/stability-metrics.csv`、`stability/stress-summary.json`、`stability/stability-analysis.json`、`stability-constant20/stability-metrics.csv`、`stability-constant20/manual-late-metrics.txt`、`stability-constant20/handle-type-analysis.json`、`post-stress/`、`install-database/`、`update-sim/update-sim-result.json`、`validation-matrix.md`。最终真机走查录屏在 `C:\Users\Administrator\screencasts\rec-de16e7cc-0018-4b74-ba61-cedb0c288374\rec-de16e7cc-0018-4b74-ba61-cedb0c288374-edited.mp4`。

helper 源码 zip 是 `evidence/T-092/helper-src-final.zip`（只含 `Program.cs` 与 `walk.csproj`，3891 字节）。重建：解压到 `evidence/tools/walk-src/`，运行 `dotnet publish evidence/tools/walk-src/walk.csproj -c Release -o evidence/tools/walk-publish`，把生成的 `walk.exe` 拷为 `evidence/tools/walk.exe` 或 `walk-const.exe`；这些 helper 都在 gitignore 的 `evidence/` 下，不进仓库。

### 检查与收尾

- 最终集成分支 `fa23636` 的 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 全绿（T-106 收尾日志 `evidence/T-106/check-reviewfix2.log`）。
- 常量稳定性脚本结束时自动跑了 `windows/scripts/clean-dev.ps1`；`dailyWasRunning=false`，无需恢复日常版。更新模拟进程与本地 HTTP server 已停止；更新模拟数据在 `evidence/T-092/update-sim/` 内，没有使用真实日常数据目录。
- 本地更新模拟为保护数据目录，在替换脚本等待旧进程退出期间给脚本注入 `ENCOPY_CHECKS_RUNNER/ENCOPY_CHECKS_DATA_DIR`；这只是验收隔离手段，不改变产品代码。签名验证使用本机固定自签名证书，Windows 信任状态显示自签名根不受信任，但 updater 按摘要与公钥指纹验证通过。
