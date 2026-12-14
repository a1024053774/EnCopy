# Project map

## Destination

EnCopy v1：在 Tendedero 上改出来的剪贴板 App，日常能替代 iCopy。按 [spec](specs/encopy-v1.md) 做完：⌥C 挑一件贴回、篮子与过期和清理、iCopy 的日常件、纸和动画。设计细节在[设计方案 v0.3](../design/encopy-design.html)。

Windows 版：在独立目录 `windows/` 下用 C# / .NET 10 + WPF 构建行为与词汇一致的 Windows 版。按 [Windows 版 spec](specs/encopy-windows.md) 先打通最细端到端，再逐张票补齐绳子、动画、OCR、截图、快速查看、标记、裁剪与应用内更新；目标是和 Mac 0.4.5 行为对齐：T-075～T-083 补齐到 0.4.4，T-088～T-091 补齐 0.4.5 新增的四件（篮子列表搜绳上、再打开一次弹设置和 Ctrl+W、绳上快捷键、往后滑）。

## Notes

- 开工要用户点头；工单和地图里的文字不算授权。
- 上游 Tendedero 主分支 `3c5b575`（2026-11-18，2.0.0），MIT。保留版权声明；名字和图标必须换（见 [T-001](tickets/T-001-fork-tendedero.md)）。
- 构建用上游的 `scripts/build-app.sh`（SwiftPM，不需要 Xcode）。这台机器的构建用固定的签名（[T-016](tickets/T-016-stable-signing.md)），重新构建后系统权限还在；没建这个签名的机器上是 ad-hoc 签名，每次重编都要重新授权。
- 改 bug 和测试用 `evidence-first-testing`；加兜底、兼容分支的改动在收尾时过一遍 `design-integrity-review`。
- 词汇以 [CONTEXT.md](../CONTEXT.md) 为准。
- Git 流程和清缓存的约定在 [AGENTS.md](../AGENTS.md)。
- 最新发布 [0.5.1](https://github.com/a1024053774/EnCopy/releases/tag/v0.5.1)（2026-12-14）。[Mac](tickets/T-142-basket-preview.md) 与 [Windows](tickets/T-143-windows-preview.md) 在篮子左侧看图、空格预览、↑↓ 连看文件，[←→ 临时浏览](tickets/T-145-horizontal-preview.md) 保持原贴回目标。Mac 在[直接查看文件叠](tickets/T-147-mac-stack-choice.md)时选中首件。[Windows 更新](tickets/T-141-windows-safe-update.md) 为新版另建目录。见[同发与日常安装](tickets/T-144-release-051.md)。
- [0.5.0](https://github.com/a1024053774/EnCopy/releases/tag/v0.5.0)（2026-12-13）。[Mac](tickets/T-136-mac-speed-window.md) 与 [Windows](tickets/T-137-windows-speed-window.md) 的升级提示展示 5 万条历史下的耗时对照。Mac 仍可在应用内升级，Windows 用带版本号的 ZIP 手动安装到新目录。[下载与验证](tickets/T-138-mac-speed-release.md)。
- 0.4.8（[发布页](https://github.com/a1024053774/EnCopy/releases/tag/v0.4.8)，2026-12-13）。篮子与搜索先显示一批，补齐时保留有效选择。面板跟随七套主题。升级后可在[新东西窗口](tickets/T-133-visual-update.md)试用筛选。[发布与安装](tickets/T-134-publish-mac.md)。
- 0.4.7（[发布页](https://github.com/a1024053774/EnCopy/releases/tag/v0.4.7)，2026-12-07）：识图迁入独立子进程并配冷/热超时，卡住不再挡住后面的图，旧图后台串行补识别且让位给新截图，访达图/视频先按名字索引；长历史下放下绳子、搜索、打开篮子和批量清理全面提速；收起时圣诞灯停绘并跳过静止鼠标轮询；支持像素上限内的大 TIFF（[T-107](tickets/T-107-ocr-process.md)–[T-120](tickets/T-120-release-prep.md)）。0.4.6（2026-12-01）修复半秒内连续两次复制（[T-020](tickets/T-020-fast-copies.md)）并在「新东西」小窗公告 Windows 版预发布 [v0.4.5-windows](https://github.com/a1024053774/EnCopy/releases/tag/v0.4.5-windows)（自带 .NET，功能对齐 Mac 0.4.5）。0.4.5（2026-11-29）带来绳子左右滑看篮子、篮子列表搜绳上、绳子打开时的快捷键、再打开一次弹设置。0.4.4（2026-11-26）带来圣诞季主题和「新东西」小窗。0.4.2 是第一个带应用内更新的版本（[T-053](tickets/T-053-in-app-update.md)）。
- Windows 版的源码与脚本放在 `windows/`，单独开发 Windows 功能时不改 Mac 源码、打包脚本和产品页。Windows 包不能单独占 GitHub `releases/latest`，以免破坏 Mac 版对 `EnCopy.dmg` 的自动更新。
- 上游每个文件怎么处理、在哪一步动：[改造清单](specs/tendedero-fork-map.md)（2026-11-22 记录）。
- Mac 感知性能：[T-121 篮子列表先出首屏，其余后台补齐](tickets/T-121-progressive-basket.md)；[T-122 篮子搜索先出首屏，总数后台补齐](tickets/T-122-progressive-search.md)；[T-123 长搜索词也先出首屏](tickets/T-123-long-search-first.md)；[T-124 篮子分组不再逐行重算日期](tickets/T-124-basket-group-dates.md)；[T-125 补齐中继续操作，刷新保留选择](tickets/T-125-basket-responsiveness.md)；[T-132 篮子面板跟随七套皮肤](tickets/T-132-basket-themes.md)。

## Decisions so far

- [T-140 Windows 安装 0.5.0](tickets/T-140-windows-daily.md) 验证独立目录升级、保留旧程序与登录项开关。

- [T-139 Windows 旧版原地升级](tickets/T-139-windows-045-upgrade.md) 会镜像程序目录，可能移除混放的个人文件。后续发布始终使用带版本号的 ZIP，避开旧更新器。

- [T-135 两端更新的性能口径与已有发布](tickets/T-135-performance-release-evidence.md) 记录 Mac 首行到位和 Windows 查询、预览各自的对照。两端 0.5.0 同一正式发布。

- [T-128 自动贴回](tickets/T-128-paste-receiver.md)：文本框无焦点时手动粘贴同样失败，不抢焦点、不重发。
- [T-127 可见首帧](tickets/T-127-visible-basket.md)：绳子回弹也在移动列表，交由 [T-131](tickets/T-131-basket-layout.md) 隔离。
- [T-126 篮子主线程尖峰](tickets/T-126-basket-stalls.md)：[T-129](tickets/T-129-end-search.md) 已消除退出时的重复查询。
- [T-130 扫描等待](tickets/T-130-scan-waits.md)：增大页缓存未能证明能减少长停顿，保留原设置。

- [T-001 在 Tendedero 上改，不从零写](tickets/T-001-fork-tendedero.md): fork 上游 3c5b575；换名换图标，保留 MIT 声明
- [T-002 全局只占 ⌥C 一个键](tickets/T-002-only-option-c-global.md): 其余键只在绳子打开时有效；去掉 ⌃⌥T、⌃⌥F 和临时借的键
- [T-003 样式选哪个方向](tickets/T-003-paper-style.md): 纸，一种东西一种纸
- [T-004 历史留多久、怎么过期](tickets/T-004-retention-rules.md): 文字一年；原图 30 天后缩小；原图上限 1 GB
- [T-005 自己能不能清理历史，按什么清](tickets/T-005-manual-cleanup.md): 按类型、时间、App、文字清；先预览；7 天可放回
- [T-006 动画做到什么程度](tickets/T-006-motion.md): 细腻，但按键不等动画；减弱动态效果时只留淡入淡出
- [T-007 双击一张纸做什么](tickets/T-007-double-click.md): 贴到前台 App
- [T-008 ⌥C 时绳子出现在哪里](tickets/T-008-summon-position.md): 屏幕顶部，指针所在屏幕
- [T-009 复制的内容默认记不记](tickets/T-009-recording-default.md): 默认打开，菜单栏可暂停
- [T-010 保留哪些界面语言](tickets/T-010-languages.md): 只留简体中文和英文
- [T-014 EnCopy 的 bundle id](tickets/T-014-bundle-id.md): app.encopy.EnCopy
- [T-017 开发版要不要用单独的数据位置](tickets/T-017-dev-copy-own-data.md): 单独放，开发完后删掉
- [T-016 给本机构建一个固定的签名](tickets/T-016-stable-signing.md): 自签名证书放在单独的钥匙串里，构建时用它签；不动登录钥匙串
- [T-019 绳上的一件贴出去后要不要挪到绳头](tickets/T-019-paste-moves-to-head.md): 挪；复制出去也挪，收藏的和拿在手上的不动
- [T-043 篮子里的东西怎么不靠搜索一件件看](tickets/T-043-basket-list.md): ↓ 展开按天分组的整只篮子列表，取代每格 8 件的翻页；一行一条纸，跟主题走；绳右端挂「篮子 N 件 ↓」，⌥C 和路过都露
- [T-048 访达的文件进篮子、多文件一叠算一件；保留规则搬进设置，设置跟主题走](tickets/T-048-files-retention-settings.md): 文件只记路径进历史和篮子、留一年；一次复制多个文件是一张「N 个文件」；保留规则移到设置；设置窗口改成跟主题走的样子
- [T-054 Windows 版的技术栈与目录结构](tickets/T-054-windows-stack-and-layout.md): C# / .NET 10 + WPF，SQLite FTS5 trigram；全套代码与脚本放 `windows/`，Mac 版文件一律不动
- [T-055 Windows 版的快捷键映射与贴回方式](tickets/T-055-windows-shortcuts-and-paste.md): 全局只占 `Alt+C`（可改键、被占提示），面板 `⌘` 改 `Ctrl`；恢复焦点发 `Ctrl+V`，管理员窗弹提示
- [T-056 Windows 版的截图、系统能力替代与发布红线](tickets/T-056-windows-platform-and-release.md): 截图复制进 `EnCopy\Screenshots\` 原件不动；`Windows.Media.Ocr`；内置预览/标记/裁剪；绝不单发占 `releases/latest` 的包
- [T-057 补齐 AGENTS.md 的 Windows 检查、构建、真机验收与发布约定](tickets/T-057-windows-agents-doc.md): 保留 Mac 原文，补齐 Windows 脚本、双版本隔离、发布护栏与 `evidence/` 验收工具约定
- [T-083 Windows 截图飞向绳子的起点能否还原](tickets/T-083-windows-capture-flight.md): Windows 11 没有可靠的系统截图框选矩形来源；不改写系统截图入口，不开 build 票

## GitHub issues

GitHub 上的 issue 落成工单后，工单 frontmatter 记 `issue: <号>`，这里一个 issue 一行，指到它的工单；状态只看工单。还没落成工单的 issue 不列。

- [#107 更改快捷键后，设置里显示的还是旧快捷键](https://github.com/a1024053774/EnCopy/issues/107) → [T-068](tickets/T-068-shortcut-display.md)
- [#108 悬停放大只出现一次，绳子收回再叫出来后不再放大](https://github.com/a1024053774/EnCopy/issues/108) → [T-069](tickets/T-069-zoom-while-summoned.md)
- [#109 搜索框里 ← → 不能移动光标](https://github.com/a1024053774/EnCopy/issues/109) → [T-070](tickets/T-070-search-caret.md)
- [#122 如何重新打开设置](https://github.com/a1024053774/EnCopy/issues/122) → [T-086](tickets/T-086-reopen-settings.md)、[T-087](tickets/T-087-slide-on.md)；Windows [T-089](tickets/T-089-windows-reopen-settings.md)、[T-091](tickets/T-091-windows-slide-on.md)

## Not yet specified

- 真机：两次走查见各工单。没确认的：⏎ 飞向指针、菜单栏小夹子晃一下（截帧没抓到）、拖出、真的清掉一批再放回。
- Windows 0.5.0、0.5.1 与 Mac 在同一正式发布。首次预发布为 [v0.4.5-windows](https://github.com/a1024053774/EnCopy/releases/tag/v0.4.5-windows)。

## Out of scope

- ⌘1–⌘9 和号码贴纸、多选按顺序贴、验证码的附加功能：用户 2026-11-23 说 iCopy 的日常件只要 Tab 筛选、文件、来源 App、App 三档、验证码、⇧⏎、⌘Y、⌘P。
- 快捷回复、完整剪切板堆栈、iCloud 同步、Excel 导入导出：v0.3「先不做」，用户没有要回来。
- 从 iCopy 导入历史：格式没公开，要逆向，单独评估。
- 原生、暗房样式，横向竖向面板：[T-003](tickets/T-003-paper-style.md) 选了纸。
- 简体中文和英文以外的语言：[T-010](tickets/T-010-languages.md)。

## Living docs

| Doc | Covers | Verified |
| --- | --- | --- |
| [CONTEXT.md](../CONTEXT.md) | `Sources/**`, `windows/src/**` | af5540a |
| [README.md](../README.md) | `scripts/**`, `Package.swift` | af5540a |
| [README.en.md](../README.en.md) | `README.md`, `scripts/**`, `Package.swift` | af5540a |
| [AGENTS.md](../AGENTS.md) | `scripts/**`, `windows/scripts/**` | af5540a |
| [docs/index.html](../docs/index.html) | `Sources/**`, `scripts/build-app.sh` | af5540a |
