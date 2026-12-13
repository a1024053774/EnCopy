---
id: T-134
title: 发布 Mac 0.4.8，安装正式副本并同步下载信息
type: build
status: closed
blocked_by: [T-133]
claimed_by: codex
supersedes:
---

## What to build

从 main 用固定签名做通用 DMG，版本号沿用补丁递增。发布 Mac 正式版，只上传 EnCopy.dmg。安装发布映像里的日常版并核实运行身份。以实际 DMG 大小更新中英文 README、产品页和地图，清理本轮开发缓存与临时目录。保留非测试开发数据。

## Acceptance

- [x] 核对 DMG 内版本、架构、标识和签名与已安装版本的升级条件。GitHub 最新正式版指向发布提交，说明含升级、未公证和安装步骤。
- [x] 安装 DMG 内日常版，核对签名、进程与更新提示。关闭虚拟屏，不遗留开发实例。
- [x] 下载信息与实际发布一致，PR 合并后清理缓存，检查工作区和证据。

## Resolution

2026-12-13，[v0.4.8](https://github.com/a1024053774/EnCopy/releases/tag/v0.4.8) 指向 [#211](https://github.com/a1024053774/EnCopy/pull/211) 合并后的 c62e762。签名开发版与正式包产品代码一致。只发布 Mac，唯一附件 EnCopy.dmg，4,096,135 字节。固定本机签名，未公证。中英文 [发布说明](../release-0.4.8.md) 含「仍要打开」步骤，第二节含纸与霓虹的示例图。GitHub 最新正式版、tag 指向、发布说明、图片及 latest 下载内容均已核对。

- 在干净 main 上运行 `scripts/make-dmg.sh`，只读挂载。验证 bundle id、最低系统版本、Applications 链接、两种架构与签名。用 0.4.7 公开包和本机副本各自的 designated requirement 运行产品的 `Updater.verify`，两者均接受 0.4.8，拒绝同版。第一版检查脚本的 lipo 参数顺序有误，临时路径别名也导致卸载失败。保留原日志，手动卸载两个只读卷，改用规范路径和架构列表后重新验证成功。
- [#212](https://github.com/a1024053774/EnCopy/pull/212) 更新了中英文 README 和产品页。合成 607 件记录，用开发版同一 SwiftUI 搜索面板生成 1200 × 960 的两张配图。核对中英文版下载链接、大小、分类名称、描述和选中色条。未修改 Windows 发布。
- 本机证据在 evidence/T-134/。打包、检查、公开验证、安装分别由 package.sh、dmg-check.sh candidate、verify-public.sh、dmg-check.sh release 执行。历史和开发库均只作本机核对。清缓存后检查实际打开的数据库路径，保留非测试文件。

下载已发布的 EnCopy.dmg，逐字节比对后挂载，从中用 ditto 暂存并验签，正常退出旧版后替换。/Applications/EnCopy.app 为 app.encopy.EnCopy 0.4.8，安装后签名和两种架构核对通过。辅助功能树确认出现「EnCopy 0.4.8 的新东西」及示例链接，留给用户自行操作。日常进程打开原历史库。核对安装后再清理约 623 MB 编译缓存、14 MB 构建目录和临时验证程序。虚拟屏和两个只读挂载点均已退出，没有 encopy-* 临时目录、开发进程或遗留打包任务。原始证据保留在本机，没有上传屏幕内容。
