# T-107 识图等待信号复核

在 T-125 的两次全套检查中，第 176 项通过后，“本轮不重新排队”失败。对 main 9f193e6 的临时副本只添加时间和调用记录，运行 `ENCOPY_CHECKS_SCREEN="EnCopy walk screen" scripts/check.sh` 复现同一问题。第一次检查 second 时只过去 1.4 ms，调用列表为空。3 ms 时识别器才收到第一张图。406 ms 时只有第一张的调用，第二张特有的识别词 words 仍搜不到。

原夹具的文件名 OCR second.png 已经包含等待词 second 和断言里的 ocr。T-116 使访达图片在识图前就能按文件名搜索。改用 next.png，等待词只能来自第二张图的识别结果。两条断言、超时和等候上限均未修改。

反证在隔离的临时副本中提取原检查的前两条和所需夹具，用 scripts/perf.sh 的独立 home 和私有剪贴板执行。将模拟识别器返回的 second ocr words 改为空串，第一条断言失败，退出码 1。恢复正常返回，连续三次两条都通过，退出码为 0。详细日志保留在本地 evidence/T-125/ 的 check-1.log、check-2.log、base.log 和 ocr-mutation.log。
