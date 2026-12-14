---
id: T-140
title: 在原 Windows 电脑安装正式 0.5.0 日常版
type: task
status: closed
blocked_by: [T-139]
claimed_by: codex
supersedes:
---

## What to do

在 Windows 机上从 GitHub 正式发布取回 0.5.0。只解压到全新专用目录，不调用旧版原地替换和清空安装目录的脚本。核对原证书、包版本和运行路径。记录登录项与原日常版状态，保持原来的开关，保留旧程序供回退。真机在输入空闲时操作。验证升级窗、历史库路径和旧目录未变，清理本轮临时文件。

## Resolution

2026-12-13，PASS。在原 Windows 机器上下载 [0.5.0 正式发布](https://github.com/a1024053774/EnCopy/releases/tag/v0.5.0) 的 EnCopy-windows-x64-0.5.0.zip，81,883,951 字节。初次下载连接超时后成功，原 0.4.5 更新器在隔离目录中接受签名升级并拒绝同版。用新目录 Programs 下的 EnCopy-0.5.0 安装，不运行旧版镜像或清空脚本。

在 Windows 交互会话核对空闲、前台和旧进程。移动验签后的目录，退出旧版后启动日常版，确认升级窗、原 History.sqlite 打开、剪贴板变化计数不变。原先登录项已开启且指向旧程序，保持开启，改为新路径并读回核对。旧目录 481 个文件的路径、大小、修改时间保持不变。需要回退时从托盘退出并从原目录启动，在设置中重新开启登录项。

本机 evidence/T-140/ 内 start.sh、validate-win.ps1、go.sh daily1、live.ps1、verify1.log、daily1/ 和 clean.log 记录命令及结果。一次性任务已移除，回收本轮 214,439,761 字节的安装暂存目录。未更改历史内容。
