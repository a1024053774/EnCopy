# 找图、看文件，留在篮子里

在 Mac 或 Windows 上打开篮子，选中图片，左侧空间足够时就能看到大图。无论窗口宽窄，选中图片或文件后都可以按空格预览，用 ↑↓ 连续浏览，再按空格回到刚看的那一项。Mac 使用系统「快速查看」，Windows 使用内置预览。输入搜索词时可以照常打空格。Windows 以后的自动更新会把新版装到独立目录，旧版和旁边的个人文件都保留。

## Mac · 选图即看

![纸主题下，左侧大图跟随右侧选中项，空格快速查看、上下切换](https://raw.githubusercontent.com/a1024053774/EnCopy/v0.5.1/promo/basket-0.5.1.png)

默认按 **⌥C → ↓** 打开篮子。找图片或文件时，搜索框旁边会显示快捷键。正在输入多词搜索时，可以用 **⌘Y**，也可以先用方向键选中文件再按空格。预览只为当前选择加载较大图片，快速翻动时会合并请求。想临时看一眼旁边的内容，用 **←→**，关闭后仍能贴回原先选中的那一项。

**大图加载更快。** 在 Mac 上用一张 4608 × 3072 的测试图对比这项新功能的两个开发版本。早期同步加载缩略图时，侧边预览约 640 毫秒出现，改用后台加载后约 211 毫秒出现。两端都只为侧图解码最长边 640 像素的缩略图，缓存最近用过的图片，原文件保持不变。以上耗时是同机单次观察，实际取决于设备和文件。

## Windows · 安全升级

![Windows 版选图与空格预览示例](https://raw.githubusercontent.com/a1024053774/EnCopy/v0.5.1/promo/windows-0.5.1.png)

默认按 **Alt+C → ↓** 打开篮子。按空格打开内置预览，输入时也可以按 **Ctrl+Y**。可查看的内容取决于文件类型。部分文档显示名称、位置和大小。

**快速翻图时，60 毫秒内连续发出的请求会合并。** 在 Windows 测试机上，4608 × 3072 测试图的侧图首次加载用时 191 毫秒，缓存命中时为 64 毫秒。连续切换 101 次，110 毫秒后只返回最后一张。以上为单次加载测量，包含 60 毫秒等待，不含窗口绘制。

**Windows 0.5.0 及更早版本请手动升级这一次。** 旧更新器可能清除安装目录中不属于 EnCopy 的文件。本次使用带版本号的 ZIP，旧版不会自动安装。请退出旧版，把 [Windows x64 压缩包](https://github.com/a1024053774/EnCopy/releases/download/v0.5.1/EnCopy-windows-x64-0.5.1.zip) 解到一个新的专用文件夹，再打开 EnCopy.exe。换掉指向旧版的快捷方式。如已开启登录启动，请在新版中重新开关一次，让它指向新位置。从 0.5.1 起，更新会保留旧目录。若新版在启动确认前退出，旧版会重开并跳过这个版本的自动安装。

## 安装与签名

- **Mac** 可在菜单栏检查更新，或下载 [EnCopy.dmg](https://github.com/a1024053774/EnCopy/releases/download/v0.5.1/EnCopy.dmg)，将 EnCopy 拖进「应用程序」。支持 Apple 芯片与 Intel。使用固定本机签名，未经 Apple 公证。确认下载来源后，如首次打开被拦截，请在「系统设置 → 隐私与安全性」点「仍要打开」。
- **Windows** 自带 .NET 桌面运行时，使用固定自签名证书。确认下载来源后，如 SmartScreen 拦截首次运行，请选「更多信息 → 仍要运行」。

---

# Browse pictures and files in the basket

Open the basket with **⌥C → ↓** on Mac or **Alt+C → ↓** on Windows. Pick a picture to see it on the left when there is room. Press **Space** for macOS Quick Look or the built-in Windows viewer. Use **↑↓** to browse files, then press Space again to return to your selection. While typing, use **⌘Y** or **Ctrl+Y** so spaces still work in your search. Use **←→** to browse temporarily without changing what you will paste. Narrow screens leave more room for the list.

Both apps limit the side preview to 640 pixels on the long edge and reuse recently decoded images. We compared two development builds of this new feature on one Mac with a 4608 × 3072 test image. The side preview took about 640 ms to appear when thumbnails loaded synchronously and 211 ms after loading moved to the background. On Windows, one test of the same image dimensions measured 191 ms for a cold load, 64 ms from cache and 110 ms to return just the last image after 101 rapid selections. The Windows timings include a 60 ms delay to combine requests and exclude window rendering. Results vary by device and file.

**Windows 0.5.0 and earlier need one manual upgrade.** Old updaters can remove unrelated files from the installation folder. Quit the old app, extract the versioned x64 ZIP to a new, dedicated folder, and open EnCopy.exe. Update shortcuts and toggle login startup off and on if needed. Future updates from 0.5.1 install separately and leave the old folder intact. The app uses a self-signed certificate. If SmartScreen appears, verify the source before choosing More info → Run anyway.

**Mac** users can check for updates or drag EnCopy from the universal DMG into Applications. The app is locally signed and has not been notarized. If blocked, verify the source before choosing System Settings → Privacy & Security → Open Anyway.
