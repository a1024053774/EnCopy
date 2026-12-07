---
id: T-093
title: Windows 性能基线和测量脚本
type: build
status: closed
blocked_by: [T-091]
claimed_by: devin
supersedes:
---

## What to build

给 Windows 版一套能反复跑的性能基线，让后面的每项优化都有同一台机器、同一套数据、同一遍数的“前后对比”。只做不需要发按键的自动测量；需要按键和看画面的项目在本票写清手动/辅助测量方法，验证走查在 T-092 做。

范围：

- `windows/scripts/perf.ps1`：生成开发版数据，启动 `EnCopy Dev`，读启动、闲置 CPU、内存/句柄/GDI/USER、搜索、吞入历史、保留策略，按需加 `-IncludePackage` 测安装包大小，写出 JSON 与 Markdown 表，最后跑 `clean-dev.ps1`；日常版在跑时打印提示并退出，不碰日常版数据。
- `windows/tools/EnCopy.Perf/`：本地测量助手，可重复生成 1 万/5 万条混合历史（最近多、老的少；文字、代码、链接、中英文、截图 OCR、文件列表），并测核心搜索/吞入/保留策略路径。助手不进发布包，不引入新界面行为。
- 数据先于优化：先跑基线，再决定优化顺序；每项优化另开一张工单和一个 PR。
- `AGENTS.md` 的 Windows 命令表加一行 `perf.ps1`。
- 不加进 `check.ps1` 的计时断言；`evidence/` 不进 git。

测量矩阵：

- 启动到剪贴板探针被开发版吞入历史（作为“能叫它来”的无按键近似）：空数据/1 万条，首次/重复启动各至少 5 次，取中位数；首次启动不清系统文件缓存，不伪装成真正冷启动。
- 闲置：开发版挂起不占前台，先等启动后后台工作安静下来，再记 120 秒 CPU；同时记录这次就绪后收敛 CPU、内存、句柄、GDI、USER、线程和能读到的上下文切换速率。圣诞主题或绳子可见时的对比需要按键/画面，走查时补测。
- 搜索：1 万/5 万条历史上跑中英文、子串、无结果、短查询，warm-up 后各至少 5 次，取中位数。
- 吞入：10 万字符文本、5 MB 文本（产品现在超过 100k 字符会按既有上限跳过，记录事实）、8K PNG、1000 个文件。
- 保留策略：1.1 GB 未过期原图按 200 MB 容量上限缩图的耗时和结果。
- 安装包：显式 `-IncludePackage` 时测 zip 与解压后大小；只复用已有签名证书，没有证书就跳过，不创建或改写签名资料。ReadyToRun/裁剪只在另开优化票时对比，不作为默认发布形态。

## Acceptance

- [x] `windows/scripts/perf.ps1` 在本机跑通完整流程，输出 `perf-results.json` 和 `perf-results.md`，末尾清理开发版数据；日常版在跑时退出且不碰日常版数据。
- [x] 基线覆盖启动、闲置 CPU、内存/句柄/GDI/USER、1 万/5 万搜索、10 万字符/5 MB/8K PNG/1000 文件吞入、1.1 GB 保留策略、包大小；同一批数据重复至少 5 次的项目记录每次值和中位数。
- [x] 手动/辅助测量项（Alt+C 到绳子出现、绳子可见闲置、动画帧率、快速查看内存）在本票或证据里写清方法，不伪装成已自动测完。
- [x] `windows/scripts/check.ps1` 全绿。
- [x] PR 附基线表，说明哪些数字只是代理测量；性能优化顺序由测量结果决定。

## Resolution

完成。

- 日常版保护：日常版 `EnCopy.exe` 运行时脚本打印“Daily EnCopy is running”并以退出码 2 退出；保护按进程名判断，不依赖安装目录。脚本会在退出前尽力恢复进入测量前的剪贴板数据对象。
- 完整基线：`powershell -ExecutionPolicy Bypass -File windows/scripts/perf.ps1 -OutputDir evidence/T-093/baseline-after-review` 跑通，退出码 0，输出 `evidence/T-093/baseline-after-review/perf-results.json` 与 `perf-results.md`，末尾清理 EnCopy Dev 数据。
- 基线关键值（Windows Server 2022 build 20348，8 核 Xeon Platinum 8559C，32 GB，.NET 10.0.404）：空数据重复启动中位数 948.3 ms；1 万数据重复启动 1179.8 ms；就绪后收敛 CPU 3359.375 ms；隐藏闲置 120 秒 CPU 23156.25 ms；5 万条搜索中位数：`performance` 38.094 ms、`晾衣绳` 14.859 ms、`发票` 30.788 ms、`br` 39.827 ms、`a` 78.19 ms、无结果 `zxq` 0.076 ms；8K PNG 吞入 413.753 ms；1.1 GB 原图按 200 MB 容量上限保留策略运行 37363.174 ms、缩图 1063 张；包 78.09 MB zip / 199.48 MB 解压。
- 代理测量说明：启动时间量的是进程启动到开发版吞入剪贴板就绪探针，不等同于用户按下 Alt+C 后的像素出现时间；首次启动不清系统文件缓存，所以不是真正 OS 冷启动。脚本只做不用按键的测量。交互测量在 T-092 用 `evidence/tools/` 辅助工具补。
- 检查：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 最后一行 `[check] PASS`，日志 `evidence/T-093/check-review-fixes.log`。
- 测量结论：隐藏闲置 CPU 仍是第一优化目标；短查询和单字符查询随历史规模接近线性增长，是第二优化目标；保留策略和 8K 图片吞入已有明确基线但优先级低于前两项。
- 合并评审修复：默认 `perf.ps1` 不再调用发布打包；只有显式 `-IncludePackage` 且本机已有固定签名证书时，才通过 `make-package.ps1 -UseExistingSigningIdentity` 测包大小，避免测量创建或改写签名资料。提交 `25b5ff4`；该修复与 T-106 评审修复同在工作树跑 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`，结果 PASS（`evidence/review-fix-check.log`）。
- 实现提交 `57789b7`；测量修正提交 `aeb478d`。
