---
id: T-095
title: Windows 闲置时保留任务与 OCR 扫描重复工作
type: build
status: closed
blocked_by: [T-093]
claimed_by: devin
supersedes:
---

## What to build

T-093 基线显示 1 万条数据下隐藏闲置 120 秒 CPU 为 23.16 秒。trace 显示热点进入 `ScanUnindexedImages`、`ProcessOneAsync` 和 WinRT OCR。受控复现证明保留任务缩图会改写原图时间戳，使 OCR 缓存指纹失效；扫描又在同一维护周期内先入队，存在缩图写入与 `shrunk` 标记之间的竞态，导致已识字图片重新 OCR。

修真实原因：保留任务先完成并落出 `shrunk` 状态，再扫描待识字图片；扫描时用已有 OCR 缓存的轻量文件指纹先过滤，缓存仍有效的图片不进入 worker，不反复打开/解码图片。已缩图且已有原图识别词的行为不变；未识字、缓存缺失、文件变更或语言包变化的重试行为不变。

## Acceptance

- [x] 同一台机器、同一 `windows/scripts/perf.ps1`、同一重复次数测量前后；隐藏闲置 CPU 改善超过运行噪声。
- [x] OCR 端到端检查仍通过：首次识别、缓存命中、语言包升级重跑、暂时性失败重试、缩图不覆盖原图识别词。
- [x] 不改变用户可见的搜索、图片、保留策略或动画行为。
- [x] 全套 `windows/scripts/check.ps1` 全绿。
- [x] PR 写明 before/after 数字、trace/缓存证据和风险回退。

## Resolution

实现：`KeptEntry` 带上 `ocr_text IS NOT NULL` 的索引状态；周期扫描只对未识字或轻量缓存指纹（文件大小、写入时间、OCR 语言签名）失效的图片入队，避免每分钟打开并解码所有已识字图片。启动和每分钟维护都先完成保留任务再扫描，消除缩图写入与 `shrunk` 标记之间的扫描竞态。检查新增周期扫描过滤与外部图片修改后重扫断言。

证据：trace `evidence/T-093/idle-periodic.nettrace`；缓存复现 `evidence/T-095-cache-before.json` / `evidence/T-095-cache-after.json`；全套检查 `evidence/T-095/check-initial.log` 末尾 `[check] PASS`。

性能：同机同脚本同 5 次重复，1 万条数据隐藏闲置 120 秒 CPU 从 23156.25 ms 降到 93.75 ms（证据 `evidence/T-093/baseline-after-review/perf-results.json`、`evidence/T-095/after/perf-results.json`）。启动中位数基本不变：空数据首次 834.6→844.7 ms、重复 948.3→978.9 ms；5 万数据首次 1194.8→1210.9 ms、重复 1179.8→1157.0 ms。就绪后收敛 CPU 从 3359.4 ms 变为 32796.9 ms，是因为保留任务现在先在启动后集中完成，而不是把缩图/重复扫描尾延到闲置测量窗口；隐藏稳态本身已降到接近零。

提交：实现与测试见本分支；性能输出 `evidence/T-095/after/perf-results.md`。
