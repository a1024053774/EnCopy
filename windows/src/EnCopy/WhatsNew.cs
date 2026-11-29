namespace EnCopy;

/// <summary>
/// 写在 App 里的版本新内容。启动时先记录本次版本，再决定是否作为更新后的第一次启动展示。
/// </summary>
public static class WhatsNew
{
    public sealed record Entry(IReadOnlyList<string> Points, LineTheme? Theme);

    public static IReadOnlyDictionary<string, Entry> Entries => new Dictionary<string, Entry>
    {
        ["0.4.4"] = new Entry(
            [
                Localization.L("New seasonal theme, Christmas: a holly garland with fairy lights, candy-cane pegs and greeting cards. It is in Settings → Appearance."),
                Localization.L("With any theme but Paper, a file copied in Explorer now shows its name, not “Copied ….files”.")
            ],
            LineTheme.Christmas)
    };

    public static Entry? OnLaunch(string currentVersion, AppSettings settings)
    {
        var current = WindowsUpdater.NormalizeVersion(currentVersion);
        var seen = settings.WhatsNewSeenVersion;
        bool returning = seen is not null || settings.RecordingExplained;
        settings.WhatsNewSeenVersion = current;
        if (!returning || !Entries.TryGetValue(current, out var entry)) return null;
        if (seen is not null && !WindowsUpdater.IsNewer(current, seen)) return null;
        return entry;
    }
}
