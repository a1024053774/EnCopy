---
id: T-101
title: 修复锁定 History.sqlite 时静默退出
type: build
status: closed
blocked_by: [T-092]
claimed_by: devin
supersedes: []
---

# T-101 修复锁定 History.sqlite 时静默退出

## What to build

T-092 install/database 真机验证发现：开发版 `History.sqlite` 被 `FileShare.None` 独占锁定时启动 EnCopy Dev，没有窗口、没有用户可见错误，进程直接退出。Event Log 记录未处理 `Microsoft.Data.Sqlite.SqliteException`: `SQLite Error 14: 'unable to open database file'`，位置 `History.cs:72`，发生在 `App.OnStartup`。释放锁后同一数据目录可正常启动。证据：`evidence/T-092/install-database/`。

需要修复为可预期行为：启动时数据库不可用不能未处理崩溃/静默退出；至少给用户明确错误并保持应用不无声消失。若能安全地降级运行则需不改变既有数据语义；若语义不明，先选择明确报错退出。

## Acceptance

- [x] `windows/scripts/check.ps1` 全套检查通过，并新增/保留回归断言。
- [x] 真机复查锁定数据库启动有明确用户可见错误，不静默退出；解锁后正常启动。
- [x] Resolution 记录命令、结果、证据文件和提交号。

## Resolution

已完成：启动构造 History 时捕获 SqliteException/IOException/UnauthorizedAccessException，显示本地化错误对话框，包含数据库路径、恢复方法和底层错误；用户确认后干净退出。检查：修复提交 `735dbe5` 上运行 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`，结果 PASS（`evidence/T-101-check.log`）；最终集成分支 `18af815` 的合并回归检查也 PASS（`evidence/merge-regression-check.log`）。真机锁定数据库验证 PASS（evidence/T-101/locked-db/03-locked-db-dialog-visible.png），解锁后正常进入引导。提交：735dbe5 fix(T-101): 明确报告历史数据库锁定。
