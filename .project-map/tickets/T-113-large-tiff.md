---
id: T-113
title: 大 TIFF 复制不再因为字节上限被丢掉
type: build
status: closed
blocked_by: [T-112]
claimed_by: devin
supersedes:
---

## What to build

先用私有剪贴板和合成 TIFF 复现：6016×3384 RGBA 未压缩 TIFF 约 81 MB，没过 8000 万像素上限，却过了 PNG/TIFF 共用的 64 MB 字节上限。复现后 PNG 和 TIFF 分开设字节上限；复现不了就写证据关闭，不改行为。

## Acceptance

- [x] 私有剪贴板、合成 TIFF 的复现步骤和耗时写进证据。
- [x] 若复现：PNG 与 TIFF 分开限字节，新的检查先在改前失败再在改后通过。
- [x] 若复现不了：票写清证据并关闭。（本票已复现并修复）
- [x] `scripts/check.sh` 通过。

## Resolution

完成，复现成立。私有剪贴板只放 6016×3384 RGBA 未压缩 TIFF（ fixture 大于 64 MiB，小于 8000 万像素）：改前检查失败 “A large TIFF within the pixel limit is kept”（`evidence/T-113/check-red.log`），即被共用 PNG 上限丢掉。

修复：PNG 仍限 64 MiB；TIFF 按 8000 万像素×4 字节加 1 MiB 元数据余量单独限字节，像素上限不变。改后同一私有剪贴板检查通过，`scripts/check.sh` 555 项通过（`evidence/T-113/check-green.log`）。未做真机走查。
