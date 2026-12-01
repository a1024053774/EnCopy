using System.Windows;
using System.Windows.Input;

namespace EnCopy;

/// <summary>
/// EnCopy 自带标题栏窗口的 Ctrl+W 关闭键；无边框面板（绳子、搜索框、拿在手上的纸）明确不受理。
/// </summary>
public static class WindowCloseShortcut
{
    public static bool ShouldClose(Window window, Key key, ModifierKeys modifiers) =>
        window.WindowStyle != WindowStyle.None &&
        key == Key.W &&
        modifiers == ModifierKeys.Control;

    public static bool TryClose(Window window, Key key, ModifierKeys modifiers)
    {
        if (!ShouldClose(window, key, modifiers)) return false;
        window.Close();
        return true;
    }

    public static void Attach(Window window)
    {
        window.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (!TryClose(window, key, Keyboard.Modifiers)) return;
            e.Handled = true;
        };
    }
}
