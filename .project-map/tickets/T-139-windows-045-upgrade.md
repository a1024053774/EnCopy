---
id: T-139
title: 核实 Windows 0.4.5 自动升级对混放文件的影响
type: research
status: closed
blocked_by: []
claimed_by: codex
supersedes:
---

## What to establish

PR #214 的评审指出旧程序替换时会镜像整个安装目录。双端合发前必须确认哪些文件会受影响、哪些附件会触发旧版安装。只在空白测试目录放两个合成文件，用旧更新器的同一命令复现，不接触现有安装。

若确认会删除混放文件，用新版 ZIP 的专有文件名隔离旧版自动安装，对照旧版真实更新列表与新发布的模拟响应。要确认旧版不会选中新包，手动安装说明给出独立新目录，两个平台仍在一个 GitHub Release。附件名和发布时间由维护者决定。旧用户已安装的更新器不会因新版源码修改而改变。

## Evidence

2026-12-13，旧版 v0.4.5-windows 的 WindowsUpdater.ParseReleaseList 按文件名精确匹配，自动更新会跳过人工确认。WriteReplacementScript 对安装目录执行 robocopy /MIR，旧版已经安装到用户机器，更新 0.5.0 的代码不能改变此次替换。

在原 Windows 机器上使用两个空白临时目录，源中放 example.txt，目标中放 unrelated.txt。执行旧替换脚本的镜像命令，合成 example.txt 复制成功，合成 unrelated.txt 被移除。与原签名安装的 EnCopy.dll 链接，调用 WindowsUpdater.ParseReleaseList 和 IsNewer，给定 v0.5.0 与 v0.4.5-windows 两个条目，模拟新标签只改 ZIP 名。

| 0.5.0 的 ZIP 名 | 0.4.5 选中 | 提供更新 |
| --- | --- | --- |
| EnCopy-windows-x64.zip | 0.5.0 | 是 |
| EnCopy-windows-x64-0.5.0.zip | 0.4.5 | 否 |

本机 evidence/T-137/mirror-proof.ps1、mirror-proof.log 和 evidence/T-138/feed-proof.ps1、old-feed.log 保留步骤和结果。避免在不确定安装目录是否专用时触发 0.4.5 自动替换。后续重新启用原文件名之前仍要考虑没有更新的旧用户。

## Resolution

2026-12-13，复现成立。程序目录中的合成额外文件在镜像后消失。只要旧客户端仍在使用，原文件名就会触发它们选择新包。带版本的文件名可让旧更新器跳过此包。手动安装应使用全新专用目录。登录项保存绝对路径，启用过「登录时打开」的用户要在新目录的程序里关闭再开启一次。未改动替换脚本或真实登录设置。本次双端同一正式发布，Mac 保留 EnCopy.dmg，Windows 使用带版本名的 EnCopy-windows-x64-0.5.0.zip 手动安装，不向 0.4.5 提供原地更新。公开验证见 [T-138](T-138-mac-speed-release.md)。
