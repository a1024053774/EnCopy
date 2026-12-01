---
id: T-090
title: Windows 绳子打开时的快捷键，自己设，默认都没有
type: build
status: closed
blocked_by: [T-089]
claimed_by: devin
supersedes:
---

## What to build

对齐 Mac 版 [T-085](T-085-line-keys.md)（提交 `32f8573`，PR #146）：卡片右键菜单里的事只能用鼠标点。设置「晾衣绳」页加「绳子打开时的快捷键」，给这些事自己设快捷键。

规则：

- 能设的十件事，和卡片右键菜单一样叫法：复制、复制路径、打开、打开链接、拿在手上、标记、在资源管理器中显示、存储到桌面、取下、移到回收站（Windows 菜单里实际叫什么就用什么）。
- 默认一个都没有；设的时候按 Delete 去掉，Esc 取消。
- 只在叫出绳子后、搜索框拿着键盘时有效，作用于选中的那件，篮子列表开着时是列表里选中的那件。不注册新的全局快捷键：全局仍只有 `Alt+C` 那一个（[T-055](T-055-windows-shortcuts-and-paste.md)）。
- 键必须带 Ctrl 或 Alt。设不进去的键当场在录键窗口里说为什么：
  - 绳子和搜索框已经在用的：`Ctrl+P`、`Ctrl+Y`、`Ctrl+↓`、`Ctrl+Backspace`、`Ctrl+Z`、`Ctrl+C`、`Ctrl+Shift+Backspace`、`Ctrl+W`、`Ctrl+,`（T-089），以及搜索框编辑用的 `Ctrl+A`、`Ctrl+V`、`Ctrl+X`、`Ctrl+Shift+Z`；
  - 方向键、回车、Tab、Backspace、Delete、Esc，带不带修饰键都不收；
  - 叫出绳子的键；已经给了别的事的键（理由里写那件事的名字）。
  - 反过来，改叫出绳子的键时，也不收已经给了这些事的键。
- 键只做卡片右键菜单会给的事（比如「打开链接」只对链接、「标记」只对能标记的图片）；不该做的不做、也不把篮子里的那件拿回来。篮子里的那件先回到绳头再做，和 `Ctrl+P`、⏎ 对它一样；「取下」「移到回收站」不因此挤掉绳上别的。
- 卡片右键菜单里这几项和键走同一条路，菜单项旁边标出设了的键。

## Acceptance

- [x] 本地检查：默认都没有键；设了以后搜索框把它交给对应的事，没设的、多按了 Shift 的、输入法组字时都不拿；上面每一类设不进去的键都有理由；叫出绳子的键不收已给了事的键；列表里对篮子那件「拿在手上」先回到绳上再拿；「取下」篮子那件不挤掉绳上的；对没有这件事的那件按键，它留在篮子里。检查在搜索框不分发这些键的版本上失败。
- [x] 真机：设置里十件事都写「无」；给「拿在手上」按 `Ctrl+P` 被拒并说明原因；设成 `Ctrl+H`；`Alt+C` 后按 `Ctrl+H`，选中的那件拿到手上。留截图。
- [x] `windows/scripts/check.ps1` 全绿，且全局热键仍只注册一个。

## Resolution

实现：

- 新增 `LineAction` / `LineActionCatalog` / `LineActionKeys`：十个动作、默认无键、精确修饰键匹配、所有保留键与互相占用键的拒绝理由；这些键只由搜索框里的 `LineKeyRouter` 分发，不注册新的全局热键。
- `AppSettings` 持久化每个动作的键；设置「晾衣绳」页新增「绳子放下时的快捷键」区，十个动作默认写「无」。录键窗口在窗口内红字说明拒绝原因；Delete/Backspace 清除，Esc 取消。改呼出绳子的键时也会拒绝已经分给动作的键。
- `LinePanel.PerformLineAction` 成为单卡右键菜单与快捷键共用路径；菜单项用 `InputGestureText` 标出已设快捷键。多卡菜单仍沿用原批量逻辑。
- 篮子项先做动作时通过 `Line.ReclaimForAction` 回绳头；「取下」「移到回收站」用不腾位路径，不挤掉绳上别的纸。动作不适用时先返回，不召回篮子项。
- 审查后补修一：篮子动作的召回和执行合成一笔事务，失败或异常会恢复绳子成员、顺序与滚动位置；动作录键窗口打开时暂停全局召唤键，关闭后恢复（PR #156）。
- 审查后补修二：键盘路径先用 `PeekActiveBasketNote` 无副作用地判断动作是否适用，确认可用后才 `ResolveActiveBasketNote` 实体化展开子文件的单文件清单；不适用的动作不改 history、不在 `Files/` 里新增清单，也不动绳子。

检查证据：

- 改动前红灯：`evidence/T-090-red-build.txt`（新契约引用的类型/方法尚不存在，37 个编译错误）。
- 契约转绿：`evidence/T-090-focused-final.txt` 末尾 `[PASS] LineActionShortcutsAndExecution`。
- 自查补出的反例也有红灯：`evidence/T-090-summon-red.txt`（呼出键冲突判断把“别的动作已有不同键”误报成冲突），修复后同一契约转绿。
- 全套检查：`evidence/T-090-full-check-final.txt` 与合并 T-089 exact-once 修复后的 `evidence/T-090-full-check-merged.txt` 末尾都是 `[check] PASS`。检查仍强制全局热键只有 HotKey.cs 一处注册。
- 审查补修一红灯：`evidence/T-090-rollback-red.txt`；修复后全套：`evidence/T-090-fix-check.txt` 末尾 `[check] PASS`。
- 审查补修二红灯：`evidence/T-090-unavailable-keyboard-red.txt`（旧顺序下不可用 `Ctrl+U` 把 history 从 6 改成 7）；同一聚焦契约修复后转绿：`evidence/T-090-unavailable-keyboard-green.txt`；全套：`evidence/T-090-side-effects-full-check.txt` 末尾 `[check] PASS`。

真机走查（证据在 `evidence/T-090/`）：

- `settings-line-default.png`：设置「晾衣绳」页十件事都写「无」。
- `recorder-ctrl-p-rejected.png`：给「拿在手上」按 `Ctrl+P`，录键窗口留在原处并红字说明「绳子放下时，Ctrl+P 已经有别的用途」。
- `settings-hold-ctrl-h.png`：随后设成 `Ctrl+H`。
- `summon-rejects-line-key.png`：改呼出绳子的键时按 `Ctrl+H` 被拒，理由写明它已经是「拿在手上」的快捷键。
- `after-ctrl-shift-h.png` / `after-ctrl-h-hold.png`：`Alt+C` 后 `Ctrl+Shift+H` 不触发，`Ctrl+H` 把选中的那件拿到手上（辅助功能树确认出现「EnCopy Dev — 拿在手上」窗口）。
- `basket-open-target.png` / `basket-hold-after-ctrl-h.png`：篮子列表里选中目标文本后按 `Ctrl+H`，目标先回到绳头再拿在手上；走查后读 `LineState.json`，目标在 index 0。
- 走查时系统剪贴板被其他程序长时间占用（`0x800401D0`），批量造篮子条目的 `clip-set` 不可靠；按走查记录把测试文本直接种进开发版自己的数据文件夹后再启动开发版，后续召唤、搜索、篮子选择、快捷键与 Hold 全是真实运行路径。详见 `walk-state.json`。
- 走查结束已跑 `windows/scripts/clean-dev.ps1` 并重新打开日常版；`walk-state.json` 记录 `dailyRestored=true`。
