---
id: T-083
title: 研究 Windows 截图飞向绳子的起点能否还原
type: research
status: closed
blocked_by: []
claimed_by: devin
supersedes:
---

## What to build

对照 Mac 版 `Sources/EnCopy/CaptureFlight.swift`：Mac 从截图文件的元数据读出框选区域，截图能从这个区域缩小飞向绳上卡片。Windows 版已有 `FlightOverlay` 的贴出飞行、取下坠落与 Held 飞回，但截图上绳时没有同样的起飞动画；`Win+Shift+S` / 截图工具写出的 PNG 通常不记录框选屏幕坐标。研究 Windows 11 截图工具、剪贴板、文件元数据、UIA/WinRT 是否有可靠来源能还原截图区域；有可实现来源则开 build 票，没有则记录平台边界并关闭。

## Resolution

结论：Windows 11 目前没有可靠来源能还原用户用系统截图工具框选时的屏幕区域，不开后续 build 票，按平台边界关闭。

依据：

- Mac 能实现是因为 macOS 把 `com.apple.metadata:kMDItemScreenCaptureGlobalRect` 写在截图文件扩展属性里，`CaptureFlight.swift` 直接读出全局矩形。Windows 截图 PNG 没有对应元数据；实际样本只有 `IHDR`、`sRGB`、`gAMA`、`pHYs`、`IDAT`、`IEND` 这类颜色/尺寸块，没有 EXIF 或文本块可放坐标。
- Microsoft 当前的 `ms-screenclip:` 协议只支持启动矩形、自由形状、窗口截图或录屏。成功响应携带 `code`、`reason`、`x-request-correlation-id` 和一次性的 `file-access-token`，文档没有框选矩形字段；兑换 token 还要求 package identity。EnCopy Windows 版是未打包 WPF/Win32 可执行文件，且现在的入口是事后监听截图文件夹，而不是代替用户发起截图。
- 剪贴板只承载位图/图片数据，不携带这次框选在虚拟屏幕中的来源矩形。
- UIA 或许能在截图覆盖层还存在时观察到一些界面元素，但这不是稳定文档化契约；覆盖层关闭后没有可查询对象，自由形状、多屏和 DPI 缩放也无法可靠反推出全局矩形。
- Windows Graphics Capture 能让 App 自己截取屏幕/窗口，但不能回答「系统截图工具刚才框了哪里」。要得到起点只能由 EnCopy 自己实现整套框选截图体验，绕过 `Win+Shift+S` 与截图工具；这超出本票对齐系统截图来源的目标，也会改变用户习惯的系统入口。

因此 Windows 版截图上绳继续使用现有无起点动画/直接挂卡行为。若未来 Microsoft 在 `ms-screenclip:` 响应或文件元数据中公开 capture rect，可再开 build 票补起飞动画。
