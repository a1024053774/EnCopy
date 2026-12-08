---
id: T-118
title: 审查发现的识图、刷新和隐藏计时问题逐项核对
type: build
status: closed
blocked_by: [T-117]
claimed_by: devin
supersedes:
---

## What to build

逐项复现审查里看到的四处；复现不了就写出证据并关掉：

1. 「最近清掉」整批放回时，从来没识别过的图不能被记成已识别；识别过但没有字的图仍要记成已识别。
2. `SearchIndex.onChange` 不再手动 `objectWillChange.send()` 后，绳子放下且正在搜索时，新识别到的字到达，绳上卡片的高亮和篮子列表都要更新。写检查证明。
3. T-110 收起时跳过鼠标计时：列出收起状态 `tick()` 要做的每一件事，说明由 `HiddenMouseState`、`hotZoneSince`、`hasOpenGaps` 哪一个管着，或为什么不需要管；有漏就补并加检查。
4. 升级后补识别 `ocr_modified IS NULL` 的旧图必须一张一张来，主线程不卡；记下 1000 张旧图时补识别总时间和 CPU。

## Acceptance

- [x] 四项都有结论和证据；能复现的修掉，复现不了的写明为什么关闭。
- [x] 新检查在改前失败、改后通过。
- [x] 1000 张旧图补识别的总时间、CPU 和主线程证据写入工单。
- [x] `scripts/check.sh` 通过。

## Resolution

完成，四处结论如下。

1. **整批放回把未识图记成已识图：复现并修复。**
   - red：`evidence/T-118/check-red.log`。改前「Recognized words arriving during a search show the line card」和「update the open basket list」都通过后，在「A never-read picture keeps no words marker in its clearing entry」失败；这正好证明问题存在。
   - 修复：`Clearing.clear` 写 manifest 时，只有 `ocr_modified` 非空的图片才保留 `words` 完成标记；`putBack` 直接把可选的 `entry.words` 交给 `history.recordImage`，不再用空字符串冒充「识别过」。识别过但没有字的图仍保留非 nil 的空串标记。
   - green：`evidence/T-118/check-green.log`。

2. **去掉手动 `objectWillChange.send()` 后搜索刷新：未复现，行为正确，补了证明。**
   - 新检查证明识图结果到达时，正在搜索的绳上卡片出现、`matchCount` 更新、`objectWillChange` 有发布；篮子已打开时列表也出现这张图。
   - 这两个行为在改前代码上也通过（同一份 red 日志 PASS 194–196），所以这项关闭，不改产品代码。
   - 写检查时发现过一个测试工具问题，不是产品问题：第二个 `Line` 会恢复上一张图，两个识别worker共用同一个一次性 semaphore，第一个 worker 把唯一信号吃掉，第二个永远等不到。检查改用一旦打开就放行所有 worker 的 `OpenGate`。

3. **收起时 `tick()` 审计：漏了全屏设置变化，已补。**
   - 菜单栏停留展开：指针位置由 `HiddenMouseState.mouse` 管；已经开始计时的停留由 `hotZoneSince` 管，计时未完不能睡。
   - 点菜单栏后的抑制：点击本身不是隐藏 tick 的工作；`menuBarSuppressed` 只在指针离开菜单栏时解除，离开一定会改变 `HiddenMouseState.mouse`，所以不需要单独比特。
   - 新东西出来露一下：露出由到来路径直接 `reveal(peekFor:)`，不靠隐藏 tick 发现；`liveCount` 仍在 `HiddenMouseState` 里，数量变化会叫醒下一次 tick。
   - 关闭掉落空位：`hasOpenGaps` 管，空位没关不能睡；`closeGaps()` 收掉后无后续 tick 工作。
   - 换屏、换桌面/Space、App 前后台变化和菜单栏展开开关：都会递增 `MouseConfiguration.version`，也就是 `HiddenMouseState.configuration`。
   - **漏洞**：`FullScreen.showLineOver` 改变全屏 App 是否挡绳子，但原来不改 configuration；如果指针静止、绳子收起，tick 会一直睡。现在它也递增同一个版本。`evidence/T-118/check-red-hidden-compile.log` 是改前红色证据（新检查引用的版本接口不存在）；green 中「Changing full-screen behavior wakes hidden mouse ticks」通过。

4. **旧图补识别：一张一张来，主线程不卡。**
   - 检查里用并发计数证明补识别 worker 最大并发是 1，顺序仍是新的先补。
   - 1000 张合成旧图测量命令：`scripts/perf.sh backfill 1000`；结果见 `evidence/T-118/backfill-1000.log`：wall 388.1 秒，总 CPU 267.2 秒，最大并发识别器 1，最后无未补图。
   - 测量同时派生一个每 0.5 秒触发的 main-thread 回调，用来证明主线程没有被补识别堵住：753 / 约 776 个半秒回调按时跑到。

另外把 `FullScreen.swift` 加进 `scripts/check.sh` 的检查编译清单；`scripts/perf.swift` 的 bench 程序现在会先处理 `--encopy-ocr`，否则测量程序自己作为识图子进程启动时不会走 OCR 分支。
