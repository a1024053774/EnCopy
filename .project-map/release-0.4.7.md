## 新东西

- **识图卡住不再挡住后面的图。** 识图放进独立子进程并加超时保护，单张卡住后之后的截图又能按图里的字搜到；历史里之前没识别完的图片会在后台慢慢补上，不挡新截图；访达里的图片和视频先按文件名进搜索，不等识图。
- **历史很长时更顺手。** 放下绳子、搜索、打开和翻看篮子列表、批量清理历史都更快了。
- **绳子收起时更省电。** 收起后圣诞灯停止重绘，指针不动时跳过无变化的鼠标轮询。
- **大的 TIFF 图片也能存下来了。** 不再因为未压缩体积超过 PNG 上限而被丢掉。

## 从 0.4.1 或更早升级

这些版本没有应用内更新，也不会提醒你有新版本。请下载下面的 `EnCopy.dmg` 覆盖安装一次，以后就能在 App 里点一下更新了。

## 安装

下载 `EnCopy.dmg`，把 EnCopy 拖进「应用程序」。需要 macOS 14 及以上，Apple 芯片和 Intel 都能用。已经装了 0.4.2 到 0.4.6 的，在菜单栏菜单最上面点「更新到 0.4.7 并重启…」就行。

这一版没有经过 Apple 公证，第一次打开会被 macOS 拦下：到「系统设置 → 隐私与安全性」，点「仍要打开」。想按 ⏎ 直接贴，在「系统设置 → 隐私与安全性 → 辅助功能」里打开 EnCopy。

---

New in 0.4.7: Text recognition runs in a short-lived child process with a timeout so a stuck picture no longer blocks later screenshots, unread older screenshots catch up in the background behind new ones, and Finder pictures and videos are searchable by name right away; bringing down the line, searching, opening the basket and cleaning up a long history are faster; the line uses less power while tucked away; and large uncompressed TIFF pictures within the pixel limit are kept. Upgrading from 0.4.1 or earlier: download EnCopy.dmg once and install it over the old one. Not notarized: the first time, open it from System Settings → Privacy & Security → Open Anyway.
