---
id: T-144
title: 两端同发 0.5.1 并安装签名日常版
type: build
status: open
blocked_by: [T-141, T-142, T-143]
claimed_by: codex
supersedes:
---

## What to build

Mac、Windows 首次升级时都能看懂图片预览和翻页。用合成素材示范，不展示个人记录。正式发布同一 v0.5.1，Mac 使用 EnCopy.dmg，Windows 使用 EnCopy-windows-x64-0.5.1.zip。更新产品页、说明和项目约定。

## Acceptance

- [ ] 独立复核、全套检查与两端签名走查已过。版本与发布稿、安装说明和已测性能范围一致。
- [ ] 从合并后的主分支构建并验签，验证旧版不会触发镜像安装，在同一正式发布中核对两个下载。
- [ ] 两台机器从公开包安装日常版，核对启动、签名、原历史库与原设置。确认没有遗留测试进程，清理本轮可再生缓存。
