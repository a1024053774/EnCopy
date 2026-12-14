---
id: T-136
title: Mac 0.5.0 在更新窗里展示篮子首行耗时对比
type: build
status: closed
blocked_by: [T-135]
claimed_by: codex
supersedes:
---

## What to build

在升级后的可点篮子上方，用图示和数值解释 0.4.8 已包含的优化。保留原快捷键和示例筛选，不读取真实历史，不修改更新机制或性能路径。

## Acceptance

- [x] 0.4.8 升级和跳版各显示一次。新装、同版、降级不弹。新检查能抓住无新版条目的旧实现。
- [x] 5 万条合成笔记下，打开和搜 3 的按键至首行到位中位数与 T-135 一致。图上标出前后值、单位和来源版本，保留可点示例。
- [x] 中英文、七主题、明暗外观排版可读。用签名开发版验证更新窗、换分类、关闭和重启，用户数据不受影响。
- [x] 发布稿首段能被旧版正确提取，图示只用组件渲染。检查、验收、独立复核通过后由 PR 合入。

## Resolution

2026-12-13，893ce2c。保留 0.4.9 未写说明的旧测试。按 T-135 的前后对照给更新窗加双色横条、毫秒值和降幅，沿用 T-133 篮子示例。只更改说明和版本，0.4.8 已包含所示性能改进。

- 在 8ad551a 的旧条目上仅加默认关闭的字段，运行新检查，新装静默通过，升级缺少示例的断言失败。以 ENCOPY_CHECKS_SCREEN="EnCopy walk screen" scripts/check.sh 验证候选，675 项通过，第 659–664 项覆盖升级与静默。英文、中文各 251 个词条。
- 用 NSHostingView 呈现实际窗口组件。两种语言、七主题、两种系统外观，加菜单入口、自定义键、功能键各 5 例，共 38 个窗口。用 ImageRenderer 将纸主题和内置两条示例渲染为 [发布配图](../../promo/basket-0.5.0.png)。对双端发布稿执行 Updater.whatsNew，包含两端数字，不含图链或安装段。
- scripts/build-app.sh 固定签名。隔离开发设置和历史，模拟从 0.4.8 升级。辅助功能树读到打开 293 → 93 ms 和搜索 339 → 72 ms，依次点链接、文字、全部和知道了，对应行数 1、1、2。窗口保持 420 × 482 点。重启静默，系统剪贴板变化计数和主题未变。
- 本机 evidence/T-136/ 的 red.py、red.log、suite1.log、build-suite1.log、preview1.log、pass1/ 和 walk1/ 记录命令及结果。复现用 python3 evidence/T-136/red.py、bash evidence/T-136/render.sh 新目录名 和 bash evidence/T-136/trial.sh 新目录名。后两项需使用本机虚拟屏和正式发布稿，真机脚本要求开始前的开发版状态。
- 临时屏、测试程序已退出。开发版 10 MB 已直接清理，SwiftPM 缓存 348 MB 留作 T-138 打包。两个数据库完整性检查通过，开发偏好逐项还原，日常版继续访问原始 History.sqlite。未在仓库上传真机截图。

[PR #213](https://github.com/a1024053774/EnCopy/pull/213) 合入 bc34099。独立复核通过（same-model review）。再用 v0.4.8 的 Updater.whatsNew 解析 24c7ddd 的双端发布稿，首段包含两端测量和 200 条上限，未混入图片链接与安装步骤。执行 bash evidence/T-138/parse-notes.sh，原始输出在 old-mac-notes.log。
