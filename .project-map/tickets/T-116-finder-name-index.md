---
id: T-116
title: Finder 里的图不等识图，先按名字搜得到
type: build
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

一张不是 EnCopy 自己截的图（Finder 里复制的图或视频）挂上绳子时，名字和所在文件夹马上进搜索索引；识图结果出来后，把识别到的字追加进去。识图卡住、超时、失败都不影响按名字搜到它。

先证实或推翻「第 524 项失败是因为冷启动 Vision 子进程超过检查的等待」这个推测，再动手修。证实或推翻的证据写进 Resolution。

## Acceptance

- [x] `A picture from Finder is found by its name and its folder` 不断言放松、不加长等待；给 `SearchIndex` 注入永远不返回的识别器也通过。
- [x] 识图结果出来后追加进同一索引，名字仍保留；EnCopy 自己的截图仍不按文件名搜到。
- [x] 新检查在 b16f6de 上失败、改后通过，两份日志留下。
- [x] 翻完 `scripts/checks.swift` 里所有依赖真 Vision 速度的检查，列清单；每项改用注入识别器，或写清冷启动 Vision 下最多等多久。
- [x] `scripts/check.sh` 通过。

## Resolution

完成，2026-12-07。

推测核对：`b16f6de` 的 `SearchIndex` 只有在识别返回后才写入任何索引项，所以只要冷启动的第一张子进程超过检查等待，Finder 图的名字也一定搜不到；这与主人真机「第一次 15–90 秒、第 524 项 20 秒内失败」相符，方向证实。此虚拟机是 macOS 26.6.2，不是主人的 macOS 27；同一合成图、每次换一个可执行文件路径的新进程识图只有约 0.86–0.99 秒（`evidence/T-116/ocr-probe.txt`），不能复现 15–90 秒本身。`scripts/check.sh` 在本机的 `b16f6de` 反而 561 项通过（`evidence/T-116/baseline-check.log`），所以冷启动时长仍列入主人真机验收。

修复：Finder 里的图或视频挂上绳子时，先把文件名和所在文件夹写进搜索索引（`complete=false`），不等 Vision；识别返回后把识别字追加到同一项并标完成。识图卡住、超时或失败时名字仍在，下次启动仍会按未完成补识别。EnCopy 自己文件夹里的截图和录屏仍不按文件名搜。

检查：新检查注入永远不返回的识别器，未改实现前在 b16f6de 上失败：`FAIL ... A picture from Finder is found by its name and its folder`（`evidence/T-116/check-red.log`）。改后 `scripts/check.sh` 563 项通过（`evidence/T-116/check-green.log`），覆盖 Finder 图、Finder 视频、识别字追加、自己的截图不按名字搜。

真 Vision 速度依赖清单：

- `checkFinderPicturesByName`：原来用默认真子进程并最多等 20 秒；现在全部改成注入识别器，不依赖真 Vision。
- `checkOCRProcess`：第一张永不返回、第二张文字、250 毫秒合并、旧库补识别全部用注入识别器；真实子进程检查用 `/bin/sh` 打印或 `sleep`，不调用 Vision。
- `scripts/checks.swift` 里没有其他断言等待图片 OCR。文件清单检查（约 1149 行）等的是 `FileList.words`，在 Vision 前返回；截图文字检查都直接调用 `onRead` 注入文字。后台默认 `SearchIndex` 即使偶发启动真识别，也没有任何断言等它。
