using System.Windows.Input;

namespace EnCopy;

/// <summary>
/// 绳子打开时能自己设键的十件事；键只由搜索框分发，绝不注册成全局热键。
/// </summary>
public enum LineAction
{
    Copy,
    CopyPath,
    Open,
    OpenLink,
    Hold,
    Markup,
    ShowInExplorer,
    SaveToDesktop,
    TakeDown,
    MoveToRecycleBin
}

public static class LineActionCatalog
{
    public static readonly LineAction[] All =
    [
        LineAction.Copy,
        LineAction.CopyPath,
        LineAction.Open,
        LineAction.OpenLink,
        LineAction.Hold,
        LineAction.Markup,
        LineAction.ShowInExplorer,
        LineAction.SaveToDesktop,
        LineAction.TakeDown,
        LineAction.MoveToRecycleBin
    ];

    public static string Title(LineAction action) => action switch
    {
        LineAction.Copy => Localization.L("Copy"),
        LineAction.CopyPath => Localization.L("Copy Path"),
        LineAction.Open => Localization.L("Open"),
        LineAction.OpenLink => Localization.L("Open Link"),
        LineAction.Hold => Localization.L("Hold"),
        LineAction.Markup => Localization.L("Markup"),
        LineAction.ShowInExplorer => Localization.L("Show in Explorer"),
        LineAction.SaveToDesktop => Localization.L("Save to Desktop"),
        LineAction.TakeDown => Localization.L("Take down"),
        LineAction.MoveToRecycleBin => Localization.L("Move to Recycle Bin"),
        _ => action.ToString()
    };
}

public static class LineActionKeys
{
    private const uint VkBackspace = 0x08;
    private const uint VkTab = 0x09;
    private const uint VkEnter = 0x0D;
    private const uint VkEscape = 0x1B;
    private const uint VkLeft = 0x25;
    private const uint VkUp = 0x26;
    private const uint VkRight = 0x27;
    private const uint VkDown = 0x28;
    private const uint VkDelete = 0x2E;
    private const uint VkA = 0x41;
    private const uint VkC = 0x43;
    private const uint VkP = 0x50;
    private const uint VkV = 0x56;
    private const uint VkW = 0x57;
    private const uint VkX = 0x58;
    private const uint VkY = 0x59;
    private const uint VkZ = 0x5A;
    private const uint VkOemComma = 0xBC;

    private static readonly uint[] LineNavigationKeys =
    [
        VkLeft, VkRight, VkUp, VkDown, VkEnter, VkTab, VkBackspace, VkDelete, VkEscape
    ];

    private static readonly (uint Modifiers, uint VirtualKey)[] TakenWhileLineDown =
    [
        (Shortcut.ModControl, VkP),
        (Shortcut.ModControl, VkY),
        (Shortcut.ModControl, VkDown),
        (Shortcut.ModControl, VkBackspace),
        (Shortcut.ModControl, VkZ),
        (Shortcut.ModControl, VkC),
        (Shortcut.ModControl | Shortcut.ModShift, VkBackspace),
        (Shortcut.ModControl, VkW),
        (Shortcut.ModControl, VkOemComma),
        (Shortcut.ModControl, VkA),
        (Shortcut.ModControl, VkV),
        (Shortcut.ModControl, VkX),
        (Shortcut.ModControl | Shortcut.ModShift, VkZ)
    ];

    public static string? ConflictForAction(LineAction action, Shortcut candidate, Shortcut? summon, AppSettings settings)
    {
        if (LineNavigationKeys.Contains(candidate.VirtualKey))
        {
            return Localization.L("Arrows, Enter, Tab, Backspace, Delete and Escape stay with the line");
        }
        if ((candidate.Modifiers & (Shortcut.ModControl | Shortcut.ModAlt)) == 0)
        {
            return Localization.L("Line keys need Ctrl or Alt");
        }
        if (TakenWhileLineDown.Any(t => t.Modifiers == candidate.Modifiers && t.VirtualKey == candidate.VirtualKey))
        {
            return Localization.Format("{0} already does something while the line is down", candidate.Display);
        }
        if (summon is { } summonKey && summonKey.SameKey(candidate))
        {
            return Localization.Format("{0} brings the line down", candidate.Display);
        }
        foreach (var otherAction in LineActionCatalog.All)
        {
            if (otherAction == action) continue;
            if (settings.GetLineActionShortcut(otherAction) is { } assigned && assigned.SameKey(candidate))
            {
                return Localization.Format("{0} is already the key for “{1}”", candidate.Display, LineActionCatalog.Title(otherAction));
            }
        }
        return null;
    }

    public static string? ConflictForSummon(Shortcut candidate, AppSettings settings)
    {
        foreach (var action in LineActionCatalog.All)
        {
            if (settings.GetLineActionShortcut(action) is { } assigned && assigned.SameKey(candidate))
            {
                return Localization.Format("{0} is already the key for “{1}”", candidate.Display, LineActionCatalog.Title(action));
            }
        }
        return null;
    }

    public static LineAction? Match(Key key, ModifierKeys modifiers, AppSettings settings)
    {
        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk <= 0) return null;
        uint winMods = 0;
        if ((modifiers & ModifierKeys.Control) != 0) winMods |= Shortcut.ModControl;
        if ((modifiers & ModifierKeys.Alt) != 0) winMods |= Shortcut.ModAlt;
        if ((modifiers & ModifierKeys.Shift) != 0) winMods |= Shortcut.ModShift;
        if ((modifiers & ModifierKeys.Windows) != 0) winMods |= Shortcut.ModWin;

        foreach (var action in LineActionCatalog.All)
        {
            if (settings.GetLineActionShortcut(action) is { } shortcut &&
                shortcut.VirtualKey == (uint)vk && shortcut.Modifiers == winMods)
            {
                return action;
            }
        }
        return null;
    }
}
