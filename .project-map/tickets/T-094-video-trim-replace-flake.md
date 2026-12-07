---
id: T-094
title: Windows è§†é¢‘è£å‰ªæ›¿æ¢åŽŸæ–‡ä»¶å¶å‘æ‹’ç»è®¿é—®
type: build
status: closed
blocked_by: [T-091]
claimed_by: devin
supersedes:
---

## What to build

T-092 åŸºçº¿éªŒè¯æ—¶å‘çŽ° `VideoTrimBoundaryExportAndHiddenTemp` åœ¨å¹²å‡€ Windows ä¸Šå¶å‘å¤±è´¥ï¼šè£å‰ªæ¸²æŸ“å·²ç»å®ŒæˆåŽï¼Œ`File.Move(tempPath, full, overwrite: true)` æŠ› `UnauthorizedAccessException`ï¼Œå¤±è´¥çŽ‡çº¦ 2/5ã€‚ç”¨æˆ·çœŸæ­£è£å‰ªå½•å±æ—¶ä¼šçœ‹åˆ°è£å‰ªå¤±è´¥ï¼Œä¸”éšè—ä¸´æ—¶æ–‡ä»¶æ¸…ç†ä¾èµ–å¼‚å¸¸è·¯å¾„ã€‚

ä¿®çœŸå®žåŽŸå› ï¼šWinRT `MediaClip`/`MediaComposition`/æ¸²æŸ“ç®¡çº¿å¯èƒ½åœ¨ `RenderToFileAsync` è¿”å›žåŽä»çŸ­æš‚æŒæœ‰æº MP4ã€‚æ›¿æ¢åŽŸæ–‡ä»¶å‰å¿…é¡»ç¡®å®šé‡Šæ”¾è¾“å…¥èµ„æºï¼›å¦‚æžœå¹³å°å…³é—­å¥æŸ„æœ‰çŸ­æš‚å°¾å»¶è¿Ÿï¼Œç”¨æœ‰ç•Œé‡è¯•ç­‰å®ƒè½ä¸‹ï¼Œä¸èƒ½æ— é™ç­‰ï¼Œä¹Ÿä¸èƒ½åžæŽ‰å¤±è´¥ã€‚è¾“å‡ºä»ç”¨åŒç›®å½•ç‚¹å¼€å¤´éšè—ä¸´æ—¶æ–‡ä»¶ï¼Œå¤±è´¥æ—¶æ¸…ç†ï¼ŒæˆåŠŸåŽæ¢å¤æ™®é€šå±žæ€§ã€‚

ä¸æ”¾å®½çŽ°æœ‰æ£€æŸ¥ï¼Œä¸æ”¹ç”¨æˆ·å¯è§çš„è£å‰ªè¾¹ç•Œå’Œç»“æžœã€‚

## Acceptance

- [x] ç”¨éš”ç¦»æ£€æŸ¥èšç„¦ `VideoTrimBoundaryExportAndHiddenTemp` è¿žç»­è·‘è‡³å°‘ 10 æ¬¡å…¨ç»¿ï¼›ä¿®å¤å‰ä¿ç•™å¤±è´¥è¯æ®ã€‚
- [x] å…¨å¥— `windows/scripts/check.ps1` å…¨ç»¿ã€‚
- [x] è£å‰ªæˆåŠŸåŽæ—¶é•¿å’Œéšè—ä¸´æ—¶æ–‡ä»¶æ–­è¨€ä¸å˜ï¼›å¤±è´¥è·¯å¾„ä¸ç•™ä¸‹ `.trimming-*`ã€‚
- [x] PR è¯´æ˜Žæ ¹å› ã€ä¿®å¤æ–¹å¼å’Œæœ‰ç•Œé‡è¯•çš„ä¸Šé™ã€‚

## Resolution

ä¿®å¤å‰è¯æ®ï¼š`evidence/T-093/check-before-pr.log` ä¸­ `[FAIL] VideoTrimBoundaryExportAndHiddenTemp ... UnauthorizedAccessException`ï¼›åŒä¸€ç‰ˆæœ¬èšç„¦è·‘ 5 æ¬¡ï¼Œ0/2/4 é€šè¿‡ã€1/3 å¤±è´¥ï¼ˆ`evidence/T-093/video-focused-*.log`ï¼‰ã€‚

å®žçŽ°ï¼š`VideoTrimExporter` çŽ°åœ¨æŒæœ‰å¹¶é‡Šæ”¾ WinRT `StorageFile`ã€`MediaClip`ã€`MediaComposition`ï¼ˆæŒ‰å®ƒä»¬æ˜¯å¦å…¬å¼€ `IDisposable` åšå…¼å®¹å…³é—­ï¼‰ï¼Œç”Ÿæˆçº¯è‰²æµ‹è¯•è§†é¢‘å’Œè¯»å–æ—¶é•¿è·¯å¾„ä¹Ÿä¸€èµ·é‡Šæ”¾ã€‚æ¸²æŸ“è¿”å›žåŽæ›¿æ¢åŽŸæ–‡ä»¶èµ°æœ‰ç•Œé‡è¯•ï¼šæœ€å¤š 20 æ¬¡ã€æ¯æ¬¡é—´éš” 50 msï¼ˆçº¦ 1 ç§’ï¼‰ï¼Œåªåœ¨ `IOException`/`UnauthorizedAccessException` æ—¶ç­‰å¾…å¹³å°å¥æŸ„å°¾å»¶è¿Ÿï¼Œæœ€åŽä¸€æ¬¡å¤±è´¥ä»æŠ›å‡ºï¼›éšè—ä¸´æ—¶æ–‡ä»¶ä»ç”±åŽŸæœ‰ `finally` æ¸…ç†ã€‚

éªŒè¯ï¼šä¿®å¤åŽ `evidence/T-094/video-focused-fixed-0.log` åˆ° `video-focused-fixed-9.log` è¿žç»­ 10 æ¬¡ `[PASS] VideoTrimBoundaryExportAndHiddenTemp`ï¼›å…¨å¥—æ£€æŸ¥ `evidence/T-094-fixbuild-check.log` æœ«å°¾ `[check] PASS`ã€‚

