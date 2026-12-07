---
id: T-098
title: 修复微软拼音组合串提前触发搜索
type: build
status: closed
blocked_by: [T-092]
claimed_by: devin
supersedes: []
---

# T-098 修复微软拼音组合串提前触发搜索

## What to build

T-092 第二轮真机验证发现：在搜索框用微软拼音输入 `ceshi` 时，尚未选择/提交候选，组合串（如 `ce'shi`）已经写进 `Line.Query`，绳面板提前显示 `0 of 4` / 无结果；按 Space 提交 `测试` 后又能正确找到中文笔记。组合阶段的临时文本不是用户最终查询，不应触发搜索、匹配计数或“无结果”状态。

修复要求：

- IME 组合字符串存在时，不把临时组合文本同步进 `Line.Query`。
- 提交或取消组合后，搜索框最终文本仍同步进 `Line.Query`。
- Enter 在组合期间仍交给 IME，不贴回、不收起绳；既有按键路由行为不变。
- 英文/数字直接输入、粘贴搜索、清除搜索行为不变。

## Acceptance

- [x] `windows/scripts/check.ps1` 全套检查通过。
- [x] 真机微软拼音走查：组合 `ceshi` 时不提前显示无结果；提交 `测试` 后能搜到对应中文笔记。
- [x] Resolution 记录命令、结果、证据文件和提交号。

## Resolution

修复在 `windows/src/EnCopy/LinePanel.xaml.cs`：搜索框用 WPF `TextCompositionManager` 的开始/更新/完成事件跟踪组合状态；组合中不把临时文本同步进 `Line.Query`，组合完成或取消后再同步最终文本。第一次只查 IMM32 组合串的实现经真机验证无效，因为 `TextChanged` 发生时该接口不能保证看到组合串；第二次改用 WPF 组合事件后通过。

验证：

- `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`：PASS（`evidence/T-098/check-second.log`）。
- `powershell -ExecutionPolicy Bypass -File windows/scripts/build-app.ps1`：PASS（`evidence/T-098/build-second.log`）。
- 真机微软拼音走查（干净 EnCopy Dev，确认输入法指示为 `中`）：
  - ASCII 搜索 `T098R-213923` 立即显示 `1 of 1`。
  - 未提交组合 `ce'shi` 和候选窗出现时，不再提前显示 `0 of ...` 或 “Nothing matches”。
  - 组合中 Enter 不贴回、不收起绳。
  - Space 提交 `测试` 后约一秒内正确显示 `1 of 1`。
  - Esc 取消组合后恢复空搜索，绳不关闭。
  - 证据：`evidence/T-098/retest/03-ime-composition-uncommitted.png`、`05-committed-chinese-search.png`、`06-escape-cancelled-composition.png`、`observations.txt`；录屏 `C:\Users\Administrator\screencasts\rec-2e2504e7-dde2-484c-9ba1-776c3b836f99\rec-2e2504e7-dde2-484c-9ba1-776c3b836f99-edited.mp4`。
- Review 修复后真机复查：组合事件/TextChanged 顺序可能让首个字母先进入查询；现把查询同步合并到 dispatcher，并把 WPF 组合状态纳入按键路由。已选中文卡片在输入 `ceshi`、Esc 取消并等待 2 秒后仍保持选中；提交 `测试` 和 ASCII 搜索正常（`evidence/T-098/check-reviewfix3.log`、`evidence/T-098/reviewfix3/03-composition-before-escape.png`、`05-after-escape-stable.png`、录屏 `rec-216e5ed1-3b09-4392-996a-6130db49fec5-edited.mp4`）。

提交号：`b1d192b` 及 review 修复提交。
