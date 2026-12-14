---
id: T-144
title: 两端同发 0.5.1 并安装签名日常版
type: build
status: closed
blocked_by: [T-141, T-142, T-143]
claimed_by: codex
supersedes:
---

## What to build

Mac、Windows 首次升级时都能看懂图片预览和翻页。用合成素材示范，不展示个人记录。正式发布同一 v0.5.1，Mac 使用 EnCopy.dmg，Windows 使用 EnCopy-windows-x64-0.5.1.zip。更新产品页、说明和项目约定。

## Acceptance

- [x] 独立复核、全套检查与两端签名走查已过。版本与发布稿、安装说明和已测性能范围一致。
- [x] 从合并后的主分支构建并验签，验证旧版不会触发镜像安装，在同一正式发布中核对两个下载。
- [x] 两台机器从公开包安装日常版，核对启动、签名、原历史库与原设置。确认没有遗留测试进程，清理本轮可再生缓存。

## Resolution

从 main 的 3b081a2 发布 [v0.5.1](https://github.com/a1024053774/EnCopy/releases/tag/v0.5.1)。本机证据位于 evidence/T-144。Mac 的 T-142、T-145、T-147 和 Windows 的 T-141、T-143 记录了各自的反例与处理。独立上下文复核采用同模型，覆盖更新交接、预览和发布说明。最后的文件叠和空格修正用实际反例、PR 复核和签名真机确认，未重复委派评审。

- 检查旧版 Mac 的首段解析，172 字符，未夹入图片或安装步骤。两端升级窗均使用可点选的合成图。Mac 701 项，Windows 36 组和附加的双语渲染通过。性能数字限定于开发机与加载阶段，见 T-142、T-143。
- 在干净主分支运行 scripts/make-dmg.sh 和 windows/scripts/make-package.ps1 -UseExistingSigningIdentity。DMG 4,213,178 字节，包含 arm64 和 x86_64，Windows x64 ZIP 81,893,720 字节，481 个可读且不重复的条目。两端均接受原签名的升级，拒绝同版。见 preflight.log、zip-check.log、windows.log。
- 草稿与公开下载分别逐字节比对两个附件，正式标签、正文、两张合成插图和 latest 指向一致。见 finish1.log 和 public.log。Windows 真机下载公开包，0.5.0 不自动执行旧安装逻辑，0.5.1 可选中带版本号的 ZIP。见 win-public.log 和 current-feed1.log。后续仍不得发布固定名 Windows ZIP。
- Mac 从公开 DMG 用 ditto 分阶段安装到 /Applications/EnCopy.app，严格验证签名，首次窗口显示 0.5.1 和两张示例。确认原 History.sqlite 在用，两个库完整性检查通过。见 install.log 和 sanity.py。保留开发版原数据。
- Windows 从已核验的公开 ZIP 启动 Programs 下独立的 EnCopy-0.5.1。原登录项保持启用并指向新版。界面出现升级窗，原历史库打开，剪贴板序号不变。旧目录全部 481 个文件的路径、长度、修改时间未变。见 daily1 的 walk-state.json、result.txt 与 win-final.log。回收测试根目录约 1.03 GB，Mac 清理 SwiftPM 344 MiB、已交付包与日常构建副本 93 MiB、旧公开包中转副本和临时验签器。见 win-clean.log、cache.log、cleanup.log、mac-sanity.log。两端均无开发版运行。
- Mac 仍是本地固定签名，未经 Apple 公证。Windows 为自签名 EXE，未对每个运行时库逐个签名。以后自动升级需要为保留的旧版留出空间。若需回退，退出新版，Mac 从 0.5.0 映像恢复，Windows 启动保留的 0.5.0 并核对登录项，原库留在原位置。下载页与文档见 T-146。
