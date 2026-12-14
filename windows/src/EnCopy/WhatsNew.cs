namespace EnCopy;

/// <summary>
/// 写在 App 里的版本新内容。启动时先记录本次版本，再决定是否作为更新后的第一次启动展示。
/// </summary>
public static class WhatsNew
{
    public sealed record Entry(IReadOnlyList<string> Points, LineTheme? Theme)
    {
        public bool ShowPreview { get; init; }
        public bool ShowTimings { get; init; }
    }

    public static IReadOnlyDictionary<string, Entry> Entries => new Dictionary<string, Entry>
    {
        ["0.5.1"] = new Entry(
            [
                Localization.L("Select a picture in the basket to see it on the left. Press Space to preview a file and ↑ or ↓ to browse."),
                Localization.L("Updates now install in a new folder. Your old copy and the files next to it stay in place.")
            ],
            null) { ShowPreview = true },
        ["0.5.0"] = new Entry(
            [
                Localization.L("Pinyin search waits until you choose the characters."),
                Localization.L("You can now keep 8K images from the clipboard.")
            ],
            null) { ShowTimings = true },
        ["0.4.5"] = new Entry(
            [
                Localization.L("Typing with the basket open now also searches the cards still on the line; line matches are grouped at the top."),
                Localization.L("Opening EnCopy again brings back Settings, and Ctrl+W closes Settings, cleanup, what's-new windows and the rope."),
                Localization.L("You can set your own keys for card actions in Settings → Line. They only work while the rope is open, and none are set by default."),
                Localization.L("When the rope is full, scroll or press Left and Right to keep going into the basket. Basket cards hang after a little Basket tag, and using one brings it back to the rope head.")
            ],
            null),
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
