---
id: T-100
title: 隐藏 Windows Server 上不可用的共享入口
type: build
status: closed
blocked_by: [T-092]
claimed_by: devin
supersedes: []
---

# T-100 隐藏 Windows Server 上不可用的共享入口

## What to build

T-092 媒体/交互真机验证发现：绳子卡片右键选择 `Share…` 后菜单关闭，但超过 3.5 秒没有 Windows 系统共享面板，也没有新窗口出现（证据 `evidence/T-092/media-interactions/windows-after-share.txt` 与录屏）。

诊断结果：这不是 EnCopy 的 payload 组装错误。临时诊断确认 `IDataTransferManagerInterop.ShowShareUIForWindow` 已被调用且返回，但 `DataRequested` 从未触发。按 Microsoft 文档示例独立实现的最小 WPF shareprobe 在同一台 Windows Server 2022 上同样 `show returned`、无共享面板、无 `DataRequested`（`evidence/T-100/shareprobe-screen.png`、`shareprobe.log` 复制件）。Microsoft `IDataTransferManagerInterop::ShowShareUIForWindow` 文档标注 server 支持为「Windows Server 2012 [UWP apps only]」；因此当前桌面实现依赖的系统共享面板在 Windows Server SKU 上不可用。

修复：检测 `ProductType`；在 `ServerNT` / `LanmanNT`（Windows Server/域控）上隐藏 `Share…` 菜单入口，避免给用户一个必然无反应的入口。普通 Windows 工作站 (`WinNT`) 行为不变。

## Acceptance

- [x] `windows/scripts/check.ps1` 全套检查通过。
- [x] 真机复查 Server 上右键菜单不再出现 `Share…`，并记录证据。
- [x] Resolution 记录命令、结果、证据文件和提交号。

## Resolution

进行中。已完成的诊断/验证：

- 诊断：`ENCOPY_SHARE_DEBUG=1` 中 `show hwnd=...` 出现但无 `data-requested`；独立最小 WPF shareprobe 在同一 Windows Server 2022 上同样 `show returned` 但无系统共享面板、无 `DataRequested`（`evidence/T-100/shareprobe.log`、`evidence/T-100/shareprobe-screen.png`）。
- 结论：Microsoft 文档对 Server SKU 标注 `[UWP apps only]`，桌面 Share interop 在 Windows Server 上不可用；产品应避免显示必然无反应的 `Share…`。
- 修复：`WindowsShareService.IsSupported` 读取 `ProductType`，`ServerNT`/`LanmanNT` 返回 false；`LinePanel` 仅在不支持时隐藏 Share 菜单项。工作站 `WinNT` 行为不变。
- 真机验证：Windows Server 2022 (`ProductType=ServerNT`) 私有图片右键菜单中 `Share…` 消失，`Quick Look`/`Markup`/`Show in Explorer`/`Hold`/`Pin`/`Save to Desktop` 等相邻项仍在（`evidence/T-100/server-menu/02-context-menu-no-share.png`）。
- 检查：修复提交 `1cf9e1d` 上运行 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`，结果 PASS（`evidence/T-100-check-final.log`）；最终集成分支 `18af815` 的合并回归检查也 PASS（`evidence/merge-regression-check.log`）。
- 提交：1cf9e1d fix(T-100): 隐藏 Server 上不可用共享入口。
