## 新东西

- **Mac** · 这次把 0.4.8 的提速画进更新窗。5 万条模拟笔记下，从按键到首行就位，打开篮子从 293 降到 93 毫秒，搜索「3」从 339 降到 72 毫秒。
- **Windows** · 请退出旧版，把新版解压到新的专用文件夹。旧版原地更新可能删除混放的文件。5 万条测试历史下，分页搜索「a」（最多 200 条）从 72 降到 40 毫秒，清理预览从 1007 降到 601 毫秒。输入拼音时，选定汉字后再搜索。

## 在 Mac 上试试篮子

![打开篮子和搜索的首行耗时对比，下方是可试用的分类和选中标记](https://raw.githubusercontent.com/a1024053774/EnCopy/v0.5.0/promo/basket-0.5.0.png)

更新后，在小窗里点「链接」，再点「全部」。示例只使用两条内置内容。要打开自己的篮子，用你的快捷键（默认 ⌥C）叫出绳子，再按 ↓。件数还显示「…」时，就能开始挑选。

这组优化已在 0.4.8 交付，0.5.0 新增对比图。数据来自同一台 Mac、纸主题、虚拟屏上的 3 次测试中位数，从按下 ↓ 或 3 算到首行就位。它不包含叫出绳子的时间，也不代表全部历史加载完成。[查看测试记录](https://github.com/a1024053774/EnCopy/blob/v0.5.0/.project-map/tickets/T-135-performance-release-evidence.md)

## Windows 里的变化

![Windows 搜索和清理预览耗时对比](https://raw.githubusercontent.com/a1024053774/EnCopy/v0.5.0/promo/windows-0.5.0.png)

历史很长时，搜索「a」的分页查询（最多 200 条）耗时减少约 45%，清理预览减少约 40%。这些数字分别取自同机优化前后的 7 次和 5 次测试中位数，不含窗口绘制或删除文件的时间。大图复制也有改进，8K 图片现在能正常收进来。

## 安装和升级

- **Mac** · 0.4.2 及以上可从菜单栏更新。首次安装或从 0.4.1 及更早版本升级，请下载 [EnCopy.dmg](https://github.com/a1024053774/EnCopy/releases/download/v0.5.0/EnCopy.dmg)，退出旧版，再拖进「应用程序」。支持 macOS 14 及以上的 Apple 芯片和 Intel Mac。本版未经 Apple 公证。首次打开若被拦截，到「系统设置 → 隐私与安全性」点「仍要打开」。
- **Windows 64 位** · 本次请手动升级。从托盘退出旧版，下载 [EnCopy-windows-x64-0.5.0.zip](https://github.com/a1024053774/EnCopy/releases/download/v0.5.0/EnCopy-windows-x64-0.5.0.zip)，解压到全新的专用文件夹（例如 `%LOCALAPPDATA%\Programs\EnCopy-0.5.0\`），再打开 EnCopy.exe。不要和个人文件混放。旧版原地更新会镜像整个程序目录，可能移除其他文件。历史保留在独立的数据目录。原先勾了「登录时打开」的话，请在新版设置中关一次再打开，让下次登录启动新版。自带 .NET，使用自签名证书。若 SmartScreen 拦截，点「更多信息 → 仍要运行」。

---

## New in 0.5.0

**Mac** · Try the sample filters in the update window and see the improvements delivered in 0.4.8. With 50,000 sample notes, median time from key press to the first row settling fell from 293 to 93 ms for opening the basket and from 339 to 72 ms for a search for “3” (three runs).

**Windows** · With 50,000 test items, the median time for a paged search for “a” (up to 200 results) fell from 72 to 40 ms (seven runs), and the cleanup preview took 601 instead of 1007 ms (five runs). These measure the operations before and after each optimization, excluding display and file deletion. Pinyin composition now waits for confirmed text. You can also copy 8K images.

On Mac, update from the menu bar. On macOS 14 or later, drag EnCopy from the DMG into Applications. Install manually for 0.4.1 and earlier. This build is not notarized. If blocked, use System Settings → Privacy & Security → Open Anyway.

On 64-bit Windows, upgrade manually. Quit the old copy, extract [EnCopy-windows-x64-0.5.0.zip](https://github.com/a1024053774/EnCopy/releases/download/v0.5.0/EnCopy-windows-x64-0.5.0.zip) to a new dedicated folder, and run EnCopy.exe. The old updater mirrors the program directory and can remove unrelated files. Your history stays in a separate data folder. If you use Open at login, turn it off and back on in the new app to register its location. The app is self-signed. If SmartScreen intervenes, choose More info → Run anyway.
