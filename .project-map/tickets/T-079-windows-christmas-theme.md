---
id: T-079
title: Windows 第七套主题「圣诞季」
type: build
status: closed
blocked_by: [T-078]
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-072](T-072-christmas-theme.md)（提交 `58a54a6`）：新增第七套主题「圣诞季」，一直能选不看日期；外观页它的卡上斜挂「季节限定」丝带。冬青绳挂彩灯，夹子是红白拐杖糖（收藏绿白），纸是奶油色贺卡，选中描边圣诞红，设置窗口底色深绿。彩灯轮流慢慢亮暗；Windows 系统关闭动画效果时彩灯全亮、不动。

## Acceptance

- [x] 本地检查：七套主题，各有名字；只有圣诞季标季节限定；任何一天都能选。
- [x] 真机：外观页七张卡，圣诞季丝带完整；点它后设置窗口深绿，绳子显示冬青绳、彩灯、拐杖糖夹子和贺卡纸。留截图。
- [x] 真机：彩灯隔一段时间亮暗变化；系统关闭动画效果后不再变。
- [x] `windows/scripts/check.ps1` 全绿。

## Resolution

2026-11-29，devin。

### 做了什么

- 在 Windows 版加入第七套主题 `christmas` / 「圣诞季」，不看日期、任何时候都能选；持久化值是 `christmas`。
- 外观页主题卡使用圣诞小绳景，卡角斜挂红底金边「季节限定」丝带；七套主题里只有圣诞季带这个标记。
- 绳上主题改为冬青绳、四色彩灯、红白拐杖糖夹子（收藏为绿白）、奶油色贺卡纸、红绿双线贺卡边、圣诞红选中描边；设置窗口使用深绿底色。
- 彩灯用 800ms 三拍轮换明暗；`Motion.IsReduced`（Windows 关闭「动画效果」）时不给相位，全部常亮不动。
- 检查程序新增 `ChristmasThemeSeasonalAndFairyLights`，原主题检查扩为 `SevenThemesAndTrayIcon`。

### 红灯证据

先只改契约测试、不改实现，运行编译/聚焦检查，按预期失败：`LineTheme` 不含 `Christmas`、`ThemePalette` 不含 `IsSeasonal`、上下文中没有 `FairyLights`、`PaperCardView` 不含 `FairyLightStatesForTest` / `ApplyFairyLightsPhase`；共 22 个编译错误（`Program.cs` 1302～1360 行附近，后台构建 `872001` 的输出）。实现期间曾出现 3 个 `PenLineCap.Butt` 编译错误，改成 WPF 的 `PenLineCap.Flat` 后消除。

### 绿灯证据

- 聚焦检查 `[PASS] ChristmasThemeSeasonalAndFairyLights`。
- 聚焦检查 `[PASS] SevenThemesAndTrayIcon`。
- 全量 `powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1` 输出 `[check] PASS`，28 项检查全过，其中包括 `SevenThemesAndTrayIcon` 与 `ChristmasThemeSeasonalAndFairyLights`。
- 离屏渲染人工查看：`evidence/T-079/offscreen/00-offscreen-christmas-line.png`、`evidence/T-079/offscreen/00-offscreen-settings-christmas.png`。

### 真机走查

走查状态先写进 `evidence/T-079/walk-state.json`：日常版原本在跑，先退出；开发版首次引导中取消「登录时打开」再点「好」，没有写入开发版登录项。收尾前恢复系统动画设置并启动日常版。

1. 托盘菜单打开开发版「设置 → 外观」。真机截图确认七张主题卡，只有「圣诞季」斜挂完整「季节限定」丝带：`evidence/T-079/settings-appearance-before-christmas.png`。
2. 点击「圣诞季」后设置窗口变深绿，圣诞卡出现红色选中描边：`evidence/T-079/settings-appearance-christmas.png`。
3. 复制测试文本 `T079 圣诞季真机贺卡`，按 `Alt+C` 呼出绳子。截图确认冬青绳、彩灯、拐杖糖夹子、奶油贺卡纸与红绿贺卡边：`evidence/T-079/christmas-line-frame0.png`、`christmas-line-frame1.png`，细节裁图 `christmas-line-card-crop.png`。
4. 正常动画下两张间隔截图的灯泡采样发生变化（rope band 粗 diff 3713 像素；灯泡中心采样在红/黄/绿/蓝的亮暗状态间轮换），说明彩灯会慢慢亮暗。
5. 用 `SystemParametersInfoW` 读取 `SPI_GETCLIENTAREAANIMATION(0x1042)`，原值为 `True` 并写入 `walk-state.json`。停止开发版，用 `SPI_SETCLIENTAREAANIMATION(0x1043)` 暂时关闭系统动画效果，再启动开发版、呼出绳子，连拍三张：`christmas-line-reduced-frame0.png`、`christmas-line-reduced-frame1.png`、`christmas-line-reduced-frame2.png`；54 个内部灯泡中心采样在三帧间变化数均为 0，视觉上全部保持亮起（蓝色灯泡在蓝色桌面背景上较不显眼）。随后在脚本的 `finally` 中把系统动画效果恢复为原值 `True`。
6. 走查期间一次重写剪贴板遇到系统剪贴板短暂占用；绳上已有同一条本轮测试卡，不影响本轮主题验证。发键前后均确认前台，`walk.exe mods` 均为 `ModsDown=0 (clean)`。

使用工具：`evidence/tools/walk.exe` 的 `tray/click/right-click/key/shot/clip-set/fg/uia/mods`。工具源码在 `evidence/tools/walk-src`，可用 .NET 10 按原方式重新 publish；系统动画开关用 Python `ctypes` 调 `user32.SystemParametersInfoW`，只在本轮临时关闭并已恢复。
