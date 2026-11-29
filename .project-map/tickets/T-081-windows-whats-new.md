---
id: T-081
title: Windows 更新后第一次打开弹「新东西」小窗
type: build
status: closed
blocked_by: [T-067]
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-074](T-074-whats-new.md)（提交 `57a429e`）：Windows 应用内更新完成后第一次打开新版，用一个不大的小窗说明这一版的新东西；新装不弹，同一版本不弹第二次，换回旧版不弹，没写新内容的版本不弹但记下版本。每一版的新东西写在 App 里不联网。窗口可用真实主题画一小段绳配图，提供「知道了」，主题相关更新可提供「换上这个主题」。排在本次启动其他引导框后面。检查更新频率按用户 2026-11-28 的要求为「启动时一次 + 每小时一次」。

## Acceptance

- [x] 本地检查：新装不弹且记下版本；同一版本第二次不弹；从没记版本的老用户更新上来会弹；只弹一次；跳版本也弹；换回旧版不弹；没写的版本不弹但记下。
- [x] 真机/本地模拟：从旧版更新到新开发版后第一次打开弹窗，按钮行为正确；再开不弹。留截图。
- [x] 检查更新为启动时一次加每小时一次。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

2026-11-29，devin。

### 做了什么

- 新增 `WhatsNew` 版本门禁：启动时先记录本次版本；新装不弹，老用户从没记版本或从更旧版本升级会弹；同一版本、回退旧版和没写内容的版本不弹但记下版本。0.4.4 内置两条新内容，关联圣诞季主题。
- 新增 `WhatsNewWindow`：420 宽小窗，真实主题小绳图、两条说明、「知道了」按钮；当前不是关联主题时提供「换上圣诞季」，点击后换主题并关闭。
- 设置页主题卡和「新东西」窗口共用 `ThemeScene`，避免两套主题小图越改越分叉。
- 启动流程在首次引导仍挂起时不排队；引导关闭后再排「新东西」。检查更新仍是启动后一次加每小时一次（`WindowsUpdater.CheckEvery == 1h`）。

### 红灯证据

先加入 `WhatsNewUpdateWindowAndFrequency` 契约测试，不改实现。聚焦编译失败，共 18 个错误：没有 `WhatsNew` / `WhatsNewWindow`，`AppSettings` 没有 `WhatsNewSeenVersion`。

### 绿灯证据

- 聚焦：`[PASS] WhatsNewUpdateWindowAndFrequency`；离屏渲染 `evidence/T-081/offscreen/00-offscreen-whats-new.png`。
- 全量：`powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 输出 `[check] PASS`，30 项检查全过。

### 真机走查

走查状态写入 `evidence/T-081/walk-state.json`：日常版走查前在跑，先退出；走查结束清开发版并恢复日常版。为模拟更新，先把开发版设置写成已引导老用户、`WhatsNewSeenVersion=0.4.3`、暂停记录，再启动新构建的 0.4.4 开发版；不碰系统剪贴板。

1. 第一次启动后小窗出现，标题 `EnCopy 0.4.4 的新东西`，窗口约 420×310，内有圣诞季绳图、两条说明、「知道了」和「换上圣诞季」：`evidence/T-081/whats-new-first-launch.png`，细节 `whats-new-first-launch-crop.png`。
2. 用 UIA 点「换上圣诞季」后窗口关闭，`Settings.json` 变为 `Theme=christmas`、`WhatsNewSeenVersion=0.4.4`：`evidence/T-081/after-use-christmas.png`。
3. 重启开发版后没有再次出现小窗：`evidence/T-081/second-launch-no-whats-new.png`。
4. 再把测试设置重置成 `Theme=paper`、`WhatsNewSeenVersion=0.4.3` 启动一次，用 UIA 点「知道了」后窗口关闭，主题仍是 `paper`，版本记为 `0.4.4`：`evidence/T-081/after-got-it-confirmed.png`。

工具：`evidence/tools/walk.exe` 的 `uia/uia-invoke/shot/fg/idle`。源码在 `evidence/tools/walk-src`，可按原方式用 .NET 10 重建。
