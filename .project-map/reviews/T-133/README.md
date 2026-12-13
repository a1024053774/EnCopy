# Mac 0.4.8 更新窗的键位检查

[工单](../../tickets/T-133-visual-update.md) · [发布说明](../../release-0.4.8.md) · [合成示意图](../../../promo/basket-0.4.8.png)

按键说明有两个要求。

1. 仅展示已注册且能读出键名的组合，关闭、未注册和无法显示的键用菜单里的「显示晾衣绳」。筛选示例不绑定任何全局按键。
2. 让用户看得懂键名，不改变保存的字符、物理键码或事件匹配。

## 对照

| 输入 | 旧实现 | 修正结果 |
| --- | --- | --- |
| 自定义 ⌃⌥B | 63688a2 显示 ⌥C | 54069ad 显示 ⌃⌥B |
| 移除快捷键 | 63688a2 显示 ⌥C | 54069ad 显示「显示晾衣绳」 |
| ⌃⌥F6 | 2e00941 输出 U+2303、U+2325、U+F709 | ⌃⌥F6 |
| 其他不可读键值 U+F747 | 直接放进键帽 | 显示「显示晾衣绳」 |

测试在本机用 AppKit 构造事件，不向任何应用发送。51 组期望来自 AppKit 的键值定义及菜单符号，含字母、空格、F1–F35、方向和编辑键。再枚举 U+F700 至 U+F747、控制字符和两个额外样例，核对可读性判定。两段有重叠，共执行 157 次。下表的旧实现额外补一个恒真的可读性属性，仅为让同一段检查编译，代表原来无条件显示按键的窗口。

| 版本 | 键名不符 | 合计未通过 |
| --- | ---: | ---: |
| 2e00941 | 49 / 51 | 155 / 157 |
| 修正后 | 0 / 51 | 0 / 157 |

## 重现

在 Mac 仓库根目录执行。两次均只使用临时目录。对照必须失败。

```bash
(
  set -eu
  source scripts/swift-sdk.sh
  d=$(mktemp -d "${TMPDIR}/encopy-keys.XXXXXX")
  trap 'rm -rf "$d"' EXIT
  cp .project-map/reviews/T-133/main.swift Sources/EnCopy/Localization.swift "$d/"
  git show 2e00941:Sources/EnCopy/HotKey.swift > "$d/HotKey.swift"
  echo 'extension Shortcut { var hasReadableLabel: Bool { true } }' >> "$d/HotKey.swift"
  swiftc -target "$(uname -m)-apple-macosx14.0" "$d"/*.swift -o "$d/before"
  if CFFIXED_USER_HOME="$d" "$d/before"; then exit 1; fi
  cp Sources/EnCopy/HotKey.swift "$d/HotKey.swift"
  swiftc -target "$(uname -m)-apple-macosx14.0" "$d"/*.swift -o "$d/after"
  CFFIXED_USER_HOME="$d" "$d/after"
)
```

事件构造检查无法证明系统一定会注册每个组合。签名应用的升级走查另见工单，屏幕和偏好内容不随仓库发布。
