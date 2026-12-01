---
id: T-088
title: Windows 篮子列表里打字，绳上的也搜得到
type: build
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-084](T-084-search-line-from-list.md)（提交 `8881710`，PR #144）：`Alt+C` 后按 ↓ 打开篮子列表再打字，现在只筛篮子里的，挂在绳上的搜不到。

规则和 Mac 一样：

- 列表开着、打了字时，绳上对得上的排在列表最上面一组「绳上」，按它们在绳上从左到右的顺序（收藏的在前，然后从新到旧）；下面照旧是篮子里对得上的，按今天、昨天、本周、按月分组。拿在手上的那件不列。
- ↑↓、← → 跳组、⏎、⇧⏎、`Ctrl+P`、`Ctrl+Y` 对「绳上」一组的行和别的行一样用；对绳上那件做，就是对绳上那张纸本身做，不另挂一张、不挤掉绳上别的。
- 种类筛选（Tab、标签）的件数也算上「绳上」那一组；篮子把手的件数仍只算篮子里的。
- 没打字时列表照旧只列篮子里的；绳子本身照原样挂着，不跟着筛。
- 搜索框占位字改成「打字搜索绳上和篮子里的」，什么都没对上时写「绳上和篮子里都没有对上的」。

## Acceptance

- [x] 本地检查：列表开着打字，绳上对得上的在最上面一组「绳上」，篮子里的照旧分组跟在后面；⏎ 贴的是绳上那张纸本身；`Ctrl+P` 收藏的是绳上那张；种类件数算上绳上的、把手件数不算；筛到图片时绳上的文字不列。检查在改动前的版本上失败。
- [x] 真机：绳上和篮子里各一条带同一串数字的文字，`Alt+C` → ↓ → 打这串数字，列表最上面「绳上」一组是绳上那条，⏎ 贴进记事本测试标签（贴完 `Ctrl+Z` 撤掉）。留截图。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

实现：`LoadBasket` 在有查询时把 `History.Search` 命中的绳上项按 `_lineItems` 的从左到右顺序组成最上方「绳上」组；拿在手上的路径排除。绳上组直接引用绳上卡片对象，所以 Enter、Shift+Enter、Ctrl+P、Ctrl+Y 都作用在原纸，不复制上绳、不挤掉其他纸。种类筛选计数包含绳上匹配，`BasketCount`/篮子把手仍只统计篮内项；空查询不建「绳上」组。占位和空结果文案改为同时说明绳上与篮子。

证据优先：新契约 `BasketSearchIncludesLineItems` 在改动前红灯，失败为 `Assertion failed: Searching with the list open must produce line and basket groups`；同一检查在实现后 `[PASS]`。完整 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 输出 `[check] PASS`。

真机走查（2026-12-01，工具 `evidence/tools/walk.exe`，源码在 `evidence/tools/walk-src`，可用 .NET 10 重建）：先退出日常版并记录 `walk-state.json`；开发版干净数据中复制一条 `T088 58213 basket source`、12 条填充项、一条 `T088 58213 rope source`。在记事本测试标签前台按 `Alt+C` → ↓ → 输入数字串。`search-58213.png` / `search-58213-crop.png` 显示最上方「绳上」组为 `T088 58213 rope source`，下面「今天」组为 `T088 58213 basket source`。Enter 后 `pasted-rope-source.png` 与前台标题证明贴入的是绳上那条；随后 `Ctrl+Z` 撤销、`Ctrl+W` 关闭测试标签。`after-close-test-tab.png` 记录清理后状态。收尾 `clean-dev.ps1` 已清空开发版数据，日常版已按 `walk-state.json` 恢复，修饰键干净。
