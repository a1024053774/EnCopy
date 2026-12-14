using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EnCopy.Checks;

/// <summary>
/// 隔离集成与行为契约测试：必须在 ENCOPY_CHECKS_RUNNER=1 + 临时目录下运行，
/// 严禁直接执行或读写用户真实数据目录及系统剪贴板。
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var runnerFlag = Environment.GetEnvironmentVariable(DataFolder.ChecksRunnerEnv);
        var checkDir = Environment.GetEnvironmentVariable(DataFolder.ChecksDataDirEnv);
        if (!string.Equals(runnerFlag, "1", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(checkDir))
        {
            Console.Error.WriteLine("Refusing to run EnCopy.Checks directly: run powershell -ExecutionPolicy Bypass -File windows/scripts/check.ps1.");
            return 2;
        }

        var fullCheckDir = Path.GetFullPath(checkDir);
        var dailyDefault = Path.GetFullPath(DataFolder.DefaultRootForEdition("EnCopy"));
        var devDefault = Path.GetFullPath(DataFolder.DefaultRootForEdition("EnCopy Dev"));
        if (fullCheckDir.StartsWith(dailyDefault, StringComparison.OrdinalIgnoreCase) ||
            fullCheckDir.StartsWith(devDefault, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"Refusing to run inside real user data folder: {fullCheckDir}");
            return 3;
        }

        Directory.CreateDirectory(fullCheckDir);
        string? previewDir = PreviewDirArg(args);
        string? filterArg = FilterArg(args);

        var results = new List<(string Name, Action Run)>
        {
            ("EditionIsolation", TestEditionIsolation),
            ("ClipboardAndBurstPersistence", TestClipboardAndBurstPersistence),
            ("Fts5TrigramAndShortWordSearch", TestFts5TrigramAndShortWordSearch),
            ("KeyboardAndImeRouting", TestKeyboardAndImeRouting),
            ("ReopenSettingsAndCloseKeys", TestReopenSettingsAndCloseKeys),
            ("LineActionShortcutsAndExecution", TestLineActionShortcutsAndExecution),
            ("SlideOnIntoBasket", TestSlideOnIntoBasket),
            ("PasteKeyAndUipiFallback", TestPasteKeyAndUipiFallback),
            ("ScreenPlacementMultiMonitorDpi", TestScreenPlacementMultiMonitorDpi),
            ("HotKeyConflictNotice", TestHotKeyConflictNotice),
            ("LocalizationBilingual", TestLocalizationBilingual),
            ("SettingsAndNoteParsing", TestSettingsAndNoteParsing),
            ("PaperKindsAndMarkdown", TestPaperKindsAndMarkdown),
            ("RopeSlotsPinMoveToHeadAndOverflow", TestRopeSlotsPinMoveToHeadAndOverflow),
            ("TakeDownPutBackAndMultiSelect", TestTakeDownPutBackAndMultiSelect),
            ("BasketGroupsFilterAndNavigation", TestBasketGroupsFilterAndNavigation),
            ("BasketSearchIncludesLineItems", TestBasketSearchIncludesLineItems),
            ("BasketPhotos", TestBasketPhotos),
            ("QuickLookPreviewListAndFocusContract", TestQuickLookPreviewListAndFocusContract),
            ("ShortcutRecorderAndPersistence", TestShortcutRecorderAndPersistence),
            ("LinePanelRenderAndClickThrough", () => TestLinePanelRenderAndClickThrough(previewDir)),
            ("MotionSpringsAndReducedMotion", TestMotionSpringsAndReducedMotion),
            ("SevenThemesAndTrayIcon", () => TestSevenThemesAndTrayIcon(previewDir)),
            ("ChristmasThemeSeasonalAndFairyLights", () => TestChristmasThemeSeasonalAndFairyLights(previewDir)),
            ("TopEdgeHoverAndFullScreenAvoidance", TestTopEdgeHoverAndFullScreenAvoidance),
            ("HeldZoomDragAndTakeDownNeighbours", TestHeldZoomDragAndTakeDownNeighbours),
            ("ThemedFileCardNamesAndIcons", TestThemedFileCardNamesAndIcons),
            ("NotesExternalEditWatcherAndRefresh", TestNotesExternalEditWatcherAndRefresh),
            ("FilesImagesAppRulesAndRetentionContract", () => TestFilesImagesAppRulesAndRetentionContract(previewDir)),
            ("WindowsOcrAndImageTextBadge", () => TestWindowsOcrAndImageTextBadge(previewDir)),
            ("ScreenshotsWatchedFoldersLoginAndWindowTraits", () => TestScreenshotsWatchedFoldersLoginAndWindowTraits(previewDir)),
            ("MarkupBoundaryRenderWritebackAndReindex", TestMarkupBoundaryRenderWritebackAndReindex),
            ("VideoTrimBoundaryExportAndHiddenTemp", TestVideoTrimBoundaryExportAndHiddenTemp),
            ("WhatsNewUpdateWindowAndFrequency", () => TestWhatsNewUpdateWindowAndFrequency(previewDir)),
            ("WindowsUpdaterReleaseSignatureAndReplacement", TestWindowsUpdaterReleaseSignatureAndReplacement),
            ("InstallScriptIsolated", TestInstallScriptIsolated),
        };

        int failed = 0;
        foreach (var (name, run) in results)
        {
            if (!string.IsNullOrWhiteSpace(filterArg) &&
                !name.Contains(filterArg, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var caseDir = Path.Combine(fullCheckDir, name);
            Directory.CreateDirectory(caseDir);
            DataFolder.UseTestRoot(caseDir);
            Localization.SetLanguageOverride(null);
            ThemePalette.SetDarkOverride(null);
            try
            {
                run();
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Console.Error.WriteLine($"[FAIL] {name}: {ex}");
            }
        }

        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Assertion failed: {message}");
    }

    private static string? FilterArg(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--filter", StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }
        return null;
    }

    private static void TestEditionIsolation()
    {
        Check(AppIdentity.IsDev, "Checks build runs under dev edition");
        var dailyDir = DataFolder.DefaultRootForEdition("EnCopy");
        var devDir = DataFolder.DefaultRootForEdition("EnCopy Dev");
        Check(!string.Equals(dailyDir, devDir, StringComparison.OrdinalIgnoreCase), "Daily and dev data folders differ");
        Check(DataFolder.Root != dailyDir && DataFolder.Root != devDir, "Checks run in isolated temp folder");
    }

    private static void TestClipboardAndBurstPersistence()
    {
        var backend = new FakeClipboardBackend();
        using var history = new History();
        var settings = new AppSettings();
        var line = new Line(history);
        using var watcher = new ClipboardWatcher(
            backend, history, settings,
            onNew: p => line.AddNew(p),
            onAgain: (p, ts) => line.Use(p, ts));
        watcher.Start();

        int retryWaits = 0;
        var exhaustedRead = Win32ClipboardBackend.RetryClipboard<string?>(
            () => throw new System.Runtime.InteropServices.COMException("locked", unchecked((int)0x800401D0)),
            fallback: null,
            maxAttempts: 5,
            onRetryWait: () => retryWaits++);
        Check(exhaustedRead is null && retryWaits == 4, $"Exhausted clipboard read returns null after 4 retries (waits={retryWaits})");

        int writeAttempts = 0;
        var transientWrite = Win32ClipboardBackend.RetryClipboard(
            () =>
            {
                writeAttempts++;
                if (writeAttempts < 3) throw new System.Runtime.InteropServices.COMException("busy", unchecked((int)0x800401D0));
                return true;
            },
            fallback: false,
            maxAttempts: 5,
            onRetryWait: () => { });
        Check(transientWrite && writeAttempts == 3, "Clipboard retry succeeds after transient lock");

        backend.Push(new ClipboardSnapshot(1, ContainsSelfCopy: true, ContainsFiles: false, IsPrivacyBlocked: false, "self-secret", null));
        backend.Push(new ClipboardSnapshot(2, ContainsSelfCopy: false, ContainsFiles: false, IsPrivacyBlocked: true, "pw-secret", null));
        Check(history.Count == 0, "SelfCopy and privacy-marked copies are ignored");

        var sw = Stopwatch.StartNew();
        backend.Push(new ClipboardSnapshot(3, false, false, false, "First burst note alpha", null));
        Thread.Sleep(40);
        backend.Push(new ClipboardSnapshot(4, false, false, false, "Second burst note beta", null));
        Check(sw.ElapsedMilliseconds < 200 || history.Count == 2, "Burst timing stayed under test expectation");
        Check(history.Count == 2, $"Expected 2 burst items in history, got {history.Count}");
        Check(line.ShownItems.Count == 2, "Both burst items appear on line");
        Check(line.ShownItems[0].FullText == "Second burst note beta", "Newest burst item sits at head");

        var rtfBytes = Encoding.ASCII.GetBytes(@"{\rtf1\ansi {\b Bold} word}");
        backend.Push(new ClipboardSnapshot(5, false, false, false, "Bold word", rtfBytes));
        backend.Push(new ClipboardSnapshot(6, false, false, false, "https://github.com/a1024053774/EnCopy", null));
        Check(history.Count == 4, "Link and RTF note recorded");
        Check(line.ShownItems[0].Kind == ItemKind.Link && line.ShownItems[0].Title == "github.com", "Link parsed with site title");

        backend.Push(new ClipboardSnapshot(7, false, false, false, "First burst note alpha", null));
        Check(history.Count == 4, "Duplicate text does not create a 5th row");
        Check(line.ShownItems[0].FullText == "First burst note alpha", "Re-copied item moves back to head");

        using var historyReopened = new History();
        var lineReopened = new Line(historyReopened);
        Check(lineReopened.ShownItems.Count == 4, "Items persist across reopen");
        Check(lineReopened.ShownItems[0].FullText == "First burst note alpha", "Most recently used item remains first after reopen");

        backend.Push(new ClipboardSnapshot(8, false, false, false, "Same-ms item one", null));
        backend.Push(new ClipboardSnapshot(9, false, false, false, "Same-ms item two", null));
        backend.Push(new ClipboardSnapshot(10, false, false, false, "Same-ms item three", null));
        for (uint seq = 11; seq <= 25; seq += 3)
        {
            backend.Push(new ClipboardSnapshot(seq, false, false, false, "Same-ms item two", null));
            backend.Push(new ClipboardSnapshot(seq + 1, false, false, false, "Same-ms item three", null));
            backend.Push(new ClipboardSnapshot(seq + 2, false, false, false, "Same-ms item one", null));
        }
        using var historyBurstReopen = new History();
        var lineBurstReopen = new Line(historyBurstReopen);
        Check(lineBurstReopen.ShownItems[0].FullText == "Same-ms item one",
            $"Duplicate copy after same-ms burst must stay first after reopen (got '{lineBurstReopen.ShownItems[0].FullText}')");

        // 7. 异步突发合并复现：队列中有连续两份快照只触发一次 Changed 时，首条与次条都必须入库
        backend.QueueSnapshotWithoutNotify(new ClipboardSnapshot(100, false, false, false, "EC_RAPID_FIRST", null));
        backend.QueueSnapshotWithoutNotify(new ClipboardSnapshot(101, false, false, false, "EC_RAPID_SECOND", null));
        backend.NotifyChanged();
        Check(history.NoteHolding("EC_RAPID_FIRST") is not null && history.NoteHolding("EC_RAPID_SECOND") is not null,
            "Coalesced burst notification must persist both EC_RAPID_FIRST and EC_RAPID_SECOND");
        Check(line.ShownItems[0].FullText == "EC_RAPID_SECOND",
            $"EC_RAPID_SECOND must sit at head after coalesced burst (got '{line.ShownItems[0].FullText}')");

        // 8. 瞬时返回 null 时不能提前推进 _lastSequence，下次读到同一序号时仍应正常入库
        backend.FailNextReadsWithNull(1);
        backend.Push(new ClipboardSnapshot(102, false, false, false, "After transient lock", null));
        Check(history.NoteHolding("After transient lock") is null, "First CheckNow sees null transiently");
        watcher.CheckNow();
        Check(history.NoteHolding("After transient lock") is not null,
            "Subsequent CheckNow at same SequenceNumber must still record item after transient null read");

        // 9. 纯 Win32 HGLOBAL 读取辅助校验（零碰系统剪贴板）
        TestWin32GlobalReaders();

        // 10. 暂停/停止监听生命周期回归（P1）：Stop() 后通知后端停止入队并清空残留队列
        Check(backend.IsListening, "Backend listening is active after Start()");
        backend.QueueSnapshotWithoutNotify(new ClipboardSnapshot(103, false, false, false, "Before pause item", null));
        watcher.Stop();
        Check(!backend.IsListening && !backend.TryDequeueSnapshot(out _),
            "Stop() must disable backend capture and discard any unconsumed queued snapshots");
        backend.QueueSnapshotWithoutNotify(new ClipboardSnapshot(104, false, false, false, "Copied while paused", null));
        Check(!backend.TryDequeueSnapshot(out _), "Backend must not enqueue snapshots while paused");
        watcher.Start();
        backend.Push(new ClipboardSnapshot(105, false, false, false, "Resumed item", null));
        Check(history.NoteHolding("Copied while paused") is null && history.NoteHolding("Resumed item") is not null,
            "Paused copy stays ignored while resumed copy records cleanly");
    }

    private static void TestWin32GlobalReaders()
    {
        static T WithMoveableGlobal<T>(byte[] bytes, Func<IntPtr, T> probe)
        {
            IntPtr hMem = GlobalAlloc(0x0002, (nuint)bytes.Length);
            Check(hMem != IntPtr.Zero, "GlobalAlloc(GMEM_MOVEABLE) succeeds");
            try
            {
                IntPtr ptr = GlobalLock(hMem);
                Check(ptr != IntPtr.Zero, "GlobalLock succeeds");
                try
                {
                    Marshal.Copy(bytes, 0, ptr, bytes.Length);
                }
                finally
                {
                    GlobalUnlock(hMem);
                }
                return probe(hMem);
            }
            finally
            {
                GlobalFree(hMem);
            }
        }

        // CF_UNICODETEXT 带尾随 \0 与额外对齐填充
        var unicodeBytes = Encoding.Unicode.GetBytes("EC_RAPID_你好\0extra");
        var parsedUnicode = WithMoveableGlobal(unicodeBytes, Win32ClipboardBackend.ReadUnicodeFromGlobal);
        Check(parsedUnicode == "EC_RAPID_你好", $"ReadUnicodeFromGlobal trims at null terminator (got '{parsedUnicode}')");

        // RTF 带尾随 \0 剥离后可被 Note.ExtractTextFromRtf 正常解析
        var rtfBytes = Encoding.ASCII.GetBytes(@"{\rtf1\ansi {\b Hi} Win32}" + "\0\0");
        var parsedRtf = WithMoveableGlobal(rtfBytes, Win32ClipboardBackend.ReadRtfFromGlobal);
        Check(parsedRtf is not null && parsedRtf[^1] == (byte)'}', "ReadRtfFromGlobal strips trailing null terminators");
        Check(Note.ExtractTextFromRtf(parsedRtf!) == "Hi Win32", "Stripped RTF parses cleanly");

        // CanIncludeInClipboardHistory DWORD 0 vs 1
        var zeroDword = BitConverter.GetBytes(0);
        var oneDword = BitConverter.GetBytes(1);
        Check(WithMoveableGlobal(zeroDword, Win32ClipboardBackend.IsZeroDwordGlobal), "DWORD 0 detected as privacy blocked");
        Check(!WithMoveableGlobal(oneDword, Win32ClipboardBackend.IsZeroDwordGlobal), "DWORD 1 allowed");

        // 8K 24bpp DIB 的未压缩字节数会超过 64 MB PNG 上限，但像素数低于产品上限，仍必须完成 BMP→PNG 转换
        const int width = 7680;
        const int height = 4320;
        int rowBytes = ((width * 3) + 3) & ~3;
        int pixelBytes = rowBytes * height;
        var dib8k = new byte[40 + pixelBytes];
        BitConverter.GetBytes(40).CopyTo(dib8k, 0);
        BitConverter.GetBytes(width).CopyTo(dib8k, 4);
        BitConverter.GetBytes(height).CopyTo(dib8k, 8);
        BitConverter.GetBytes((ushort)1).CopyTo(dib8k, 12);
        BitConverter.GetBytes((ushort)24).CopyTo(dib8k, 14);
        BitConverter.GetBytes(pixelBytes).CopyTo(dib8k, 20);
        var dibReader = typeof(Win32ClipboardBackend).GetMethod(
            "ReadDibAsPngFromGlobal",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Check(dibReader is not null, "ReadDibAsPngFromGlobal reflection target exists");
        var converted8k = WithMoveableGlobal(dib8k, hMem =>
            (byte[]?)dibReader!.Invoke(null, new object?[] { hMem }));
        Check(converted8k is { Length: > 8 } &&
              converted8k[0] == 0x89 && converted8k[1] == 0x50 && converted8k[2] == 0x4E && converted8k[3] == 0x47,
            "8K DIB larger than 64 MB still converts to PNG");
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    private static void TestFts5TrigramAndShortWordSearch()
    {
        var backend = new FakeClipboardBackend();
        using var history = new History();
        var settings = new AppSettings();
        var line = new Line(history);
        using var watcher = new ClipboardWatcher(backend, history, settings, line.AddNew, (p, ts) => line.Use(p, ts));
        watcher.Start();

        backend.Push(new ClipboardSnapshot(1, false, false, false, "周会改到周四下午三点\n带上项目进度表", null));
        backend.Push(new ClipboardSnapshot(2, false, false, false, "Menú de configuración", null));
        backend.Push(new ClipboardSnapshot(3, false, false, false, "发票 #2041：¥1,280", null));

        line.Query = "周会";
        Check(line.ShownItems.Count == 1 && line.ShownItems[0].Title.Contains("周会"), "2-char Chinese search finds match via instr");

        line.Query = "票";
        Check(line.ShownItems.Count == 1 && line.ShownItems[0].Title.Contains("2041"), "1-char Chinese search finds match");

        line.Query = "menu";
        Check(line.ShownItems.Count == 1 && line.ShownItems[0].FullText.Contains("Menú"), "Diacritic & case folded trigram search matches Menú");
        var menuPath = line.ShownItems[0].FilePath;
        var menuFound = history.Search(SearchText.Words("menu"), [menuPath.ToUpperInvariant()], limit: 20);
        Check(menuFound.OnLine.Contains(Path.GetFullPath(menuPath)) && menuFound.Basket.Count == 0 && menuFound.BasketTotal == 0,
            "Search excludes on-line path from basket while still reporting it on line");

        line.Query = "周会 进度表";
        Check(line.ShownItems.Count == 1, "Combined short + long words match expected note");

        line.Query = "周会 2041";
        Check(line.ShownItems.Count == 0, "Disjoint words return empty match");

        var notesDir = DataFolder.NotesFolder;
        Directory.CreateDirectory(notesDir);
        var baseUtc = DateTime.UtcNow.AddMinutes(-10);
        var deepPath = Path.Combine(notesDir, "Text deep-history.txt");
        File.WriteAllText(deepPath, "DeepHistoryNeedle999 远期历史条目", new UTF8Encoding(false));
        history.Record(deepPath, "DeepHistoryNeedle999 远期历史条目", baseUtc);
        for (int i = 1; i <= 505; i++)
        {
            var p = Path.Combine(notesDir, $"Text bulk-{i:D4}.txt");
            var content = $"Bulk filler note number {i}";
            File.WriteAllText(p, content, new UTF8Encoding(false));
            history.Record(p, content, baseUtc.AddSeconds(i));
        }
        line.ReloadFromHistory();
        line.Query = "DeepHistoryNeedle999";
        Check(line.MatchCount == 1 && line.ShownItems.Count == line.MatchCount && line.ShownItems[0].FullText.Contains("DeepHistoryNeedle999"),
            $"Search beyond 500 items must return matched item (MatchCount={line.MatchCount}, ShownItems={line.ShownItems.Count})");

        string[] names = ["t102-online.txt", "t102-first.txt", "t102-stale-before.txt", "t102-second.txt", "t102-stale-after.txt"];
        var paths = names.Select(n => Path.Combine(notesDir, n)).ToArray();
        for (int i = 0; i < paths.Length; i++)
        {
            File.WriteAllText(paths[i], $"NeedleT102XYZ {i}", new UTF8Encoding(false));
            history.Record(paths[i], $"NeedleT102XYZ {i}", baseUtc.AddMinutes(20 - i));
        }
        File.Delete(paths[2]);
        File.Delete(paths[4]);
        var paged = history.Search(SearchText.Words("NeedleT102XYZ"), [paths[0]], limit: 2);
        Check(paged.OnLine.Contains(Path.GetFullPath(paths[0])), "Paged search reports exact on-line key");
        Check(paged.Basket.Count == 2 && paged.Basket[0].Equals(paths[1], StringComparison.OrdinalIgnoreCase) && paged.Basket[1].Equals(paths[3], StringComparison.OrdinalIgnoreCase),
            "Paged search skips stale rows before filling the page in recency order");
        Check(paged.BasketTotal == 3, $"Paged search preserves legacy total semantics including stale rows after the filled page (got {paged.BasketTotal})");
        Check(!history.Contains(paths[2]) && history.Contains(paths[4]), "Paged search prunes only stale rows scanned before the page filled");
        var unlimited = history.Search(SearchText.Words("NeedleT102XYZ"), [paths[0]], limit: int.MaxValue);
        Check(unlimited.Basket.Count == 2 && unlimited.BasketTotal == 2 && unlimited.OnLine.Count == 1,
            "Unlimited search scans once and counts only existing basket rows");

        var casePath = Path.Combine(notesDir, "t102-case-dup.txt");
        var caseVariant = Path.Combine(notesDir, "T102-CASE-DUP.TXT");
        File.WriteAllText(casePath, "NeedleT102CASE", new UTF8Encoding(false));
        history.Record(casePath, "NeedleT102CASE", baseUtc.AddMinutes(30));
        history.Record(caseVariant, "NeedleT102CASE", baseUtc.AddMinutes(29));
        var caseMatches = history.Search(SearchText.Words("NeedleT102CASE"), [caseVariant], limit: 10);
        Check(caseMatches.Basket.Count == 0 && caseMatches.BasketTotal == 0 && caseMatches.OnLine.Count == 1,
            "Search excludes every case-variant row of an on-line path");

        var asciiCasePath = Path.Combine(notesDir, "t102-sample-fold.txt");
        var longSPath = Path.Combine(notesDir, "t102-ſample-fold.txt");
        File.WriteAllText(asciiCasePath, "NeedleT102FOLD ascii", new UTF8Encoding(false));
        File.WriteAllText(longSPath, "NeedleT102FOLD long-s", new UTF8Encoding(false));
        history.Record(asciiCasePath, "NeedleT102FOLD ascii", baseUtc.AddMinutes(31));
        history.Record(longSPath, "NeedleT102FOLD long-s", baseUtc.AddMinutes(30));
        var foldMatches = history.Search(SearchText.Words("NeedleT102FOLD"), [asciiCasePath], limit: 10);
        Check(foldMatches.OnLine.Count == 1 && foldMatches.Basket.Count == 1 && foldMatches.BasketTotal == 1 &&
            foldMatches.Basket[0].Equals(longSPath, StringComparison.OrdinalIgnoreCase),
            "Search does not treat a long-s path as the same ordinal-ignore-case on-line path");
    }

    private static void TestKeyboardAndImeRouting()
    {
        using var history = new History();
        var line = new Line(history);
        var backend = new FakeClipboardBackend();
        using var watcher = new ClipboardWatcher(backend, history, new AppSettings(), line.AddNew, (p, ts) => line.Use(p, ts));
        watcher.Start();
        backend.Push(new ClipboardSnapshot(1, false, false, false, "older item", null));
        backend.Push(new ClipboardSnapshot(2, false, false, false, "newer item", null));
        line.PickDefault();

        int pastedPlain = -1;
        int copied = 0;
        int dismissed = 0;
        int cleared = 0;

        foreach (var k in new[] { Key.Left, Key.Right, Key.Up, Key.Down, Key.Enter, Key.Escape, Key.Tab })
        {
            bool handled = LineKeyRouter.HandleKeyDown(k, ModifierKeys.None, isImeComposing: true, "pin", false, line,
                p => pastedPlain = p ? 1 : 0, () => copied++, () => dismissed++, () => cleared++);
            Check(!handled, $"IME composing must not swallow {k}");
        }
        Check(pastedPlain == -1 && copied == 0 && dismissed == 0 && cleared == 0, "No actions triggered during IME composition");

        Check(LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { }), "Right handled");
        Check(line.Picked?.FullText == "older item", "Right picks older item");
        Check(LineKeyRouter.HandleKeyDown(Key.Left, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { }), "Left handled");
        Check(line.Picked?.FullText == "newer item", "Left picks newer item");

        Check(LineKeyRouter.HandleKeyDown(Key.C, ModifierKeys.Control, false, "", hasQuerySelection: false, line, _ => { }, () => copied++, () => { }, () => { }), "Ctrl+C without query selection copies picked card");
        Check(copied == 1, "Copy callback invoked once");
        Check(!LineKeyRouter.HandleKeyDown(Key.C, ModifierKeys.Control, false, "abc", hasQuerySelection: true, line, _ => { }, () => copied++, () => { }, () => { }), "Ctrl+C with query text selection stays with TextBox");

        // Ctrl+Z 与 QueryBox.CanUndo 交互：输入框仍有可撤销打字时让位给 TextBox，无输入撤回时触发绳子 PutBack()
        line.PickCard(line.ShownItems[0]);
        Check(line.TakeDownPicked() && line.CanPutBack, "TakeDown prepares undo step for Ctrl+Z test");
        Check(!LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "typed", false, line, _ => { }, () => { }, () => { }, () => { }, canUndoQuery: true),
            "Ctrl+Z yields to QueryBox when canUndoQuery is true");
        Check(line.CanPutBack, "PutBack remains pending while QueryBox handles Ctrl+Z");
        Check(LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "typed", false, line, _ => { }, () => { }, () => { }, () => { }, canUndoQuery: false),
            "Ctrl+Z triggers PutBack when canUndoQuery is false even with non-empty query");
        Check(!line.CanPutBack, "PutBack executed when QueryBox has nothing to undo");

        Check(LineKeyRouter.HandleKeyDown(Key.Enter, ModifierKeys.Shift, false, "", false, line, p => pastedPlain = p ? 1 : 0, () => { }, () => { }, () => { }), "Shift+Enter handled");
        Check(pastedPlain == 1, "Shift+Enter requests plain paste");

        string q = "hello";
        Check(LineKeyRouter.HandleKeyDown(Key.Escape, ModifierKeys.None, false, q, false, line, _ => { }, () => { }, () => dismissed++, () => { q = ""; cleared++; }), "First Esc handled");
        Check(cleared == 1 && dismissed == 0 && q == "", "First Esc clears query without dismissing");
        Check(LineKeyRouter.HandleKeyDown(Key.Escape, ModifierKeys.None, false, q, false, line, _ => { }, () => { }, () => dismissed++, () => cleared++), "Second Esc handled");
        Check(dismissed == 1, "Second Esc dismisses panel");

        // CONTEXT.md / T-070：搜索框里有文字且光标不在末尾时，← → 归输入框移动光标，不切卡片或篮子分组
        line.PickDefault();
        var beforeCaretPick = line.Picked?.FullText;
        Check(!LineKeyRouter.HandleKeyDown(Key.Left, ModifierKeys.None, false, "hello", false, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: false),
            "Left yields to QueryBox when caret is inside query");
        Check(!LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.None, false, "hello", false, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: false),
            "Right yields to QueryBox when caret is inside query");
        Check(line.Picked?.FullText == beforeCaretPick, "Picked card unchanged while caret moves inside query");
        Check(!LineKeyRouter.HandleKeyDown(Key.Left, ModifierKeys.Control, false, "hello world", false, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: false),
            "Ctrl+Left (Windows equivalent of Option-Left) yields to QueryBox word navigation");
        Check(!LineKeyRouter.HandleKeyDown(Key.Home, ModifierKeys.None, false, "hello world", false, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: false),
            "Home (Windows equivalent of Command-Left) yields to QueryBox caret navigation");
        Check(!LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.None, false, "hello", true, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: true),
            "Right with selected query text yields to TextBox selection/caret handling");
        Check(LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.None, false, "hello", false, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: true),
            "Right picks a card again once caret is back at query end");

        line.OpenBasket();
        var beforeBasketGroupPick = line.BasketPicked?.FilePath;
        Check(!LineKeyRouter.HandleKeyDown(Key.Left, ModifierKeys.None, false, "hello", false, line, _ => { }, () => { }, () => { }, () => { }, caretAtEnd: false),
            "Basket Left also yields while caret is inside query");
        Check(line.BasketPicked?.FilePath == beforeBasketGroupPick, "Basket group pick unchanged while caret moves inside query");
        line.CloseBasket();
    }

    private static void TestReopenSettingsAndCloseKeys()
    {
        using var history = new History();
        var line = new Line(history);
        int dismissed = 0;
        int settingsOpened = 0;

        Check(LineKeyRouter.HandleKeyDown(Key.W, ModifierKeys.Control, false, "", false, line,
            _ => { }, () => { }, () => dismissed++, () => { }, openSettings: () => settingsOpened++),
            "Ctrl+W must be handled while the line is open");
        Check(dismissed == 1 && settingsOpened == 0,
            $"Ctrl+W tucks the line without opening settings (dismissed={dismissed}, settings={settingsOpened})");
        Check(LineKeyRouter.HandleKeyDown(Key.OemComma, ModifierKeys.Control, false, "", false, line,
            _ => { }, () => { }, () => dismissed++, () => { }, openSettings: () => settingsOpened++),
            "Ctrl+, must be handled while the line is open");
        Check(dismissed == 2 && settingsOpened == 1,
            $"Ctrl+, tucks the line and opens settings (dismissed={dismissed}, settings={settingsOpened})");
        Check(!LineKeyRouter.HandleKeyDown(Key.W, ModifierKeys.Control | ModifierKeys.Shift, false, "", false, line,
            _ => { }, () => { }, () => dismissed++, () => { }, openSettings: () => settingsOpened++),
            "Ctrl+Shift+W is not the close shortcut");
        Check(!LineKeyRouter.HandleKeyDown(Key.W, ModifierKeys.None, false, "", false, line,
            _ => { }, () => { }, () => dismissed++, () => { }, openSettings: () => settingsOpened++),
            "Plain W stays with the search box");

        var titled = new Window { WindowStyle = WindowStyle.SingleBorderWindow };
        var borderless = new Window { WindowStyle = WindowStyle.None };
        Check(WindowCloseShortcut.ShouldClose(titled, Key.W, ModifierKeys.Control),
            "Ctrl+W closes an EnCopy window with a title bar");
        Check(!WindowCloseShortcut.ShouldClose(titled, Key.W, ModifierKeys.Control | ModifierKeys.Shift),
            "Ctrl+Shift+W does not close titled windows");
        Check(!WindowCloseShortcut.ShouldClose(titled, Key.W, ModifierKeys.None),
            "Plain W does not close titled windows");
        Check(!WindowCloseShortcut.ShouldClose(borderless, Key.W, ModifierKeys.Control),
            "Ctrl+W must not close borderless panels");
        bool titledClosed = false;
        titled.Closed += (_, _) => titledClosed = true;
        Check(WindowCloseShortcut.TryClose(titled, Key.W, ModifierKeys.Control) && titledClosed,
            "The close path used by titled EnCopy windows actually closes the window");
        Check(!WindowCloseShortcut.TryClose(borderless, Key.W, ModifierKeys.Control),
            "The close path refuses a borderless panel even if attached by mistake");

        string suffix = Guid.NewGuid().ToString("N");
        int reopenCallbacks = 0;
        using var reopened = new ManualResetEventSlim();
        using var first = new SingleInstanceReopen(
            $"Local\encopy-check-{suffix}",
            $"Local\encopy-check-{suffix}.reopen",
            () =>
            {
                Interlocked.Increment(ref reopenCallbacks);
                reopened.Set();
            });
        Check(first.IsPrimary, "First test instance owns its mutex");
        var second = new SingleInstanceReopen(
            $"Local\encopy-check-{suffix}",
            $"Local\encopy-check-{suffix}.reopen",
            () => { });
        Check(!second.IsPrimary, "Second test instance does not own the mutex");
        Check(second.SignalExisting(), "Second instance can signal the running instance");
        Check(reopened.Wait(TimeSpan.FromSeconds(2)), "Running instance receives the reopen/settings signal");
        Check(reopenCallbacks == 1, $"One relaunch signal produces one reopen callback before shutdown (count={reopenCallbacks})");
        second.Dispose();
        Thread.Sleep(550);
        Check(reopenCallbacks == 1,
            $"Disposing the non-primary relauncher must not emit a second reopen callback (count={reopenCallbacks})");

        var app = new App();
        var backends = new List<FakeHotKeyBackend>();
        app.HotKeyFactoryForChecks = (shortcut, pressed) =>
        {
            var backend = new FakeHotKeyBackend(succeeds: true);
            backends.Add(backend);
            return new HotKey(shortcut, pressed, backend);
        };
        Check(app.ApplyHotKey(Shortcut.Standard) && app.ActiveHotKeyForChecks?.IsRegistered == true,
            "Fixture summon hotkey is registered through the injectable backend");
        var firstBackend = backends[^1];
        app.SuspendHotKeyForRecorder();
        Check(app.ActiveHotKeyForChecks is null && !firstBackend.IsRegistered,
            "Opening a recorder suspends the active summon hotkey");
        Check(app.RestoreHotKeyAfterRecorder() && app.ActiveHotKeyForChecks?.IsRegistered == true,
            "Closing a recorder restores the configured summon hotkey");
        Check(backends.Count == 2 && backends[^1].IsRegistered,
            "The restored summon hotkey is a fresh registration on the injectable backend");
        app.ActiveHotKeyForChecks?.Dispose();
    }

    private static void TestSlideOnIntoBasket()
    {
        using var history = new History();
        Directory.CreateDirectory(DataFolder.NotesFolder);
        var now = DateTime.UtcNow;
        var paths = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            var path = Path.Combine(DataFolder.NotesFolder, $"t091-{i}.txt");
            File.WriteAllText(path, $"T091 item {i}", new UTF8Encoding(false));
            history.Record(path, $"T091 item {i}", now.AddMinutes(i - 20), appName: "Notepad");
            paths.Add(path);
        }

        var line = new Line(history);
        line.SetVisibleCapacity(4);
        Check(line.LineItems.Count == 4, $"fixture line is full with four cards (count={line.LineItems.Count})");
        Check(string.Equals(line.LineItems[0].FilePath, paths[9], StringComparison.OrdinalIgnoreCase),
            "newest fixture card is at the rope head");
        Check(line.ShownItems.Count == 4 && line.TrailItems.Count == 0,
            "before sliding only the rope's own cards are shown");

        var firstBasket = paths[5];
        double spacing = ScreenPlacement.CardSpacing;
        var initialBunches = line.BunchCounts(800);
        Check(initialBunches.Left == 0 && initialBunches.Right > 0,
            $"a full line initially has only a right bunch including the unhung basket ({initialBunches})");

        line.ScrollBy(spacing);
        Check(line.TrailItems.Count >= 1 && line.ShownItems.Count >= 5,
            "sliding past the oldest rope card hangs the first basket card");
        Check(string.Equals(line.ShownItems[4].FilePath, firstBasket, StringComparison.OrdinalIgnoreCase),
            "the first basket continuation is the most recently used basket card");
        Check(Math.Abs(line.SlideOffsetForIndex(4) - (4 * spacing + 52.0)) < 0.01,
            "the basket continuation starts after the 52pt tag gap");

        for (int i = 0; i < 8; i++) line.ScrollBy(spacing);
        var afterSlideBunches = line.BunchCounts(800);
        Check(afterSlideBunches.Left > 0,
            $"sliding far enough forms a left bunch of cards already passed ({afterSlideBunches})");
        double atEnd = line.ScrollOffset;
        line.ScrollBy(spacing * 4);
        Check(Math.Abs(line.ScrollOffset - Math.Min(atEnd + spacing * 4, line.MaxScrollOffset())) < 0.01,
            "the slide clamps at the end instead of running forever");

        line.PickDefault();
        for (int i = 0; i < 4; i++) line.MovePick(1);
        Check(line.Picked is not null && string.Equals(line.Picked.FilePath, firstBasket, StringComparison.OrdinalIgnoreCase),
            "Right past the oldest rope card picks the first basket continuation card");
        var usedPath = line.Picked!.FilePath;
        line.Use(usedPath);
        Check(string.Equals(line.LineItems[0].FilePath, usedPath, StringComparison.OrdinalIgnoreCase),
            "using a basket continuation card brings it back to the rope head");
        Check(line.ScrollOffset == 0.0 && line.TrailItems.Count == 0,
            "using a basket continuation card slides the rope home and puts the trail away");

        line.ScrollBy(spacing * 2);
        Check(line.TrailItems.Count > 0, "fixture can slide out again before search reset");
        line.Query = "T091 item";
        Check(line.TrailItems.Count == 0 && line.ScrollOffset == 0.0,
            "searching puts the basket continuation away and returns to the head");
        line.Query = "";
        line.ScrollBy(spacing * 2);
        line.KindFilter = KindFilter.Text;
        Check(line.TrailItems.Count == 0 && line.ScrollOffset == 0.0,
            "Tab narrowing puts the basket continuation away and returns to the head");
        line.KindFilter = KindFilter.All;

        line.ScrollBy(spacing * 2);
        Check(line.TrailItems.Count > 0, "fixture can slide out again before visual assertions");
        var panel = new LinePanel(line, (_, _, _) => true, _ => true, () => { }, () => { });
        try
        {
            panel.RenderOffscreen(900, 344, darkOverride: false);
            var root = (FrameworkElement)panel.Content;
            var canvas = (Canvas)root.FindName("LineCanvas")!;
            var visualCounts = PaperCardView.SlideVisualCountsForTest(canvas);
            Check(visualCounts.LeftBunches == 1 && visualCounts.RightBunches == 1,
                $"a slid line renders both end bunches (got {visualCounts})");
            Check(visualCounts.BasketTags == 1,
                $"the basket continuation gap renders the hanging Basket tag (got {visualCounts})");
            Check(VisualContainsText(panel, Localization.L("Basket")),
                "the hanging tag says Basket in the active language");
        }
        finally
        {
            panel.Close();
        }

        line.SetVisibleCapacity(20);
        line.ScrollBy(spacing * 3);
        Check(line.TrailItems.Count == 0,
            "a line that is no longer full does not hang basket continuation cards");
    }

    private static void TestLineActionShortcutsAndExecution()
    {
        Localization.SetLanguageOverride("zh-Hans");
        var settings = new AppSettings();
        Check(LineActionCatalog.All.All(a => settings.GetLineActionShortcut(a) is null),
            "All ten line actions must default to no key");

        Shortcut Parse(Key key, ModifierKeys mods)
        {
            var parsed = Shortcut.TryFromKeyInput(key, Key.None, mods, out var sc);
            Check(parsed == ShortcutInputResult.Valid, $"fixture shortcut {mods}+{key} must parse");
            return sc;
        }

        var ctrlH = Parse(Key.H, ModifierKeys.Control);
        var ctrlP = Parse(Key.P, ModifierKeys.Control);
        Check(LineActionKeys.ConflictForAction(LineAction.Copy, ctrlP, Shortcut.Standard, settings) is not null,
            "Ctrl+P is reserved for pinning and must be rejected with a reason");
        foreach (var key in new[] { Key.Left, Key.Right, Key.Up, Key.Down, Key.Enter, Key.Tab, Key.Back, Key.Delete, Key.Escape })
        {
            int vk = KeyInterop.VirtualKeyFromKey(key);
            var bare = new Shortcut(0, (uint)vk, key.ToString());
            var withCtrl = new Shortcut(Shortcut.ModControl, (uint)vk, "Ctrl+" + key);
            Check(LineActionKeys.ConflictForAction(LineAction.Copy, bare, Shortcut.Standard, settings) is not null,
                $"{key} without modifiers must stay with the line/search field");
            Check(LineActionKeys.ConflictForAction(LineAction.Copy, withCtrl, Shortcut.Standard, settings) is not null,
                $"Ctrl+{key} must stay with the line/search field");
        }
        foreach (var (key, mods) in new[]
        {
            (Key.Y, ModifierKeys.Control), (Key.Down, ModifierKeys.Control), (Key.Back, ModifierKeys.Control),
            (Key.Z, ModifierKeys.Control), (Key.C, ModifierKeys.Control), (Key.Back, ModifierKeys.Control | ModifierKeys.Shift),
            (Key.W, ModifierKeys.Control), (Key.OemComma, ModifierKeys.Control), (Key.A, ModifierKeys.Control),
            (Key.V, ModifierKeys.Control), (Key.X, ModifierKeys.Control), (Key.Z, ModifierKeys.Control | ModifierKeys.Shift)
        })
        {
            var reserved = Parse(key, mods);
            Check(LineActionKeys.ConflictForAction(LineAction.Copy, reserved, Shortcut.Standard, settings) is not null,
                $"{mods}+{key} is already used while the line is down");
        }
        Check(LineActionKeys.ConflictForAction(LineAction.Copy, ctrlH, ctrlH, settings) is not null,
            "The summon key cannot also be a line-action key");
        Check(LineActionKeys.ConflictForAction(LineAction.Copy, ctrlH, Shortcut.Standard, settings) is null,
            "Ctrl+H is a valid line-action key before assignment");
        settings.SetLineActionShortcut(LineAction.Hold, ctrlH);
        Check(LineActionKeys.ConflictForAction(LineAction.Copy, ctrlH, Shortcut.Standard, settings) is not null,
            "A key already assigned to another action is rejected");
        Check(LineActionKeys.ConflictForSummon(ctrlH, settings) is not null,
            "The summon recorder rejects a key already assigned to a line action");
        var ctrlJ = Parse(Key.J, ModifierKeys.Control);
        var altK = Parse(Key.K, ModifierKeys.Alt);
        var ctrlU = Parse(Key.U, ModifierKeys.Control);
        settings.SetLineActionShortcut(LineAction.Copy, ctrlJ);
        settings.SetLineActionShortcut(LineAction.OpenLink, ctrlU);
        Check(LineActionKeys.ConflictForSummon(altK, settings) is null,
            "An unrelated summon key stays valid when another action already has a different key");

        Check(LineActionKeys.Match(Key.U, ModifierKeys.Control, settings) == LineAction.OpenLink,
            "Ctrl+U is assigned to Open Link for the unavailable-action keyboard contract");
        Check(LineActionKeys.Match(Key.H, ModifierKeys.Control, settings) == LineAction.Hold,
            "Exact configured key matches its action");
        Check(LineActionKeys.Match(Key.H, ModifierKeys.Control | ModifierKeys.Shift, settings) is null,
            "Extra Shift does not match the configured key");
        Check(LineActionKeys.Match(Key.H, ModifierKeys.Control, new AppSettings()) is null,
            "Unassigned keys do not match");

        using var history = new History();
        Directory.CreateDirectory(DataFolder.NotesFolder);
        var now = DateTime.UtcNow;
        string Record(string name, string text, int minutesAgo)
        {
            var path = Path.Combine(DataFolder.NotesFolder, name);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            history.Record(path, text, now.AddMinutes(-minutesAgo), appName: "Notepad");
            return path;
        }
        var basketHoldPath = Record("t090-basket-hold.txt", "篮子里的拿在手上", 40);
        var basketTakePath = Record("t090-basket-take.txt", "篮子里的取下", 30);
        Record("t090-rope-older.txt", "绳上较旧", 20);
        Record("t090-rope-newer.txt", "绳上较新", 10);
        Record("t090-rope-newest.txt", "绳头最新", 5);

        var stackFileA = Path.Combine(DataFolder.Root, "t090-stack-alpha.txt");
        var stackFileB = Path.Combine(DataFolder.Root, "t090-stack-beta.txt");
        File.WriteAllText(stackFileA, "叠件第一张，只是普通文字", new UTF8Encoding(false));
        File.WriteAllText(stackFileB, "叠件第二张，只是普通文字", new UTF8Encoding(false));
        var stackManifest = FileList.Make([stackFileA, stackFileB]);
        Check(stackManifest is not null, "Two-file basket manifest fixture is created");
        history.RecordFileList(stackManifest!, appName: "Explorer", usedAt: now.AddMinutes(-50));

        var line = new Line(history);
        line.SetVisibleCapacity(3);
        Check(line.LineItems.Count == 3 && !line.LineItems.Any(n => string.Equals(n.FilePath, basketHoldPath, StringComparison.OrdinalIgnoreCase)),
            $"Fixture has two rope cards and the action targets start in the basket (count={line.LineItems.Count}, paths={string.Join('|', line.LineItems.Select(n => Path.GetFileName(n.FilePath)))})");
        line.OpenBasket();
        var basketHold = line.BasketGroups.SelectMany(g => g.Rows).Select(r => r.Note)
            .First(n => string.Equals(n.FilePath, basketHoldPath, StringComparison.OrdinalIgnoreCase));
        var basketTake = line.BasketGroups.SelectMany(g => g.Rows).Select(r => r.Note)
            .First(n => string.Equals(n.FilePath, basketTakePath, StringComparison.OrdinalIgnoreCase));

        LineAction? routed = null;
        bool routerHandled = LineKeyRouter.HandleKeyDown(Key.H, ModifierKeys.Control, false, "", false, line,
            _ => { }, () => { }, () => { }, () => { },
            matchLineAction: (key, mods) => LineActionKeys.Match(key, mods, settings),
            performLineAction: a => routed = a);
        Check(routerHandled && routed == LineAction.Hold, "Search box routes an assigned line-action key");
        routed = null;
        Check(!LineKeyRouter.HandleKeyDown(Key.H, ModifierKeys.Control | ModifierKeys.Shift, false, "", false, line,
            _ => { }, () => { }, () => { }, () => { },
            matchLineAction: (key, mods) => LineActionKeys.Match(key, mods, settings),
            performLineAction: a => routed = a) && routed is null,
            "Router does not match the key with extra Shift");
        Check(!LineKeyRouter.HandleKeyDown(Key.H, ModifierKeys.Control, true, "", false, line,
            _ => { }, () => { }, () => { }, () => { },
            matchLineAction: (key, mods) => LineActionKeys.Match(key, mods, settings),
            performLineAction: a => routed = a),
            "IME composition keeps line-action keys");

        using var heldMgr = new HeldWindowManager();
        var panel = new LinePanel(
            line,
            onPasteNotes: (_, _, _) => true,
            onCopyNotes: _ => true,
            onVisibilityChanged: () => { },
            onRequestChangeShortcut: () => { },
            heldManager: heldMgr);
        try
        {
            var stackRow = line.BasketGroups.SelectMany(g => g.Rows)
                .First(r => string.Equals(r.Note.FilePath, stackManifest, StringComparison.OrdinalIgnoreCase)).Note;
            line.SelectBasketRow(stackRow);
            bool expanded = LineKeyRouter.HandleKeyDown(Key.Down, ModifierKeys.Control, false, "", false, line,
                _ => { }, () => { }, () => { }, () => { });
            Check(expanded && string.Equals(line.BasketExpandedPath, stackManifest, StringComparison.OrdinalIgnoreCase),
                "Ctrl+Down expands the two-file basket manifest");
            line.VerticalArrow(1);
            Check(string.Equals(line.BasketSubPickedFile, Path.GetFullPath(stackFileA), StringComparison.OrdinalIgnoreCase),
                $"The first file inside the expanded manifest is selected, got '{line.BasketSubPickedFile}'");

            long historyBeforeUnavailableKeyboardAction = history.Count;
            int manifestsBeforeUnavailableKeyboardAction = Directory.GetFiles(DataFolder.FilesFolder)
                .Count(path => FileList.IsManifestPath(path));
            var ropeBeforeUnavailableKeyboardAction = line.LineItems.Select(n => n.FilePath).ToArray();
            bool routedUnavailable = LineKeyRouter.HandleKeyDown(Key.U, ModifierKeys.Control, false, "", false, line,
                _ => { }, () => { }, () => { }, () => { },
                matchLineAction: (key, mods) => LineActionKeys.Match(key, mods, settings),
                performLineAction: panel.PerformKeyboardLineAction);
            Check(routedUnavailable, "Ctrl+U routes to the Open Link keyboard action");
            Check(history.Count == historyBeforeUnavailableKeyboardAction,
                $"An unavailable keyboard action must not record a single-file manifest (history {historyBeforeUnavailableKeyboardAction}->{history.Count})");
            Check(Directory.GetFiles(DataFolder.FilesFolder).Count(path => FileList.IsManifestPath(path)) == manifestsBeforeUnavailableKeyboardAction,
                "An unavailable keyboard action must not create a single-file .files manifest");
            Check(line.LineItems.Select(n => n.FilePath).SequenceEqual(ropeBeforeUnavailableKeyboardAction),
                "An unavailable keyboard action leaves the rope unchanged");

            var beforeInvalid = line.LineItems.Select(n => n.FilePath).ToArray();
            Check(!panel.PerformLineAction(LineAction.OpenLink, basketHold, showHeldWindow: false),
                "Open Link is not offered on plain text");
            Check(line.LineItems.Select(n => n.FilePath).SequenceEqual(beforeInvalid),
                "An unavailable action leaves the basket card where it is");

            var failingCopyPanel = new LinePanel(
                line,
                onPasteNotes: (_, _, _) => true,
                onCopyNotes: _ => false,
                onVisibilityChanged: () => { },
                onRequestChangeShortcut: () => { },
                heldManager: heldMgr);
            try
            {
                var beforeFailedCopy = line.LineItems.Select(n => n.FilePath).ToArray();
                var historyBeforeFailedCopy = history.AllEntries().Select(e => e.FullPath).ToArray();
                Check(!failingCopyPanel.PerformLineAction(LineAction.Copy, basketTake, showHeldWindow: false),
                    "A clipboard write failure makes basket Copy fail");
                Check(line.LineItems.Select(n => n.FilePath).SequenceEqual(beforeFailedCopy),
                    "A failed basket Copy rolls the speculative rope reclaim back");
                Check(line.LineItems.Count == 3,
                    "A failed basket Copy restores rope capacity");
                Check(history.AllEntries().Select(e => e.FullPath).SequenceEqual(historyBeforeFailedCopy),
                    "A failed basket Copy does not consume a history use");
            }
            finally
            {
                failingCopyPanel.Close();
            }

            using (var lockStream = new FileStream(basketTakePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var beforeFailedTake = line.LineItems.Select(n => n.FilePath).ToArray();
                var historyBeforeFailedTake = history.AllEntries().Select(e => e.FullPath).ToArray();
                Check(!panel.PerformLineAction(LineAction.TakeDown, basketTake, showHeldWindow: false),
                    "A locked basket file makes Take down fail");
                Check(line.LineItems.Select(n => n.FilePath).SequenceEqual(beforeFailedTake),
                    "A failed basket Take down rolls the speculative rope reclaim back");
                Check(line.LineItems.Count == 3,
                    "A failed basket Take down restores rope capacity");
                Check(history.AllEntries().Select(e => e.FullPath).SequenceEqual(historyBeforeFailedTake),
                    "A failed basket Take down does not consume a history use");
            }

            Check(panel.PerformLineAction(LineAction.Hold, basketHold, showHeldWindow: false),
                "Hold is performed through the shared line-action path");
            Check(heldMgr.HeldPaths.Contains(Path.GetFullPath(basketHoldPath)),
                "Basket Hold target is now held");
            Check(string.Equals(line.LineItems[0].FilePath, basketHoldPath, StringComparison.OrdinalIgnoreCase),
                "Basket Hold target first returns to the rope head");
            Check(line.LineItems.Count == 3,
                "Hold makes room like other uses of a basket card");

            var beforeTake = line.LineItems.Select(n => n.FilePath).ToArray();
            Check(panel.PerformLineAction(LineAction.TakeDown, basketTake, showHeldWindow: false),
                "Take down is performed on a basket card");
            Check(line.LineItems.Select(n => n.FilePath).SequenceEqual(beforeTake),
                "Taking down a basket card does not displace another rope card");
        }
        finally
        {
            panel.Close();
        }

        var callbacks = new SettingsCallbacks(
            SaveAndApplySettings: () => { },
            ChangeShortcut: after => after(),
            OpenCleanup: () => { },
            OpenScreenshotsFolder: () => { },
            OpenDataFolder: () => { },
            ChangeLineKey: (_, after) => after());
        var settingsWin = new SettingsWindow(new AppSettings(), line, callbacks);
        try
        {
            settingsWin.SelectTab(4);
            settingsWin.RenderOffscreen(610, 640);
            foreach (var action in LineActionCatalog.All)
            {
                Check(VisualContainsText(settingsWin, LineActionCatalog.Title(action)),
                    $"The line tab lists {action}");
            }
            Check(CountVisualText(settingsWin, Localization.L("None")) >= 10,
                "All ten line-action keys show None by default");
        }
        finally
        {
            settingsWin.Close();
        }
    }

    private static void TestBasketSearchIncludesLineItems()
    {
        Localization.SetLanguageOverride("zh-Hans");
        using var history = new History();
        Directory.CreateDirectory(DataFolder.NotesFolder);

        var now = DateTime.Now;
        string RecordNote(string name, string content, DateTime localStamp)
        {
            var p = Path.Combine(DataFolder.NotesFolder, name);
            File.WriteAllText(p, content, new UTF8Encoding(false));
            history.Record(p, content, localStamp.ToUniversalTime(), appName: "Notepad");
            return p;
        }

        var basketStamp = now.AddMinutes(-30);
        var basketPath = RecordNote("t088-basket-hit.txt", "篮子里带着 58213 的一条", basketStamp);
        var pinnedPath = RecordNote("t088-line-pinned-hit.txt", "绳上收藏带着 58213", now.AddMinutes(-20));
        RecordNote("t088-line-plain.txt", "绳上普通的一条", now.AddMinutes(-15));
        var newestPath = RecordNote("t088-line-newest-hit.txt", "绳头也带着 58213", now.AddMinutes(-10));

        var line = new Line(history);
        line.SetVisibleCapacity(3);
        line.TogglePinByPath(pinnedPath);
        Check(line.LineItems.Count == 3 &&
              string.Equals(line.LineItems[0].FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase) &&
              string.Equals(line.LineItems[1].FilePath, newestPath, StringComparison.OrdinalIgnoreCase),
            "Fixture line order is pinned first, then newest loose cards");

        line.OpenBasket();
        Check(line.BasketCount == 1 && line.BasketMatchCount == 1,
            "Before typing the basket list still counts only basket rows");
        Check(!line.BasketGroups.Any(g => g.Title == Localization.L("On the line")),
            "Before typing there is no On the line group");

        line.Query = "58213";
        Check(line.BasketGroups.Count >= 2, "Searching with the list open must produce line and basket groups");
        Check(line.BasketGroups[0].Title == Localization.L("On the line"),
            $"Line matches form the first group (got '{line.BasketGroups[0].Title}')");
        Check(line.BasketGroups[0].Rows.Count == 2 &&
              string.Equals(line.BasketGroups[0].Rows[0].Note.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase) &&
              string.Equals(line.BasketGroups[0].Rows[1].Note.FilePath, newestPath, StringComparison.OrdinalIgnoreCase),
            "Line matches stay in left-to-right rope order: pinned first, then newest to oldest");
        Check(line.BasketGroups[1].Title == Line.BasketGroupTitle(basketStamp) &&
              line.BasketGroups[1].Rows.Count == 1 &&
              string.Equals(line.BasketGroups[1].Rows[0].Note.FilePath, basketPath, StringComparison.OrdinalIgnoreCase),
            "Basket matches keep their date groups below the line group");
        Check(line.BasketMatchCount == 3 && line.BasketCount == 1,
            $"Search count includes line rows while the basket handle still counts only the basket (match={line.BasketMatchCount}, basket={line.BasketCount})");
        Check(line.BasketKindCounts[KindFilter.Text] == 3,
            $"Kind chip count includes matching line rows before narrowing (text={line.BasketKindCounts.GetValueOrDefault(KindFilter.Text)})");
        Check(ReferenceEquals(line.BasketGroups[0].Rows[0].Note, line.LineItems[0]),
            "A row in the On the line group is the rope card object itself, not a duplicate basket card");

        line.KindFilter = KindFilter.Image;
        Check(!line.BasketGroups.SelectMany(g => g.Rows).Any(r =>
                  string.Equals(r.Note.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(r.Note.FilePath, newestPath, StringComparison.OrdinalIgnoreCase)),
            "When narrowed to images, matching text cards on the line are not listed");
        Check(line.BasketKindCounts[KindFilter.Text] == 3,
            "Kind counts still describe all matches before the image narrowing");
        line.KindFilter = KindFilter.All;

        var firstLineObject = line.LineItems[0];
        line.SelectBasketRow(line.BasketGroups[0].Rows[0].Note);
        Check(ReferenceEquals(line.ResolveActiveBasketNote(), firstLineObject),
            "Enter/quick-look actions resolve a line row to the rope card itself");
        var paste = new FakePastePlatform { CanSend = true };
        var paster = new Paster(line, paste);
        Check(paster.PastePicked(new IntPtr(100), false) && paste.LastPlainText == firstLineObject.FullText,
            "Enter pastes the text of the rope card selected in the On the line group");
        Check(line.LineItems.Count == 3 &&
              line.LineItems.Count(n => string.Equals(n.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase)) == 1,
            "Pasting a line row neither hangs a duplicate nor displaces another rope card");

        line.LoadBasket();
        var newestRow = line.BasketGroups[0].Rows.First(r => string.Equals(r.Note.FilePath, newestPath, StringComparison.OrdinalIgnoreCase));
        line.SelectBasketRow(newestRow.Note);
        int pinsBefore = line.PinnedCount;
        LineKeyRouter.HandleKeyDown(Key.P, ModifierKeys.Control, false, line.Query, false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == pinsBefore + 1 &&
              line.LineItems.Count == 3 &&
              line.LineItems.Count(n => string.Equals(n.FilePath, newestPath, StringComparison.OrdinalIgnoreCase)) == 1,
            "Ctrl+P pins the rope card itself in place instead of hanging another copy");

        line.Query = string.Empty;
        var panel = new LinePanel(
            line,
            onPasteNotes: (_, _, _) => true,
            onCopyNotes: _ => true,
            onVisibilityChanged: () => { },
            onRequestChangeShortcut: () => { });
        try
        {
            panel.RenderOffscreen(1280, 680, darkOverride: false);
            Check(VisualContainsText(panel, Localization.L("Type to search the line and the basket")),
                "Basket search placeholder says typing searches both the line and the basket");
            line.Query = "no-such-needle-998877";
            panel.RenderOffscreen(1280, 680, darkOverride: false);
            Check(VisualContainsText(panel, Localization.L("Nothing on the line or in the basket matches")),
                "Empty search result says neither the line nor the basket matches");
        }
        finally
        {
            panel.Close();
        }
    }

    private static void TestBasketPhotos()
    {
        string root = Path.Combine(DataFolder.Root, "preview-test");
        Directory.CreateDirectory(root);
        string a = Path.Combine(root, "landscape.png");
        string b = Path.Combine(root, "portrait.png");
        WriteSamplePng(a, 4608, 3072);
        WriteSamplePng(b, 640, 1280);
        Task.Run(async () =>
        {
            var loader = new PreviewImages(640, 8);
            var watch = Stopwatch.StartNew();
            var first = await loader.Load(a);
            Check(first is { IsFrozen: true, PixelWidth: 640 } && Math.Abs(first.PixelHeight - 427) <= 1,
                "Large pictures preserve their aspect ratio within 640 pixels");
            var cold = watch.ElapsedMilliseconds;
            watch.Restart();
            Check(ReferenceEquals(first, await loader.Load(a)), "The selected picture can be reused after the stream closes");
            var warm = watch.ElapsedMilliseconds;
            watch.Restart();
            var requests = Enumerable.Range(0, 101).Select(i => loader.Load(i % 2 == 0 ? b : a)).ToArray();
            var images = await Task.WhenAll(requests);
            Check(images.Take(100).All(image => image is null) &&
                  images.Last() is { IsFrozen: true, PixelWidth: 320, PixelHeight: 640 },
                  "Rapid selection publishes only the final portrait");
            Console.WriteLine($"Basket photo, including debounce: cold {cold} ms, cached {warm} ms, 101 changes {watch.ElapsedMilliseconds} ms");
            WriteSamplePng(a, 320, 180);
            Check(await loader.Load(a) is { PixelWidth: 320, PixelHeight: 180 }, "Same-path edits invalidate a cached preview");
            File.Delete(a);
            Check(await loader.Load(a) is null, "Missing pictures never use stale cached pixels");
            var pending = loader.Load(b);
            loader.Cancel();
            Check(await pending is null, "Dismissal invalidates pending work");
            var limited = new PreviewImages(640, 2);
            var small = await limited.Load(b);
            for (int i = 0; i < 2; i++)
            {
                var other = Path.Combine(root, $"{i}.png");
                File.Copy(b, other);
                Check(await limited.Load(other) is not null, "The eviction fixture decodes");
            }
            Check(small is not null && !ReferenceEquals(small, await limited.Load(b)), "The oldest entry can be evicted at capacity");
        }).GetAwaiter().GetResult();
        using var history = new History();
        history.Record(b, "portrait", DateTime.UtcNow);
        var line = new Line(history);
        line.OpenBasket();
        line.Query = "portrait";
        var row = line.BasketGroups.SelectMany(group => group.Rows).Single(r => r.Note.FilePath == b);
        var panel = new LinePanel(line, (_, _, _) => true, _ => true, () => { }, () => { });
        try
        {
            var editor = (TextBox)((FrameworkElement)panel.Content).FindName("QueryBox")!;
            editor.Text = "portrait";
            line.SelectBasketRow(row.Note);
            Check(line.SpacePreviews, "A file picked after typing has the preview shortcut");
            editor.CaretIndex = editor.Text.Length;
            editor.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            {
                RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent
            });
            Check(!line.SpacePreviews && line.Query == "portrait", "Clicking back in a search gives Space to the next word");
        }
        finally { panel.Close(); }
    }

    private static void TestQuickLookPreviewListAndFocusContract()
    {
        using var history = new History();
        var notesDir = DataFolder.NotesFolder;
        Directory.CreateDirectory(notesDir);
        var baseUtc = DateTime.UtcNow.AddMinutes(-20);
        string? imagePath = null;
        for (int i = 0; i < 10; i++)
        {
            string path;
            string text;
            if (i == 3)
            {
                path = Path.Combine(notesDir, $"quicklook-image-{i}.png");
                WriteSamplePng(path, 120, 90);
                imagePath = path;
                text = $"quicklook image {i}";
            }
            else
            {
                path = Path.Combine(notesDir, $"quicklook-{i}.txt");
                text = $"quicklook item {i}\nbody {i}";
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
            history.Record(path, text, baseUtc.AddSeconds(i));
        }

        var line = new Line(history);
        Check(line.ShownItems.Count == 8 && line.BasketCount == 2,
            $"Expected 8 rope items and 2 basket items before quicklook test (rope={line.ShownItems.Count}, basket={line.BasketCount})");

        line.PickCard(line.ShownItems[1]);
        var session = QuickLookSession.Open(line);
        Check(session is not null, "Ctrl+Y quicklook session opens for picked rope card");
        Check(session!.Items.Select(n => n.FilePath).SequenceEqual(line.ShownItems.Select(n => n.FilePath)),
            "Rope quicklook items follow current screen order exactly");
        Check(session.Index == 1 && ReferenceEquals(session.Current, line.ShownItems[1]),
            $"Rope quicklook starts at picked card index 1 (got {session.Index})");

        bool closeRequested;
        Check(session.HandleKey(Key.Right, ModifierKeys.None, out closeRequested) && !closeRequested,
            "Right arrow is consumed while quicklook is open");
        Check(session.Index == 2, "Right arrow advances to next rope item");
        Check(session.HandleKey(Key.Left, ModifierKeys.None, out closeRequested) && !closeRequested,
            "Left arrow is consumed while quicklook is open");
        Check(session.Index == 1, "Left arrow returns to previous rope item");
        Check(session.HandleKey(Key.Left, ModifierKeys.None, out closeRequested) && !closeRequested,
            "Left arrow at boundary is still consumed");
        Check(session.Index == 0, "Left arrow clamps at first rope item");
        Check(session.HandleKey(Key.Left, ModifierKeys.None, out closeRequested) && !closeRequested,
            "Left arrow before first item is consumed without falling through");
        Check(session.Index == 0, "Quicklook index remains clamped at boundary");
        Check(session.HandleKey(Key.Y, ModifierKeys.Control, out closeRequested) && closeRequested && !session.IsOpen,
            "Ctrl+Y closes an open quicklook session");

        session = QuickLookSession.Open(line);
        Check(session is not null, "Quicklook can reopen after Ctrl+Y close");
        Check(session!.HandleKey(Key.Enter, ModifierKeys.None, out closeRequested) && closeRequested && !session.IsOpen,
            "Enter closes quicklook and is consumed before paste routing");
        session = QuickLookSession.Open(line);
        Check(session is not null, "Quicklook can reopen after Enter close");
        Check(session!.HandleKey(Key.Escape, ModifierKeys.None, out closeRequested) && closeRequested && !session.IsOpen,
            "Escape closes quicklook and is consumed before line dismissal");
        Check(!session.HandleKey(Key.Right, ModifierKeys.None, out closeRequested) && !closeRequested,
            "Closed quicklook session no longer borrows or swallows keyboard focus");

        int openQuickLookCalls = 0;
        int pasteCalls = 0;
        Check(LineKeyRouter.HandleKeyDown(Key.Y, ModifierKeys.Control, false, "", false, line,
                _ => pasteCalls++, () => { }, () => { }, () => { }, openQuickLook: () => openQuickLookCalls++),
            "Ctrl+Y is handled by the line key router");
        Check(openQuickLookCalls == 1 && pasteCalls == 0,
            $"Ctrl+Y opens quicklook exactly once without paste (open={openQuickLookCalls}, paste={pasteCalls})");

        line.OpenBasket();
        var expectedBasket = line.BasketGroups.SelectMany(g => g.Rows.Select(r => r.Note)).ToList();
        Check(expectedBasket.Count == 2, "Basket fixture exposes the two overflow notes");
        line.BasketPicked = expectedBasket[1];
        var basketSession = QuickLookSession.Open(line);
        Check(basketSession is not null, "Quicklook opens for basket row");
        Check(basketSession!.Items.Select(n => n.FilePath).SequenceEqual(expectedBasket.Select(n => n.FilePath)),
            "Basket quicklook items follow flattened visible basket row order");
        Check(basketSession.Index == 1 && ReferenceEquals(basketSession.Current, expectedBasket[1]),
            "Basket quicklook starts at picked basket row");

        Check(!basketSession.HandleKey(Key.Up, ModifierKeys.None, out _) &&
              !basketSession.HandleKey(Key.Down, ModifierKeys.None, out _),
              "A normal note keeps vertical arrows for the text viewer");
        Check(basketSession.HandleKey(Key.Left, ModifierKeys.None, out _) &&
              basketSession.Current == expectedBasket[0], "Left browses the neighbouring note");
        basketSession.Close();
        Check(line.PeekActiveBasketNote() == expectedBasket[1],
              "Horizontal browsing does not change the paste target of a note");
        var ropeTargetWhileBasketOpen = line.ShownItems[0];
        var ropeSessionWhileBasketOpen = QuickLookSession.Open(line, ropeTargetWhileBasketOpen, useBasket: false);
        Check(ropeSessionWhileBasketOpen is not null, "Rope card quicklook can open while basket is open");
        Check(ropeSessionWhileBasketOpen!.Items.Select(n => n.FilePath).SequenceEqual(line.ShownItems.Select(n => n.FilePath)) &&
              ReferenceEquals(ropeSessionWhileBasketOpen.Current, ropeTargetWhileBasketOpen),
            "Rope context-menu quicklook keeps rope ownership and order even when basket is open");

        Check(LinePanel.ShouldPromoteForQuickLook(isVisible: true, isPinnedBySummon: false),
            "Quicklook entry promotes a hover-revealed line before borrowing focus");
        Check(!LinePanel.ShouldPromoteForQuickLook(isVisible: true, isPinnedBySummon: true) &&
              !LinePanel.ShouldPromoteForQuickLook(isVisible: false, isPinnedBySummon: false),
            "Quicklook promotion is only needed for a visible unpinned line");
        Check(LinePanel.ShouldReturnQuickLookFocus(isVisible: true, isPinnedBySummon: true, isDismissing: false),
            "Closing quicklook returns keyboard focus to a visible pinned line");
        Check(!LinePanel.ShouldReturnQuickLookFocus(isVisible: false, isPinnedBySummon: true, isDismissing: false) &&
              !LinePanel.ShouldReturnQuickLookFocus(isVisible: true, isPinnedBySummon: false, isDismissing: false) &&
              !LinePanel.ShouldReturnQuickLookFocus(isVisible: true, isPinnedBySummon: true, isDismissing: true),
            "Quicklook focus return is suppressed when line is hidden, unpinned, or dismissing");

        line.CloseBasket();
        var lastItemSession = QuickLookSession.Open(line, line.ShownItems[^1]);
        Check(lastItemSession is not null, "Quicklook opens at last rope item for right-boundary check");
        Check(lastItemSession!.HandleKey(Key.Right, ModifierKeys.None, out closeRequested) && !closeRequested,
            "Right arrow at final rope item is consumed");
        Check(lastItemSession.Index == line.ShownItems.Count - 1,
            "Right arrow clamps at final rope item");

        var imageNote = line.ShownItems.First(n => string.Equals(n.FilePath, imagePath, StringComparison.OrdinalIgnoreCase));
        var imageContent = QuickLookContentFactory.For(imageNote);
        Check(imageContent.Kind == QuickLookContentKind.Image && string.Equals(imageContent.MediaPath, imagePath, StringComparison.OrdinalIgnoreCase),
            "Image note produces image quicklook content with original media path");
        var visualSmokeSession = QuickLookSession.Open(line, imageNote);
        var visualSmoke = new QuickLookWindow(visualSmokeSession!, line.Theme, new DipRect(0, 0, 1920, 1040));
        visualSmoke.RenderCurrent();
        Check(visualSmoke.Content is UIElement && !visualSmoke.IsVisible,
            "Quicklook window constructs image preview offscreen without opening or stealing focus");

        var textNote = line.ShownItems.First(n => n.FilePath.EndsWith("quicklook-7.txt", StringComparison.OrdinalIgnoreCase));
        var textContent = QuickLookContentFactory.For(textNote);
        Check(textContent.Kind == QuickLookContentKind.Text && textContent.Text == "quicklook item 7\nbody 7",
            "Text note produces complete selectable text content without truncation");

        var videoPath = Path.Combine(DataFolder.Root, "quicklook-sample.mp4");
        File.WriteAllBytes(videoPath, []);
        var videoNote = Note.Load(videoPath, videoPath, DateTime.Now);
        var videoContent = QuickLookContentFactory.For(videoNote!);
        Check(videoContent.Kind == QuickLookContentKind.Video && string.Equals(videoContent.MediaPath, videoPath, StringComparison.OrdinalIgnoreCase),
            "Video note produces video quicklook content with media path");

        var fileA = Path.Combine(DataFolder.Root, "quicklook-a.bin");
        var fileB = Path.Combine(DataFolder.Root, "quicklook-b.bin");
        var fileMissing = Path.Combine(DataFolder.Root, "quicklook-missing.bin");
        File.WriteAllBytes(fileA, new byte[2048]);
        File.WriteAllBytes(fileB, new byte[513]);
        var manifest = FileList.Make([fileA, fileB, fileMissing]);
        Check(manifest is not null, "Multi-file manifest fixture is created");
        var fileNote = Note.Load(manifest!, manifest!, DateTime.Now);
        var filesContent = QuickLookContentFactory.For(fileNote!);
        Check(filesContent.Kind == QuickLookContentKind.Files && filesContent.Files.Count == 3,
            $"File manifest produces three file rows (got {filesContent.Files.Count})");
        Check(filesContent.Files.Select(f => f.Path).SequenceEqual(new[] { fileA, fileB, fileMissing }),
            "File rows preserve the original manifest path order exactly");
        Check(filesContent.Files[0].Exists && filesContent.Files[0].SizeBytes == 2048 &&
              filesContent.Files[1].Exists && filesContent.Files[1].SizeBytes == 513 &&
              !filesContent.Files[2].Exists && filesContent.Files[2].SizeBytes is null,
            "File rows expose original path existence, missing state, and byte sizes");
    }

    private static void TestPasteKeyAndUipiFallback()
    {
        var strokes = PasteKey.CtrlV;
        Check(strokes.Count == 4, "Ctrl+V generates 4 key strokes");
        Check(strokes[0].KeyDown && strokes[0].VirtualKey == KeyStroke.VkLControl, "First stroke presses LCtrl");
        Check(strokes[1].KeyDown && strokes[1].VirtualKey == KeyStroke.VkV, "Second stroke presses V");
        Check(!strokes[2].KeyDown && strokes[2].VirtualKey == KeyStroke.VkV, "Third stroke releases V");
        Check(!strokes[3].KeyDown && strokes[3].VirtualKey == KeyStroke.VkLControl && strokes[3].ModifiersClearedAfter, "Final stroke releases LCtrl with zero lingering modifiers");

        using var history = new History();
        var backend = new FakeClipboardBackend();
        var line = new Line(history);
        using var watcher = new ClipboardWatcher(backend, history, new AppSettings(), line.AddNew, (p, ts) => line.Use(p, ts));
        watcher.Start();

        var rtfBytes = Encoding.ASCII.GetBytes(@"{\rtf1\ansi {\b Styled}}");
        backend.Push(new ClipboardSnapshot(1, false, false, false, "Styled", rtfBytes));

        var normalPlatform = new FakePastePlatform { CanSend = true };
        var paster = new Paster(line, normalPlatform);
        Check(paster.PastePicked(new IntPtr(100), plain: false), "Normal paste succeeds");
        Check(normalPlatform.LastPlainText == "Styled" && normalPlatform.LastRtfBytes is not null, "Normal paste keeps RTF bytes");
        Check(normalPlatform.SendCalls == 1 && normalPlatform.HintCalls == 0, "Normal window receives SendInput without PasteHint");

        Check(paster.PastePicked(new IntPtr(100), plain: true), "Plain paste succeeds");
        Check(normalPlatform.LastPlainText == "Styled" && normalPlatform.LastRtfBytes is null, "Plain paste strips RTF");

        var adminPlatform = new FakePastePlatform { CanSend = false };
        var adminPaster = new Paster(line, adminPlatform);
        Check(adminPaster.PastePicked(new IntPtr(200), plain: false), "Admin fallback returns true after copying");
        Check(adminPlatform.SendCalls == 0 && adminPlatform.HintCalls == 1, "UIPI-blocked window skips SendInput and triggers PasteHint");
    }

    private static void TestScreenPlacementMultiMonitorDpi()
    {
        var monitors = new List<DisplayMonitor>
        {
            new(new PixelRect(0, 0, 2560, 1440), new PixelRect(0, 0, 2560, 1380), 1.25, true),
            new(new PixelRect(-1920, 0, 0, 1080), new PixelRect(-1920, 0, 0, 1040), 1.0, false)
        };

        var primaryStrip = ScreenPlacement.TopLineStrip(500, 300, monitors, 300);
        Check(Math.Abs(primaryStrip.Width - 2048.0) < 0.01 && Math.Abs(primaryStrip.Top) < 0.01, "Primary clothesline strip spans full DIP width at top edge");
        Check(ScreenPlacement.ComputeVisibleCapacity(primaryStrip.Width) == 10, $"Expected 10 cards fit on 2048 DIP screen (got {ScreenPlacement.ComputeVisibleCapacity(primaryStrip.Width)})");

        var secondaryStrip = ScreenPlacement.TopLineStrip(-1000, 200, monitors, 300);
        Check(Math.Abs(secondaryStrip.Left - (-1920.0)) < 0.01 && Math.Abs(secondaryStrip.Width - 1920.0) < 0.01, "Secondary strip lands on secondary monitor top edge");
    }

    private static void TestHotKeyConflictNotice()
    {
        var busyBackend = new FakeHotKeyBackend(succeeds: false);
        using var hk = new HotKey(Shortcut.Standard, () => { }, busyBackend);
        Check(!hk.IsRegistered, "HotKey cleanly reports conflict when OS registration fails");
        Check(hk.Shortcut.Display == "Alt+C", "Default shortcut display is Alt+C");
    }

    private static void TestLocalizationBilingual()
    {
        Localization.SetLanguageOverride("en");
        Check(Localization.L("Copied. Press Ctrl+V to paste.") == "Copied. Press Ctrl+V to paste.", "English copy matches");
        Check(Localization.Format("Basket {0}", 4) == "Basket 4", "English basket format matches");

        Localization.SetLanguageOverride("zh-Hans");
        Check(Localization.L("Copied. Press Ctrl+V to paste.") == "已复制，按 Ctrl+V 粘贴", "Simplified Chinese copy matches");
        Check(Localization.Format("Basket {0}", 4) == "篮子 4 件", "Chinese basket format matches");
        Check(Localization.Format("{0} of {1}", 3, 10) == "3 / 10", "Chinese count format matches");

        var dbError = App.HistoryDatabaseErrorText(new IOException("locked"));
        Check(dbError.Contains(DataFolder.HistoryDatabasePath, StringComparison.OrdinalIgnoreCase) && dbError.Contains("详情：", StringComparison.Ordinal),
            "Chinese history database startup error is explicit and includes path/details");
        Localization.SetLanguageOverride("en");
        dbError = App.HistoryDatabaseErrorText(new IOException("locked"));
        Check(dbError.Contains(DataFolder.HistoryDatabasePath, StringComparison.OrdinalIgnoreCase) && dbError.Contains("Close any program", StringComparison.Ordinal),
            "English history database startup error is explicit and includes path/recovery");
    }

    private static void TestSettingsAndNoteParsing()
    {
        var store = new SettingsStore();
        var saved = new AppSettings { RecordingPaused = true, TextEnabled = true, LinksEnabled = false, KeepOnLine = 50 };
        store.Save(saved);
        var loaded = store.Load();
        Check(loaded.RecordingPaused && loaded.TextEnabled && !loaded.LinksEnabled && loaded.NormalizedKeepOnLine == 50,
            "SettingsStore round-trips settings atomically including KeepOnLine");

        var codeNote = Note.Parse("Notes/Code.txt", "Notes/Code.txt", "  var x = 1;\n  return x + 2;", DateTime.Now);
        Check(codeNote.Kind == ItemKind.Code && codeNote.Paper == PaperKind.Tractor && codeNote.IsCode,
            "Indented semicolon block classifies as Code/Tractor");

        var linkNote = Note.Parse("Notes/Link.txt", "Notes/Link.txt", "https://www.example.com/docs/intro?ref=123", DateTime.Now);
        Check(linkNote.Kind == ItemKind.Link && linkNote.Paper == PaperKind.Tag && linkNote.Title == "example.com" && linkNote.LinkPath == "/docs/intro"
            && linkNote.FullText == "https://www.example.com/docs/intro?ref=123", "Link parses to Tag paper with host and path");

        var rtfBytes = Encoding.ASCII.GetBytes(@"{\rtf1\ansi {\b Hello} EnCopy}");
        var extracted = Note.ExtractTextFromRtf(rtfBytes);
        Check(extracted == "Hello EnCopy", $"RTF extracts plain text cleanly (got '{extracted}')");
    }

    private static void TestPaperKindsAndMarkdown()
    {
        Localization.SetLanguageOverride("zh-Hans");

        var mdText = "# 周五采购清单\n- [x] **牛奶** 与 `面包`\n- [ ] 水果 [超市](https://example.com)";
        Check(Markdown.LooksLikeMarkdown(mdText), "Markdown heuristic detects heading + checklist + inline emphasis");

        var mdPath = Path.Combine(DataFolder.NotesFolder, "md-sample.txt");
        Directory.CreateDirectory(DataFolder.NotesFolder);
        File.WriteAllText(mdPath, mdText, new UTF8Encoding(false));
        var mdNote = Note.Load(mdPath, "Notes/md-sample.txt", DateTime.Now);
        Check(mdNote is not null && mdNote.IsMarkdown && mdNote.Paper == PaperKind.Receipt && mdNote.Title == "周五采购清单",
            "Markdown heading stripped into receipt Title while keeping FullText verbatim");
        Check(mdNote!.FullText == mdText, "Raw Markdown preserved for copy/paste");

        var inlines = Markdown.BuildInlines(mdNote.Body, 9.0, Brushes.Black, Brushes.Gray, Brushes.Brown);
        Check(inlines.Count >= 4, "Markdown.BuildInlines renders formatted runs for checklists and inline code");

        // 5 种纸张 + 视频区分 6 色 TagColor
        var pngPath = Path.Combine(DataFolder.NotesFolder, "shot.png");
        WriteSamplePng(pngPath, 160, 100);
        var mp4Path = Path.Combine(DataFolder.NotesFolder, "clip.mp4");
        File.WriteAllBytes(mp4Path, [0, 1, 2]);
        var filesListPath = Path.Combine(DataFolder.FilesFolder, "stack.filelist");
        Directory.CreateDirectory(DataFolder.FilesFolder);
        File.WriteAllLines(filesListPath, [pngPath, mp4Path], new UTF8Encoding(false));

        var imgNote = Note.Load(pngPath, "Notes/shot.png", DateTime.Now);
        var vidNote = Note.Load(mp4Path, "Notes/clip.mp4", DateTime.Now);
        var fileNote = Note.Load(filesListPath, "Files/stack.filelist", DateTime.Now);
        Check(imgNote?.Kind == ItemKind.Image && imgNote.Paper == PaperKind.Polaroid, "PNG renders as Polaroid image");
        Check(vidNote?.Kind == ItemKind.Video && vidNote.Paper == PaperKind.Polaroid, "MP4 renders as Polaroid video");
        Check(fileNote?.Kind == ItemKind.File && fileNote.Paper == PaperKind.Folder && fileNote.Title == "2 个文件",
            $"Multi-file .filelist renders as Folder with count (got '{fileNote?.Title}')");

        var distinctColors = new[]
        {
            ThemePalette.TagColor(ItemKind.Text),
            ThemePalette.TagColor(ItemKind.Code),
            ThemePalette.TagColor(ItemKind.Link),
            ThemePalette.TagColor(ItemKind.Image),
            ThemePalette.TagColor(ItemKind.Video),
            ThemePalette.TagColor(ItemKind.File)
        }.Distinct().Count();
        Check(distinctColors == 6, "All 6 ItemKind badges have distinct colors");
    }

    private static void TestRopeSlotsPinMoveToHeadAndOverflow()
    {
        var backend = new FakeClipboardBackend();
        using var history = new History();
        var line = new Line(history);
        line.SetVisibleCapacity(4);

        using var watcher = new ClipboardWatcher(backend, history, new AppSettings(), line.AddNew, (p, ts) => line.Use(p, ts));
        watcher.Start();

        var labels = new[] { "A-one", "B-two", "C-three", "D-four", "E-five", "F-six" };
        uint seq = 1;
        foreach (var label in labels)
        {
            backend.Push(new ClipboardSnapshot(seq++, false, false, false, label, null));
            Thread.Sleep(15);
        }

        // 容量 4：最新 F, E, D, C 挂在绳上；最老 A, B 落入篮子且历史记录不丢
        Check(line.LineItems.Count == 4, $"Expected 4 items on line, got {line.LineItems.Count}");
        Check(line.BasketCount == 2 && history.Count == 6, $"Expected 2 in basket out of 6 total (basket={line.BasketCount}, hist={history.Count})");
        Check(line.LineItems[0].FullText == "F-six" && line.LineItems[3].FullText == "C-three", "Loose cards hang newest-to-oldest right of knot");

        // 选中 D-four 按 Ctrl+P 收藏到绳结左（index 0）
        line.PickCard(line.LineItems[2]);
        Check(line.Picked?.FullText == "D-four", "Picked D-four before pinning");
        line.TogglePinPicked();
        Check(line.PinnedCount == 1 && line.LineItems[0].FullText == "D-four" && line.LineItems[0].Pinned,
            "Pinned item moves left of knot at index 0");

        // 新增一条 G-seven：D-four 牢牢留在 index 0，G-seven 挂到 index 1，最老非收藏 C-three 被挤入篮子
        backend.Push(new ClipboardSnapshot(seq++, false, false, false, "G-seven", null));
        Check(line.PinnedCount == 1 && line.LineItems[0].FullText == "D-four", "Pinned item never leaves left of knot");
        Check(line.LineItems[1].FullText == "G-seven" && line.LineItems[3].FullText == "E-five",
            "New item takes first loose slot after knot; oldest loose C-three overflowed to basket");
        Check(line.BasketCount == 3, "Basket now holds 3 items (A, B, C)");

        // 单击/再次复制/贴回 E-five -> 非收藏回到绳头（index 1），收藏卡 D-four 原地不动
        backend.Push(new ClipboardSnapshot(seq++, false, false, false, "E-five", null));
        Check(line.LineItems[0].FullText == "D-four", "Pinned stays at index 0");
        Check(line.LineItems[1].FullText == "E-five" && line.LineItems[2].FullText == "G-seven", "Re-copied loose item moves right after knot");

        // 再次复制篮子里的 A-one -> 召回绳头（index 1），最老非收藏 F-six 落回篮子
        backend.Push(new ClipboardSnapshot(seq++, false, false, false, "A-one", null));
        Check(line.LineItems[1].FullText == "A-one" && line.BasketCount == 3, "Re-copying basket item brings it to head of line");

        // 重开 History + Line 验证 LineState.json 持久化收藏与顺序
        using var reopenedHistory = new History();
        var reopenedLine = new Line(reopenedHistory);
        reopenedLine.SetVisibleCapacity(4);
        Check(reopenedLine.PinnedCount == 1 && reopenedLine.LineItems[0].FullText == "D-four" && reopenedLine.LineItems[1].FullText == "A-one",
            "Reopened line restores pinned position left of knot and loose order from LineState.json");

        // TiltFor 角度必须在 [-2.3, 2.3] 度内（防止 uint 下溢倒置）
        for (int i = 0; i < 30; i++)
        {
            double tilt = Line.TiltFor($"C:/notes/sample-card-{i}.txt");
            Check(Math.Abs(tilt) <= 2.3, $"Card tilt must stay near horizontal (got {tilt})");
        }

        // KeepOnLine=25 滚动后，Tab 筛选或搜索缩窄列表时必须归零/夹紧 ScrollOffset
        reopenedLine.SetKeepOnLine(25);
        for (int k = 0; k < 4; k++)
        {
            var extraPath = Path.Combine(DataFolder.NotesFolder, $"extra-scroll-{k}.txt");
            File.WriteAllText(extraPath, $"Extra scroll note {k}", new UTF8Encoding(false));
            reopenedHistory.Record(extraPath, $"Extra scroll note {k}", DateTime.UtcNow.AddSeconds(k));
            reopenedLine.AddNew(extraPath);
        }
        reopenedLine.ScrollBy(ScreenPlacement.CardSpacing * 3);
        Check(reopenedLine.ScrollOffset > 0, "ScrollBy advances ScrollOffset when items exceed VisibleCapacity");
        reopenedLine.CycleKindFilter(2); // Link
        Check(reopenedLine.ScrollOffset == 0 && reopenedLine.ScrollOffset <= reopenedLine.MaxScrollOffset(),
            $"Filtering must clamp ScrollOffset (got {reopenedLine.ScrollOffset}, max={reopenedLine.MaxScrollOffset()})");
        reopenedLine.KindFilter = KindFilter.All;

        // CardClickCoordinator 竞态回归：双击 slot>=1 的卡片时不得被 Click1 提前挪回绳头而误贴邻居
        reopenedLine.ReloadFromHistory();
        Note slot1Target = reopenedLine.ShownItems[1];
        string? doubleClickedText = null;
        int singleClickCalls = 0;
        bool timerArmed = false;
        var coord = new CardClickCoordinator(
            onSingleClick: (n, _) => { singleClickCalls++; reopenedLine.Use(n.FilePath); },
            onDoubleClick: n => doubleClickedText = n.FullText,
            scheduleTimer: () => timerArmed = true,
            cancelTimer: () => timerArmed = false);
        coord.HandleClick(slot1Target, clickCount: 1, extendSelection: false);
        Check(timerArmed && singleClickCalls == 0, "Click1 arms timer without immediately reordering line");
        coord.HandleClick(slot1Target, clickCount: 2, extendSelection: false);
        Check(!timerArmed && singleClickCalls == 0 && doubleClickedText == slot1Target.FullText,
            $"Click2 cancels single-click timer and double-clicks exact target '{slot1Target.FullText}' (got '{doubleClickedText}')");
    }

    private static void TestTakeDownPutBackAndMultiSelect()
    {
        var backend = new FakeClipboardBackend();
        using var history = new History();
        var line = new Line(history);
        line.SetVisibleCapacity(5);
        using var watcher = new ClipboardWatcher(backend, history, new AppSettings(), line.AddNew, (p, ts) => line.Use(p, ts));
        watcher.Start();

        backend.Push(new ClipboardSnapshot(1, false, false, false, "Slot-3-Alpha", null));
        Thread.Sleep(12);
        backend.Push(new ClipboardSnapshot(2, false, false, false, "Slot-2-Beta", null));
        Thread.Sleep(12);
        backend.Push(new ClipboardSnapshot(3, false, false, false, "Slot-1-Gamma", null));
        Thread.Sleep(12);
        backend.Push(new ClipboardSnapshot(4, false, false, false, "Slot-0-Delta", null));

        // 1. Shift+Right 多选：连续框选 Delta (index 0) 与 Gamma (index 1) 并按顺序合并粘贴
        line.PickCard(line.ShownItems[0]);
        LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.Shift, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        var selected = line.GetSelectedNotesInLineOrder();
        Check(selected.Count == 2 && selected[0].FullText == "Slot-0-Delta" && selected[1].FullText == "Slot-1-Gamma",
            "Shift+Right multi-selects left-to-right cards");

        var fakePaste = new FakePastePlatform { CanSend = true };
        var paster = new Paster(line, fakePaste);
        Check(paster.PastePicked(new IntPtr(100), plain: false), "Multi-select paste succeeds");
        Check(fakePaste.LastPlainText == "Slot-0-Delta\n\nSlot-1-Gamma",
            $"Multi-select joins selected cards in line order (got '{fakePaste.LastPlainText}')");

        // 2. 多选连续框选 [1, 2] 并 TakeDown + Ctrl+Z 放回：必须严格恢复原始 [1, 2] 顺序，不能倒序
        line.PickCard(line.ShownItems[1]);
        LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.Shift, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        string orig1 = line.LineItems[1].FullText;
        string orig2 = line.LineItems[2].FullText;
        Check(LineKeyRouter.HandleKeyDown(Key.Back, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { }),
            "Ctrl+Backspace takes down multi-selection");
        Check(line.LineItems.Count == 2 && line.CanPutBack, "Both selected cards removed from line");
        line.Query = orig2;
        Check(line.MatchCount == 0, "Taken down item no longer shows in search");
        line.Query = string.Empty;

        Check(LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { }),
            "Ctrl+Z puts multi-selected items back");
        Check(!line.CanPutBack && line.LineItems.Count == 4 && line.LineItems[1].FullText == orig1 && line.LineItems[2].FullText == orig2,
            $"PutBack must preserve exact original order ([1]='{line.LineItems[1].FullText}', [2]='{line.LineItems[2].FullText}')");

        // 3. Ctrl+P 收藏后 Ctrl+Z 撤销收藏
        line.PickCard(line.LineItems[2]);
        LineKeyRouter.HandleKeyDown(Key.P, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == 1 && line.LineItems[0].FullText == orig2, "Pinned card moves left of knot");
        LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == 0 && line.LineItems[2].FullText == orig2, "Ctrl+Z reverts pin back to original loose index");

        // 4. 多选 TakeDown 时第 2 件文件被外部进程独占锁定抛出 IOException：必须全批回滚，SQLite 与文件都不丢失
        line.PickCard(line.LineItems[1]);
        LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.Shift, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        string lockedPath = line.LineItems[2].FilePath;
        using (File.Open(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Check(!line.TakeDownPicked(), "TakeDownPicked aborts cleanly when a selected file is locked");
        }
        Check(line.LineItems.Count == 4 && history.Count == 4 && File.Exists(line.LineItems[1].FilePath) && File.Exists(lockedPath),
            "IOException rollback keeps all files, SQLite rows, and line items intact");
    }

    private static void TestBasketGroupsFilterAndNavigation()
    {
        Localization.SetLanguageOverride("zh-Hans");
        using var history = new History();
        Directory.CreateDirectory(DataFolder.NotesFolder);
        Directory.CreateDirectory(DataFolder.FilesFolder);

        var now = DateTime.Now;
        void RecordNote(string name, string content, DateTime localStamp)
        {
            var p = Path.Combine(DataFolder.NotesFolder, name);
            File.WriteAllText(p, content, new UTF8Encoding(false));
            history.Record(p, content, localStamp.ToUniversalTime(), appName: "Notepad");
        }

        // 7 条历史：3 条在今天（占满容量 3 的绳子），其余 4 条按天/按月落入篮子
        RecordNote("04-month.txt", "https://docs.microsoft.com/dotnet", now.Date.AddDays(-45).AddHours(10));
        RecordNote("03-week.txt", "  int sum = 0;\n  return sum;", now.Date.AddDays(-3).AddHours(14));
        RecordNote("02-yesterday.txt", "昨天会议记录\n确认上线清单", now.Date.AddDays(-1).AddHours(16));
        RecordNote("01-today-1.txt", "今天最早一条文本", now.Date.AddHours(8));
        RecordNote("00b-today-mid.txt", "今天第二条文本", now.Date.AddHours(9));
        RecordNote("00a-today-head.txt", "最新挂在绳头", now.Date.AddHours(10));

        var filePath = Path.Combine(DataFolder.FilesFolder, "report.filelist");
        var dummyTarget = Path.Combine(DataFolder.NotesFolder, "01-today-1.txt");
        File.WriteAllLines(filePath, [dummyTarget], new UTF8Encoding(false));
        history.Record(filePath, "01-today-1.txt", now.Date.AddDays(-2).AddHours(11).ToUniversalTime());

        var line = new Line(history);
        line.SetVisibleCapacity(3); // 绳上留 3 条，其余 4 条进篮子

        Check(line.LineItems.Count == 3 && line.BasketCount == 4,
            $"Expected 3 on line and 4 in basket (line={line.LineItems.Count}, basket={line.BasketCount})");

        // Tab 循环筛选（全部 -> 文字 -> 链接 -> 图片 -> 文件 -> 全部）
        line.CycleKindFilter(1);
        Check(line.KindFilter == KindFilter.Text, "First Tab switches to Text");
        line.CycleKindFilter(1);
        Check(line.KindFilter == KindFilter.Link, "Second Tab switches to Link");
        line.CycleKindFilter(-2);
        Check(line.KindFilter == KindFilter.All, "Shift+Tab x2 returns to All");

        // 按 ↓ 展开篮子列表
        LineKeyRouter.HandleKeyDown(Key.Down, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.BasketOpen && line.BasketMatchCount == 4, "Down arrow opens basket with 4 items");
        Check(line.BasketKindCounts[KindFilter.Text] == 2, "Pre-filter chips count Text+Code together (2 items)");
        Check(line.BasketKindCounts[KindFilter.Link] == 1 && line.BasketKindCounts[KindFilter.File] == 1,
            "Chips accurately count links and files before KindFilter narrows rows");

        // 模态守卫回归：篮子空筛选（BasketPicked == null）时绝不穿透选中/贴出背后绳子上的卡
        line.Query = "NoSuchNeedle987";
        Check(line.BasketOpen && line.BasketPicked is null, "Empty basket search leaves BasketPicked null");
        Check(line.GetSelectedNotesInLineOrder().Count == 0, "Modal basket returns empty selection instead of falling through to rope");
        var guardPaste = new FakePastePlatform { CanSend = true };
        var guardPaster = new Paster(line, guardPaste);
        Check(!guardPaster.PastePicked(new IntPtr(100), false) && guardPaste.SendCalls == 0,
            "Enter with empty basket must not paste behind-the-scenes rope card");
        line.Query = string.Empty;

        // 分组顺序：昨天 -> 本周 -> 更早月份（Today 三条此时全部在绳上）
        Check(line.BasketGroups.Count == 3, $"Expected 3 date groups in basket (got {line.BasketGroups.Count})");
        Check(line.BasketGroups[0].Title == "昨天" && line.BasketGroups[1].Title == "本周",
            $"Expected 昨天 & 本周 headers (got '{line.BasketGroups[0].Title}', '{line.BasketGroups[1].Title}')");

        // 篮子里按 → 跳到「本周」第一行（report.filelist），按 Ctrl+P 收藏到绳结左，按 ← 回第一组，在首行按 ↑ 回到绳上
        var firstPicked = line.BasketPicked;
        LineKeyRouter.HandleKeyDown(Key.Right, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.BasketPicked is not null && line.BasketPicked.Kind == ItemKind.File && line.BasketPicked.FilePath != firstPicked?.FilePath,
            "Right arrow jumps to next basket group (report.filelist)");

        var displacedBeforePin = line.LineItems[2].FilePath;
        var pinnedPath = line.BasketPicked!.FilePath;
        LineKeyRouter.HandleKeyDown(Key.P, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == 1 && string.Equals(line.LineItems[0].FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase),
            "Ctrl+P in basket pins picked item onto left of knot");
        Check(!line.BasketGroups.SelectMany(g => g.Rows).Any(r => string.Equals(r.Note.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase)),
            "Pinned item leaves the basket list");

        // Ctrl+Z 撤销从篮子刚收藏的条目：应撤回篮子、补回被挤下绳的卡片并恢复 LineState.json，之后仍可再次 Ctrl+P 收藏上绳
        LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == 0 && line.BasketGroups.SelectMany(g => g.Rows).Any(r => string.Equals(r.Note.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase)),
            "Ctrl+Z after basket Ctrl+P unpins and returns item to basket");
        Check(line.LineItems.Count == 3 && string.Equals(line.LineItems[2].FilePath, displacedBeforePin, StringComparison.OrdinalIgnoreCase) && line.BasketCount == 4,
            $"Ctrl+Z after basket Ctrl+P on full line must restore displaced card onto line (count={line.LineItems.Count}, basket={line.BasketCount})");

        // 若被挤掉的卡在撤销前已被重新 Use() 拉回绳上，Ctrl+Z 取消收藏时仍需从篮子补齐满绳且不把刚取消收藏的那件拉成普通卡
        line.BasketPicked = line.BasketGroups.SelectMany(g => g.Rows).First(r => string.Equals(r.Note.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase)).Note;
        LineKeyRouter.HandleKeyDown(Key.P, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        line.Use(displacedBeforePin, DateTime.UtcNow.AddSeconds(1));
        LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == 0 && line.LineItems.Count == 3 &&
              !line.LineItems.Any(n => string.Equals(n.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase)),
            $"Ctrl+Z after intervening Use() must backfill full line from basket without leaving {line.LineItems.Count} cards");
        line.BasketPicked = line.BasketGroups.SelectMany(g => g.Rows).First(r => string.Equals(r.Note.FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase)).Note;
        LineKeyRouter.HandleKeyDown(Key.P, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.PinnedCount == 1 && string.Equals(line.LineItems[0].FilePath, pinnedPath, StringComparison.OrdinalIgnoreCase),
            "Re-pinning restored basket item succeeds cleanly");

        LineKeyRouter.HandleKeyDown(Key.Left, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        var topGroupFirstRow = line.BasketGroups[0].Rows[0].Note;
        Check(string.Equals(line.BasketPicked?.FilePath, topGroupFirstRow.FilePath, StringComparison.OrdinalIgnoreCase),
            "Left arrow jumps to first basket group row");

        // 在第 0 行按 ↑ 关闭篮子，回到绳子最前一条
        while (!string.Equals(line.BasketPicked?.FilePath, topGroupFirstRow.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            LineKeyRouter.HandleKeyDown(Key.Up, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        }
        LineKeyRouter.HandleKeyDown(Key.Up, ModifierKeys.None, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(!line.BasketOpen && line.Picked is not null, "Up arrow on first basket row closes basket and returns pick to line");

        // 调高 KeepOnLine 使绳不满且未挤掉任何卡时，从篮子 Ctrl+P 再 Ctrl+Z 绝不能把无关篮子条目拉上绳（P2 回归）
        line.SetKeepOnLine(25);
        int prePinCount = line.LineItems.Count;
        int prePinBasket = line.BasketCount;
        line.OpenBasket();
        LineKeyRouter.HandleKeyDown(Key.P, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.LineItems.Count == prePinCount + 1, "Zero-displacement basket pin adds pinned card to line");
        LineKeyRouter.HandleKeyDown(Key.Z, ModifierKeys.Control, false, "", false, line, _ => { }, () => { }, () => { }, () => { });
        Check(line.LineItems.Count == prePinCount && line.BasketCount == prePinBasket,
            $"Zero-displacement Ctrl+Z must return exact count {prePinCount} without pulling basket items (got {line.LineItems.Count})");

        // 交叉调度不变量（[Pin -> AddNew -> Undo] 与 [Pin1 -> Pin2 -> Undo -> Undo]）：撤销篮子收藏不得用更老卡顶掉后挤下的更新卡
        using var schedHistory = new History(Path.Combine(DataFolder.Root, "schedule.sqlite"));
        string AddSchedNote(string fileName, string text, DateTime utcStamp)
        {
            var p = Path.Combine(DataFolder.NotesFolder, fileName);
            File.WriteAllText(p, text, new UTF8Encoding(false));
            schedHistory.Record(p, text, utcStamp);
            return p;
        }

        var utcNow = DateTime.UtcNow;
        AddSchedNote("sched-Y.txt", "sched-Y", utcNow.AddMinutes(-180));
        var schedP2 = AddSchedNote("sched-P2.txt", "sched-P2", utcNow.AddMinutes(-120));
        var schedP1 = AddSchedNote("sched-P1.txt", "sched-P1", utcNow.AddMinutes(-60));
        var schedZ = AddSchedNote("sched-Z.txt", "sched-Z", utcNow.AddMinutes(-30));
        AddSchedNote("sched-B.txt", "sched-B", utcNow.AddMinutes(-20));
        AddSchedNote("sched-A.txt", "sched-A", utcNow.AddMinutes(-10));

        var schedLine = new Line(schedHistory, lineStatePath: Path.Combine(DataFolder.Root, "sched-LineState.json"));
        schedLine.SetVisibleCapacity(3);
        Check(schedLine.LineItems.Count == 3 && schedLine.LineItems[2].FullText == "sched-Z", "Schedule setup holds [A, B, Z]");

        // 1) [Pin -> AddNew -> Undo]: Pin(P1) 挤下 Z -> AddNew(N) 挤下更晚的 B -> PutBack() 应优先补回更新的 B 而非更老的 Z
        schedLine.TogglePinByPath(schedP1);
        var schedN = AddSchedNote("sched-N.txt", "sched-N", utcNow.AddMinutes(-5));
        schedLine.AddNew(schedN);
        Check(schedLine.LineItems.Select(n => n.FullText).SequenceEqual(["sched-P1", "sched-N", "sched-A"]),
            "After Pin(P1) + AddNew(N), line holds [P1*, N, A]");
        Check(schedLine.PutBack(), "PutBack undoes Pin(P1)");
        Check(schedLine.PinnedCount == 0 && schedLine.LineItems.Count == 3 &&
              schedLine.LineItems.Select(n => n.FullText).SequenceEqual(["sched-N", "sched-A", "sched-B"]),
            $"[Pin -> AddNew -> Undo] must preserve loose-card recency [N, A, B] (got [{string.Join(", ", schedLine.LineItems.Select(n => n.FullText))}])");

        // 2) [Pin1 -> Pin2 -> Undo -> Undo]: 连续收藏两件后再两次 PutBack，应逐格恢复 A、B
        schedLine.TogglePinByPath(schedP1);
        schedLine.TogglePinByPath(schedP2);
        Check(schedLine.LineItems.Select(n => n.FullText).SequenceEqual(["sched-P1", "sched-P2", "sched-N"]),
            "After two basket pins, line holds [P1*, P2*, N]");
        Check(schedLine.PutBack() && schedLine.LineItems.Select(n => n.FullText).SequenceEqual(["sched-P1", "sched-N", "sched-A"]),
            "First PutBack after double pin restores A cleanly");
        Check(schedLine.PutBack() && schedLine.PinnedCount == 0 &&
              schedLine.LineItems.Select(n => n.FullText).SequenceEqual(["sched-N", "sched-A", "sched-B"]),
            "Second PutBack after double pin restores B cleanly");
    }

    private static void TestShortcutRecorderAndPersistence()
    {
        Check(Shortcut.TryFromKeyInput(Key.C, Key.None, ModifierKeys.None, out _) == ShortcutInputResult.InvalidNeedsModifier,
            "Bare letter key must be rejected");
        Check(Shortcut.TryFromKeyInput(Key.C, Key.None, ModifierKeys.Shift, out _) == ShortcutInputResult.InvalidNeedsModifier,
            "Shift-only letter combo must be rejected");
        Check(Shortcut.TryFromKeyInput(Key.LeftCtrl, Key.None, ModifierKeys.Control, out _) == ShortcutInputResult.ModifierOnly,
            "Modifier-only press waits for main key");
        Check(Shortcut.TryFromKeyInput(Key.Escape, Key.None, ModifierKeys.None, out _) == ShortcutInputResult.Cancel,
            "Plain Escape cancels recorder");
        Check(Shortcut.TryFromKeyInput(Key.Delete, Key.None, ModifierKeys.None, out _) == ShortcutInputResult.Clear,
            "Plain Delete removes shortcut");

        var parsed = Shortcut.TryFromKeyInput(Key.Space, Key.None, ModifierKeys.Control | ModifierKeys.Shift, out var custom);
        Check(parsed == ShortcutInputResult.Valid && (custom.Display == "Ctrl+Shift+空格" || custom.Display == "Ctrl+Shift+Space"),
            $"Expected valid Ctrl+Shift+Space (got {parsed}, '{custom.Display}')");

        // Alt 组合键与中文 IME 活跃状态下 ImeProcessedKey 都能正确解析
        var parsedAlt = Shortcut.TryFromKeyInput(Key.System, Key.C, ModifierKeys.Alt, out var altC);
        Check(parsedAlt == ShortcutInputResult.Valid && altC.Display == "Alt+C" && altC.VirtualKey == Shortcut.VkC,
            $"Expected valid Alt+C via Key.System (got {parsedAlt}, '{altC.Display}')");

        var parsedIme = Shortcut.TryFromKeyInput(Key.ImeProcessed, Key.None, ModifierKeys.Control | ModifierKeys.Alt, out var imeCombo, Key.K);
        Check(parsedIme == ShortcutInputResult.Valid && imeCombo.Display == "Ctrl+Alt+K",
            $"Expected valid Ctrl+Alt+K via ImeProcessedKey (got {parsedIme}, '{imeCombo.Display}')");

        // 取消或关闭录制窗口不得触动 commit 回调或重写 Settings.json
        int commitCalls = 0;
        var cancelWindow = new ShortcutRecorderWindow(Shortcut.Standard, _ => true, _ => commitCalls++);
        cancelWindow.CloseSilently();
        Check(commitCalls == 0, "Closing recorder without confirming must not persist ShortcutCustomized");

        var store = new SettingsStore();
        var s1 = new AppSettings();
        s1.SetActiveShortcut(custom);
        store.Save(s1);
        var loaded1 = store.Load();
        Check(loaded1.GetActiveShortcut() is { } restored && restored.VirtualKey == custom.VirtualKey && restored.Modifiers == custom.Modifiers,
            "Custom shortcut persists across SettingsStore reload");

        loaded1.SetActiveShortcut(null);
        store.Save(loaded1);
        var loadedNone = store.Load();
        Check(loadedNone.GetActiveShortcut() is null, "Removed shortcut persists as None rather than snapping back to Alt+C");

        // T-075：设置页「更改快捷键…」把 Rebuild 直接交给录制流程；提交/删除/取消结束后不用重开设置就能看到当前生效值。
        using var history = new History();
        var uiLine = new Line(history);
        var uiSettings = new AppSettings();
        Action? finishRefresh = null;
        var uiWin = new SettingsWindow(
            uiSettings,
            uiLine,
            new SettingsCallbacks(
                SaveAndApplySettings: () => { },
                ChangeShortcut: after => finishRefresh = after,
                OpenCleanup: () => { },
                OpenScreenshotsFolder: () => { },
                OpenDataFolder: () => { }));
        uiWin.RenderOffscreen();

        Button FindShortcutButton()
        {
            uiWin.RenderOffscreen();
            var label = Localization.L("Change Shortcut…");
            var found = FindVisualDescendants(uiWin)
                .OfType<Button>()
                .FirstOrDefault(b => Equals(b.Content, label) || (b.Content is TextBlock tb && tb.Text == label));
            Check(found is not null, "Settings shortcut button must exist");
            return found!;
        }

        FindShortcutButton().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(finishRefresh is not null, "Change Shortcut must receive the settings refresh callback");
        uiSettings.SetActiveShortcut(custom);
        finishRefresh!();
        uiWin.RenderOffscreen();
        Check(VisualContainsText(uiWin, custom.Display), "settings must show the newly recorded shortcut immediately");

        finishRefresh = null;
        FindShortcutButton().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(finishRefresh is not null, "second recording must also receive refresh callback");
        uiSettings.SetActiveShortcut(null);
        finishRefresh!();
        uiWin.RenderOffscreen();
        Check(VisualContainsText(uiWin, Localization.L("None")), "removing shortcut must show None immediately");

        finishRefresh!();
        uiWin.RenderOffscreen();
        Check(VisualContainsText(uiWin, Localization.L("None")), "cancel after removal must leave the effective shortcut display unchanged");
        uiWin.Close();
    }

    private static void TestLinePanelRenderAndClickThrough(string? previewDir)
    {
        Localization.SetLanguageOverride("zh-Hans");
        Directory.CreateDirectory(DataFolder.NotesFolder);
        Directory.CreateDirectory(DataFolder.FilesFolder);

        using var history = new History();
        var now = DateTime.Now;

        void AddFile(string name, string content, DateTime stamp)
        {
            var p = Path.Combine(DataFolder.NotesFolder, name);
            File.WriteAllText(p, content, new UTF8Encoding(false));
            history.Record(p, content, stamp.ToUniversalTime(), appName: "Notepad");
        }

        // 篮子条目（旧）
        AddFile("08-old-link.txt", "https://learn.microsoft.com/en-us/dotnet/desktop/wpf/", now.AddDays(-40));
        AddFile("07-old-code.txt", "  var builder = Host.CreateBuilder();\n  builder.Run();", now.AddDays(-2));
        AddFile("06-old-text.txt", "昨天的报销单已审批通过，请归档。", now.AddDays(-1));

        // 绳上 5 种纸张 + 1 件收藏
        AddFile("05-pin-note.txt", "# 常用提示词\n**请保持简短**，附真实路径 `windows/`", now.AddMinutes(-20));
        AddFile("04-code.txt", "  public sealed class Rope\n  {\n      public int Pegs => 6;\n  }", now.AddMinutes(-12));
        AddFile("03-link.txt", "https://github.com/a1024053774/EnCopy/pulls", now.AddMinutes(-8));

        var imgPath = Path.Combine(DataFolder.NotesFolder, "preview.png");
        WriteSamplePng(imgPath, 240, 140);
        history.Record(imgPath, "preview screenshot", now.AddMinutes(-5).ToUniversalTime());

        var fileStackPath = Path.Combine(DataFolder.FilesFolder, "bundle.filelist");
        File.WriteAllLines(fileStackPath, [imgPath, Path.Combine(DataFolder.NotesFolder, "04-code.txt")], new UTF8Encoding(false));
        history.Record(fileStackPath, "preview.png\n04-code.txt", now.AddMinutes(-3).ToUniversalTime());

        AddFile("01-receipt.txt", "# 发布检查\n- [x] **check.ps1** 全绿\n- [ ] 桌面走查", now.AddMinutes(-1));

        var line = new Line(history);
        line.SetVisibleCapacity(6);
        line.PickCard(line.LineItems[0]); // 选中最右下的收藏候选，Pin 到绳结左侧
        var pinTarget = line.LineItems.First(n => n.FullText.Contains("常用提示词"));
        line.TogglePinByPath(pinTarget.FilePath);
        line.PickDefault();

        var panel = new LinePanel(
            line,
            onPasteNotes: (_, _, _) => true,
            onCopyNotes: _ => true,
            onVisibilityChanged: () => { },
            onRequestChangeShortcut: () => { });

        try
        {
            panel.SetConflictNotice(Localization.Format("Shortcut {0} is in use by another app.", Shortcut.Standard.Display));

            // 1. 浅色顶部绳子 + 5 种纸 + 绳结 + 篮子把手渲染 + 穿透性验证（height 344 容纳冲突横幅 + 提示条）
            panel.RenderOffscreen(1280, 344, darkOverride: false);
            var root = (FrameworkElement)panel.Content;
            var lightBmp = RenderVisualToBitmap(root, 1280, 344);

            byte[] blankCardBandPx = SampleBgra(lightBmp, 20, 110);
            byte[] blankSearchSidePx = SampleBgra(lightBmp, 150, 245);
            byte[] searchBoxPx = SampleBgra(lightBmp, 640, 232);
            Check(blankCardBandPx[3] == 0 && VisualTreeHelper.HitTest(root, new Point(20, 110)) is null,
                $"Blank area around rope cards must be transparent click-through (alpha={blankCardBandPx[3]})");
            Check(blankSearchSidePx[3] == 0 && VisualTreeHelper.HitTest(root, new Point(150, 245)) is null,
                $"Blank area beside SearchShell must be transparent click-through (alpha={blankSearchSidePx[3]})");
            Check(searchBoxPx[3] > 200 && VisualTreeHelper.HitTest(root, new Point(640, 232)) is not null,
                $"Interactive SearchShell must be opaque and hit-testable (alpha={searchBoxPx[3]})");

            if (!string.IsNullOrWhiteSpace(previewDir))
            {
                SavePng(lightBmp, Path.Combine(previewDir, "00-offscreen-line-light.png"));
            }

            // 2. 深色模式下展开篮子列表（验证纸面保持浅色、外框与列表随深色切换）
            line.OpenBasket();
            panel.RenderOffscreen(1280, 680, darkOverride: true);
            var darkBmp = RenderVisualToBitmap(root, 1280, 680);
            if (!string.IsNullOrWhiteSpace(previewDir))
            {
                SavePng(darkBmp, Path.Combine(previewDir, "00-offscreen-basket-dark.png"));
            }

            // 3. 快捷键录制窗口离屏渲染
            var recorder = new ShortcutRecorderWindow(Shortcut.Standard, _ => true, _ => { });
            try
            {
                var recRoot = (FrameworkElement)recorder.Content;
                recRoot.Measure(new Size(390, 240));
                recRoot.Arrange(new Rect(0, 0, 390, Math.Max(140, recRoot.DesiredSize.Height)));
                recRoot.UpdateLayout();
                var recBmp = RenderVisualToBitmap(recRoot, 390, (int)Math.Ceiling(recRoot.ActualHeight));
                if (!string.IsNullOrWhiteSpace(previewDir))
                {
                    SavePng(recBmp, Path.Combine(previewDir, "00-offscreen-shortcut-recorder.png"));
                }
            }
            finally
            {
                recorder.CloseSilently();
            }
        }
        finally
        {
            panel.Close();
        }
    }

    private static void TestMotionSpringsAndReducedMotion()
    {
        try
        {
            Motion.SetReducedOverride(false);
            double tReceipt = SpringValue.MeasureSettleTime(Motion.WeightFor(PaperKind.Receipt));
            double tTag = SpringValue.MeasureSettleTime(Motion.WeightFor(PaperKind.Tag));
            double tPolaroid = SpringValue.MeasureSettleTime(Motion.WeightFor(PaperKind.Polaroid));
            double tTractor = SpringValue.MeasureSettleTime(Motion.WeightFor(PaperKind.Tractor));
            double tFolder = SpringValue.MeasureSettleTime(Motion.WeightFor(PaperKind.Folder));
            Check(tFolder > 0.1 && tReceipt > tTag && tTag > tPolaroid && tPolaroid > tTractor && tTractor > tFolder,
                $"Paper weights must settle from lightest (longest) to heaviest (fastest): receipt={tReceipt:F3}s, tag={tTag:F3}s, polaroid={tPolaroid:F3}s, tractor={tTractor:F3}s, folder={tFolder:F3}s");

            using var engine = new MotionEngine();
            Check(!engine.IsActive && !engine.IsRenderingSubscribed, "MotionEngine starts idle without rendering subscription");
            engine.BeginReveal(bySummon: true, panelHeight: 344.0);
            engine.TriggerNewCard("card-a", PaperKind.Receipt);
            engine.TriggerHop("card-a");
            Check(engine.IsActive && engine.IsRenderingSubscribed, "MotionEngine activates and subscribes to CompositionTarget.Rendering");
            Check(engine.PanelSlideY < -10.0 && engine.RopeSagScale < 0.5 && engine.GetPegScale("card-a") > 1.1 && engine.GetCardHop("card-a") < -1.0,
                "Initial spring displacements applied for panel, rope tautness, peg clamp, and hop");

            for (int frame = 0; frame < 600 && engine.IsActive; frame++)
            {
                engine.StepManual(1.0 / 120.0);
            }
            Check(!engine.IsActive && !engine.IsRenderingSubscribed, "MotionEngine stops ticking automatically once all springs settle");
            Check(Math.Abs(engine.PanelSlideY) < 0.01 && Math.Abs(engine.RopeSagScale - 1.0) < 0.01 && Math.Abs(engine.GetPegScale("card-a") - 1.0) < 0.01,
                "Settled values reach exact targets");

            var now = DateTime.UtcNow;
            Check(!Motion.CanBreeze(now, now.AddSeconds(-2.0)), "No breeze within 4s of keyboard activity");
            Check(Motion.CanBreeze(now, now.AddSeconds(-5.0)), "Breeze allowed after 4s quiet");

            var (sink0, grav0) = Motion.FallProgress(0.0);
            var (sinkMid, gravMid) = Motion.FallProgress(0.10);
            var (sinkEnd, gravEnd) = Motion.FallProgress(1.0);
            Check(sink0 == 0 && grav0 == 0 && Math.Abs(sinkMid - 5.0) < 0.05 && gravMid == 0 && Math.Abs(gravEnd - 1.0) < 0.01,
                $"FallProgress sinks 5px in first 10% then accelerates under gravity (mid={sinkMid},{gravMid}; end={sinkEnd},{gravEnd})");

            // 减弱动态效果开启：仅保留淡入淡出，无位移、无摇摆、无微风
            Motion.SetReducedOverride(true);
            Check(Motion.IsReduced, "Reduced motion override reflected");
            Check(!Motion.CanBreeze(now, now.AddSeconds(-20.0)), "Reduced motion disables breeze");
            using var reducedEngine = new MotionEngine();
            reducedEngine.BeginReveal(bySummon: true, panelHeight: 344.0);
            Check(Math.Abs(reducedEngine.PanelSlideY) < 0.001 && reducedEngine.PanelOpacity < 1.0,
                "Reduced motion fades opacity without sliding panel");
            for (int f = 0; f < 30 && reducedEngine.IsActive; f++)
            {
                reducedEngine.StepManual(1.0 / 120.0);
            }
            Check(!reducedEngine.IsActive && Math.Abs(reducedEngine.PanelOpacity - 1.0) < 0.01, "Reduced motion fade completes cleanly");
        }
        finally
        {
            Motion.SetReducedOverride(null);
        }
    }

    private static void TestChristmasThemeSeasonalAndFairyLights(string? previewDir)
    {
        var themes = Enum.GetValues<LineTheme>();
        Check(themes.Length == 7, $"Christmas makes seven selectable themes (got {themes.Length})");
        Check(themes.Contains(LineTheme.Christmas), "Christmas is one of the selectable themes");

        var titles = themes.Select(ThemePalette.ThemeTitle).ToArray();
        Check(titles.All(t => !string.IsNullOrWhiteSpace(t)) && titles.Distinct().Count() == themes.Length,
            $"Every theme has a distinct non-empty title (got {string.Join('|', titles)})");
        Check(ThemePalette.ThemeTitle(LineTheme.Christmas) == Localization.L("Christmas"),
            "Christmas uses the localized Christmas title");
        Check(ThemePalette.IsSeasonal(LineTheme.Christmas), "Christmas is marked seasonal");
        Check(themes.Where(t => t != LineTheme.Christmas).All(t => !ThemePalette.IsSeasonal(t)),
            "Only Christmas is marked seasonal");

        var settings = new AppSettings();
        settings.SetActiveTheme(LineTheme.Christmas);
        Check(settings.Theme == "christmas" && settings.GetActiveTheme() == LineTheme.Christmas,
            $"Christmas persists as 'christmas' independent of the calendar (stored '{settings.Theme}')");

        Check(ThemePalette.CardFill(LineTheme.Christmas, PaperKind.Receipt) == Color.FromRgb(0xFE, 0xF9, 0xED),
            "Christmas card paper is the Mac greeting-card cream");
        Check(ThemePalette.PickedColor(LineTheme.Christmas) == Color.FromRgb(0xC7, 0x17, 0x24),
            "Christmas picked edge is the Mac Christmas red");
        Check(ThemePalette.SettingsBackdropColor(LineTheme.Christmas) == Color.FromRgb(0x0E, 0x40, 0x26),
            "Christmas settings backdrop is the deep green of the Mac settings gradient");
        Check(Math.Abs(ThemePalette.CardCorner(LineTheme.Christmas) - 6.0) < 0.01,
            "Christmas cards use the Mac greeting-card corner radius");

        Check(FairyLights.PhaseForTick(reduced: false, tick: 8) is not null,
            "Fairy lights animate in normal motion mode");
        Check(FairyLights.PhaseForTick(reduced: true, tick: 8) is null,
            "Fairy lights have no animated phase when Windows animation effects are off");

        using var history = new History();
        var line = new Line(history);
        Directory.CreateDirectory(DataFolder.NotesFolder);
        var notePath = Path.Combine(DataFolder.NotesFolder, "Christmas note.txt");
        File.WriteAllText(notePath, "圣诞季贺卡\n彩灯和拐杖糖", new UTF8Encoding(false));
        history.Record(notePath, "圣诞季贺卡\n彩灯和拐杖糖", DateTime.UtcNow, "Notepad");
        line.ReloadFromHistory();
        line.Theme = LineTheme.Christmas;

        var panel = new LinePanel(line, (_, _, _) => true, _ => true, () => { }, () => { });
        try
        {
            panel.RenderOffscreen(1280, 344);
            var root = (FrameworkElement)panel.Content;
            var canvas = (Canvas)root.FindName("LineCanvas")!;
            var bulbs = PaperCardView.FairyLightStatesForTest(canvas);
            Check(bulbs.Count >= 4, $"Christmas rope has a visible string of fairy bulbs (got {bulbs.Count})");

            PaperCardView.ApplyFairyLightsPhase(canvas, 0);
            var phase0 = PaperCardView.FairyLightStatesForTest(canvas);
            PaperCardView.ApplyFairyLightsPhase(canvas, 1);
            var phase1 = PaperCardView.FairyLightStatesForTest(canvas);
            Check(!phase0.Select(b => b.BulbOpacity).SequenceEqual(phase1.Select(b => b.BulbOpacity)),
                "Fairy bulbs dim in turn from one animation phase to the next");
            Check(phase0.Any(b => b.BulbOpacity < 0.7) && phase0.Any(b => b.BulbOpacity >= 0.99),
                "Each animated phase mixes dimmed and lit bulbs");

            PaperCardView.ApplyFairyLightsPhase(canvas, null);
            var still = PaperCardView.FairyLightStatesForTest(canvas);
            Check(still.All(b => b.BulbOpacity >= 0.99 && b.GlowOpacity > 0.2),
                "Reduced-motion fairy bulbs stay fully lit with their glow");

            if (!string.IsNullOrWhiteSpace(previewDir))
            {
                SaveVisualPng(panel, 1280, 344, Path.Combine(previewDir, "00-offscreen-christmas-line.png"));
            }
        }
        finally
        {
            panel.Close();
        }

        var settingsWin = new SettingsWindow(
            settings,
            line,
            new SettingsCallbacks(
                SaveAndApplySettings: () => { },
                ChangeShortcut: after => after(),
                OpenCleanup: () => { },
                OpenScreenshotsFolder: () => { },
                OpenDataFolder: () => { }));
        try
        {
            settingsWin.SelectTab(1);
            settingsWin.RenderOffscreen(610, 640);
            Check(VisualContainsText(settingsWin, Localization.L("Christmas")),
                "Appearance tab shows the Christmas theme card");
            Check(CountVisualText(settingsWin, Localization.L("Seasonal")) == 1,
                $"Exactly one seasonal ribbon appears, on the Christmas card (got {CountVisualText(settingsWin, Localization.L("Seasonal"))})");
            if (!string.IsNullOrWhiteSpace(previewDir))
            {
                SaveVisualPng(settingsWin, 610, 640, Path.Combine(previewDir, "00-offscreen-settings-christmas.png"));
            }
        }
        finally
        {
            settingsWin.Close();
        }
    }

    private static void TestSevenThemesAndTrayIcon(string? previewDir)
    {
        using var history = new History();
        var line = new Line(history);
        var notesDir = DataFolder.NotesFolder;
        Directory.CreateDirectory(notesDir);

        var pText = Path.Combine(notesDir, "Text theme.txt");
        File.WriteAllText(pText, "主题外观小票\n温暖纸张与六套主题切换", new UTF8Encoding(false));
        history.Record(pText, "主题外观小票\n温暖纸张与六套主题切换", DateTime.UtcNow.AddSeconds(-40), "Notepad");

        var pCode = Path.Combine(notesDir, "Text code.txt");
        var codeStr = "public static int Add(int a, int b)\n{\n    return a + b;\n}";
        File.WriteAllText(pCode, codeStr, new UTF8Encoding(false));
        history.Record(pCode, codeStr, DateTime.UtcNow.AddSeconds(-30), "Code");

        var pLink = Path.Combine(notesDir, "Link site.txt");
        File.WriteAllText(pLink, "https://github.com/a1024053774/EnCopy", new UTF8Encoding(false));
        history.Record(pLink, "https://github.com/a1024053774/EnCopy", DateTime.UtcNow.AddSeconds(-20), "Edge");

        var pImg = Path.Combine(DataFolder.Root, "Clipboard theme.png");
        WriteSamplePng(pImg, 160, 100);
        history.Record(pImg, "Clipboard theme", DateTime.UtcNow.AddSeconds(-10), "Photos");

        for (int i = 0; i < 9; i++)
        {
            var extra = Path.Combine(notesDir, $"Text extra-{i}.txt");
            File.WriteAllText(extra, $"Basket overflow item {i}", new UTF8Encoding(false));
            history.Record(extra, $"Basket overflow item {i}", DateTime.UtcNow.AddSeconds(-100 - i));
        }

        line.ReloadFromHistory();
        line.TogglePinByPath(pText);

        var panel = new LinePanel(line, (_, _, _) => true, _ => true, () => { }, () => { });
        try
        {
            var root = (FrameworkElement)panel.Content;
            var renderedBuffers = new List<(LineTheme Theme, byte[] Pixels)>();

            foreach (var theme in Enum.GetValues<LineTheme>())
            {
                line.Theme = theme;
                line.CloseBasket();
                panel.RenderOffscreen(1280, 344, darkOverride: theme == LineTheme.Neon);
                var bmp = RenderVisualToBitmap(root, 1280, 344);
                var blankPx = SampleBgra(bmp, 24, 90);
                Check(blankPx[3] == 0, $"Theme {theme} keeps blank area alpha==0 for click-through (got {blankPx[3]})");

                var allPixels = new byte[1280 * 344 * 4];
                bmp.CopyPixels(allPixels, 1280 * 4, 0);
                renderedBuffers.Add((theme, allPixels));

                if (!string.IsNullOrWhiteSpace(previewDir))
                {
                    SavePng(bmp, Path.Combine(previewDir, $"00-offscreen-theme-{theme.ToString().ToLowerInvariant()}.png"));
                }

                line.OpenBasket();
                panel.RenderOffscreen(1280, 680, darkOverride: theme == LineTheme.Neon);
            }

            // 审查回归 1（P1）：动画帧推进期间不得销毁重建 LineCanvas 卡片实例，且原位变换切实更新
            line.Theme = LineTheme.Paper;
            line.CloseBasket();
            panel.RenderOffscreen(1280, 344);
            var canvas = (Canvas)root.FindName("LineCanvas")!;
            var firstCardBefore = canvas.Children.OfType<FrameworkElement>().First(fe => fe.Tag is string);
            panel.MotionForTest.TriggerHop(line.ShownItems[0].FilePath);
            panel.MotionForTest.StepManual(1.0 / 120.0);
            var firstCardAfter = canvas.Children.OfType<FrameworkElement>().First(fe => fe.Tag is string);
            Check(ReferenceEquals(firstCardBefore, firstCardAfter),
                "Advancing MotionEngine frames must preserve existing card FrameworkElement instances in LineCanvas");
            var cardTx = (TransformGroup)firstCardAfter.RenderTransform;
            var hopTx = cardTx.Children.OfType<TranslateTransform>().First();
            Check(hopTx.Y < -1.0, $"In-place hop transform updates card Y without rebuilding visual tree (hopY={hopTx.Y:F2})");

            for (int i = 0; i < renderedBuffers.Count; i++)
            {
                for (int j = i + 1; j < renderedBuffers.Count; j++)
                {
                    Check(!renderedBuffers[i].Pixels.AsSpan().SequenceEqual(renderedBuffers[j].Pixels),
                        $"Theme {renderedBuffers[i].Theme} and {renderedBuffers[j].Theme} must render distinct visuals");
                }
            }
        }
        finally
        {
            panel.Close();
        }

        var activeTwo = TrayIcon.RenderIconRgbaForTest(paused: false, itemCount: 2, swayAngle: 0f);
        var pausedTwo = TrayIcon.RenderIconRgbaForTest(paused: true, itemCount: 2, swayAngle: 0f);
        var activeEmpty = TrayIcon.RenderIconRgbaForTest(paused: false, itemCount: 0, swayAngle: 0f);
        var activeSway = TrayIcon.RenderIconRgbaForTest(paused: false, itemCount: 2, swayAngle: 8f);
        Check(!activeTwo.SequenceEqual(pausedTwo), "Tray icon differs between active and paused states");
        Check(!activeTwo.SequenceEqual(activeEmpty), "Tray icon differs between empty line and hanging cards");
        Check(!activeTwo.SequenceEqual(activeSway), "Tray icon pegs visibly sway when angle=8 deg");
    }

    private static void TestTopEdgeHoverAndFullScreenAvoidance()
    {
        var primary = new DisplayMonitor(new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 30, 1920, 1040), 1.0, true);
        Check(TopEdgeHoverTracker.IsInTopCenterBand(960, 0, primary), "y=0 center is inside top hover band");
        Check(TopEdgeHoverTracker.IsInTopCenterBand(960, 2, primary), "y=2 center is inside top hover band");
        Check(!TopEdgeHoverTracker.IsInTopCenterBand(960, 3, primary), "y=3 is outside top hover band");
        Check(!TopEdgeHoverTracker.IsInTopCenterBand(200, 1, primary), "Left 1/3 browser tab zone does not trigger hover reveal");
        Check(!TopEdgeHoverTracker.IsInTopCenterBand(1700, 1, primary), "Right 1/3 window close button zone does not trigger hover reveal");

        var tracker = new TopEdgeHoverTracker();
        var t0 = new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
        Check(tracker.Update(960, 1, primary, mouseButtonDown: false, isRevealed: false, isPinnedBySummon: false, keepOpenForMenuOrDrag: false, panelBottomPhysicalY: 374, t0) == HoverAction.None,
            "Entering top edge starts dwell timer without immediate reveal");
        Check(tracker.Update(960, 1, primary, false, false, false, false, 374, t0.AddMilliseconds(200)) == HoverAction.None,
            "200ms dwell < 250ms threshold does not reveal yet");
        Check(tracker.Update(960, 1, primary, false, false, false, false, 374, t0.AddMilliseconds(260)) == HoverAction.RevealByHover,
            "260ms dwell >= 250ms triggers RevealByHover");

        // 鼠标按下点击顶栏时抑制触发，离开顶栏前不误滑出
        tracker.Reset();
        Check(tracker.Update(960, 1, primary, mouseButtonDown: true, false, false, false, 374, t0) == HoverAction.None, "Click at top suppresses reveal");
        Check(tracker.Update(960, 1, primary, mouseButtonDown: false, false, false, false, 374, t0.AddMilliseconds(400)) == HoverAction.None, "Remains suppressed until cursor leaves top bar");
        Check(tracker.Update(960, 100, primary, false, false, false, false, 374, t0.AddMilliseconds(450)) == HoverAction.None, "Leaving top bar clears suppression");

        // 离开已滑下面板后延时收起，但右键菜单或拖拽期间保持不收起
        Check(tracker.Update(960, 500, primary, false, isRevealed: true, isPinnedBySummon: false, keepOpenForMenuOrDrag: true, 374, t0.AddSeconds(1)) == HoverAction.None,
            "Menu/drag keeps hover-revealed panel open");
        Check(tracker.Update(960, 500, primary, false, isRevealed: true, isPinnedBySummon: false, keepOpenForMenuOrDrag: false, 374, t0.AddSeconds(2)) == HoverAction.None,
            "Leaving panel starts retract grace timer");
        Check(tracker.Update(960, 500, primary, false, isRevealed: true, isPinnedBySummon: false, keepOpenForMenuOrDrag: false, 374, t0.AddSeconds(2).AddMilliseconds(480)) == HoverAction.Retract,
            "Leaving panel >= 450ms retracts hover-revealed panel");

        // 审查回归 2（P1）：双屏下指针横向移到副屏顶部（x=-500, y=100）也必须触发主屏悬停面板延时收起
        tracker.Reset();
        Check(tracker.Update(-500, 100, primary, false, isRevealed: true, isPinnedBySummon: false, keepOpenForMenuOrDrag: false, 374, t0.AddSeconds(3)) == HoverAction.None,
            "Moving horizontally off monitor starts retract timer");
        Check(tracker.Update(-500, 100, primary, false, isRevealed: true, isPinnedBySummon: false, keepOpenForMenuOrDrag: false, 374, t0.AddSeconds(3).AddMilliseconds(480)) == HoverAction.Retract,
            "Cursor on adjacent monitor retracts hover-revealed panel after grace");

        // 全屏检测与 Alt+C 覆盖
        Check(FullScreenDetector.IsWindowCoveringMonitor(new PixelRect(0, 0, 1920, 1080), "Chrome_WidgetWin_1", primary),
            "Borderless fullscreen app window detected");
        Check(!FullScreenDetector.IsWindowCoveringMonitor(new PixelRect(0, 0, 1920, 1080), "Progman", primary),
            "Desktop Progman window ignored by fullscreen check");
        Check(!FullScreenDetector.IsWindowCoveringMonitor(new PixelRect(0, 30, 1920, 1040), "Notepad", primary),
            "Maximized work-area window is not fullscreen");
        Check(!FullScreenDetector.IsWindowCoveringMonitor(new PixelRect(0, 0, 1920, 1080), "Notepad", primary, isTitledMaximized: true),
            "Titled maximized window with auto-hidden taskbar is not misclassified as fullscreen");
        Check(FullScreenDetector.IsNotificationStateFullScreen(3) && FullScreenDetector.IsNotificationStateFullScreen(4) && !FullScreenDetector.IsNotificationStateFullScreen(5),
            "QUNS fullscreen states 3 and 4 recognized");
        Check(FullScreenDetector.ShouldSuppressAutoReveal(isMonitorFullScreen: true, showOverFullScreen: false, openedOnPurpose: false),
            "Fullscreen suppresses automatic hover/peek by default");
        Check(!FullScreenDetector.ShouldSuppressAutoReveal(isMonitorFullScreen: true, showOverFullScreen: false, openedOnPurpose: true),
            "Explicit Alt+C summon overrides fullscreen suppression");
        Check(!FullScreenDetector.ShouldSuppressAutoReveal(isMonitorFullScreen: true, showOverFullScreen: true, openedOnPurpose: false),
            "ShowOverFullScreen setting allows reveal over fullscreen");
    }

    private static void TestHeldZoomDragAndTakeDownNeighbours()
    {
        var zoom = new HoverZoomState();
        Check(HoverZoomController.CanOpen(isSummoned: true, zoomOnHoverEnabled: true, interactionHoldActive: false, basketOpen: false),
            "Alt+C summoned rope permits hover zoom when setting is on");
        Check(!HoverZoomController.CanOpen(isSummoned: false, zoomOnHoverEnabled: true, interactionHoldActive: false, basketOpen: false),
            "unsummoned/tucked rope does not open hover zoom");
        Check(!HoverZoomController.CanOpen(isSummoned: true, zoomOnHoverEnabled: false, interactionHoldActive: false, basketOpen: false),
            "ZoomOnHover setting off suppresses hover zoom");
        Check(!HoverZoomController.CanOpen(isSummoned: true, zoomOnHoverEnabled: true, interactionHoldActive: true, basketOpen: false),
            "held/interaction card suppresses hover zoom");
        Check(!HoverZoomController.CanOpen(isSummoned: true, zoomOnHoverEnabled: true, interactionHoldActive: false, basketOpen: true),
            "open basket suppresses hover zoom so it never covers the list");
        var t0 = new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
        Check(zoom.Update("a.png", t0) is null, "Hover zoom waits before opening");
        Check(zoom.Update("a.png", t0.AddMilliseconds(360)) == "a.png", "Hover zoom opens after 350ms");
        Check(zoom.Update(null, t0.AddMilliseconds(450)) == "a.png", "100ms gap between cards keeps zoom within 150ms grace");
        Check(zoom.Update(null, t0.AddMilliseconds(620)) is null, "Leaving cards >= 150ms hides zoom");

        double noteScale = 1.0;
        var startRect = new Rect(200, 150, 300, 220);
        var anchor = new Point(260, 194);
        double fxBefore = (anchor.X - startRect.Left) / startRect.Width;
        double fyBefore = (anchor.Y - startRect.Top) / startRect.Height;
        var zoomed = HeldGeometry.ZoomAroundAnchor(startRect, new Size(300, 220), isTextNote: true, ref noteScale, 1.5, anchor);
        double fxAfter = (anchor.X - zoomed.Left) / zoomed.Width;
        double fyAfter = (anchor.Y - zoomed.Top) / zoomed.Height;
        Check(zoomed.Width > 400 && Math.Abs(fxBefore - fxAfter) < 0.001 && Math.Abs(fyBefore - fyAfter) < 0.001,
            "Held zoom scales window while keeping point under cursor fixed");

        using var history = new History();
        var line = new Line(history);
        var notesDir = DataFolder.NotesFolder;
        Directory.CreateDirectory(notesDir);
        var paths = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            var p = Path.Combine(notesDir, $"Text item-{i}.txt");
            File.WriteAllText(p, $"Neighbour item {i}", new UTF8Encoding(false));
            history.Record(p, $"Neighbour item {i}", DateTime.UtcNow.AddSeconds(-50 + i * 10));
            paths.Add(p);
        }
        line.ReloadFromHistory();
        line.TogglePinByPath(paths[0]);
        // Shown order: [Pinned(item-0), item-4, item-3, item-2, item-1]
        var pivot = line.ShownItems[2].FilePath; // item-3
        var leftNeighbours = line.Neighbours(pivot, toTheLeft: true);
        var rightNeighbours = line.Neighbours(pivot, toTheLeft: false);
        Check(leftNeighbours.Count == 1 && leftNeighbours[0].FullText == "Neighbour item 4",
            $"Left neighbours must exclude pinned items and include loose left cards (count={leftNeighbours.Count})");
        Check(rightNeighbours.Count == 2 && rightNeighbours[0].FullText == "Neighbour item 2" && rightNeighbours[1].FullText == "Neighbour item 1",
            $"Right neighbours must list loose right cards in order (count={rightNeighbours.Count})");

        Check(line.TakeDownNeighbours(pivot, toTheLeft: false), "TakeDownNeighbours removes right cards");
        Check(line.ShownItems.Count == 3, "2 right cards removed from line");
        Check(line.PutBack() && line.ShownItems.Count == 5 && line.ShownItems[3].FullText == "Neighbour item 2" && line.ShownItems[4].FullText == "Neighbour item 1",
            "Ctrl+Z PutBack restores taken-down neighbour cards in exact order");

        var desktopDir = Path.Combine(DataFolder.Root, "DesktopTest");
        var saved1 = line.SaveToDesktop([line.ShownItems[1]], desktopDir);
        var saved2 = line.SaveToDesktop([line.ShownItems[1]], desktopDir);
        Check(saved1.Count == 1 && File.Exists(saved1[0]) && saved2.Count == 1 && File.Exists(saved2[0]) && !string.Equals(saved1[0], saved2[0], StringComparison.OrdinalIgnoreCase),
            "SaveToDesktop copies card to Desktop with collision-free naming and preserves original note");

        using var heldMgr = new HeldWindowManager();
        var holdTarget = line.ShownItems[1];
        Check(heldMgr.Hold(holdTarget, line, _ => true, showWindow: false), "HeldWindowManager holds note");
        Check(line.HeldPaths.Contains(Path.GetFullPath(holdTarget.FilePath)), "Line tracks held card path");
        var backRect = heldMgr.HangBack(holdTarget.FilePath);
        Check(backRect is not null && !line.HeldPaths.Contains(Path.GetFullPath(holdTarget.FilePath)), "HangBack clears held state and returns departure frame");

        // 审查回归 5（P2）：被 Hold 的卡片若通过 TakeDownNotes 取下，必须同步关闭 HeldWindowManager 中的残留项
        Check(heldMgr.Hold(holdTarget, line, _ => true, showWindow: false) && heldMgr.HasOpenWindows, "Hold re-opens target");
        Check(line.TakeDownNotes([holdTarget]), "TakeDownNotes removes held card");
        Check(!heldMgr.HasOpenWindows, "Taking down a held card closes its HeldWindowManager entry");
        Check(line.PutBack(), "Restore card after held take-down test");

        // 审查回归 3（P1）：单条纯文本共享只传文本，不附带内部 .txt 临时路径
        var textSharePayload = WindowsShareService.BuildPayload([line.ShownItems[1]]);
        Check(textSharePayload.PlainText == line.ShownItems[1].FullText && textSharePayload.FilePaths.Count == 0,
            $"Single text note share must omit internal .txt file path (count={textSharePayload.FilePaths.Count})");
        var productType = Microsoft.Win32.Registry.GetValue(
            @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\ProductOptions",
            "ProductType",
            null) as string;
        var expectedShareSupported = !string.Equals(productType, "ServerNT", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(productType, "LanmanNT", StringComparison.OrdinalIgnoreCase);
        Check(WindowsShareService.IsSupported == expectedShareSupported,
            $"Share support gate must match ProductType={productType ?? "<missing>"}");

        // 审查回归 6（P3）：悬停放大窗顶部必须位于搜索框底边之下，绝不遮挡 SearchShell
        double zoomTop = HoverZoomController.ComputeZoomWindowTopDip(workTopDip: 30, panelContentBottomDip: 298, workHeightDip: 1010, zoomWindowHeightDip: 260);
        Check(zoomTop >= 306, $"HoverZoomController top ({zoomTop}) must sit below SearchShell bottom (298)");

        // 审查回归 4（P1）：私有图片可移动/入回收站，而 .files/.filelist 清单与外部文件不可入回收站；IFileOperation 记真实回收站路径
        var privImg = Path.Combine(DataFolder.Root, "Clipboard movable.png");
        WriteSamplePng(privImg, 80, 60);
        var manifestFake = Path.Combine(DataFolder.FilesFolder, "Copied 1.filelist");
        Directory.CreateDirectory(DataFolder.FilesFolder);
        File.WriteAllText(manifestFake, privImg, new UTF8Encoding(false));
        Check(DataFolder.IsMovablePrivateItem(privImg), "Private copied image is movable/trashable");
        Check(!DataFolder.IsMovablePrivateItem(manifestFake), "Internal filelist manifest is never trashable");
        Check(!DataFolder.IsMovablePrivateItem(Path.Combine(Path.GetTempPath(), "outside-encopy.txt")), "External file outside DataFolder is never trashable");

        history.Record(privImg, "Clipboard movable", DateTime.UtcNow);
        line.AddNew(privImg);
        var imgNote = line.ShownItems.First(n => string.Equals(n.FilePath, privImg, StringComparison.OrdinalIgnoreCase));

        static bool DiscardedIsEmpty() =>
            !Directory.Exists(DataFolder.DiscardedFolder) ||
            !Directory.EnumerateFileSystemEntries(DataFolder.DiscardedFolder).Any();

        // 复审回归 P2：移入系统回收站失败时绝不能静默退化到私有 DiscardedFolder
        RecycleBinInterop.SetSimulateFailureForChecks(true);
        try
        {
            Check(!line.TakeDownNotes([imgNote], sendToRecycleBin: true), "Failed Recycle Bin operation must return false instead of silently stashing");
            Check(File.Exists(privImg) && DiscardedIsEmpty(), "Failed Recycle Bin operation leaves file in place without DiscardedFolder fallback");
        }
        finally
        {
            RecycleBinInterop.SetSimulateFailureForChecks(false);
        }

        Check(line.TakeDownNotes([imgNote], sendToRecycleBin: true), "TakeDownNotes sends private image to system Recycle Bin");
        Check(!File.Exists(privImg) && DiscardedIsEmpty(), "Recycled private image moved to system Recycle Bin without DiscardedFolder copy");
        Check(line.PutBack() && File.Exists(privImg), "Ctrl+Z PutBack restores recycled image back to DataFolder");

        // 复审回归 P1：外部拖拽落入桌面回收站（Explorer 已将文件移入 $Recycle.Bin）后对账必须生成 Ctrl+Z 撤销记录
        var dragImgNote = line.ShownItems.First(n => string.Equals(n.FilePath, privImg, StringComparison.OrdinalIgnoreCase));
        Check(RecycleBinInterop.MoveFileToRecycleBin(privImg, out var explorerRecycledPath) && !string.IsNullOrEmpty(explorerRecycledPath),
            "Explorer drop moves private image into $Recycle.Bin");
        line.PruneMissingFromLine();
        Check(!line.ShownItems.Any(n => string.Equals(n.FilePath, privImg, StringComparison.OrdinalIgnoreCase)),
            "Dragged-to-Recycle-Bin card leaves the line");
        Check(line.PutBack() && File.Exists(privImg) && line.ShownItems.Any(n => string.Equals(n.FilePath, privImg, StringComparison.OrdinalIgnoreCase)),
            "Ctrl+Z PutBack restores card dragged into Recycle Bin");

        // 审查回归 5b（P2）：损坏图片执行 Hold 不抛异常
        var corruptImg = Path.Combine(DataFolder.Root, "Corrupt.png");
        File.WriteAllBytes(corruptImg, [0x00, 0x01, 0x02, 0x03]);
        var corruptNote = Note.Load(corruptImg, "Corrupt.png", DateTime.Now)!;
        Check(heldMgr.Hold(corruptNote, line, _ => true, showWindow: false), "Corrupt image Hold degrades safely without throwing");
        heldMgr.HangBack(corruptImg);

        var linkNote = Note.Parse(Path.Combine(notesDir, "Link s.txt"), "Notes/Link s.txt", "https://example.com/docs", DateTime.Now);
        var sharePayload = WindowsShareService.BuildPayload([linkNote]);
        Check(sharePayload.WebLink == new Uri("https://example.com/docs"), "Share payload extracts Uri for link cards");
    }

    private static void TestThemedFileCardNamesAndIcons()
    {
        Localization.SetLanguageOverride("zh-Hans");
        var extDir = Path.Combine(Path.GetTempPath(), "encopy-themed-filecard-" + Guid.NewGuid().ToString("N"));
        var folder = Path.Combine(extDir, "HolidayFolder");
        Directory.CreateDirectory(folder);
        try
        {
            var f1 = Path.Combine(folder, "alpha one.txt");
            var f2 = Path.Combine(folder, "beta two.pdf");
            var f3 = Path.Combine(folder, "gamma three.csv");
            File.WriteAllText(f1, "alpha");
            File.WriteAllText(f2, "beta");
            File.WriteAllText(f3, "gamma");

            using var history = new History();
            var line = new Line(history);
            line.SetVisibleCapacity(5);
            line.Theme = LineTheme.Pixel;
            line.ShowsSourceApp = false;

            var singleManifest = FileList.Make([f1]);
            Check(singleManifest is not null, "Single-file manifest fixture is created");
            history.RecordFileList(singleManifest!);
            line.AddNew(singleManifest!);
            var singleNote = line.LineItems.First(n => string.Equals(n.FilePath, singleManifest, StringComparison.OrdinalIgnoreCase));
            Check(singleNote.Title == "alpha one.txt",
                $"Single-file themed card title is the copied file name, got '{singleNote.Title}'");
            Check(singleNote.Body == "HolidayFolder",
                $"Single-file themed card footer is the containing folder name, got '{singleNote.Body}'");
            var singleVisual = InspectRenderedRopeCard(line, singleManifest!);
            Check(singleVisual.Images >= 1, "Single-file themed card uses the copied file's icon");
            Check(singleVisual.HasText("alpha one.txt") && singleVisual.HasText("HolidayFolder"),
                "Single-file themed card renders file name and folder");

            var multiManifest = FileList.Make([f1, f2, f3]);
            Check(multiManifest is not null, "Three-file manifest fixture is created");
            history.RecordFileList(multiManifest!);
            line.AddNew(multiManifest!);
            var multiNote = line.LineItems.First(n => string.Equals(n.FilePath, multiManifest, StringComparison.OrdinalIgnoreCase));
            Check(multiNote.Title == "3 个文件",
                $"Three-file themed card title is the localized count, got '{multiNote.Title}'");
            Check(multiNote.Body == "alpha one.txt, beta two.pdf, gamma three.csv",
                $"Three-file themed card footer lists the first file names, got '{multiNote.Body}'");
            var multiVisual = InspectRenderedRopeCard(line, multiManifest!);
            Check(multiVisual.HasText("3 个文件") && multiVisual.HasText("alpha one.txt") && multiVisual.HasText("gamma three.csv"),
                "Three-file themed card renders count and first names");
            Check(multiVisual.Images >= 1,
                $"Three-file themed card uses the first copied file's icon instead of a count-only badge (images={multiVisual.Images})");

            File.Delete(f1);
            File.Delete(f2);
            File.Delete(f3);
            line.ReloadFromHistory();
            var movedVisual = InspectRenderedRopeCard(line, multiManifest!);
            Check(movedVisual.HasText("alpha one.txt") && movedVisual.HasText("beta two.pdf"),
                "After every copied file moves away, the themed card still uses the names recorded in the manifest");

            var ordinary = Path.Combine(folder, "ordinary.bin");
            File.WriteAllText(ordinary, "ordinary");
            var ordinaryNote = Note.Load(ordinary, ordinary, DateTime.Now);
            Check(ordinaryNote is not null && ordinaryNote.Title == "ordinary.bin" && ordinaryNote.Body == "HolidayFolder",
                $"A non-manifest file still speaks for itself (got '{ordinaryNote?.Title}' / '{ordinaryNote?.Body}')");
        }
        finally
        {
            try { Directory.Delete(extDir, recursive: true); } catch (IOException) { }
        }
    }

    private static (int Images, Func<string, bool> HasText) InspectRenderedRopeCard(Line line, string cardPath)
    {
        var panel = new LinePanel(line, (_, _, _) => true, _ => true, () => { }, () => { });
        try
        {
            panel.RenderOffscreen(1280, 344);
            var root = (FrameworkElement)panel.Content;
            var canvas = (Canvas)root.FindName("LineCanvas")!;
            var fullPath = Path.GetFullPath(cardPath);
            var card = canvas.Children.Cast<UIElement>()
                .OfType<FrameworkElement>()
                .FirstOrDefault(el => string.Equals(el.Tag as string, fullPath, StringComparison.OrdinalIgnoreCase));
            Check(card is not null, $"Rendered rope contains the file card {Path.GetFileName(cardPath)}");
            return (CountVisualChildrenOfType<Image>(card!), text => VisualContainsText(card!, text));
        }
        finally
        {
            panel.Close();
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        int children = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < children; i++)
        {
            foreach (var nested in FindVisualChildren<T>(VisualTreeHelper.GetChild(root, i))) yield return nested;
        }
        if (children == 0)
        {
            if (root is ContentControl cc && cc.Content is DependencyObject contentObj)
            {
                foreach (var nested in FindVisualChildren<T>(contentObj)) yield return nested;
            }
            if (root is Decorator dec && dec.Child is DependencyObject decChild)
            {
                foreach (var nested in FindVisualChildren<T>(decChild)) yield return nested;
            }
        }
    }

    private static int CountVisualChildrenOfType<T>(DependencyObject root) where T : DependencyObject
    {
        int count = root is T ? 1 : 0;
        int children = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < children; i++)
        {
            count += CountVisualChildrenOfType<T>(VisualTreeHelper.GetChild(root, i));
        }
        return count;
    }

    private static void TestNotesExternalEditWatcherAndRefresh()
    {
        Check(NoteWatcher.DebounceMilliseconds >= 300 && NoteWatcher.DebounceMilliseconds <= 500,
            $"Notes watcher debounce must stay within 300-500ms (got {NoteWatcher.DebounceMilliseconds})");

        Directory.CreateDirectory(DataFolder.NotesFolder);
        string mdPath = Path.Combine(DataFolder.NotesFolder, "external edit note.md");
        string codePath = Path.Combine(DataFolder.NotesFolder, "external code note.txt");
        string basketPath = Path.Combine(DataFolder.NotesFolder, "external basket note.txt");
        string basketNewerPath = Path.Combine(DataFolder.NotesFolder, "external basket newer.txt");
        File.WriteAllText(mdPath, "plain old title\nold body OLDTOKEN");
        File.WriteAllText(codePath, "plain code note\nnot code yet");

        using var history = new History();
        history.Record(mdPath);
        history.Record(codePath);
        var line = new Line(history);
        line.AddNew(mdPath);
        line.AddNew(codePath);
        File.WriteAllText(basketPath, "basket old title\nBASKETOLD");
        File.WriteAllText(basketNewerPath, "basket newer title\nBASKETNEWER");
        history.Record(basketPath, usedAt: DateTime.Now.AddMinutes(-2));
        history.Record(basketNewerPath, usedAt: DateTime.Now.AddMinutes(-1));

        string caseOriginalPath = Path.Combine(DataFolder.NotesFolder, "external case note.txt");
        string caseUpperPath = Path.Combine(DataFolder.NotesFolder, "EXTERNAL CASE NOTE.TXT");
        File.WriteAllText(caseOriginalPath, "case old title\nCASEOLD");
        history.Record(caseOriginalPath, usedAt: DateTime.Now.AddMinutes(-3));
        File.WriteAllText(caseUpperPath, "case new title\nCASEUPDATED");
        Check(history.RefreshTextContent(caseUpperPath),
            "External save through a case-only renamed note path must refresh the existing history entry");
        string? caseIndexed = history.WordsOf(caseOriginalPath);
        Check(caseIndexed is not null && caseIndexed.Contains("caseupdated", StringComparison.Ordinal) && !caseIndexed.Contains("caseold", StringComparison.Ordinal),
            "Case-only renamed note refresh updates the full-text index");
        File.Delete(caseUpperPath);
        Check(history.Remove(caseUpperPath, requireMissing: true),
            "Deleting a case-only renamed note path must remove the existing history entry");
        Check(!history.Remove(Path.Combine(DataFolder.NotesFolder, "never-recorded.txt.tmp")),
            "Removing a watcher temporary path that was never recorded must report no history row removed");

        string caseLowerImagePath = @"C:\EnCopyCaseProbe\image.png";
        string caseUpperImagePath = @"C:\EnCopyCaseProbe\IMAGE.PNG";
        using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DataFolder.HistoryDatabasePath}"))
        {
            db.Open();
            using var insert = db.CreateCommand();
            insert.CommandText = """
                INSERT INTO item (path, hash, modified, used, path_key) VALUES
                (@lower, @lowerHash, 0, 0, @pathKey),
                (@upper, @upperHash, 0, 0, @pathKey)
                """;
            insert.Parameters.AddWithValue("@lower", caseLowerImagePath);
            insert.Parameters.AddWithValue("@upper", caseUpperImagePath);
            insert.Parameters.AddWithValue("@lowerHash", new byte[] { 1 });
            insert.Parameters.AddWithValue("@upperHash", new byte[] { 2 });
            insert.Parameters.AddWithValue("@pathKey", caseLowerImagePath.ToUpperInvariant());
            insert.ExecuteNonQuery();
        }
        Check(history.Contains(caseLowerImagePath) && history.Contains(caseUpperImagePath),
            "Case-sensitive history probe rows must both be present");
        Check(history.Remove(caseUpperImagePath),
            "Removing one case variant must remove its exact history row");
        Check(history.Contains(caseLowerImagePath),
            "Removing one case variant must keep the other variant's history row");
        Check(!history.Contains(caseUpperImagePath),
            "Removing one case variant must not keep the removed exact row");
        Check(history.Remove(caseLowerImagePath),
            "Case-sensitive history probe cleanup must remove the remaining exact row");

        var mdBefore = line.ShownItems.First(n => string.Equals(n.FilePath, mdPath, StringComparison.OrdinalIgnoreCase));
        var codeBefore = line.ShownItems.First(n => string.Equals(n.FilePath, codePath, StringComparison.OrdinalIgnoreCase));
        line.PickCard(mdBefore, extendSelection: false);
        line.PickCard(codeBefore, extendSelection: true);
        Check(line.SelectedPaths.Count == 2, "Test setup selects both notes");
        var quickLook = QuickLookSession.Open(line, mdBefore);
        Check(quickLook is not null && quickLook.Current.FullText.Contains("OLDTOKEN", StringComparison.Ordinal),
            "Quick Look starts with the old note text");
        var quickLookWindow = new QuickLookWindow(quickLook!, line.Theme, new DipRect(0, 0, 1280, 800));

        using var watcher = new NoteWatcher(DataFolder.NotesFolder, paths =>
        {
            if (paths is null)
            {
                line.RefreshNotes();
                line.PruneMissingFromLine();
            }
            else
            {
                line.RefreshNotes(paths);
                line.PruneMissingFromLine(paths);
            }
        });
        watcher.Start();

        var sw = Stopwatch.StartNew();
        File.WriteAllText(mdPath, "# Alpha temporary\nstill being written");
        Thread.Sleep(80);
        File.WriteAllText(mdPath, "# Beta external title\nnew body SEARCHTOKEN");
        File.WriteAllText(codePath, "function externalAnswer() {\n  return 42;\n}\n");

        bool refreshedTooEarly = false;
        while (sw.ElapsedMilliseconds < 180)
        {
            var now = line.ShownItems.FirstOrDefault(n => string.Equals(n.FilePath, mdPath, StringComparison.OrdinalIgnoreCase));
            if (now?.Title == "Beta external title") refreshedTooEarly = true;
            Thread.Sleep(10);
        }
        Check(!refreshedTooEarly, "Notes watcher must debounce instead of refreshing immediately");

        bool refreshed = false;
        while (sw.ElapsedMilliseconds < 2500)
        {
            var now = line.ShownItems.FirstOrDefault(n => string.Equals(n.FilePath, mdPath, StringComparison.OrdinalIgnoreCase));
            var codeNow = line.ShownItems.FirstOrDefault(n => string.Equals(n.FilePath, codePath, StringComparison.OrdinalIgnoreCase));
            if (now?.Title == "Beta external title" && codeNow?.Kind == ItemKind.Code)
            {
                refreshed = true;
                break;
            }
            Thread.Sleep(25);
        }
        Check(refreshed, "External edit refreshes markdown title/body and code detection on the line");

        var mdNow = line.ShownItems.First(n => string.Equals(n.FilePath, mdPath, StringComparison.OrdinalIgnoreCase));
        var codeNow2 = line.ShownItems.First(n => string.Equals(n.FilePath, codePath, StringComparison.OrdinalIgnoreCase));
        Check(mdNow.IsMarkdown && mdNow.Body.Contains("SEARCHTOKEN", StringComparison.Ordinal),
            "Markdown flag and body refresh after external edit");
        Check(codeNow2.IsCode, "Edited note is reclassified as code");
        Check(line.Picked is not null && string.Equals(line.Picked.FilePath, codePath, StringComparison.OrdinalIgnoreCase),
            "The active picked note remains the same card after refresh");
        Check(line.SelectedPaths.Contains(Path.GetFullPath(mdPath)) && line.SelectedPaths.Contains(Path.GetFullPath(codePath)),
            "External refresh preserves multi-selection by path");

        string? indexed = history.WordsOf(mdPath);
        Check(indexed is not null && indexed.Contains("searchtoken", StringComparison.Ordinal) && !indexed.Contains("oldtoken", StringComparison.Ordinal),
            $"Full-text index follows the edited note (got '{indexed}')");
        Check(quickLookWindow.RefreshNote(mdNow) && quickLook!.Current.FullText.Contains("SEARCHTOKEN", StringComparison.Ordinal),
            "Quick Look receives the refreshed note without reopening");
        quickLookWindow.Close();

        File.Delete(mdPath);
        bool removed = false;
        var deleteSw = Stopwatch.StartNew();
        while (deleteSw.ElapsedMilliseconds < 2500)
        {
            bool onLine = line.ShownItems.Any(n => string.Equals(n.FilePath, mdPath, StringComparison.OrdinalIgnoreCase));
            if (!onLine && !history.Contains(mdPath))
            {
                removed = true;
                break;
            }
            Thread.Sleep(25);
        }
        Check(removed, "Deleting a note externally removes it from the line and history after the debounce");
        Check(line.SelectedPaths.Contains(Path.GetFullPath(codePath)) && !line.SelectedPaths.Contains(Path.GetFullPath(mdPath)),
            "Deleting one note keeps the surviving selection and drops only the missing path");

        line.OpenBasket();
        Check(line.BasketPicked is not null && string.Equals(line.BasketPicked.FilePath, basketNewerPath, StringComparison.OrdinalIgnoreCase),
            "Test setup starts on the newer basket row");
        Check(line.MoveBasketPick(1) && line.BasketPicked is not null && string.Equals(line.BasketPicked.FilePath, basketPath, StringComparison.OrdinalIgnoreCase),
            "Test setup moves the pick to a non-first basket-only note");
        Check(line.BasketPicked!.FullText.Contains("BASKETOLD", StringComparison.Ordinal),
            "Basket pick starts with the old note text");

        File.WriteAllText(basketPath, "basket new title\nBASKETNEW");
        bool basketRowRefreshed = false;
        var basketSw = Stopwatch.StartNew();
        while (basketSw.ElapsedMilliseconds < 2500)
        {
            var rowNote = line.BasketGroups
                .SelectMany(g => g.Rows)
                .Select(r => r.Note)
                .FirstOrDefault(n => string.Equals(n.FilePath, basketPath, StringComparison.OrdinalIgnoreCase));
            if (rowNote?.FullText.Contains("BASKETNEW", StringComparison.Ordinal) == true)
            {
                basketRowRefreshed = true;
                break;
            }
            Thread.Sleep(25);
        }
        Check(basketRowRefreshed, "External edit rebuilds the basket row with the new note text");
        Check(line.BasketPicked is not null &&
            string.Equals(line.BasketPicked.FilePath, basketPath, StringComparison.OrdinalIgnoreCase) &&
            line.BasketPicked.FullText.Contains("BASKETNEW", StringComparison.Ordinal),
            "The same picked basket path refreshes instead of keeping stale text or jumping to the first row");
        Check(line.ResolveActiveBasketNote()?.FullText.Contains("BASKETNEW", StringComparison.Ordinal) == true,
            "Actions on the picked basket note use the refreshed text");
    }

    private static void TestFilesImagesAppRulesAndRetentionContract(string? previewDir)
    {
        Localization.SetLanguageOverride("zh-Hans");
        var extDir = Path.Combine(Path.GetTempPath(), "encopy-ext-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extDir);
        try
        {
            var f1 = Path.Combine(extDir, "alpha.txt");
            var f2 = Path.Combine(extDir, "beta.pdf");
            var f3 = Path.Combine(extDir, "gamma.csv");
            File.WriteAllText(f1, "Alpha content");
            File.WriteAllText(f2, "Beta content");
            File.WriteAllText(f3, "Gamma content");

            var samplePngPath = Path.Combine(extDir, "sample-clip.png");
            WriteSamplePng(samplePngPath, 160, 120);
            var pngBytes = File.ReadAllBytes(samplePngPath);

            using var history = new History();
            var settingsStore = new SettingsStore();
            var settings = new AppSettings
            {
                ImagesEnabled = true,
                FilesEnabled = true,
                TextEnabled = true,
                LinksEnabled = true
            };
            var line = new Line(history);
            line.SetVisibleCapacity(3);

            var backend = new FakeClipboardBackend();
            var watcher = new ClipboardWatcher(
                backend,
                history,
                settings,
                onNew: p => line.AddNew(p),
                onAgain: (p, ts) => line.Use(p, ts));
            watcher.Start();

            // 1. 复制图片入库与字节哈希去重回绳头
            uint seq = 1;
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, null, null, null, pngBytes, @"C:\Windows\System32\mspaint.exe"));
            Check(line.LineItems.Count == 1 && line.LineItems[0].Kind == ItemKind.Image, "Copied PNG hangs on the line as Polaroid image");
            var savedClipPng = line.LineItems[0].FilePath;
            Check(DataFolder.Contains(savedClipPng) && File.Exists(savedClipPng), "Copied PNG stored inside DataFolder\\Screenshots");

            // 再复制一条普通文本把图片挤到第二格，随后重复制同一张 PNG 验证去重且挪回绳头
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Intervening text note", null, null, null, @"C:\Windows\System32\notepad.exe"));
            long countBeforeReCopy = history.Count;
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, null, null, null, pngBytes, @"C:\Windows\System32\mspaint.exe"));
            Check(history.Count == countBeforeReCopy && string.Equals(line.LineItems[0].FilePath, savedClipPng, StringComparison.OrdinalIgnoreCase),
                "Re-copying identical PNG deduplicates without creating a second file and moves card back to rope head");

            // 2. 资源管理器单/多文件 .files 清单、路径集合无序去重、篮子 Ctrl+↓ 展开栈单挑粘贴与「已移走」灰化
            backend.Push(new ClipboardSnapshot(++seq, false, true, false, null, null, [f1, f2, f3], null, @"C:\Windows\explorer.exe"));
            var stackNote = line.LineItems[0];
            Check(stackNote.Kind == ItemKind.File && FileList.IsManifestPath(stackNote.FilePath) && stackNote.Title == "3 个文件",
                $"Expected 3-file .files manifest card titled '3 个文件', got '{stackNote.Title}'");
            Check(!DataFolder.Contains(f1) && File.Exists(f1), "Original Explorer files remain untouched outside DataFolder");

            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Push stack note 1", null));
            long countBeforeReverseFiles = history.Count;
            backend.Push(new ClipboardSnapshot(++seq, false, true, false, null, null, [f3, f1, f2], null, @"C:\Windows\explorer.exe"));
            Check(history.Count == countBeforeReverseFiles && string.Equals(line.LineItems[0].FilePath, stackNote.FilePath, StringComparison.OrdinalIgnoreCase),
                "Copying the same files in different order deduplicates .files manifest and moves back to rope head");

            // 连续复制 3 条普通文本把 3-文件清单挤进篮子
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Overflow push A", null));
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Overflow push B", null));
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Overflow push C", null));
            line.OpenBasket();
            var inBasketStack = line.BasketGroups.SelectMany(g => g.Rows).First(r => string.Equals(r.Note.FilePath, stackNote.FilePath, StringComparison.OrdinalIgnoreCase)).Note;
            line.SelectBasketRow(inBasketStack);

            var whole = QuickLookSession.Open(line)!;
            var wholePreview = QuickLookContentFactory.For(whole.Current);
            var allMembers = wholePreview.Files.Select(entry => entry.Path).ToArray();
            whole.Close();
            bool stackOpened = LineKeyRouter.HandleKeyDown(
                Key.Down,
                ModifierKeys.Control,
                isImeComposing: false,
                currentQuery: string.Empty,
                hasQuerySelection: false,
                line,
                paste: _ => { },
                copyPicked: () => { },
                dismiss: () => { },
                clearQuery: () => { });
            Check(stackOpened && line.BasketExpandedPath is not null, "Ctrl+Down expands multi-file stack in basket");

            line.VerticalArrow(1); // 第 1 个子文件 alpha.txt
            line.VerticalArrow(1); // 第 2 个子文件 beta.pdf
            Check(string.Equals(line.BasketSubPickedFile, Path.GetFullPath(f2), StringComparison.OrdinalIgnoreCase),
                $"Downx2 inside expanded stack selects second file beta.pdf, got '{line.BasketSubPickedFile}'");

            var secondA = Path.Combine(extDir, "orchard-apple.pdf");
            var secondB = Path.Combine(extDir, "orchard-pear.pdf");
            File.WriteAllText(secondA, "apple");
            File.WriteAllText(secondB, "pear");
            var orchard = FileList.Make([secondA, secondB])!;
            history.RecordFileList(orchard);
            line.Query = "orchard";
            Check(line.BasketPicked?.FilePath == orchard, "Search selects the other stack");
            var searched = QuickLookSession.Open(line)!;
            var searchedMembers = QuickLookContentFactory.For(searched.Current).Files.Select(entry => entry.Path);
            Check(line.BasketSubPickedFile is null && searchedMembers.SequenceEqual([secondA, secondB]),
                "A different search result never inherits a previous stack member");
            Check(allMembers.SequenceEqual([f1, f2, f3]), "The whole stack previews exactly the files that Enter will paste");
            searched.Close();
            line.Query = "";
            Check(line.PickBasketSubFile(inBasketStack.FilePath, f2), "Select beta again after clearing the search");
            int opened = 0;
            bool PreviewSpace(bool ime, bool selection = false) =>
                LineKeyRouter.HandleKeyDown(Key.Space, ModifierKeys.None, ime, line.Query, selection, line,
                    _ => { }, () => { }, () => { }, () => { }, openQuickLook: () => opened++);
            Check(!PreviewSpace(true) && !PreviewSpace(false, true) && PreviewSpace(false) && opened == 1,
                "Basket Space opens a file only outside composition and selection");
            var fileSession = QuickLookSession.Open(line);
            Check(fileSession is not null && fileSession.Current.FilePath == f2,
                "The preview starts with the selected stack member");
            Check(fileSession!.HandleKey(Key.Up, ModifierKeys.None, out bool closed) && !closed &&
                fileSession.Current.FilePath == f1 && line.BasketSubPickedFile == f1,
                "Up previews the previous file and selects it in the basket");
            Check(fileSession.HandleKey(Key.Down, ModifierKeys.None, out closed) && !closed &&
                fileSession.Current.FilePath == f2 && line.BasketSubPickedFile == f2,
                "Down returns to the selected file without replacing the stack");
            Check(fileSession.HandleKey(Key.Space, ModifierKeys.None, out closed) && closed &&
                  !fileSession.IsOpen, "Space closes the basket preview");
            var across = QuickLookSession.Open(line)!;
            Check(across.Items.Count > 1 && across.Current.FilePath == f2, "Stack navigation has a neighbour and starts on beta");
            int neighbour = across.Index == 0 ? 1 : -1;
            Check(across.HandleKey(neighbour > 0 ? Key.Right : Key.Left, ModifierKeys.None, out _) &&
                  across.Current.FilePath != f2, "Horizontal navigation can leave the file stack");
            Check(across.HandleKey(neighbour > 0 ? Key.Left : Key.Right, ModifierKeys.None, out _) &&
                  across.Current.FilePath == inBasketStack.FilePath, "Horizontal navigation returns to the stack summary");
            Check(across.HandleKey(Key.Down, ModifierKeys.None, out _) && across.Current.FilePath == f1 &&
                  line.BasketSubPickedFile == f1, "Down from a stack summary enters its first available member");
            Check(across.HandleKey(Key.Down, ModifierKeys.None, out _) && across.Current.FilePath == f2 &&
                  line.BasketSubPickedFile == f2, "The next file remains the target for paste");
            var beforeEdit = File.ReadAllBytes(inBasketStack.FilePath);
            try
            {
                File.WriteAllLines(inBasketStack.FilePath, [f2]);
                Check(File.Exists(f1) && FileList.PresentPaths(inBasketStack.FilePath).SequenceEqual([f2]),
                    "The older sibling still exists but has left this stack");
                across.HandleKey(Key.Up, ModifierKeys.None, out _);
                Check(across.Current.FilePath != f1 && line.BasketSubPickedFile != f1,
                    "A removed stack member cannot be previewed by moving up");
            }
            finally { File.WriteAllBytes(inBasketStack.FilePath, beforeEdit); }
            Check(line.PickBasketSubFile(inBasketStack.FilePath, f2), "Restore the selected member after the manifest edit");
            var fakePaste = new FakePastePlatform();
            var paster = new Paster(line, fakePaste);
            Check(paster.PastePicked(new IntPtr(1001)), "Pasting single sub-picked file from expanded stack succeeds");
            Check(fakePaste.LastWrittenFiles is { Count: 1 } wf && string.Equals(wf[0], Path.GetFullPath(f2), StringComparison.OrdinalIgnoreCase),
                "Single-file stack paste writes only beta.pdf to clipboard FileDropList");
            line.CloseBasket();

            // 验证图片粘贴写剪贴板
            Check(paster.WriteToClipboard(Note.Load(savedClipPng, "Screenshots/" + Path.GetFileName(savedClipPng), DateTime.Now)!),
                "Image card writes bitmap/PNG to clipboard");
            Check(string.Equals(fakePaste.LastWrittenImagePath, savedClipPng, StringComparison.OrdinalIgnoreCase),
                "WriteClipboardImage received exact private PNG path");

            // 删除全部外部原文件后验证清单标为「已移走」且拒绝贴出坏路径
            File.Delete(f1);
            File.Delete(f2);
            File.Delete(f3);
            var movedNote = Note.Load(stackNote.FilePath, "Files/" + Path.GetFileName(stackNote.FilePath), DateTime.Now)!;
            Check(movedNote.IsMovedAway, "Deleting all target files marks .files manifest Note.IsMovedAway = true");
            Check(!paster.WriteToClipboard(movedNote), "Moved-away file manifest refuses to write broken paths to clipboard");

            // 3. 来源 App 三档（预设密码管理器不记 / 自定义不记 / 一小时后清）与 4–8 位验证码识别及 10 分钟直接过期
            long countBeforeSkip = history.Count;
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "vault-secret-999", null, null, null, @"C:\Program Files\Bitwarden\Bitwarden.exe"));
            Check(history.Count == countBeforeSkip, "Preset password manager (Bitwarden) is skipped out of the box");

            SourceApp.SetRule(settings, @"C:\Windows\System32\notepad.exe", AppRule.Skip);
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Skipped notepad text", null, null, null, @"C:\Windows\System32\notepad.exe"));
            Check(history.Count == countBeforeSkip, "App configured as Don't record (Skip) leaves zero trace in History");

            SourceApp.SetRule(settings, @"C:\Windows\System32\notepad.exe", AppRule.Hourly);
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "Hourly temporary note", null, null, null, @"C:\Windows\System32\notepad.exe"));
            var hourlyPath = line.LineItems[0].FilePath;
            Check(history.GetTtl(hourlyPath) == 3600.0, "Hourly app rule assigns 3600s TTL");
            SourceApp.SetRule(settings, @"C:\Windows\System32\notepad.exe", AppRule.Normal);

            Check(ClipboardWatcher.IsVerificationCode("您的登录验证码是 482910，5分钟内有效", @"C:\Program Files\WeChat\WeChat.exe"), "Detects Chinese verification code");
            Check(ClipboardWatcher.IsVerificationCode("Your security code: 739201", @"C:\Program Files\Google\Chrome\Application\chrome.exe"), "Detects English verification code");
            Check(ClipboardWatcher.IsVerificationCode("826415", @"C:\Program Files\WindowsApps\olk.exe"), "Detects bare 6-digit code from Outlook");
            Check(!ClipboardWatcher.IsVerificationCode("HTTP status code 404", null), "Excludes HTTP status code");
            Check(!ClipboardWatcher.IsVerificationCode("My postal code 10001", null), "Excludes postal code");
            Check(!ClipboardWatcher.IsVerificationCode("See ticket T-1024 code review", null), "Excludes ticket identifier T-1024");

            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "登录验证码 482910", null, null, null, @"C:\Windows\System32\notepad.exe"));
            var codePath1 = line.LineItems[0].FilePath;
            Check(history.GetTtl(codePath1) == 600.0, "Verification code gets 600s (10-min) TTL");

            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "登录验证码 918273", null, null, null, @"C:\Windows\System32\notepad.exe"));
            var codePathPinned = line.LineItems[0].FilePath;
            line.TogglePinByPath(codePathPinned);
            Check(history.GetTtl(codePathPinned) is null, "Pinning a verification code clears its TTL so it never expires");

            int clearedBatchCountBeforeTtl = line.Clearing.Batches().Count;
            int expiredRemoved = line.ClearExpired(DateTime.UtcNow.AddMinutes(11));
            Check(expiredRemoved >= 1 && !File.Exists(codePath1) && !history.Contains(codePath1),
                "Unpinned verification code is deleted directly after 10 minutes");
            Check(File.Exists(codePathPinned) && history.Contains(codePathPinned),
                "Pinned verification code survives past 10 minutes");
            Check(line.Clearing.Batches().Count == clearedBatchCountBeforeTtl,
                "Expired verification code does NOT enter Recently Cleared");

            // 1 小时后按 App 一小时规则的条目同样直接删除不进 Recently Cleared
            line.ClearExpired(DateTime.UtcNow.AddMinutes(65));
            Check(!File.Exists(hourlyPath) && line.Clearing.Batches().Count == clearedBatchCountBeforeTtl,
                "Hourly app item deletes directly after 60m without entering Recently Cleared");

            // 3b. 边界回归：清理历史（CleanupFilter）不把带 TTL 的验证码/一小时项送进「最近清掉」；到期文件被锁定时保留 DB 行以便下次重试删除
            backend.Push(new ClipboardSnapshot(++seq, false, false, false, "动态码 654321", null, null, null, @"C:\Windows\System32\notepad.exe"));
            var lockedCodePath = line.LineItems[line.PinnedCount].FilePath;
            var allCleanupCandidates = line.PreviewCleanup(new CleanupFilter(Kind: KindFilter.All, OlderThanDays: null, IncludePinnedAndOnLine: true));
            Check(!allCleanupCandidates.CandidatePaths.Any(p => string.Equals(p, lockedCodePath, StringComparison.OrdinalIgnoreCase)),
                "Temporary TTL items (verification codes / hourly items) are excluded from Recently Cleared manual cleanup");

            using (var lockStream = new FileStream(lockedCodePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                line.ClearExpired(DateTime.UtcNow.AddMinutes(15));
                Check(history.Contains(lockedCodePath) && File.Exists(lockedCodePath),
                    "Locked expired code file keeps History row so next expiry tick retries deletion");
            }
            line.ClearExpired(DateTime.UtcNow.AddMinutes(15));
            Check(!history.Contains(lockedCodePath) && !File.Exists(lockedCodePath),
                "Unlocked expired code file deletes cleanly on retry");

            // 4. 保留规则：原图超上限或满 30 天缩成 <=640px 缩略图并保留原图识别词；文字超 1 年与失效清单进「最近清掉」
            var bigImgPath = Path.Combine(DataFolder.ScreenshotsFolder, "BigOriginal.png");
            WritePatternPng(bigImgPath, 1400, 980);
            long origByteLen = new FileInfo(bigImgPath).Length;
            history.RecordImage(bigImgPath, ocrWords: "报销凭证号 INV998877", pngBytesForHash: File.ReadAllBytes(bigImgPath), usedAt: DateTime.UtcNow.AddDays(-5), appName: @"C:\Windows\System32\mspaint.exe");
            var parallelImgA = Path.Combine(DataFolder.ScreenshotsFolder, "ParallelOriginalA.png");
            var parallelImgB = Path.Combine(DataFolder.ScreenshotsFolder, "ParallelOriginalB.png");
            WritePatternPng(parallelImgA, 900, 700);
            WritePatternPng(parallelImgB, 920, 720);
            history.RecordImage(parallelImgA, ocrWords: "parallel retention A", pngBytesForHash: File.ReadAllBytes(parallelImgA), usedAt: DateTime.UtcNow.AddDays(-5), appName: @"C:\Windows\System32\mspaint.exe");
            history.RecordImage(parallelImgB, ocrWords: "parallel retention B", pngBytesForHash: File.ReadAllBytes(parallelImgB), usedAt: DateTime.UtcNow.AddDays(-5), appName: @"C:\Windows\System32\mspaint.exe");

            var oldNotePath = Path.Combine(DataFolder.NotesFolder, "OldYearNote.txt");
            File.WriteAllText(oldNotePath, "Note from two years ago", new UTF8Encoding(false));
            history.Record(oldNotePath, "Note from two years ago", usedAt: DateTime.UtcNow.AddDays(-400), appName: @"C:\Windows\System32\notepad.exe");

            var retPlan = line.RunRetention(DateTime.UtcNow, capBytes: Math.Max(1024, origByteLen / 3));
            Check(retPlan.ShrunkPaths.Any(p => string.Equals(p, bigImgPath, StringComparison.OrdinalIgnoreCase)),
                "Retention shrinks private image when total unshrunk originals exceed OriginalsCapBytes");
            Check(history.IsShrunk(bigImgPath), "Shrunk image marked shrunk=1 in History");
            Check(retPlan.ShrunkPaths.Count >= 2 && retPlan.ShrunkPaths.All(history.IsShrunk),
                "Retention parallel shrink batch processes at least two independent images and marks each shrunk row");

            using (var shrunkStream = File.OpenRead(bigImgPath))
            {
                var dec = BitmapDecoder.Create(shrunkStream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                Check(dec.Frames[0].PixelWidth == Retention.ThumbnailMaxPixels && new FileInfo(bigImgPath).Length < origByteLen,
                    $"Shrunk image scaled to {Retention.ThumbnailMaxPixels}px long edge ({dec.Frames[0].PixelWidth}x{dec.Frames[0].PixelHeight}) and smaller on disk");
            }
            var ocrFound = history.Search(SearchText.Words("INV998877"), [], limit: 20);
            Check(ocrFound.Basket.Any(p => string.Equals(p, bigImgPath, StringComparison.OrdinalIgnoreCase)),
                "Shrinking original image strictly preserves its indexed OCR search words");

            Check(!File.Exists(oldNotePath) && !File.Exists(stackNote.FilePath),
                "365-day expired note and missing-target .files manifest moved into Recently Cleared");
            var expiredBatch = line.Clearing.Batches().FirstOrDefault(b => b.Reason == "expired");
            Check(expiredBatch is not null && expiredBatch.Entries.Count >= 2, "Recently Cleared records expired batch");

            // 5. 手动清理面板（预览件数/字节估算与实际一致、Ctrl+Shift+Backspace 快捷键、7 天整批放回）
            bool cleanupShortcutInvoked = false;
            Check(LineKeyRouter.HandleKeyDown(
                Key.Back,
                ModifierKeys.Control | ModifierKeys.Shift,
                isImeComposing: false,
                currentQuery: string.Empty,
                hasQuerySelection: false,
                line,
                paste: _ => { },
                copyPicked: () => { },
                dismiss: () => { },
                clearQuery: () => { },
                openCleanup: () => cleanupShortcutInvoked = true) && cleanupShortcutInvoked,
                "Ctrl+Shift+Backspace triggers Clean Up History callback");

            var cleanupWin = new CleanupWindow(line);
            cleanupWin.SetFilterForTest(new CleanupFilter(Kind: KindFilter.Image, OlderThanDays: 1.0, App: "mspaint", QueryText: "INV998877", IncludePinnedAndOnLine: false));
            var preview = cleanupWin.CurrentPreviewForTest;
            long expectedBytes = preview.CandidatePaths.Where(File.Exists).Sum(p => new FileInfo(p).Length);
            Check(preview.CandidatePaths.Count == 1 && preview.EstimatedFreedBytes == expectedBytes && expectedBytes > 0,
                "Cleanup preview count and estimated freed bytes match candidate files on disk");

            var manualBatch = cleanupWin.ExecuteCurrentCleanup();
            Check(manualBatch is not null && manualBatch.Entries.Count == preview.CandidatePaths.Count && !File.Exists(bigImgPath),
                "Cleanup execution moves exact previewed candidates into Recently Cleared");

            var restoredPaths = line.PutBackClearedBatch(manualBatch!.Id);
            Check(restoredPaths.Count == 1 && File.Exists(bigImgPath) && history.IsShrunk(bigImgPath),
                "PutBack restores cleared image file and shrunk flag");
            Check(history.Search(SearchText.Words("INV998877"), [], limit: 10).Basket.Count == 1,
                "PutBack restores image OCR words and original metadata");

            // 6. 五页主题化设置窗口持久化与离屏渲染落盘 + 真机复验回归（中文「记事本」名与托盘点击前前台应用保留）
            const string storeNotepadPath = @"C:\Program Files\WindowsApps\Microsoft.WindowsNotepad_11.2609.11.0_x64__8wekyb3d8bbwe\Notepad\Notepad.exe";
            Check(SourceApp.GetDisplayName(storeNotepadPath) == "记事本",
                $"Store Notepad exe path under zh-Hans must display '记事本', got '{SourceApp.GetDisplayName(storeNotepadPath)}'");
            Check(SourceApp.GetDisplayName(@"C:\Windows\System32\notepad.exe") == "记事本",
                $"Sys32 Notepad exe path under zh-Hans must display '记事本', got '{SourceApp.GetDisplayName(@"C:\Windows\System32\notepad.exe")}'");
            try
            {
                Localization.SetLanguageOverride("en");
                Check(SourceApp.GetDisplayName(storeNotepadPath) == "Notepad",
                    $"Store Notepad exe path under en must display 'Notepad', got '{SourceApp.GetDisplayName(storeNotepadPath)}'");
            }
            finally
            {
                Localization.SetLanguageOverride("zh-Hans");
            }
            const string certUtilPath = @"C:\Windows\System32\certutil.exe";
            if (File.Exists(certUtilPath))
            {
                var certName = SourceApp.GetDisplayName(certUtilPath);
                Check(string.Equals(certName, "CertUtil", StringComparison.OrdinalIgnoreCase),
                    $"Exe-suffixed FileDescription must strip '.exe' before falling back to OS ProductName, got '{certName}'");
            }

            var fgTracker = new ForegroundAppTracker();
            fgTracker.RecordObservation("Notepad", storeNotepadPath, pid: 1001, selfPid: 9999);
            fgTracker.RecordObservation("Shell_TrayWnd", @"C:\Windows\explorer.exe", pid: 2002, selfPid: 9999);
            fgTracker.RecordObservation("TrayNotifyWnd", @"C:\Windows\explorer.exe", pid: 2002, selfPid: 9999);
            fgTracker.RecordObservation("TopLevelWindowForXamlIsland", @"C:\Windows\SystemApps\MicrosoftWindows.Client.Core_cw5n1h2txyewy\SearchHost.exe", pid: 2003, selfPid: 9999);
            fgTracker.RecordObservation(
                "GenericDockStrip",
                @"C:\Program Files\AnyDock\OrbitDock.exe",
                pid: 2004,
                selfPid: 9999,
                traits: new WindowTraits(IsVisible: true, IsCloaked: false, Style: 0x90000000u, ExStyle: 0x00000080u, HasOwner: false, ClassName: "GenericDockStrip"));
            fgTracker.RecordObservation("#32768", @"C:\Windows\explorer.exe", pid: 2002, selfPid: 9999);
            fgTracker.RecordObservation("Window", @"D:\EnCopy\EnCopy Dev.exe", pid: 9999, selfPid: 9999);
            Check(string.Equals(fgTracker.LastExternalApp, storeNotepadPath, StringComparison.OrdinalIgnoreCase),
                "Tray/taskbar/dock shell windows and EnCopy own process must not overwrite previous foreground app");

            var explorerTracker = new ForegroundAppTracker();
            explorerTracker.RecordObservation("CabinetWClass", @"C:\Windows\explorer.exe", pid: 2002, selfPid: 9999);
            Check(string.Equals(explorerTracker.LastExternalApp, @"C:\Windows\explorer.exe", StringComparison.OrdinalIgnoreCase) &&
                  SourceApp.GetDisplayName(explorerTracker.LastExternalApp) == "文件资源管理器",
                "Real File Explorer folder window (CabinetWClass) is tracked as foreground app");
            var exploreClassicTracker = new ForegroundAppTracker();
            exploreClassicTracker.RecordObservation("ExploreWClass", @"C:\Windows\explorer.exe", pid: 2002, selfPid: 9999);
            Check(string.Equals(exploreClassicTracker.LastExternalApp, @"C:\Windows\explorer.exe", StringComparison.OrdinalIgnoreCase),
                "Classic File Explorer tree window (ExploreWClass) is tracked as foreground app");

            var listedWithFront = SourceApp.ListRuleApps(settings, historyApps: [], frontApp: fgTracker.LastExternalApp);
            Check(listedWithFront.Count > 0 &&
                  string.Equals(listedWithFront[0], storeNotepadPath, StringComparison.OrdinalIgnoreCase) &&
                  SourceApp.GetDisplayName(listedWithFront[0]) == "记事本",
                $"First row under By app must be remembered '记事本', got '{(listedWithFront.Count > 0 ? SourceApp.GetDisplayName(listedWithFront[0]) : "<empty>")}'");

            var settingsWin = new SettingsWindow(
                settings,
                line,
                new SettingsCallbacks(
                    SaveAndApplySettings: () => settingsStore.Save(settings),
                    ChangeShortcut: after => after(),
                    OpenCleanup: () => { },
                    OpenScreenshotsFolder: () => { },
                    OpenDataFolder: () => { }),
                frontApp: fgTracker.LastExternalApp);

            var outDir = previewDir ?? Path.Combine(FindRepoRoot(), "evidence", "T-061");
            Directory.CreateDirectory(outDir);
            for (int tab = 0; tab < 6; tab++)
            {
                settingsWin.SelectTab(tab);
                settingsWin.RenderOffscreen(610, 640);
                SaveVisualPng(settingsWin, 610, 640, Path.Combine(outDir, $"00-offscreen-settings-tab{tab}.png"));
            }

            settings.SetActiveTheme(LineTheme.Neon);
            line.Theme = LineTheme.Neon;
            settingsStore.Save(settings);
            settingsWin.SelectTab(1);
            settingsWin.RenderOffscreen(610, 640);
            SaveVisualPng(settingsWin, 610, 640, Path.Combine(outDir, "00-offscreen-settings-neon.png"));
            Check(VisualContainsText(settingsWin, Localization.L("Theme")) && VisualContainsText(settingsWin, Localization.L("Size")) && VisualContainsText(settingsWin, Localization.L("Zoom on hover")),
                "Appearance tab contains theme cards, size, source-app and zoom controls");
            settingsWin.SelectTab(4);
            settingsWin.RenderOffscreen(610, 640);
            Check(!VisualContainsText(settingsWin, Localization.L("Zoom on hover")) && !VisualContainsText(settingsWin, Localization.L("Theme")),
                "The line tab no longer contains appearance controls");
            settingsWin.SelectTab(5);
            settingsWin.RenderOffscreen(610, 640);
            Check(VisualContainsText(settingsWin, Localization.L("Originals may use up to")) && VisualContainsText(settingsWin, Localization.L("All on this PC")),
                "Keeping tab starts with originals cap and uses PC wording");

            cleanupWin.RenderOffscreen(530, 650);
            SaveVisualPng(cleanupWin, 530, 650, Path.Combine(outDir, "00-offscreen-cleanup.png"));

            var reloadedSettings = settingsStore.Load();
            Check(reloadedSettings.GetActiveTheme() == LineTheme.Neon && reloadedSettings.ImagesEnabled,
                "SettingsWindow changes persist across SettingsStore reload");
            reloadedSettings.LineSize = "small";
            Check(reloadedSettings.NormalizedLineSize == "small", "small line size persists as a valid choice");
            ScreenPlacement.SetLineSize("small");
            double smallWidth = ScreenPlacement.CardWidth;
            ScreenPlacement.SetLineSize("large");
            double largeWidth = ScreenPlacement.CardWidth;
            ScreenPlacement.SetLineSize("medium");
            Check(smallWidth < ScreenPlacement.CardWidth && largeWidth > ScreenPlacement.CardWidth,
                $"line size scale changes card geometry (small={smallWidth}, medium={ScreenPlacement.CardWidth}, large={largeWidth})");

            settingsWin.Close();
            cleanupWin.Close();
        }
        finally
        {
            Localization.SetLanguageOverride(null);
            Directory.Delete(extDir, recursive: true);
        }
    }

    private static void TestWindowsOcrAndImageTextBadge(string? previewDir)
    {
        Localization.SetLanguageOverride("zh-Hans");
        var extDir = Path.Combine(Path.GetTempPath(), "encopy-ocr-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extDir);
        try
        {
            // 1. 语言选择与缺失 zh-Hans-CN 回退模拟
            var statusWithZh = OcrLanguageResolver.Resolve(["en-US", "zh-Hans-CN"]);
            Check(statusWithZh.ActiveLanguageTag == "zh-Hans-CN" && !statusWithZh.IsChinesePackMissing && statusWithZh.HasAnyEngine,
                $"Expected zh-Hans-CN preferred without warning, got '{statusWithZh.ActiveLanguageTag}' (missing={statusWithZh.IsChinesePackMissing})");

            var statusEnOnly = OcrLanguageResolver.Resolve(["en-US"]);
            Check(statusEnOnly.ActiveLanguageTag == "en-US" && statusEnOnly.IsChinesePackMissing && statusEnOnly.HasAnyEngine,
                $"Expected fallback to en-US with IsChinesePackMissing=true, got '{statusEnOnly.ActiveLanguageTag}'");

            var statusNone = OcrLanguageResolver.Resolve([]);
            Check(statusNone.ActiveLanguageTag is null && statusNone.IsChinesePackMissing && !statusNone.HasAnyEngine,
                "Expected graceful empty status when zero OCR packs are installed");

            // 2. 真实含中英文文字样本图走 Windows.Media.Ocr 端到端识别、缓存与搜索「图中文字」标记
            Directory.CreateDirectory(DataFolder.ScreenshotsFolder);
            var ownImgPath = Path.Combine(DataFolder.ScreenshotsFolder, "Clipboard 2026-11-27 at 04.00.00.png");
            WriteTextBannerPng(ownImgPath, "晾衣绳识字 ENCOPY2026", "单据号 8848");

            var extImgPath = Path.Combine(extDir, "sunset-poster.png");
            WriteTextBannerPng(extImgPath, "海边日落 POSTER77", "外部图样本");

            using var history = new History();
            var line = new Line(history);
            line.SetVisibleCapacity(4);

            using var searchIndex = new SearchIndex(
                history,
                backend: null,
                onImageIndexed: _ => line.RefreshAfterIndexUpdate());

            history.RecordImage(ownImgPath, ocrWords: null, pngBytesForHash: File.ReadAllBytes(ownImgPath), usedAt: DateTime.UtcNow.AddMinutes(-2));
            line.AddNew(ownImgPath);

            // 自有截图在 OCR 前不应被其文件名 "Clipboard" 搜中
            line.Query = "Clipboard";
            Check(line.ShownItems.Count == 0, "EnCopy own screenshot must NOT match its internal 'Clipboard' filename");
            line.Query = string.Empty;

            history.RecordImage(extImgPath, ocrWords: null, pngBytesForHash: null, usedAt: DateTime.UtcNow.AddMinutes(-1));
            line.AddNew(extImgPath);

            searchIndex.Enqueue(ownImgPath);
            searchIndex.Enqueue(extImgPath);
            searchIndex.FlushAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();

            Check(searchIndex.BackendRecognitionCount == 2,
                $"Expected 2 initial OCR backend calls, got {searchIndex.BackendRecognitionCount}");

            // 重复入队未修改图片应直接命中缓存，不重复调用底层 OCR
            searchIndex.Enqueue(ownImgPath);
            searchIndex.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Check(searchIndex.BackendRecognitionCount == 2,
                $"Expected cached image to skip duplicate OCR, got {searchIndex.BackendRecognitionCount}");

            // 周期扫描先用轻量缓存指纹过滤：已识字且未修改的图片不进 OCR worker
            searchIndex.ScanUnindexedImages();
            searchIndex.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Check(searchIndex.BackendRecognitionCount == 2,
                $"Expected scan to skip OCR-indexed unmodified images, got {searchIndex.BackendRecognitionCount}");

            // 外部图片内容/时间戳变化后仍会被周期扫描重新识字
            WriteTextBannerPng(extImgPath, "海边日落 POSTER77", "外部图样本");
            searchIndex.ScanUnindexedImages();
            searchIndex.FlushAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
            Check(searchIndex.BackendRecognitionCount == 3,
                $"Expected scan to re-OCR modified image, got {searchIndex.BackendRecognitionCount}");

            // 按中文词与英文词均能搜中并标「图中文字」
            line.Query = "晾衣绳";
            Check(line.ShownItems.Any(n => string.Equals(n.FilePath, ownImgPath, StringComparison.OrdinalIgnoreCase)) &&
                  line.IsImageTextMatch(ownImgPath),
                "Chinese OCR phrase '晾衣绳' must match own image and flag IsImageTextMatch=true");

            line.Query = "encopy2026";
            Check(line.ShownItems.Any(n => string.Equals(n.FilePath, ownImgPath, StringComparison.OrdinalIgnoreCase)) &&
                  line.IsImageTextMatch(ownImgPath),
                $"English OCR token 'encopy2026' must match own image and flag IsImageTextMatch=true (ocr='{history.OcrWordsOf(ownImgPath)}')");

            // 外部资源管理器图片：按文件名搜中时不标「图中文字」，按图中文字搜中时标「图中文字」
            line.Query = "sunset-poster";
            Check(line.ShownItems.Any(n => string.Equals(n.FilePath, extImgPath, StringComparison.OrdinalIgnoreCase)) &&
                  !line.IsImageTextMatch(extImgPath),
                "External Explorer image matched solely by filename must keep IsImageTextMatch=false");

            line.Query = "POSTER77";
            Check(line.ShownItems.Any(n => string.Equals(n.FilePath, extImgPath, StringComparison.OrdinalIgnoreCase)) &&
                  line.IsImageTextMatch(extImgPath),
                "External Explorer image matched by OCR text must flag IsImageTextMatch=true");

            // 3. 挤入篮子并缩成缩略图后，原图识别词依然保留且篮子行标「图中文字」
            for (int i = 0; i < 5; i++)
            {
                var p = Path.Combine(DataFolder.NotesFolder, $"Note-fill-{i}.txt");
                Directory.CreateDirectory(DataFolder.NotesFolder);
                File.WriteAllText(p, $"Filler item {i}");
                history.Record(p, $"Filler item {i}", DateTime.UtcNow.AddSeconds(i));
                line.AddNew(p);
            }

            // 将已掉入篮子的 ownImgPath 按超限缩成缩略图
            WriteTextBannerPng(ownImgPath, "晾衣绳识字 ENCOPY2026", "单据号 8848", width: 1500, height: 960);
            line.RunRetention(DateTime.UtcNow, 1024); // 强制超过上限触发缩图
            Check(history.IsShrunk(ownImgPath), "Expected basket image to be shrunk when exceeding cap");

            // 缩成缩略图后再次入队 OCR 不得覆盖原图识别词
            searchIndex.Enqueue(ownImgPath);
            searchIndex.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();

            line.Query = string.Empty;
            line.OpenBasket();
            line.Query = "8848";
            var hitBasketRow = line.BasketGroups.SelectMany(g => g.Rows)
                .FirstOrDefault(r => string.Equals(r.Note.FilePath, ownImgPath, StringComparison.OrdinalIgnoreCase));
            Check(hitBasketRow is not null && hitBasketRow.MatchedImageText,
                "Shrunk image in basket must still match original OCR digits '8848' with MatchedImageText=true");

            var outDir = previewDir ?? Path.Combine(FindRepoRoot(), "evidence", "T-062");
            Directory.CreateDirectory(outDir);

            var panel = new LinePanel(
                line,
                onPasteNotes: (_, _, _) => true,
                onCopyNotes: _ => true,
                onVisibilityChanged: () => { },
                onRequestChangeShortcut: () => { });
            panel.RenderOffscreen(1280, 620, darkOverride: false);
            SaveVisualPng(panel, 1280, 620, Path.Combine(outDir, "00-offscreen-basket-ocr-hit.png"));

            line.CloseBasket();
            line.Query = "晾衣绳";
            panel.RenderOffscreen(1280, 290, darkOverride: false);
            SaveVisualPng(panel, 1280, 290, Path.Combine(outDir, "00-offscreen-rope-ocr-hit.png"));
            Check(VisualContainsText(panel, "图中文字"), "Rope card must render '图中文字' yellow badge on OCR search hit");
            panel.Close();

            // 4. 设置页在缺少 zh-Hans-CN 语言包时显示友好安装引导，已安装时不显示
            var testSettings = new AppSettings { ImagesEnabled = true };
            var dummyCallbacks = new SettingsCallbacks(() => { }, a => a(), () => { }, () => { }, () => { });
            var winMissingZh = new SettingsWindow(testSettings, line, dummyCallbacks, ocrStatus: statusEnOnly);
            winMissingZh.SelectTab(2);
            winMissingZh.RenderOffscreen(610, 680);
            SaveVisualPng(winMissingZh, 610, 680, Path.Combine(outDir, "00-offscreen-settings-ocr-missing-zh.png"));
            Check(VisualContainsText(winMissingZh, "未安装简体中文图片识字语言包"),
                "Settings Recording tab must display friendly prompt when Chinese OCR pack is missing");
            winMissingZh.Close();

            var winWithZh = new SettingsWindow(testSettings, line, dummyCallbacks, ocrStatus: statusWithZh);
            winWithZh.SelectTab(2);
            winWithZh.RenderOffscreen(610, 680);
            Check(!VisualContainsText(winWithZh, "未安装简体中文图片识字语言包"),
                "Settings Recording tab must NOT display missing-pack prompt when zh-Hans-CN is installed");
            winWithZh.Close();

            // 5. 审查发现回归：暂时性失败不写空缓存、语言包升级后失效重跑、未完成首次识字的原图不提前缩小
            var retryImgPath = Path.Combine(DataFolder.ScreenshotsFolder, "Clipboard 2026-11-27 at 04.05.00.png");
            WriteTextBannerPng(retryImgPath, "重试恢复 OK99", "第二行", width: 1400, height: 920);
            history.RecordImage(retryImgPath, ocrWords: null, pngBytesForHash: File.ReadAllBytes(retryImgPath), usedAt: DateTime.UtcNow.AddMinutes(-10));

            // 未识字（ocr_text IS NULL）的原图在保留任务触发时不应先于识字被缩小
            line.RunRetention(DateTime.UtcNow, 1024);
            Check(!history.IsShrunk(retryImgPath), "Unindexed original image (ocr_text IS NULL) must not be shrunk before OCR runs");

            var scriptedBackend = new ScriptedOcrBackend(["en-US"]);
            scriptedBackend.FailNextCall = true;
            var cacheFile = Path.Combine(DataFolder.Root, "ScriptedSearchIndex.json");
            using (var idxEn = new SearchIndex(history, backend: scriptedBackend, cachePath: cacheFile))
            {
                idxEn.Enqueue(retryImgPath);
                idxEn.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Check(history.OcrWordsOf(retryImgPath) is null, "Transient OCR failure must not write empty ocr_text or cache");

                // 第二次入队恢复成功（回退 en-US）
                idxEn.Enqueue(retryImgPath);
                idxEn.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Check(history.OcrWordsOf(retryImgPath) == "EN_ONLY_WORDS",
                    $"Expected fallback en-US OCR result after retry, got '{history.OcrWordsOf(retryImgPath)}'");
            }

            // 用户后续安装 zh-Hans-CN 语言包重启后，即使文件未变也应因语言配置升级重新识字
            scriptedBackend.SetLanguages(["en-US", "zh-Hans-CN"]);
            using (var idxZh = new SearchIndex(history, backend: scriptedBackend, cachePath: cacheFile))
            {
                idxZh.ScanUnindexedImages();
                idxZh.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Check(history.OcrWordsOf(retryImgPath) == "ZH_UPGRADED_WORDS",
                    $"Installing zh-Hans-CN must invalidate en-only cache and re-index original image, got '{history.OcrWordsOf(retryImgPath)}'");
            }

            // 英文 OCR 对中文图留下空串、之后又被缩图时，补装中文包仍要通过周期扫描重试
            var emptyOcrImgPath = Path.Combine(DataFolder.ScreenshotsFolder, "Clipboard 2026-11-27 at 04.06.00.png");
            WriteTextBannerPng(emptyOcrImgPath, " empty OCR fixture ", "第二行", width: 1400, height: 920);
            history.RecordImage(emptyOcrImgPath, ocrWords: null, pngBytesForHash: File.ReadAllBytes(emptyOcrImgPath), usedAt: DateTime.UtcNow.AddMinutes(-10));
            scriptedBackend.SetLanguages(["en-US"]);
            using (var idxEmptyEn = new SearchIndex(history, backend: scriptedBackend, cachePath: cacheFile))
            {
                scriptedBackend.EmptyNextCall = true;
                idxEmptyEn.Enqueue(emptyOcrImgPath);
                idxEmptyEn.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Check(history.OcrWordsOf(emptyOcrImgPath) == string.Empty,
                    $"Expected empty-string OCR result to be stored, got '{history.OcrWordsOf(emptyOcrImgPath)}'");
            }
            history.SetShrunk(emptyOcrImgPath, true);

            scriptedBackend.SetLanguages(["en-US", "zh-Hans-CN"]);
            using (var idxEmptyZh = new SearchIndex(history, backend: scriptedBackend, cachePath: cacheFile))
            {
                idxEmptyZh.ScanUnindexedImages();
                idxEmptyZh.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Check(history.OcrWordsOf(emptyOcrImgPath) == "ZH_UPGRADED_WORDS",
                    $"Shrunk empty-OCR image must retry after language upgrade, got '{history.OcrWordsOf(emptyOcrImgPath)}'");
            }
        }
        finally
        {
            Localization.SetLanguageOverride(null);
            Directory.Delete(extDir, recursive: true);
        }
    }

    private static void TestMarkupBoundaryRenderWritebackAndReindex()
    {
        Localization.SetLanguageOverride("zh-Hans");
        Directory.CreateDirectory(DataFolder.ScreenshotsFolder);

        // 1. 写回边界：只允许 EnCopy 截图目录与桌面截图；外部图片、PDF 与文本绝不写回
        var privatePng = Path.Combine(DataFolder.ScreenshotsFolder, "markup-boundary.png");
        var desktopJpg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "markup-desktop.jpg");
        var externalPng = Path.Combine(Path.GetTempPath(), "external-markup.png");
        var privatePdf = Path.Combine(DataFolder.ScreenshotsFolder, "not-image.pdf");
        Check(MarkupEditBoundary.ActionForPath(privatePng) == MarkupEditAction.Markup,
            "EnCopy screenshots folder PNG must be markup-editable");
        Check(MarkupEditBoundary.ActionForPath(desktopJpg) == MarkupEditAction.Markup,
            "Desktop JPEG screenshot must be markup-editable");
        Check(MarkupEditBoundary.ActionForPath(externalPng) == MarkupEditAction.QuickLook,
            "External Explorer image must fall back to QuickLook");
        Check(MarkupEditBoundary.ActionForPath(privatePdf) == MarkupEditAction.QuickLook,
            "PDF must fall back to QuickLook even inside private screenshots folder");

        // 2. 图元渲染：画笔、矩形、圆框、箭头、荧光笔、马赛克与文字都实际改变像素
        var source = CreateSolidBitmap(120, 90, 255, 255, 255, 255);
        var shapes = new List<MarkupShape>
        {
            MarkupShape.Stroke(MarkupShapeKind.Brush, [new Point(5, 5), new Point(45, 5)], Colors.Red, 3),
            MarkupShape.Stroke(MarkupShapeKind.Highlighter, [new Point(5, 15), new Point(45, 15)], Colors.Yellow, 8),
            MarkupShape.Box(MarkupShapeKind.Rectangle, new Point(55, 5), new Point(95, 25), Colors.Blue, 3),
            MarkupShape.Box(MarkupShapeKind.Ellipse, new Point(10, 35), new Point(40, 65), Colors.LimeGreen, 3),
            MarkupShape.Box(MarkupShapeKind.Arrow, new Point(55, 35), new Point(100, 65), Colors.Magenta, 3),
            MarkupShape.Box(MarkupShapeKind.Mosaic, new Point(5, 70), new Point(35, 88), Colors.Black, 1),
            MarkupShape.Label(new Point(55, 72), "MARK88", Colors.Black, 14)
        };
        var rendered = MarkupRenderer.Render(source, shapes, crop: null);
        Check(!BytesEqual(BitmapBytes(source), BitmapBytes(rendered)), "Annotated bitmap must differ from source pixels");
        Check(SampleBgra(rendered, 20, 5)[2] > 180, "Brush stroke must paint red pixels");
        Check(SampleBgra(rendered, 60, 5)[0] > 150, "Rectangle outline must paint blue pixels");
        Check(SampleBgra(rendered, 15, 72) != SampleBgra(rendered, 25, 72) || SampleBgra(rendered, 15, 72)[0] + SampleBgra(rendered, 15, 72)[1] + SampleBgra(rendered, 15, 72)[2] < 720,
            "Mosaic must alter pixels inside its rectangle");
        Check(MarkupShapeCountForTest(shapes) == 7, "All seven annotation kinds must be represented");

        var undoDoc = new MarkupDocument();
        foreach (var shape in shapes) undoDoc.Add(shape);
        Check(undoDoc.Undo() && undoDoc.Shapes.Count == 6, "Undo removes the newest annotation");
        Check(undoDoc.Redo() && undoDoc.Shapes.Count == 7, "Redo restores the annotation");

        // 3. 裁剪先合图再裁，尺寸精确
        var cropped = MarkupRenderer.Render(source, shapes, new Int32Rect(20, 10, 70, 55));
        Check(cropped.PixelWidth == 70 && cropped.PixelHeight == 55,
            $"Crop output must be 70x55, got {cropped.PixelWidth}x{cropped.PixelHeight}");

        // 4. PNG/JPEG 原格式原子写回；文件短暂不存在、目录不被半截文件污染
        WriteBitmapPng(privatePng, source);
        long beforeLength = new FileInfo(privatePng).Length;
        MarkupImageIO.WriteAtomic(privatePng, rendered);
        using (var fs = File.OpenRead(privatePng))
        {
            var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Check(dec.Frames[0].PixelWidth == 120 && dec.Frames[0].PixelHeight == 90, "PNG writeback keeps dimensions");
        }
        Check(new FileInfo(privatePng).Length != beforeLength, "PNG writeback replaces bytes atomically");

        var jpegPath = Path.Combine(DataFolder.ScreenshotsFolder, "markup-write.jpg");
        WriteBitmapJpeg(jpegPath, source);
        MarkupImageIO.WriteAtomic(jpegPath, rendered);
        var jpegHead = File.ReadAllBytes(jpegPath).Take(2).ToArray();
        Check(jpegHead[0] == 0xFF && jpegHead[1] == 0xD8, "JPEG writeback keeps JPEG format magic");

        // 5. 保存后重新入队 OCR：指纹变化必须使旧缓存失效并更新历史索引
        using var history = new History();
        var line = new Line(history);
        history.RecordImage(privatePng, ocrWords: null, pngBytesForHash: File.ReadAllBytes(privatePng), usedAt: DateTime.UtcNow);
        line.AddNew(privatePng);
        var backend = new ScriptedOcrBackend(["en-US"]);
        using (var index = new SearchIndex(history, backend: backend, cachePath: Path.Combine(DataFolder.Root, "MarkupSearchIndex.json")))
        {
            index.Enqueue(privatePng);
            index.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Check(history.OcrWordsOf(privatePng) == "EN_ONLY_WORDS", "Initial OCR index must be written");

            backend.SetLanguages(["zh-Hans-CN"]);
            using var indexZh = new SearchIndex(history, backend: backend, cachePath: Path.Combine(DataFolder.Root, "MarkupSearchIndex.json"));
            indexZh.Enqueue(privatePng);
            indexZh.FlushAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            Check(history.OcrWordsOf(privatePng) == "ZH_UPGRADED_WORDS",
                "Changed markup image fingerprint must invalidate OCR cache and refresh history index");
        }
    }

    private static void TestVideoTrimBoundaryExportAndHiddenTemp()
    {
        Directory.CreateDirectory(DataFolder.ScreenshotsFolder);

        // 1. 写回边界：EnCopy 私有录屏与系统 Captures 录屏可裁剪；普通外部视频只读快速查看
        var privateVideo = Path.Combine(DataFolder.ScreenshotsFolder, "trim-contract-source.mp4");
        var capturesVideo = Path.Combine(ScreenshotFolders.GetSystemCapturesFolder(), "contract-capture.mp4");
        var externalVideo = Path.Combine(Path.GetTempPath(), "external-trim-contract.mp4");
        Check(MarkupEditBoundary.ActionForPath(privateVideo) == MarkupEditAction.Trim,
            "Private EnCopy MP4 must be trim-editable");
        Check(MarkupEditBoundary.ActionForPath(capturesVideo) == MarkupEditAction.Trim,
            "System Captures MP4 must be trim-editable");
        Check(MarkupEditBoundary.ActionForPath(externalVideo) == MarkupEditAction.QuickLook,
            "External ordinary MP4 must stay read-only QuickLook");

        // 2. 裁剪范围契约：首尾保留区间必须有最小长度，且不允许颠倒
        Check(VideoTrimPlan.TryCreate(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), out var plan),
            "1s..3s inside a 4s video must be a valid trim plan");
        Check(plan.Start == TimeSpan.FromSeconds(1) && plan.End == TimeSpan.FromSeconds(3),
            "Trim plan preserves exact start/end");
        Check(!VideoTrimPlan.TryCreate(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(1), out _),
            "Inverted trim range must be rejected");
        Check(!VideoTrimPlan.TryCreate(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1.05), out _),
            "Too-short trim range must be rejected");

        // 3. 真实 WinRT 端到端：先生成 4 秒纯色 MP4，再裁成 1s..3s，时长独立探测约 2 秒
        VideoTrimExporter.CreateSolidColorVideoAsync(privateVideo, TimeSpan.FromSeconds(4)).GetAwaiter().GetResult();
        Check(File.Exists(privateVideo) && new FileInfo(privateVideo).Length > 1000,
            "Solid-color MP4 fixture must be created");
        var beforeDuration = ReadMp4Duration(privateVideo);
        Check(beforeDuration > TimeSpan.FromSeconds(3.5) && beforeDuration < TimeSpan.FromSeconds(4.5),
            $"Fixture duration must be about 4s, got {beforeDuration}");

        VideoTrimExporter.TrimInPlaceAsync(privateVideo, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        var afterDuration = ReadMp4Duration(privateVideo);
        Check(afterDuration > TimeSpan.FromSeconds(1.65) && afterDuration < TimeSpan.FromSeconds(2.35),
            $"Trimmed duration must be about 2s, got {afterDuration}");
        Check(!Directory.GetFiles(DataFolder.ScreenshotsFolder, ".trimming-*").Any(),
            "Hidden trimming temp files must not remain after atomic replacement");
    }

    private static void TestScreenshotsWatchedFoldersLoginAndWindowTraits(string? previewDir)
    {
        Localization.SetLanguageOverride("zh-Hans");
        var rootTemp = Path.Combine(Path.GetTempPath(), "encopy-shot-" + Guid.NewGuid().ToString("N"));
        var fakeSysShots = Path.Combine(rootTemp, "RedirectedScreenshots");
        var fakeCaptures = Path.Combine(rootTemp, "Captures");
        var watch1 = Path.Combine(rootTemp, "WatchA");
        var watch2 = Path.Combine(rootTemp, "WatchB");
        var watch3 = Path.Combine(rootTemp, "WatchC");
        var watch4 = Path.Combine(rootTemp, "WatchD");
        foreach (var d in new[] { rootTemp, fakeSysShots, fakeCaptures, watch1, watch2, watch3, watch4 })
        {
            Directory.CreateDirectory(d);
        }

        string tempRunSubKey = @"Software\EnCopyChecksTempRun_" + Guid.NewGuid().ToString("N");
        var createdHwnds = new List<IntPtr>();
        try
        {
            // 1. 动态读取系统已知文件夹 FOLDERID_Screenshots / FOLDERID_Captures（非空根路径）
            var resolvedShots = ScreenshotFolders.GetSystemScreenshotsFolder();
            var resolvedCaptures = ScreenshotFolders.GetSystemCapturesFolder();
            Check(!string.IsNullOrWhiteSpace(resolvedShots) && Path.IsPathRooted(resolvedShots),
                $"SHGetKnownFolderPath(FOLDERID_Screenshots) must return rooted path, got '{resolvedShots}'");
            Check(!string.IsNullOrWhiteSpace(resolvedCaptures) && Path.IsPathRooted(resolvedCaptures),
                $"SHGetKnownFolderPath(FOLDERID_Captures) must return rooted path, got '{resolvedCaptures}'");

            // 2. 尾部完整性校验：半截 PNG 判为未写完，补齐 IEND 后判为完整；JPEG EOI 同样生效
            var samplePng = Path.Combine(rootTemp, "whole-source.png");
            WriteSamplePng(samplePng, 180, 120);
            var fullPngBytes = File.ReadAllBytes(samplePng);
            var partialPng = Path.Combine(fakeSysShots, "Screen 01.png");
            File.WriteAllBytes(partialPng, fullPngBytes[..^6]); // 故意截断末尾 IEND CRC
            Check(!ScreenshotWatcher.IsWholeFile(partialPng, fullPngBytes.Length - 6, null),
                "Truncated PNG missing IEND tail must NOT be treated as whole");
            Check(ScreenshotWatcher.IsWholeFile(samplePng, fullPngBytes.Length, null),
                "Complete PNG with valid 12-byte IEND trailer must be treated as whole");

            var partialJpg = Path.Combine(rootTemp, "cut.jpg");
            File.WriteAllBytes(partialJpg, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x11, 0x22]);
            Check(!ScreenshotWatcher.IsWholeFile(partialJpg, 8, 8), "Truncated JPEG without 0xFFD9 must return false");
            var wholeJpg = Path.Combine(rootTemp, "ok.jpg");
            File.WriteAllBytes(wholeJpg, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x11, 0x22, 0xFF, 0xD9]);
            Check(ScreenshotWatcher.IsWholeFile(wholeJpg, 10, null), "Complete JPEG ending with 0xFFD9 must return true");

            // 3. 双通道协同（系统截图文件夹 + Win+Shift+S 剪贴板，ImagesEnabled=false 但 ScreenshotsEnabled=true）+ 跨编码像素级去重 + 原文件绝不删除
            using var history = new History();
            var line = new Line(history);
            var clipBackend = new FakeClipboardBackend { RequireStaOnWriteImage = true };
            var settings = new AppSettings
            {
                ImagesEnabled = false, // 默认普通复制图片关闭，验证接管截图独立生效
                ScreenshotsEnabled = true,
                CopyEachScreenshot = true
            };

            bool onboardingPending = true;
            using var clipWatcher = new ClipboardWatcher(
                clipBackend,
                history,
                settings,
                onNew: p => line.AddNew(p),
                onAgain: (p, ts) => line.Use(p, ts),
                isOnboardingPending: () => onboardingPending);
            clipWatcher.Start();

            // 首次引导尚未确认前（即使同时开启了 ImagesEnabled 与 ScreenshotsEnabled），绝不抢先记录或接管截图
            settings.ImagesEnabled = true;
            clipBackend.SimulateExternalImage(
                fullPngBytes,
                sourceAppId: @"C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\ScreenClippingHost.exe");
            Check(line.LineItems.Count == 0 && (!Directory.Exists(DataFolder.ScreenshotsFolder) || Directory.GetFiles(DataFolder.ScreenshotsFolder, "*.png").Length == 0),
                "While first-launch onboarding is pending, clipboard screenshots must NOT be ingested even when ImagesEnabled=true");
            settings.ImagesEnabled = false;
            onboardingPending = false;

            // 模拟系统截图目录在启动时尚未创建（Windows 首次截图时才自动新建 Pictures\Screenshots）
            var lazyCreatedShotsDir = Path.Combine(rootTemp, "LazyCreatedScreenshots");
            using var coordinator = new ScreenshotCoordinator(
                settings,
                history,
                clipBackend,
                onNewItem: (p, _) => line.AddNew(p),
                onRepeatedItem: (p, ts) => line.Use(p, ts),
                onExternalFolderChanged: () => line.PruneMissingFromLine(),
                systemScreenshotsOverride: lazyCreatedShotsDir,
                systemCapturesOverride: fakeCaptures);
            coordinator.RefreshWatchers();

            // 启动后系统首次创建目录并先写入半截文件
            Directory.CreateDirectory(lazyCreatedShotsDir);
            partialPng = Path.Combine(lazyCreatedShotsDir, "Screen 01.png");
            File.WriteAllBytes(partialPng, fullPngBytes[..^6]);

            // 半截文件 partialPng 在 lazyCreatedShotsDir 里不应上绳
            coordinator.TriggerImmediateScanForTest();
            Check(line.LineItems.Count == 0, "Half-written screenshot in newly created FOLDERID_Screenshots must wait until whole");

            // 补齐完整字节但模拟截图工具短暂独占锁（FileShare.None）：不得因瞬时读取失败被永久标为已知而丢图
            File.WriteAllBytes(partialPng, fullPngBytes);
            using (var exclusiveLock = new FileStream(partialPng, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                coordinator.TriggerImmediateScanForTest();
                Check(line.LineItems.Count == 0, "Exclusively locked screenshot cannot be copied yet and must remain retryable");
            }

            // 释放独占锁后，走真实异步 FileSystemWatcher/Timer 线程触发（验证 MTA 不会直接调 STA Clipboard 崩溃）
            File.SetLastWriteTimeUtc(partialPng, DateTime.UtcNow.AddSeconds(1));
            var asyncDeadline = DateTime.UtcNow.AddSeconds(3);
            while (line.LineItems.Count == 0 && DateTime.UtcNow < asyncDeadline)
            {
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                    System.Windows.Threading.DispatcherPriority.Background,
                    new Action(() => { }));
                Thread.Sleep(40);
            }
            if (line.LineItems.Count == 0)
            {
                coordinator.TriggerImmediateScanForTest();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                    System.Windows.Threading.DispatcherPriority.Background,
                    new Action(() => { }));
            }
            Check(line.LineItems.Count == 1, $"Whole screenshot after transient lock & lazy dir creation must hang once on rope, got {line.LineItems.Count}");
            var privateCopyPath = line.LineItems[0].FilePath;
            Check(DataFolder.Contains(privateCopyPath) && File.Exists(privateCopyPath) && File.Exists(partialPng),
                "Screenshot must be copied into EnCopy\\Screenshots while keeping original untouched");
            Check(clipBackend.LastWrittenImagePath == privateCopyPath,
                "CopyEachScreenshot=true must copy new screenshot to clipboard on STA thread");

            // 验证旧版字节级 PictureHash ("picture:" + rawBytes) 升级兼容：旧记录再次复制不产生重复副本
            var legacyPngPath = Path.Combine(DataFolder.ScreenshotsFolder, "Legacy 2026-11-26.png");
            var legacySampleSrc = Path.Combine(rootTemp, "legacy-src.png");
            WritePatternPng(legacySampleSrc, 96, 72);
            File.Copy(legacySampleSrc, legacyPngPath, overwrite: true);
            var legacyBytes = File.ReadAllBytes(legacyPngPath);
            history.RecordImage(legacyPngPath, ocrWords: "LEGACY_IMG", pngBytesForHash: legacyBytes, usedAt: DateTime.UtcNow.AddHours(-2));
            using (var rawDb = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DataFolder.HistoryDatabasePath}"))
            {
                rawDb.Open();
                using var cmd = rawDb.CreateCommand();
                var oldPrefix = "picture:"u8.ToArray();
                var oldBuf = new byte[oldPrefix.Length + legacyBytes.Length];
                Buffer.BlockCopy(oldPrefix, 0, oldBuf, 0, oldPrefix.Length);
                Buffer.BlockCopy(legacyBytes, 0, oldBuf, oldPrefix.Length, legacyBytes.Length);
                var oldByteHash = System.Security.Cryptography.SHA256.HashData(oldBuf);
                cmd.CommandText = "UPDATE item SET hash = @h WHERE path LIKE 'Screenshots/Legacy%'";
                cmd.Parameters.AddWithValue("@h", oldByteHash);
                cmd.ExecuteNonQuery();
            }
            Check(string.Equals(history.FindPictureHolding(legacyBytes), legacyPngPath, StringComparison.OrdinalIgnoreCase),
                "Legacy byte-hashed image in History.sqlite must still match FindPictureHolding after upgrade");
            history.Remove(legacyPngPath);
            File.Delete(legacyPngPath);

            // T-104 回归：私有图片吞入的像素哈希只算一次，但重复同图仍合并、不同图像仍分别入库
            var hashProbeAPath = Path.Combine(rootTemp, "hash-probe-a.png");
            WriteSamplePng(hashProbeAPath, 48, 32);
            var hashProbeA = File.ReadAllBytes(hashProbeAPath);
            var ingestA1 = history.IngestPrivateImage(hashProbeA, "HashProbe", ".png", DateTime.UtcNow, appName: null, ttlSeconds: null, twinWindowSeconds: 0);
            var ingestA2 = history.IngestPrivateImage(hashProbeA, "HashProbe", ".png", DateTime.UtcNow.AddSeconds(30), appName: null, ttlSeconds: null, twinWindowSeconds: 0);
            Check(ingestA1 is { IsNewFile: true } && ingestA2 is { IsNewFile: false } &&
                string.Equals(ingestA1.FullPath, ingestA2.FullPath, StringComparison.OrdinalIgnoreCase),
                "Re-ingesting the identical private image must reuse the same stored copy");
            var hashProbeBPath = Path.Combine(rootTemp, "hash-probe-b.png");
            WritePatternPng(hashProbeBPath, 49, 32);
            var ingestB = history.IngestPrivateImage(File.ReadAllBytes(hashProbeBPath), "HashProbe", ".png", DateTime.UtcNow.AddSeconds(60), appName: null, ttlSeconds: null, twinWindowSeconds: 0);
            Check(ingestB is { IsNewFile: true } &&
                !string.Equals(ingestB.FullPath, ingestA1!.FullPath, StringComparison.OrdinalIgnoreCase),
                "A different private image must still ingest as a separate stored copy");
            foreach (var ingested in new[] { ingestA1!.FullPath, ingestB!.FullPath })
            {
                history.Remove(ingested);
                File.Delete(ingested);
            }
            File.Delete(hashProbeAPath);
            File.Delete(hashProbeBPath);
            Check(Directory.GetFiles(DataFolder.ScreenshotsFolder, "HashProbe*.png").Length == 0,
                "Hash probe copies must be cleaned before the dual-channel screenshot count assertion");

            // 同一张截图同时经由 Win+Shift+S（ScreenClippingHost.exe）写入剪贴板，即使 PNG 块字节不同（插入额外元数据块），像素一致也必须合并为同一件不挂双份
            var differentlyEncodedSamePixels = InjectPngTextChunk(fullPngBytes, "Software", "SnippingTool");
            Check(!differentlyEncodedSamePixels.SequenceEqual(fullPngBytes), "Test PNG byte streams must differ while pixels match");
            clipBackend.SimulateExternalImage(
                differentlyEncodedSamePixels,
                sourceAppId: @"C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\ScreenClippingHost.exe");
            Check(line.LineItems.Count == 1 && Directory.GetFiles(DataFolder.ScreenshotsFolder, "*.png").Length == 1,
                "Dual-channel Win+Shift+S clipboard + folder arrival with different PNG encoding must deduplicate to 1 item");

            // 在 EnCopy 中取下该截图：只删 EnCopy 自己文件夹里的副本，系统截图目录里的原文件必须完好无损
            line.PickDefault();
            Check(line.TakeDownPicked(), "TakeDownPicked on private screenshot copy must succeed");
            Check(!File.Exists(privateCopyPath) && File.Exists(partialPng),
                "Taking down screenshot in EnCopy must delete only EnCopy's copy and leave original untouched");

            // 4. 最多 3 个自定义监视文件夹；取下来自自定义文件夹的图片绝不删除原文件
            Check(settings.TryAddWatchedFolder(watch1) &&
                  settings.TryAddWatchedFolder(watch2) &&
                  settings.TryAddWatchedFolder(watch3) &&
                  !settings.TryAddWatchedFolder(watch4) &&
                  settings.NormalizedWatchedFolders.Count == 3,
                "Must allow up to 3 custom watched folders and reject the 4th");
            coordinator.RefreshWatchers();

            var customImg = Path.Combine(watch2, "export-shot.png");
            WriteSamplePng(customImg, 140, 100);
            coordinator.TriggerImmediateScanForTest();
            Check(line.LineItems.Any(n => string.Equals(n.FilePath, customImg, StringComparison.OrdinalIgnoreCase)),
                "New image in custom watched folder must hang on the line");

            // 若随后系统截图产生了与自定义文件夹图片相同像素的截图，必须写入 EnCopy\Screenshots\ 私有副本而非复用外部路径
            var customImgBytes = File.ReadAllBytes(customImg);
            clipBackend.SimulateExternalImage(
                InjectPngTextChunk(customImgBytes, "Source", "SnipAfterExternal"),
                sourceAppId: @"C:\Windows\SystemApps\MicrosoftWindows.Client.CBS_cw5n1h2txyewy\ScreenClippingHost.exe");
            var privateTwin = line.LineItems.FirstOrDefault(n => DataFolder.Contains(n.FilePath));
            Check(privateTwin is not null && File.Exists(privateTwin.FilePath),
                "System screenshot matching an external watched-folder image's pixels must still create a private copy in EnCopy\\Screenshots");
            if (privateTwin is not null)
            {
                line.PickCard(privateTwin);
                line.TakeDownPicked();
            }

            line.PickCard(line.LineItems.First(n => string.Equals(n.FilePath, customImg, StringComparison.OrdinalIgnoreCase)));
            Check(line.TakeDownPicked() && File.Exists(customImg),
                "Taking down an image from a custom watched folder must NEVER delete the original file");

            Check(settings.RemoveWatchedFolder(watch2) && settings.NormalizedWatchedFolders.Count == 2,
                "Removing a custom watched folder must update NormalizedWatchedFolders");

            // 重叠扫描单次认领不变量：同一文件在消费进行中并发触发第二次扫描，绝不重复消费两次
            var overlapDir = Path.Combine(rootTemp, "OverlapWatch");
            Directory.CreateDirectory(overlapDir);
            var overlapMp4 = Path.Combine(overlapDir, "clip.mp4");
            using var enterConsume = new ManualResetEventSlim(false);
            using var allowFinish = new ManualResetEventSlim(false);
            int overlapConsumes = 0;
            using (var overlapWatcher = new ScreenshotWatcher(
                overlapDir,
                acceptRecordings: true,
                tryConsumeFile: _ =>
                {
                    int n = Interlocked.Increment(ref overlapConsumes);
                    if (n == 1)
                    {
                        enterConsume.Set();
                        allowFinish.Wait(TimeSpan.FromSeconds(3));
                    }
                    return true;
                },
                adoptExistingAsBaseline: false))
            {
                File.WriteAllBytes(overlapMp4, [1, 2, 3, 4, 5, 6, 7, 8]);
                overlapWatcher.ScanNow(); // 首次登记大小
                var t1 = Task.Run(() => overlapWatcher.ScanNow()); // 第二次大小稳定判定为 whole，进入消费阻塞
                Check(enterConsume.Wait(TimeSpan.FromSeconds(2)), "First overlapping scan must enter tryConsumeFile");
                var t2 = Task.Run(() => overlapWatcher.ScanNow()); // 并发重叠扫描
                Thread.Sleep(60);
                allowFinish.Set();
                Task.WaitAll([t1, t2], TimeSpan.FromSeconds(3));
            }
            Check(overlapConsumes == 1, $"Overlapping scans must claim and consume a candidate only once, got {overlapConsumes}");

            // 旧版图片哈希迁移不变量：启动瞬间若某张旧图被独占锁住，不得推进 user_version = 2 永久跳过迁移
            var migDir = Path.Combine(rootTemp, "LegacyMigTest");
            Directory.CreateDirectory(migDir);
            var migDbPath = Path.Combine(migDir, "History.sqlite");
            var migImgPath = Path.Combine(migDir, "LockedLegacy.png");
            WritePatternPng(migImgPath, 80, 60);
            var migImgBytes = File.ReadAllBytes(migImgPath);
            using (var seedH = new History(migDbPath))
            {
                seedH.RecordImage(migImgPath, ocrWords: null, pngBytesForHash: migImgBytes);
            }
            using (var rawMig = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={migDbPath}"))
            {
                rawMig.Open();
                using var c = rawMig.CreateCommand();
                c.CommandText = "UPDATE item SET hash = @h; PRAGMA user_version = 0;";
                c.Parameters.AddWithValue("@h", History.LegacyBytePictureHash(migImgBytes));
                c.ExecuteNonQuery();
            }
            using (var migLock = new FileStream(migImgPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                using var lockedOpen = new History(migDbPath);
            }
            long verAfterLocked;
            using (var checkMig = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={migDbPath}"))
            {
                checkMig.Open();
                using var c = checkMig.CreateCommand();
                c.CommandText = "PRAGMA user_version";
                verAfterLocked = Convert.ToInt64(c.ExecuteScalar() ?? 0L);
            }
            Check(verAfterLocked < 2, $"Migration with a locked image must NOT advance user_version to 2, got {verAfterLocked}");
            using (var unlockedOpen = new History(migDbPath))
            {
                var reencodedMig = InjectPngTextChunk(migImgBytes, "Note", "ReencodedAfterUnlock");
                // 临时切 DataFolder 验证或验证 user_version 已升至 2 且数据库内 hash 已升级为像素级哈希
                using var verifyMig = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={migDbPath}");
                verifyMig.Open();
                using var vc = verifyMig.CreateCommand();
                vc.CommandText = "SELECT (SELECT user_version FROM pragma_user_version), hash FROM item LIMIT 1";
                using var vr = vc.ExecuteReader();
                Check(vr.Read() && vr.GetInt64(0) == 2 && ((byte[])vr[1]).AsSpan().SequenceEqual(History.PictureHash(reencodedMig)),
                    "Unlocked retry must advance user_version to 2 and upgrade hash to canonical pixel hash");
            }

            // 首次引导窗口直接关闭（未点击「好」或「暂停记录」）时，不得静默启用截图接管或开机启动项
            var dismissedSettings = new AppSettings { ScreenshotsEnabled = true, RecordingExplained = false };
            bool? loginAppliedOnDismiss = null;
            var obWin = new OnboardingWindow(
                LineTheme.Paper,
                onCompleted: (_, login) => loginAppliedOnDismiss = login,
                onScreenshotsChosen: enabled => dismissedSettings.ScreenshotsEnabled = enabled);
            obWin.Closed += (_, _) =>
            {
                if (!obWin.ConfirmedByButton)
                {
                    OnboardingWindow.ApplyDismissedWithoutAnswer(dismissedSettings, login => loginAppliedOnDismiss = login);
                }
            };
            _ = new System.Windows.Interop.WindowInteropHelper(obWin).EnsureHandle();
            obWin.Close();
            Check(!obWin.ConfirmedByButton &&
                  dismissedSettings.RecordingExplained &&
                  !dismissedSettings.ScreenshotsEnabled &&
                  loginAppliedOnDismiss == false,
                "Closing OnboardingWindow without clicking a button must disable screenshot takeover and login item");

            // 5. 「登录时打开」真实 HKCU 隔离测试子键读写验证：日常版 EnCopy 与开发版 EnCopy Dev 互不覆盖
            LaunchAtLogin.SetEnabledForEdition(tempRunSubKey, "EnCopy", @"C:\Daily\EnCopy.exe", enabled: true);
            LaunchAtLogin.SetEnabledForEdition(tempRunSubKey, "EnCopy Dev", @"D:\Dev\EnCopy Dev.exe", enabled: true);
            Check(LaunchAtLogin.IsEnabledForEdition(tempRunSubKey, "EnCopy") &&
                  LaunchAtLogin.IsEnabledForEdition(tempRunSubKey, "EnCopy Dev"),
                "Both daily and dev Run registry entries must coexist independently");
            LaunchAtLogin.SetEnabledForEdition(tempRunSubKey, "EnCopy Dev", @"D:\Dev\EnCopy Dev.exe", enabled: false);
            Check(LaunchAtLogin.IsEnabledForEdition(tempRunSubKey, "EnCopy") &&
                  !LaunchAtLogin.IsEnabledForEdition(tempRunSubKey, "EnCopy Dev"),
                "Disabling dev login item must NOT remove or overwrite daily EnCopy login item");

            // 6. ForegroundAppTracker 通用窗口特征过滤（tool window / 不激活 / 不在任务栏显示），不靠硬编码 Dock_64.exe 进程名
            const string storeNotepadPath = @"C:\Program Files\WindowsApps\Microsoft.WindowsNotepad_11.2609.11.0_x64__8wekyb3d8bbwe\Notepad\Notepad.exe";
            const string unknownDockExe = @"C:\Program Files\AnyVendorDock\OrbitDock.exe";

            var normalAppHwnd = CreateTestTopWindow(
                style: 0x10CF0000u, // WS_VISIBLE | WS_OVERLAPPEDWINDOW
                exStyle: 0x00000000u,
                owner: IntPtr.Zero);
            createdHwnds.Add(normalAppHwnd);

            // 证明不再按 Dock_64.exe 硬编码名字排除：若某正常任务栏窗口名叫 Dock_64.exe 也会被正常记录
            var nonHardcodedTracker = new ForegroundAppTracker();
            nonHardcodedTracker.ObserveWindow(normalAppHwnd, @"C:\Apps\Dock_64.exe", pidOverrideForTest: 4100);
            Check(string.Equals(nonHardcodedTracker.LastExternalApp, @"C:\Apps\Dock_64.exe", StringComparison.OrdinalIgnoreCase),
                "ForegroundAppTracker must filter by window traits, not hardcoded Dock_64.exe process name");

            var tracker = new ForegroundAppTracker();
            tracker.ObserveWindow(normalAppHwnd, storeNotepadPath, pidOverrideForTest: 4200);
            Check(tracker.LastExternalApp == storeNotepadPath, "Normal taskbar app window must be recorded");

            // 通用 Dock 窗口形态 ①：WS_EX_TOOLWINDOW (0x00000080)
            var toolDockHwnd = CreateTestTopWindow(0x90000000u, 0x00000080u, IntPtr.Zero); // WS_POPUP | WS_VISIBLE + WS_EX_TOOLWINDOW
            createdHwnds.Add(toolDockHwnd);
            tracker.ObserveWindow(toolDockHwnd, unknownDockExe, pidOverrideForTest: 4301);

            // 通用 Dock 窗口形态 ②：WS_EX_NOACTIVATE (0x08000000)
            var noActivateDockHwnd = CreateTestTopWindow(0x90000000u, 0x08000000u, IntPtr.Zero); // WS_POPUP | WS_VISIBLE + WS_EX_NOACTIVATE
            createdHwnds.Add(noActivateDockHwnd);
            tracker.ObserveWindow(noActivateDockHwnd, unknownDockExe, pidOverrideForTest: 4302);

            // 通用 Dock 窗口形态 ③：有隐藏 Owner 且无 WS_EX_APPWINDOW（经典第三方 Dock 隐藏任务栏图标手法）
            var hiddenOwner = CreateTestTopWindow(0x80000000u, 0x00000000u, IntPtr.Zero); // 不可见 WS_POPUP Owner
            createdHwnds.Add(hiddenOwner);
            var ownedDockHwnd = CreateTestTopWindow(0x90000000u, 0x00000008u, hiddenOwner); // 可见置顶 Owned Popup，无 WS_EX_APPWINDOW
            createdHwnds.Add(ownedDockHwnd);
            tracker.ObserveWindow(ownedDockHwnd, unknownDockExe, pidOverrideForTest: 4303);

            // 通用 Dock 窗口形态 ④：无边框纯 WS_POPUP 条形窗口且无 WS_EX_APPWINDOW（不在任务栏显示）
            var popupStripDockHwnd = CreateTestTopWindow(0x90000000u, 0x00000008u, IntPtr.Zero);
            createdHwnds.Add(popupStripDockHwnd);
            tracker.ObserveWindow(popupStripDockHwnd, unknownDockExe, pidOverrideForTest: 4304);

            Check(string.Equals(tracker.LastExternalApp, storeNotepadPath, StringComparison.OrdinalIgnoreCase),
                $"All 4 generic Dock windows must be filtered by window traits and preserve Notepad, got '{tracker.LastExternalApp}'");

            // 7. 设置「截图」页（含「同时监视文件夹」列表）离屏渲染落盘
            var outDir = previewDir ?? Path.Combine(FindRepoRoot(), "evidence", "T-063");
            Directory.CreateDirectory(outDir);
            var settingsWin = new SettingsWindow(
                settings,
                line,
                new SettingsCallbacks(() => { }, a => a(), () => { }, () => { }, () => { }));
            settingsWin.SelectTab(3);
            settingsWin.RenderOffscreen(610, 680);
            SaveVisualPng(settingsWin, 610, 680, Path.Combine(outDir, "00-offscreen-settings-screenshots.png"));
            Check(VisualContainsText(settingsWin, "WatchA") && VisualContainsText(settingsWin, "WatchC"),
                "Settings Screenshots tab must render custom watched folders list");
            settingsWin.Close();
        }
        finally
        {
            foreach (var h in createdHwnds)
            {
                if (h != IntPtr.Zero) DestroyWindow(h);
            }
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(tempRunSubKey, throwOnMissingSubKey: false);
            Localization.SetLanguageOverride(null);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(rootTemp, recursive: true);
        }
    }

    private static IntPtr CreateTestTopWindow(uint style, uint exStyle, IntPtr owner) =>
        CreateWindowExW(exStyle, "STATIC", "EnCopyTraitProbe", style, -32000, -32000, 120, 40, owner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    private static byte[] InjectPngTextChunk(byte[] pngBytes, string keyword, string text)
    {
        // 在 PNG IHDR (前 33 字节) 之后插入合法的 tEXt 辅助块，使文件字节不同但解码像素完全一致
        var keyBytes = Encoding.ASCII.GetBytes(keyword);
        var valBytes = Encoding.ASCII.GetBytes(text);
        var data = new byte[keyBytes.Length + 1 + valBytes.Length];
        Buffer.BlockCopy(keyBytes, 0, data, 0, keyBytes.Length);
        data[keyBytes.Length] = 0;
        Buffer.BlockCopy(valBytes, 0, data, keyBytes.Length + 1, valBytes.Length);

        var typeBytes = "tEXt"u8.ToArray();
        uint crc = ComputePngCrc32(typeBytes, data);

        using var ms = new MemoryStream();
        ms.Write(pngBytes, 0, 33); // 8B signature + 25B IHDR chunk
        WriteBigEndianUInt32(ms, (uint)data.Length);
        ms.Write(typeBytes, 0, 4);
        ms.Write(data, 0, data.Length);
        WriteBigEndianUInt32(ms, crc);
        ms.Write(pngBytes, 33, pngBytes.Length - 33);
        return ms.ToArray();
    }

    private static void WriteBigEndianUInt32(Stream s, uint val)
    {
        s.WriteByte((byte)(val >> 24));
        s.WriteByte((byte)(val >> 16));
        s.WriteByte((byte)(val >> 8));
        s.WriteByte((byte)val);
    }

    private static uint ComputePngCrc32(byte[] typeBytes, byte[] data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in typeBytes) crc = StepCrc32(crc, b);
        foreach (byte b in data) crc = StepCrc32(crc, b);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint StepCrc32(uint crc, byte b)
    {
        crc ^= b;
        for (int k = 0; k < 8; k++)
        {
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
        }
        return crc;
    }

    private static IEnumerable<DependencyObject> FindVisualDescendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is not DependencyObject dep) continue;
            yield return dep;
            foreach (var nested in FindVisualDescendants(dep)) yield return nested;
        }
    }

    private static int CountVisualText(DependencyObject root, string substring)
    {
        int count = root is TextBlock tb && tb.Text is not null && tb.Text.Contains(substring, StringComparison.Ordinal) ? 1 : 0;
        int children = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < children; i++)
        {
            count += CountVisualText(VisualTreeHelper.GetChild(root, i), substring);
        }
        if (children == 0)
        {
            if (root is ContentControl cc && cc.Content is DependencyObject contentObj)
            {
                count += CountVisualText(contentObj, substring);
            }
            if (root is Decorator dec && dec.Child is DependencyObject decChild)
            {
                count += CountVisualText(decChild, substring);
            }
        }
        return count;
    }

    private static bool VisualContainsText(DependencyObject root, string substring)
    {
        if (root is TextBlock tb && tb.Text is not null && tb.Text.Contains(substring, StringComparison.Ordinal))
        {
            return true;
        }
        int children = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < children; i++)
        {
            if (VisualContainsText(VisualTreeHelper.GetChild(root, i), substring))
            {
                return true;
            }
        }
        if (children == 0)
        {
            if (root is ContentControl cc && cc.Content is DependencyObject contentObj && VisualContainsText(contentObj, substring))
            {
                return true;
            }
            if (root is Decorator dec && dec.Child is DependencyObject decChild && VisualContainsText(decChild, substring))
            {
                return true;
            }
        }
        return false;
    }

    private static void WriteTextBannerPng(string path, string line1, string line2, int width = 760, int height = 260)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, new Pen(Brushes.Black, 2), new Rect(0, 0, width, height));
            var typeface = new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            var ft1 = new FormattedText(
                line1,
                System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                typeface,
                44,
                Brushes.Black,
                1.0);
            var ft2 = new FormattedText(
                line2,
                System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                typeface,
                38,
                Brushes.Black,
                1.0);
            dc.DrawText(ft1, new Point(36, 48));
            dc.DrawText(ft2, new Point(36, 136));
        }

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void WritePatternPng(string path, int width, int height)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        int stride = width * 4;
        var pixels = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                uint h = (uint)(x * 374761393u + y * 668265263u);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                int o = y * stride + x * 4;
                pixels[o] = (byte)(h & 0xFF);
                pixels[o + 1] = (byte)((h >> 8) & 0xFF);
                pixels[o + 2] = (byte)((h >> 16) & 0xFF);
                pixels[o + 3] = 255;
            }
        }
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void SaveVisualPng(Window win, int width, int height, string outputPath)
    {
        if (win.Content is not FrameworkElement root) return;
        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(outputPath);
        enc.Save(fs);
    }

    private static void TestWhatsNewUpdateWindowAndFrequency(string? previewDir)
    {
        Localization.SetLanguageOverride("en");
        var fresh = new AppSettings();
        Check(WhatsNew.OnLaunch("0.4.4", fresh) is null,
            "A first install shows no what's-new window");
        Check(fresh.WhatsNewSeenVersion == "0.4.4",
            $"A first install still records the current version (got '{fresh.WhatsNewSeenVersion}')");
        Check(WhatsNew.OnLaunch("0.4.4", fresh) is null,
            "The same version does not show what's-new a second time");

        var legacy = new AppSettings { RecordingExplained = true };
        var news = WhatsNew.OnLaunch("0.4.4", legacy);
        Check(news is not null && news.Theme == LineTheme.Christmas && news.Points.Count == 2,
            "A welcomed user with no recorded version is treated as updating to 0.4.4 and gets the Christmas entry");
        Check(legacy.WhatsNewSeenVersion == "0.4.4", "Updating user records the version that was just shown");
        Check(WhatsNew.OnLaunch("0.4.4", legacy) is null, "The update entry is shown only once");

        var skip = new AppSettings { RecordingExplained = true, WhatsNewSeenVersion = "0.4.2" };
        Check(WhatsNew.OnLaunch("0.4.4", skip) is not null, "Skipping versions still shows the new version's entry");

        var downgrade = new AppSettings { RecordingExplained = true, WhatsNewSeenVersion = "0.4.5" };
        Check(WhatsNew.OnLaunch("0.4.4", downgrade) is null, "Going back to an older version shows nothing");
        Check(downgrade.WhatsNewSeenVersion == "0.4.4", "Even a downgrade records the version actually launched");

        var unwritten = new AppSettings { RecordingExplained = true, WhatsNewSeenVersion = "0.4.4" };
        Check(WhatsNew.OnLaunch("0.4.9", unwritten) is null,
            "A version with no written entry shows nothing");
        Check(unwritten.WhatsNewSeenVersion == "0.4.9",
            "A version with no written entry still records that it launched");

        Check(WindowsUpdater.CheckEvery == TimeSpan.FromHours(1),
            "Update checks are once at launch plus once every hour");

        Check(WhatsNew.Entries["0.4.5"].Points.Count == 4,
            "Windows 0.4.5 has one written what's-new entry covering all four new features");
        Check(WhatsNew.Entries["0.4.5"].Points.Any(point => point.Contains("basket", StringComparison.OrdinalIgnoreCase) && point.Contains("rope head", StringComparison.OrdinalIgnoreCase)),
            "The 0.4.5 entry explains sliding on into the basket and using a basket card");

        var prior = new AppSettings { WhatsNewSeenVersion = "0.5.0" };
        Check(WhatsNew.OnLaunch("0.5.1", new AppSettings()) is null &&
              WhatsNew.OnLaunch("0.5.1", prior)?.ShowPreview == true &&
              WhatsNew.OnLaunch("0.5.1", prior) is null, "The preview tour is an upgrade-only, one-time window");
        Check(WhatsNew.OnLaunch("0.5.0", new AppSettings()) is null, "Fresh installs skip the speed comparison");
        var returning = new AppSettings { WhatsNewSeenVersion = "0.4.5" };
        var speed = WhatsNew.OnLaunch("0.5.0", returning);
        Check(speed is not null, "Upgrading from 0.4.5 offers the 0.5.0 performance comparison");
        Check(WhatsNew.OnLaunch("0.5.0", returning) is null, "The speed comparison shows once");
        Check(WhatsNew.OnLaunch("0.5.0", new AppSettings { WhatsNewSeenVersion = "0.6.0" }) is null,
            "A downgrade does not show the speed comparison");
        foreach (var language in new[] { "zh-Hans", "en" })
        {
            Localization.SetLanguageOverride(language);
            var tour = new WhatsNewWindow(WhatsNew.Entries["0.5.1"], "0.5.1", LineTheme.Paper, _ => { });
            tour.RenderOffscreen(420, 400);
            Check(VisualContainsText(tour, "Lake.png") && VisualContainsText(tour, "Dusk.png") &&
                  VisualContainsText(tour, language == "en" ? "Switch files" : "切换文件"),
                  "The preview tour shows both samples and file keys in the selected language");
            if (previewDir is not null) SaveVisualPng(tour, 420, 400, Path.Combine(previewDir, $"tour-{language}.png"));
            tour.Close();
            var window = new WhatsNewWindow(WhatsNew.Entries["0.5.0"], "0.5.0", LineTheme.Paper, _ => { });
            window.RenderOffscreen(420, 360);
            Check(VisualContainsText(window, "72 ms") && VisualContainsText(window, "40 ms") &&
                VisualContainsText(window, "1007 ms") && VisualContainsText(window, "601 ms"),
                "Windows timings for search and cleanup preview are visible");
            Check(VisualContainsText(window, "−45%") && VisualContainsText(window, "−40%"),
                "Reductions use the unrounded medians for both operations");
            Check(VisualContainsText(window, language == "en" ? "Paged search" : "分页搜索") &&
                VisualContainsText(window, "200"), "Search timings identify the limited page of results");
            Check(VisualContainsText(window, language == "en" ? "Cleanup preview" : "清理预览"),
                "Preview timings are labeled in the selected language");
            if (previewDir is not null) SaveVisualPng(window, 420, 360, Path.Combine(previewDir, $"speed-{language}.png"));
            window.Close();
        }

        var entry = WhatsNew.Entries["0.4.4"];
        LineTheme? chosen = null;
        var win = new WhatsNewWindow(entry, "0.4.4", LineTheme.Paper, theme => chosen = theme);
        win.RenderOffscreen(420, 360);
        if (previewDir is not null) SaveVisualPng(win, 420, 360, Path.Combine(previewDir, "00-offscreen-whats-new.png"));
        Check(VisualContainsText(win, "New seasonal theme") && VisualContainsText(win, "file copied in Explorer"),
            "What's-new window renders both written points");
        Check(VisualContainsText(win, Localization.L("Got It")),
            "What's-new window has the Got It button");
        var useTitle = Localization.Format("Use {0}", ThemePalette.ThemeTitle(LineTheme.Christmas));
        var useButton = FindVisualChildren<Button>(win).FirstOrDefault(b => string.Equals(b.Content as string, useTitle, StringComparison.Ordinal));
        Check(useButton is not null, "Theme entry offers the Use this theme button when another theme is active");
        useButton!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Check(chosen == LineTheme.Christmas, "Use this theme invokes the theme callback");
        win.Close();

        var already = new WhatsNewWindow(entry, "0.4.4", LineTheme.Christmas, _ => { });
        already.RenderOffscreen(420, 360);
        Check(!VisualContainsText(already, useTitle),
            "Already using the entry theme hides the Use this theme button");
        already.Close();
    }

    private static void TestWindowsUpdaterReleaseSignatureAndReplacement()
    {
        Check(WindowsUpdater.IsNewer("0.10.0", "0.9.9"), "0.10 must be newer than 0.9");
        Check(WindowsUpdater.IsNewer("v0.4.4", "0.4"), "leading v and missing patch compare correctly");
        Check(!WindowsUpdater.IsNewer("0.4.4", "0.4.4"), "same version is not newer");
        Check(WindowsUpdater.CheckEvery == TimeSpan.FromHours(1), "automatic checks must run once an hour after the launch check");
        Check(!new AppSettings().AutoUpdate, "automatic update must default off");
        Check(!WindowsUpdater.IsOffered, "development copy must not check for updates");

        string feed = """
[
  {"tag_name":"v9.9.9","draft":false,"prerelease":false,"body":"mac only","assets":[{"name":"EnCopy.dmg","browser_download_url":"https://example.test/mac.dmg"}]},
  {"tag_name":"v0.5.0","draft":true,"prerelease":false,"body":"draft","assets":[{"name":"EnCopy-windows-x64-0.5.0.zip","browser_download_url":"https://example.test/draft.zip"}]},
  {"tag_name":"v0.4.7","draft":false,"assets":[{"name":"EnCopy-windows-x64.zip","browser_download_url":"https://example.test/old.zip"}]},
  {"tag_name":"v0.4.6","draft":false,"assets":[{"name":"EnCopy-windows-x64-0.4.5.zip","browser_download_url":"https://example.test/mismatch.zip"}]},
  {"tag_name":"v0.4.5","draft":false,"prerelease":true,"body":"# What's new\n**First** Windows thing.\n\n## Install\nsteps\n---\nEnglish","assets":[{"name":"EnCopy-windows-x64-0.4.5.zip","browser_download_url":"https://example.test/win.zip"}]}
]
""";
        var rel = WindowsUpdater.ParseReleaseList(feed);
        Check(rel is not null, "must skip mac-only and draft releases and accept a prerelease carrying the Windows asset");
        Check(rel!.Version == "0.4.5" && rel.Prerelease && rel.DownloadUrl.EndsWith("win.zip", StringComparison.Ordinal), "wrong release or asset selected");
        Check(WindowsUpdater.WhatsNew(rel.Notes) == "First Windows thing.", "whats-new extraction must stop before install steps and strip markdown");
        Check(WindowsUpdater.ParseReleaseList("[]") is null, "empty release list has no Windows update");

        string caseDir = DataFolder.Root;
        string zipDir = Path.Combine(caseDir, "zipsrc");
        Directory.CreateDirectory(zipDir);
        File.WriteAllText(Path.Combine(zipDir, "not-encopy.txt"), "x");
        string zipPath = Path.Combine(caseDir, "bad.zip");
        if (File.Exists(zipPath)) File.Delete(zipPath);
        System.IO.Compression.ZipFile.CreateFromDirectory(zipDir, zipPath);
        bool missingRejected = false;
        var programs = Path.Combine(caseDir, "User's [programs]");
        try
        {
            using var invalid = File.OpenRead(zipPath);
            WindowsUpdater.InstallPackage(invalid, programs, "not-used", "0.0.1", "1.0.0");
        }
        catch (InvalidOperationException) { missingRejected = true; }
        Check(missingRejected && !Directory.EnumerateFileSystemEntries(programs).Any(),
            "A zip without EnCopy.exe is rejected without leaving an install or staging directory");

        string? processPath = Environment.ProcessPath;
        Check(processPath is not null && File.Exists(processPath), "test process path missing");
        string unsignedCurrent = Path.Combine(caseDir, "current.exe");
        string stagedDir = Path.Combine(caseDir, "signed-staged");
        Directory.CreateDirectory(stagedDir);
        string signedNew = Path.Combine(stagedDir, "EnCopy.exe");
        File.Copy(processPath!, unsignedCurrent, overwrite: true);
        File.Copy(processPath!, signedNew, overwrite: true);
        var unsignedInspect = Authenticode.Inspect(unsignedCurrent);
        Check(!unsignedInspect.IsCryptographicallyValid, "unsigned test executable must not count as validly signed");

        string signCommand = "$cert = Get-ChildItem Cert:\\CurrentUser\\My | Where-Object Subject -eq 'CN=EnCopy Local Update Signing' | Select-Object -First 1; " +
            "if ($null -eq $cert) { exit 44 }; " +
            "$sig = Set-AuthenticodeSignature -FilePath '" + signedNew.Replace("'", "''") + "' -Certificate $cert -HashAlgorithm SHA256; " +
            "if ($sig.Status -eq 'NotSigned') { exit 45 }";
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + signCommand.Replace("\"", "\\\"") + "\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        var proc = Process.Start(psi)!;
        proc.WaitForExit(30000);
        Check(proc.ExitCode == 0, "fixed signing certificate must be available and sign the fixture");
        var signedInspect = Authenticode.Inspect(signedNew);
        Check(signedInspect.IsCryptographicallyValid && signedInspect.PublicKeyFingerprint.Length == 64, $"signed fixture must verify and expose a SHA-256 public key fingerprint (status=0x{signedInspect.TrustStatus:X8}, fp={signedInspect.PublicKeyFingerprint})");

        string signedCurrent = Path.Combine(caseDir, "signed-current.exe");
        File.Copy(processPath!, signedCurrent, overwrite: true);
        signCommand = signCommand.Replace(signedNew.Replace("'", "''"), signedCurrent.Replace("'", "''"));
        var psiCurrent = new ProcessStartInfo { FileName = "powershell.exe", UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        psiCurrent.ArgumentList.Add("-NoProfile");
        psiCurrent.ArgumentList.Add("-ExecutionPolicy");
        psiCurrent.ArgumentList.Add("Bypass");
        psiCurrent.ArgumentList.Add("-Command");
        psiCurrent.ArgumentList.Add(signCommand);
        proc = Process.Start(psiCurrent)!;
        proc.WaitForExit(30000);
        Check(proc.ExitCode == 0, "fixture current executable must sign too");
        WindowsUpdater.VerifyPackage(stagedDir, signedCurrent, "0.0.1");

        var packageVersion = WindowsUpdater.NormalizeVersion(FileVersionInfo.GetVersionInfo(signedNew).ProductVersion!);
        var oldFolder = Path.Combine(programs, "EnCopy-0.0.1");
        Directory.CreateDirectory(Path.Combine(oldFolder, "personal"));
        var original = Path.Combine(oldFolder, "EnCopy.exe");
        File.Copy(signedCurrent, original);
        string[] unowned = ["letter.txt", Path.Combine("personal", "item.txt"), "user.txt", ".update-write-test"];
        foreach (var file in unowned) File.WriteAllText(Path.Combine(oldFolder, file), "keep " + file);
        foreach (var file in new[] { "hostfxr.dll", "coreclr.dll", "EnCopy.dll", "EnCopy.runtimeconfig.json", "user.txt" })
            File.WriteAllText(Path.Combine(stagedDir, file), "packaged");
        using var package = new MemoryStream();
        System.IO.Compression.ZipFile.CreateFromDirectory(stagedDir, package);
        package.Position = 0;
        var installed = WindowsUpdater.InstallPackage(package, programs, original, "0.0.1", packageVersion);
        var destination = Path.GetDirectoryName(installed)!;
        Check(destination == Path.Combine(programs, "EnCopy-" + packageVersion) &&
              File.Exists(installed) && File.Exists(Path.Combine(destination, "hostfxr.dll")) &&
              File.Exists(Path.Combine(destination, "coreclr.dll")) && File.Exists(original) &&
              unowned.All(file => File.ReadAllText(Path.Combine(oldFolder, file)) == "keep " + file),
            "Publishing a complete self-contained app keeps the previous executable, nested files, probe and collisions intact");
        Check(!WindowsUpdater.CanAutoInstall(programs, packageVersion),
            "An occupied version must not be downloaded again automatically");
        string marker = Path.Combine(destination, "user.txt");
        File.WriteAllText(marker, "do not replace");
        bool conflict = false;
        try
        {
            package.Position = 0;
            WindowsUpdater.InstallPackage(package, programs, original, "0.0.1", packageVersion);
        }
        catch (IOException) { conflict = true; }
        Check(conflict && File.ReadAllText(marker) == "do not replace" && File.Exists(original),
            "An occupied destination is never merged, removed, or overwritten");
        bool mismatched = false;
        try
        {
            package.Position = 0;
            WindowsUpdater.InstallPackage(package, programs, original, "0.0.1", "42.0.0");
        }
        catch (InvalidOperationException) { mismatched = true; }
        Check(mismatched && Directory.EnumerateFileSystemEntries(programs).Count() == 2,
            "A signed package with the wrong version leaves only the two original directories");
        File.Move(installed, installed + ".quarantined");
        Check(!WindowsUpdater.StartInstalled(installed) && File.Exists(original) &&
              File.ReadAllText(Directory.GetFiles(programs, "user.txt", SearchOption.AllDirectories)
                  .Single(path => path.Contains(".failed-"))) == "do not replace",
            "Failed startup preserves the previous copy and every file in the failed candidate");
        Check(!WindowsUpdater.CanAutoInstall(programs, packageVersion) &&
              WindowsUpdater.CanAutoInstall(programs, "42.0.0"),
            "A failed launch suppresses only that version on subsequent automatic checks");
        package.Position = 0;
        Check(WindowsUpdater.InstallPackage(package, programs, original, "0.0.1", packageVersion) == installed &&
              File.Exists(installed), "The same version can be retried after launch failure");

        bool unsignedCurrentRejected = false;
        try { WindowsUpdater.VerifyPackage(stagedDir, unsignedCurrent, "0.0.1"); }
        catch (InvalidOperationException) { unsignedCurrentRejected = true; }
        Check(unsignedCurrentRejected, "an unsigned running copy must refuse replacement");

        string unsignedStaged = Path.Combine(caseDir, "unsigned-staged");
        Directory.CreateDirectory(unsignedStaged);
        File.Copy(processPath!, Path.Combine(unsignedStaged, "EnCopy.exe"), overwrite: true);
        bool unsignedDownloadRejected = false;
        try { WindowsUpdater.VerifyPackage(unsignedStaged, signedCurrent, "0.0.1"); }
        catch (InvalidOperationException) { unsignedDownloadRejected = true; }
        Check(unsignedDownloadRejected, "an unsigned downloaded package must be rejected");

        byte tamper = File.ReadAllBytes(signedNew)[0] == 0 ? (byte)1 : (byte)0;
        File.WriteAllBytes(signedNew, File.ReadAllBytes(signedNew).Select((b, i) => i == 0 ? tamper : b).ToArray());
        Check(!Authenticode.Inspect(signedNew).IsCryptographicallyValid, "tampering after signing must invalidate Authenticode");
    }

    private static void TestInstallScriptIsolated()
    {
        var repoRoot = FindRepoRoot();
        var installScript = Path.Combine(repoRoot, "windows", "scripts", "install.ps1");
        Check(File.Exists(installScript), $"install.ps1 exists at {installScript}");

        var targetDir = Path.Combine(DataFolder.Root, "Programs", "EnCopy");
        var psi = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-ExecutionPolicy Bypass -File \"{installScript}\" -TargetDir \"{targetDir}\" -NoLaunch",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start powershell for install.ps1 check");
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        Check(proc.ExitCode == 0, $"install.ps1 exited with {proc.ExitCode}: {stderr}\n{stdout}");
        var mixed = Path.Combine(targetDir, "not part of EnCopy.txt");
        File.WriteAllText(mixed, "still here");
        using (var repeat = Process.Start(psi) ?? throw new InvalidOperationException("Could not repeat install"))
        {
            _ = repeat.StandardOutput.ReadToEnd();
            _ = repeat.StandardError.ReadToEnd();
            repeat.WaitForExit();
            Check(repeat.ExitCode != 0 && File.ReadAllText(mixed) == "still here",
                "The local installer refuses an existing folder without erasing its contents");
        }
        var installedExe = Path.Combine(targetDir, "EnCopy.exe");
        Check(File.Exists(installedExe), "Daily EnCopy.exe installed into isolated target dir");
        var certJsonPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EnCopySigning", "certificate.json");
        using var certJson = JsonDocument.Parse(File.ReadAllText(certJsonPath));
        var expectedThumbprint = certJson.RootElement.GetProperty("Thumbprint").GetString();
        var sigPsi = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -Command \"(Get-AuthenticodeSignature -FilePath '{installedExe}').SignerCertificate.Thumbprint\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var sigProc = Process.Start(sigPsi) ?? throw new InvalidOperationException("Failed to inspect installed exe signature");
        var actualThumbprint = sigProc.StandardOutput.ReadToEnd().Trim();
        sigProc.WaitForExit();
        Check(sigProc.ExitCode == 0 && string.Equals(actualThumbprint, expectedThumbprint, StringComparison.OrdinalIgnoreCase),
            $"Installed daily exe is signed by the fixed local update certificate (expected {expectedThumbprint}, got {actualThumbprint})");
        Check(stdout.Contains("Verified installed signer", StringComparison.Ordinal),
            "install.ps1 verifies the copied exe signer before reporting success");
        Check(File.Exists(Path.Combine(targetDir, "hostfxr.dll")) && File.Exists(Path.Combine(targetDir, "coreclr.dll")),
            "installed daily copy carries the .NET runtime next to the app");
        using var runtimeConfig = JsonDocument.Parse(File.ReadAllText(Path.Combine(targetDir, "EnCopy.runtimeconfig.json")));
        Check(runtimeConfig.RootElement.GetProperty("runtimeOptions").TryGetProperty("includedFrameworks", out _),
            "installed runtimeconfig must use includedFrameworks for the self-contained runtime");
        Check(!Directory.Exists(Path.Combine(repoRoot, "windows", "build", "EnCopy")),
            "install.ps1 cleans temporary windows/build/EnCopy after copying");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "windows", "scripts", "install.ps1")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repository root from check test base directory.");
    }

    private static RenderTargetBitmap RenderVisualToBitmap(UIElement root, int width, int height)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        return bitmap;
    }

    private static TimeSpan ReadMp4Duration(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var needle = "mvhd"u8.ToArray();
        for (int i = 0; i <= bytes.Length - needle.Length - 24; i++)
        {
            if (bytes[i] != needle[0] || bytes[i + 1] != needle[1] || bytes[i + 2] != needle[2] || bytes[i + 3] != needle[3]) continue;
            int version = bytes[i + 4];
            if (version == 0)
            {
                uint timescale = ReadBE32(bytes, i + 16);
                uint duration = ReadBE32(bytes, i + 20);
                if (timescale > 0) return TimeSpan.FromSeconds(duration / (double)timescale);
            }
            else if (version == 1)
            {
                uint timescale = ReadBE32(bytes, i + 24);
                ulong duration = ReadBE64(bytes, i + 28);
                if (timescale > 0) return TimeSpan.FromSeconds(duration / (double)timescale);
            }
        }
        throw new InvalidOperationException("No readable mvhd duration in MP4 fixture");

        static uint ReadBE32(byte[] b, int at) =>
            ((uint)b[at] << 24) | ((uint)b[at + 1] << 16) | ((uint)b[at + 2] << 8) | b[at + 3];
        static ulong ReadBE64(byte[] b, int at) =>
            ((ulong)ReadBE32(b, at) << 32) | ReadBE32(b, at + 4);
    }

    private static BitmapSource CreateSolidBitmap(int width, int height, byte a, byte r, byte g, byte b)
    {
        int stride = width * 4;
        var pixels = new byte[stride * height];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = b; pixels[i + 1] = g; pixels[i + 2] = r; pixels[i + 3] = a;
        }
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bmp.Freeze();
        return bmp;
    }

    private static void WriteBitmapPng(string path, BitmapSource bmp)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void WriteBitmapJpeg(string path, BitmapSource bmp)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var enc = new JpegBitmapEncoder { QualityLevel = 90 };
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static byte[] BitmapBytes(BitmapSource bmp)
    {
        int stride = bmp.PixelWidth * 4;
        var pixels = new byte[stride * bmp.PixelHeight];
        bmp.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    private static bool BytesEqual(byte[] a, byte[] b) => a.SequenceEqual(b);
    private static int MarkupShapeCountForTest(IReadOnlyList<MarkupShape> shapes) => shapes.Select(x => x.Kind).Distinct().Count();

    private static byte[] SampleBgra(BitmapSource bmp, int x, int y)
    {
        var px = new byte[4];
        bmp.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
        return px;
    }

    private static void SavePng(BitmapSource bmp, string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    private static void WriteSamplePng(string path, int width, int height)
    {
        int stride = width * 4;
        var pixels = new byte[height * stride];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int idx = y * stride + x * 4;
                pixels[idx + 0] = (byte)(80 + x * 120 / width);
                pixels[idx + 1] = (byte)(120 + y * 100 / height);
                pixels[idx + 2] = 210;
                pixels[idx + 3] = 255;
            }
        }
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        SavePng(bmp, path);
    }

    private static string? PreviewDirArg(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--render-preview-dir", StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }

    private sealed class FakeClipboardBackend : IClipboardBackend
    {
        private readonly Queue<ClipboardSnapshot> _queue = new();
        private ClipboardSnapshot? _current;
        private int _nullReadsRemaining;
        public event EventHandler? Changed;
        public uint SequenceNumber { get; private set; }
        public bool IsListening { get; private set; }
        public string? LastWrittenImagePath { get; private set; }

        public void SimulateExternalImage(byte[] pngBytes, string? sourceAppId = null)
        {
            uint nextSeq = SequenceNumber + 1;
            Push(new ClipboardSnapshot(
                nextSeq,
                ContainsSelfCopy: false,
                ContainsFiles: false,
                IsPrivacyBlocked: false,
                Text: null,
                RtfBytes: null,
                CopiedPaths: null,
                PngBytes: pngBytes,
                SourceAppId: sourceAppId));
        }

        public void SetListening(bool enabled)
        {
            IsListening = enabled;
            if (!enabled)
            {
                _queue.Clear();
            }
        }

        public void Push(ClipboardSnapshot snap)
        {
            SequenceNumber = snap.SequenceNumber;
            _current = snap;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void QueueSnapshotWithoutNotify(ClipboardSnapshot snap)
        {
            SequenceNumber = snap.SequenceNumber;
            _current = snap;
            if (!IsListening) return;
            _queue.Enqueue(snap);
        }

        public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public void FailNextReadsWithNull(int count) => _nullReadsRemaining = count;

        public bool TryDequeueSnapshot(out ClipboardSnapshot? snapshot)
        {
            if (_queue.Count > 0)
            {
                snapshot = _queue.Dequeue();
                return true;
            }
            snapshot = null;
            return false;
        }

        public ClipboardSnapshot? TryRead()
        {
            if (_nullReadsRemaining > 0)
            {
                _nullReadsRemaining--;
                return null;
            }
            return _current;
        }

        public bool TryWrite(string text, byte[]? rtfBytes)
        {
            SequenceNumber++;
            _current = new ClipboardSnapshot(SequenceNumber, ContainsSelfCopy: true, ContainsFiles: false, IsPrivacyBlocked: false, text, rtfBytes);
            return true;
        }

        public bool TryWriteFiles(IReadOnlyList<string> paths)
        {
            SequenceNumber++;
            _current = new ClipboardSnapshot(SequenceNumber, ContainsSelfCopy: true, ContainsFiles: true, IsPrivacyBlocked: false, null, null, paths);
            return true;
        }

        public bool RequireStaOnWriteImage { get; set; }

        public bool TryWriteImage(string imagePath)
        {
            if (RequireStaOnWriteImage && Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                throw new ThreadStateException("Clipboard image write invoked on non-STA thread!");
            }
            SequenceNumber++;
            LastWrittenImagePath = imagePath;
            _current = new ClipboardSnapshot(SequenceNumber, ContainsSelfCopy: true, ContainsFiles: false, IsPrivacyBlocked: false, null, null);
            return File.Exists(imagePath);
        }

        public void Dispose() { }
    }

    private sealed class FakePastePlatform : IPastePlatform
    {
        public bool CanSend { get; set; } = true;
        public int SendCalls { get; private set; }
        public int HintCalls { get; private set; }
        public string? LastPlainText { get; private set; }
        public byte[]? LastRtfBytes { get; private set; }
        public IReadOnlyList<string>? LastWrittenFiles { get; private set; }
        public string? LastWrittenImagePath { get; private set; }

        public bool WriteClipboardText(string text, byte[]? rtfBytes)
        {
            LastPlainText = text;
            LastRtfBytes = rtfBytes;
            return true;
        }

        public bool WriteClipboardFiles(IReadOnlyList<string> paths)
        {
            LastWrittenFiles = paths;
            return paths.Count > 0;
        }

        public bool WriteClipboardImage(string imagePath)
        {
            LastWrittenImagePath = imagePath;
            return File.Exists(imagePath);
        }

        public void TuckAway(IntPtr restoreTargetWindow) { }
        public bool CanSendInputTo(IntPtr targetWindow) => CanSend;
        public bool SendCtrlV() { SendCalls++; return true; }
        public void ShowHint() { HintCalls++; }
    }

    private sealed class FakeHotKeyBackend : IHotKeyBackend
    {
        private readonly bool _succeeds;
        public bool IsRegistered { get; private set; }
        public FakeHotKeyBackend(bool succeeds) => _succeeds = succeeds;
        public bool Register(Shortcut shortcut, Action onPressed)
        {
            IsRegistered = _succeeds;
            return _succeeds;
        }
        public void Unregister() => IsRegistered = false;
        public void Dispose() => IsRegistered = false;
    }

    private sealed class ScriptedOcrBackend : IOcrBackend
    {
        private IReadOnlyList<string> _langs;
        public bool FailNextCall { get; set; }
        public bool EmptyNextCall { get; set; }

        public ScriptedOcrBackend(IReadOnlyList<string> langs) => _langs = langs;

        public void SetLanguages(IReadOnlyList<string> langs) => _langs = langs;

        public IReadOnlyList<string> GetInstalledLanguageTags() => _langs;

        public Task<string?> RecognizeImageAsync(string imagePath, string? preferredLanguageTag, CancellationToken cancellationToken = default)
        {
            _ = imagePath;
            _ = cancellationToken;
            if (FailNextCall)
            {
                FailNextCall = false;
                return Task.FromResult<string?>(null);
            }
            if (EmptyNextCall)
            {
                EmptyNextCall = false;
                return Task.FromResult<string?>(string.Empty);
            }
            string words = preferredLanguageTag is not null && preferredLanguageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                ? "ZH_UPGRADED_WORDS"
                : "EN_ONLY_WORDS";
            return Task.FromResult<string?>(words);
        }
    }
}
