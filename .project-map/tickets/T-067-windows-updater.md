---
id: T-067
title: Windows 应用内更新与发布打包脚本
type: build
status: closed
blocked_by: [T-066]
claimed_by: devin
supersedes:
---

## What to build

实现 Windows 版的自签名发布打包脚本与应用内检查更新闭环，同时从架构与代码层确保绝不污染 Mac 版的 `releases/latest/download/EnCopy.dmg` 自动更新通道。依据 [T-056](T-056-windows-platform-and-release.md)。

包含内容：

- **证书与打包脚本（`windows/scripts/`）**：
  - `make-signing-identity.ps1`：在本机用户专属目录 `%LOCALAPPDATA%\EnCopySigning\` 生成固定 10 年期自签名代码签名证书（若已存在则跳过）；
  - `make-package.ps1`：构建日常版 `EnCopy`、用上述固定证书做 Authenticode 签名，并打包输出带版本号的归档和 `windows/build/EnCopy-windows-x64.zip`（与 Mac 版的 `EnCopy.dmg` 资产名完全隔离）。
- **应用内更新器（Windows 版 `Updater`）**：
  - 启动时查询一次，此后每小时查询一次 GitHub Releases API（设置「通用」页可手动点「检查更新」，「自动更新」开关默认关闭）；开发版（`EnCopy Dev`）不检查更新。
  - **资产检索规则（保护 Mac 更新线）**：遍历 Releases 列表（支持包含 `prerelease`），跳过草稿，寻找**带有 `EnCopy-windows-x64.zip` 资产的最新非草稿 Release**（从而纯 Mac 版发布自动跳过，Windows 预发布版也能被正常检查到）。
  - 发现新版本时托盘图标右下出现小圆点、托盘菜单顶部出现「更新到 x.y.z 并重启…」，弹窗仅展示发布说明第一段「新东西」并请求确认。
  - 确认后下载 `EnCopy-windows-x64.zip` 解压到临时目录，校验目标主程序版本号更新且 Authenticode 签名证书公钥指纹与当前正在运行的日常版一致（任意一项不符、或当前进程未签名时一律拒绝安装，原程序纹丝不动并引导去发布页手动下载；安装目录写权限受限也优雅报错）；校验通过后拉起独立延时替换脚本，主进程正常退出释放 `.exe` 文件锁，替换完成并自动重新启动新版。

## Acceptance

- [x] `make-signing-identity.ps1` 与 `make-package.ps1` 能产出经过固定自签名证书签名的 `EnCopy-windows-x64.zip`，内置许可证等必要文件；脚本绝不触碰 `docs/index.html` 或执行 GitHub 发布命令。
- [x] 版本号比较、跳过草稿与不含 `EnCopy-windows-x64.zip` 的纯 Mac Release、识别包含该资产的 `prerelease` 与合并正式版逻辑全部正确；「自动更新」默认关闭；开发版不检查更新。
- [x] 签名校验严格：未签名、他人的证书签名、签名后文件被篡改、或版本号不高于当前的更新包一律拒绝替换，原安装目录不受任何影响；第一段「新东西」提取逻辑与 Mac 版对齐。
- [x] `windows/scripts/check.ps1` 覆盖版本比较、Release JSON 解析、签名/防篡改拦截、模拟 ZIP 解包与替换脚本行为并全绿。
- [x] **本地模拟真机验收（严禁真建 GitHub Release）**：用本地 HTTP 服务模拟 GitHub Releases JSON 响应并挂接真实签名的低版本与高版本 `EnCopy-windows-x64.zip`，验证从托盘提示点更新 → 验签 → 退出替换 → 自动拉起新版且历史数据完好，留截图与日志在 `evidence/T-067/`。

## Resolution

实现与验收已于 2026-11-29 完成。

- 打包：新增 `windows/scripts/make-signing-identity.ps1`（当前用户固定 10 年自签名代码签名证书，记录到 `%LOCALAPPDATA%\EnCopySigning\`）与 `make-package.ps1`（构建日常版、Authenticode 签名主程序、产出 `windows/build/EnCopy-windows-x64.zip`）。脚本不创建 GitHub Release、不修改 `docs/index.html`，也不触碰 Mac 的 `EnCopy.dmg` 通道。
- 更新器：新增 `windows/src/EnCopy/Updater.cs`。启动后一次、此后每小时遍历 Releases 列表；跳过草稿和没有 `EnCopy-windows-x64.zip` 的纯 Mac Release，接受带该资产的 prerelease。开发版不检查，「自动更新」默认关闭。
- 安全边界：下载后解包校验主程序存在、版本更高；用 WinVerifyTrust 验证当前 exe 与新 exe 的 Authenticode 摘要，并比较签名证书公钥 SHA-256 指纹。未签名、异证书、篡改、旧版本或安装目录不可写都拒绝，原程序不动。确认后由独立 PowerShell 脚本等主进程退出、robocopy 镜像替换并重启。
- UI：托盘图标右下圆点、托盘顶部「更新到 x.y.z 并重启…」，设置「通用」页显示版本/状态、自动更新开关和立即检查；确认框只展示发布说明第一段。
- 契约：`WindowsUpdaterReleaseSignatureAndReplacement` 覆盖版本比较、Release 解析、第一段新东西、坏包、同证书签名接受、未签名/篡改拒绝、频率和开发版关闭；最终 `windows/scripts/check.ps1` 全绿（`evidence/T-067/check-final.log`）。
- 本地模拟真机：低版本 0.4.3 + 本地 HTTP Release + 高版本签名 zip，托盘确认后实际替换并自动重启为 0.4.4，隔离数据目录保留。报告在 `evidence/T-067/walk-report.md`。
- 真实发布验收（2026-12-01，`v0.4.5-windows` 预发布）：日常版从签名的 framework-dependent 0.4.4（`0.4.4+31c2189e74ac1b2a60fc55c2ed0d0f7456f92665`）真实更新到 self-contained 0.4.5（`0.4.5+d7087cc4eefd2177508c6ff5ffa2019e823ac059`）。重启后 8 秒检查到更新，托盘菜单顶部出现「更新到 0.4.5 并重启…」；确认框第一段是发布说明的「EnCopy 有 Windows 版了…」。确认后下载、验签、robocopy 镜像替换并自动重启。新 exe 的签名者仍是固定证书 `C6095E85E64B4411C61B05F32BCAF2F87477A167`；安装目录有 `coreclr.dll`、`hostfxr.dll`，`EnCopy.runtimeconfig.json` 用 `includedFrameworks`。Alt+C 能叫出绳子；`Notes` 文件 122→122、SQLite `item` 行 122→122，篮子计数 109，原历史保留。首次引导框没出现，也没有点。截图和状态在 `evidence/release-0.4.5/update-test/`（`01`–`10` 与 `walk-state.json`）。
