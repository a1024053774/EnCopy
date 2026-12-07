---
id: T-104
title: 避免私有图片入库重复解码哈希
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes:
---

## What to build

T-093 基线里 8K 剪贴板图片入库约 404–435 ms。`IngestPrivateImage` 先通过 `FindPictureHolding` 解码整张图并计算像素哈希；确认是新图后，`RecordImage` 又对同一份字节重复解码、复制像素并计算同一个哈希。8K 图像每次解码/复制约 132 MB 像素，重复一次成本高。

在不改变去重语义、像素哈希算法、文件命名、数据库内容和用户可见行为的前提下：

- 在一次私有图片入库中只计算一次像素/旧字节哈希；
- 查重和写入 `item.hash` 使用同一份哈希结果；
- 哈希计算尽量保持在数据库互斥锁外，减少阻塞其他历史读写；
- 补回归证明同一张图仍去重、不同图仍分别入库。

## Acceptance

- [x] `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 通过。
- [x] 同一台机器、同一脚本、同一 8K PNG 字节流重复测量，前后耗时差异超过噪声。
- [x] 去重结果和数据库 hash 与旧算法一致。
- [x] PR 描述最后三行写清 Works / No regression / Risk / undo。

## Resolution

实现提交：`f83ff75`（`perf(T-104): 复用私有图片入库像素哈希`）。

- `IngestPrivateImage` 在数据库互斥锁外对同一份原始字节计算一次 `PictureHash` 和 `LegacyBytePictureHash`；私有哈希重载复用这两个结果查重，写入新记录时把同一个像素哈希传给 `RecordImage`，不再第二轮解码/复制像素。公开的 `FindPictureHolding(byte[])` 仍按原语义现场计算并查重。
- 回归：`ScreenshotsWatchedFoldersLoginAndWindowTraits` 新增 HashProbe 断言，同一张私有图片重复入库复用同一路径，不同尺寸/像素图片仍作为不同副本入库；原有旧字节哈希升级兼容和 Win+Shift+S 双通道像素去重断言继续通过。
- 检查：2026-12-07 在 `C:\Users\Administrator\repos\EnCopy-t104` 运行 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1`，PASS；日志 `evidence/T-104-check-final.log`。
- 测量：同一 Windows Server 2022 机器、同一 isolated fresh root、同一 8K PNG 字节流，各 5 次。before `458.829/434.974/428.459/426.256/439.448 ms`，中位 `434.974 ms`；after `224.515/262.961/230.684/304.292/227.088 ms`，中位 `230.684 ms`，降低 `46.97%`。数据：`evidence/T-104-ingest-before.json`、`evidence/T-104-ingest-after.json`。
- 行为边界：去重算法、旧字节哈希兼容、文件命名、数据库 hash 内容和用户可见行为不变；只去掉重复计算。
