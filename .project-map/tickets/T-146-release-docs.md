---
id: T-146
title: 同步 0.5.1 下载页、使用说明与签名安装记录
type: build
status: open
blocked_by: [T-144]
claimed_by: codex
supersedes:
---

## What to build

以正式发布的实际附件、大小和已验收的按键行为为准，更新中英文 README、下载页、项目地图与术语。升级路径必须保护早期 Windows 用户的个人文件。

## Acceptance

- [x] 下载页与 README 的版本、双端实际下载和说明一致，含窄屏预览入口、搜索词中的空格和 Windows 手动升级提醒。
- [ ] GitHub Pages 实际页面与本地说明相符。两端安装与可重建缓存清理均有记录。

## Resolution

af5540a 已按公开附件更新 README、英文 README 和下载页。Mac 下载为 4.2 MB，Windows 为 81.9 MB。双语示例为程序离屏渲染的合成图。下载链接、语言、按键、手动升级提醒与大小使用 python3 evidence/T-144/verify-pages.py 核对，见 evidence/T-146/local2.log。安装和缓存记录见 T-144。已核对 AGENTS.md 的版本目录和升级约定仍匹配安装脚本与检查。

GitHub Pages 从 main 部署。合并后用 python3 evidence/T-144/verify-pages.py live 复核线上 HTML 和中文、英文的实际图片字节，记录在 evidence/T-146/pages.log。若线上部署失败，保留本地验证记录并按同一提交重查。
