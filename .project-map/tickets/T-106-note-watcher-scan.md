---
id: T-106
title: 降低笔记监听全量历史扫描
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes:
---

## What to build

稳定性走查性能采样显示，每次复制文本后，EnCopy 自己写入 Notes 文件夹也会触发 `NoteWatcher`；防抖回调随后多次调用 `History.AllEntries`/`RecentEntries` 做全量历史扫描。历史越大，单次复制后的后台 CPU 越高，50k 历史时尤其明显。

在不改变外部编辑、删除、重命名、快速查看刷新、篮子刷新和 watcher 防抖语义的前提下：

- `NoteWatcher` 防抖期间收集具体变更路径；watcher 缓冲区错误仍回退全量扫描；
- `Line` 增加按路径刷新、按路径查缺失和按路径修剪的重载；
- App 的 watcher 回调只处理本批变更路径，内部复制产生的监听回声不再扫描全部历史；
- 保留全量路径作为错误/兼容回退，并用现有外部编辑与删除回归验证。

## Acceptance

- [x] `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过。
- [x] 同一台机器、同一份 50k 数据、同一测量命令，全量路径与目标路径耗时差异超过噪声。
- [x] 外部编辑仍更新文本/索引/篮子，外部删除仍取下并清历史。
- [x] PR 描述最后三行写清 Works / No regression / Risk / undo。

## Resolution

- 实现：`NoteWatcher` 在 350ms 防抖窗口收集创建/修改/删除/重命名路径，重命名同时带旧路径和新路径；watcher `Error` 事件把回调标成全量回退。`Line` 增加按候选路径执行的 `RefreshNotes`、`MissingNotePaths`、`PruneMissingFromLine` 与 `PruneMissingBasketNotes` 重载；`History.EntryFor` 只查询单条历史，供篮子笔记定向刷新使用。App 的监听回调按本批路径处理，只有 watcher 错误回退才走原全量路径。
- 检查：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过（输出保存于 `evidence/T-106-check.log`）；现有 `NotesExternalEditWatcherAndRefresh` 覆盖外部编辑、外部移出、索引刷新和绳子移除。
- 性能测量：同一台机器、同一份 `evidence/T-105/template-50k`（50,000 项）、同一 `note-refresh` 测量命令，前后交替 3 次。全量路径中位分别为 7344.598 / 7010.898 / 6664.413 ms；评审修复后目标路径中位分别为 0.344 / 0.342 / 0.353 ms。按三次中位数的中位数计算 7010.898 → 0.344 ms，降低 99.995%。原始结果在 `evidence/T-106-note-refresh-results.json` 与 `evidence/T-106-note-refresh-after-reviewfix.json`。
- 合并评审修复：同一路径键下有多条大小写变体时，删除/刷新优先精确匹配，只有没有精确行时才回退大小写兼容匹配；回归检查直接构造双变体行，确认删除一个变体不误删另一个。提交 `3d1f49d`；该修复与 T-093 评审修复同在工作树跑 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`，结果 PASS（`evidence/review-fix-check.log`）。
- 提交：718e9e4。
