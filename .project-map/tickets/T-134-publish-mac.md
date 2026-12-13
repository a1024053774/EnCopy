---
id: T-134
title: 发布 Mac 0.4.8，安装正式副本并同步下载信息
type: build
status: open
blocked_by: [T-133]
claimed_by: codex
supersedes:
---

## What to build

从 main 用固定签名做通用 DMG，版本号沿用补丁递增。发布 Mac 正式版，只上传 EnCopy.dmg。安装发布映像里的日常版并核实运行身份。以实际 DMG 大小更新中英文 README、产品页和地图，清理本轮开发缓存与临时目录。保留非测试开发数据。

## Acceptance

- [ ] 核对 DMG 内版本、架构、标识和签名与已安装版本的升级条件。GitHub 最新正式版指向发布提交，说明含升级、未公证和安装步骤。
- [ ] 安装 DMG 内日常版，核对签名、进程与更新提示。关闭虚拟屏，不遗留开发实例。
- [ ] 下载信息与实际发布一致，PR 合并后清理缓存，检查工作区和证据。

## Resolution
