---
id: T-097
title: 修复 8K 剪贴板图片不入库
type: build
status: closed
blocked_by: [T-092]
claimed_by: devin
supersedes: []
---

# T-097 修复 8K 剪贴板图片不入库

## What to build

T-092 大对象真机验证中，复制 7680×4320 PNG 后 EnCopy Dev 没有新增图片；1000 个文件的清单正常入库，5 MB 文本按既有 100k 字符上限正确忽略。

根因：`ReadDibAsPngFromGlobal` 在读取尚未转换的 DIB 时直接使用 `MaxPngBytes`（64 MB）作为原始字节上限。8K 24bpp 位图未压缩 DIB 约 99.5 MB，虽然 3318 万像素远低于产品既有的 8000 万像素上限，仍会在转换前被静默拒绝。

修复要求：

- DIB 原始字节上限按位图像素和位深度合理放宽，PNG 编码结果仍受既有 `MaxPngBytes` 限制。
- 超过既有像素上限的图仍拒绝；损坏或格式不对的 DIB 仍拒绝。
- 不改变图片 OCR、截图接管、隐私标记或文件清单行为。

## Acceptance

- [x] 新增自动化回归覆盖「DIB 原始数据超过 64 MB 但像素低于上限仍转换为 PNG」。
- [x] `windows/scripts/check.ps1` 全套检查通过。
- [x] 真机/真实剪贴板重跑大对象验证，7680×4320 图片入库；1000 文件清单仍入库；5 MB 文本仍按上限忽略。
- [x] Resolution 记录命令、结果、证据文件和提交号。

## Resolution

修复：`ReadDibAsPngFromGlobal` 不再用 64 MB PNG 编码上限限制未压缩 DIB 原始字节；DIB 原始数据按既有 8000 万像素、32bpp 上限放宽到约 320 MB，转换后的 PNG 仍必须不超过既有 `MaxPngBytes`。像素超限、损坏或不可解码数据仍拒绝。

验证：

```powershell
powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1
# [check] PASS，证据 evidence/T-097/check-initial.log

powershell -ExecutionPolicy Bypass -File evidence/tools/large-object-probe.ps1 `
  -OutputDir evidence/T-097/large-objects-after
```

真实剪贴板大对象结果（`evidence/T-097/large-objects-after/large-object-results.json`）：

| 项 | 结果 |
| --- | --- |
| 5 MB 文本 | 写入剪贴板成功，0 条入库；符合既有 100k 字符产品上限 |
| 7680×4320 图片 | 修复后新增 1 张入库 |
| 1000 个文件 | 新增 1 个 `.files` 清单，清单 1000 行 |

自动化回归构造 7680×4320、24bpp 的 99.5 MB DIB，断言仍能转换成 PNG。实现提交：`48ffd40`。
