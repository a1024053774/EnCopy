using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;

namespace EnCopy;

public partial class App : Application
{
    private const int VkLButton = 0x01;
    private const int VkRButton = 0x02;

    private SingleInstanceReopen? _singleInstance;
    private SettingsStore? _settingsStore;
    private AppSettings _settings = new();
    private History? _history;
    private SearchIndex? _searchIndex;
    private Line? _line;
    private Win32ClipboardBackend? _clipboardBackend;
    private ClipboardWatcher? _clipboardWatcher;
    private ScreenshotCoordinator? _screenshotCoordinator;
    private NoteWatcher? _noteWatcher;
    private HeldWindowManager? _heldManager;
    private WindowsShareService? _shareService;
    private LinePanel? _panel;
    private PasteHint? _pasteHint;
    private Paster? _paster;
    private HotKey? _hotKey;
    private Shortcut? _recorderRestoreShortcut;
    private Func<Shortcut, Action, HotKey>? _hotKeyFactoryForChecks;
    private TrayIcon? _trayIcon;
    private ShortcutRecorderWindow? _recorder;
    private SettingsWindow? _settingsWindow;
    private CleanupWindow? _cleanupWindow;
    private OnboardingWindow? _onboardingWindow;
    private WhatsNewWindow? _whatsNewWindow;
    private WhatsNew.Entry? _pendingWhatsNew;
    private bool _onboardingPending;
    private bool _whatsNewQueued;
    private DispatcherTimer? _topHoverTimer;
    private DispatcherTimer? _expiryTimer;
    private DispatcherTimer? _indexRefreshTimer;
    private readonly TopEdgeHoverTracker _hoverTracker = new();
    private readonly ForegroundAppTracker _foregroundTracker = new();
    private WinEventDelegate? _winEventDelegate;
    private IntPtr _foregroundHook;

    public static string HistoryDatabaseErrorText(Exception ex) => Localization.Format("EnCopy can't open its history database.\n\n{0}\n\nClose any program holding it open, then start EnCopy again.\n\nDetails: {1}",
        DataFolder.HistoryDatabasePath,
        ex.Message);

    private delegate void WinEventDelegate(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstanceReopen(
            AppIdentity.MutexName,
            AppIdentity.ReopenEventName,
            () => Dispatcher.BeginInvoke(new Action(OpenSettingsWindow)));
        if (!_singleInstance.IsPrimary)
        {
            _singleInstance.SignalExisting();
            Shutdown();
            return;
        }

        CleanupOrphanedDiscarded();

        _settingsStore = new SettingsStore();
        _settings = _settingsStore.Load();
        _pendingWhatsNew = WhatsNew.OnLaunch(WindowsUpdater.CurrentVersion(), _settings);
        _settingsStore.Save(_settings);
        ScreenPlacement.SetLineSize(_settings.NormalizedLineSize);
        _onboardingPending = !_settings.RecordingExplained && !IsInChecksRunner();
        try
        {
            _history = new History();
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                HistoryDatabaseErrorText(ex),
                Localization.L("History database unavailable"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
            return;
        }
        _line = new Line(_history, keepOnLine: _settings.NormalizedKeepOnLine)
        {
            Theme = _settings.GetActiveTheme(),
            ShowsSourceApp = _settings.ShowsSourceApp
        };

        var (cx, cy) = ScreenPlacement.CurrentCursorPhysical();
        var initialStrip = ScreenPlacement.TopLineStrip(cx, cy, ScreenPlacement.EnumerateMonitors(), 300.0);
        _line.SetVisibleCapacity(ScreenPlacement.ComputeVisibleCapacity(initialStrip.Width));

        _line.ClearExpired();

        _indexRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _indexRefreshTimer.Tick += (_, _) => FlushIndexRefresh();
        _searchIndex = new SearchIndex(
            _history,
            onImageIndexed: _ => Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new Action(ScheduleIndexRefresh)));
        _searchIndex.ScanUnindexedImages();
        RunRetentionIfDue();

        void MarkupSaved(string path)
        {
            _line?.ReloadFromHistory();
            _searchIndex?.Enqueue(path);
        }
        _heldManager = new HeldWindowManager(MarkupSaved);
        _shareService = new WindowsShareService();

        _clipboardBackend = new Win32ClipboardBackend();
        _clipboardWatcher = new ClipboardWatcher(
            _clipboardBackend,
            _history,
            _settings,
            onNew: HandleNewCopiedItem,
            onAgain: HandleRepeatedCopiedItem,
            isOnboardingPending: () => _onboardingPending);
        if (_clipboardWatcher.IsEnabled)
        {
            _clipboardWatcher.Start();
        }

        _screenshotCoordinator = new ScreenshotCoordinator(
            _settings,
            _history,
            _clipboardBackend,
            onNewItem: (path, _) => HandleNewCopiedItem(path),
            onRepeatedItem: (path, stampUtc) => HandleRepeatedCopiedItem(path, stampUtc),
            onExternalFolderChanged: () => _line?.PruneMissingFromLine(),
            isDesktopSaveGuard: path => _line?.IsSavedToDesktopPath(path) == true,
            isOnboardingPending: () => _onboardingPending);
        _screenshotCoordinator.RefreshWatchers();

        _pasteHint = new PasteHint();
        _paster = new Paster(
            _line,
            new Win32PastePlatform(
                _clipboardBackend,
                tuckAndRestore: targetHwnd => _panel?.Dismiss(restoreForeground: true, targetOverride: targetHwnd),
                showHint: () => _pasteHint.Show()));

        _panel = new LinePanel(
            _line,
            onPasteNotes: (notes, targetHwnd, plain) => _paster.PasteNotes(notes, targetHwnd, plain),
            onCopyNotes: notes => _paster.WriteMultipleToClipboard(notes, plain: false),
            onVisibilityChanged: RefreshTrayState,
            onRequestChangeShortcut: () => OpenShortcutRecorder(),
            heldManager: _heldManager,
            shareService: _shareService,
            getZoomOnHover: () => _settings.ZoomOnHover,
            onRequestOpenCleanup: OpenCleanupWindow,
            onRequestOpenSettings: OpenSettingsWindow,
            onMarkupSaved: MarkupSaved,
            matchLineAction: (key, modifiers) => LineActionKeys.Match(key, modifiers, _settings),
            getLineActionShortcut: action => _settings.GetLineActionShortcut(action));

        _line.PropertyChanged += (_, args) =>
        {
            if (string.Equals(args.PropertyName, nameof(Line.ShownItems), StringComparison.Ordinal) ||
                string.Equals(args.PropertyName, nameof(Line.TotalCount), StringComparison.Ordinal))
            {
                _trayIcon?.Refresh();
            }
        };

        _noteWatcher = new NoteWatcher(
            DataFolder.NotesFolder,
            paths => Dispatcher.BeginInvoke(new Action(() => HandleNotesFolderChanged(paths))));
        _noteWatcher.Start();

        WindowsUpdater.Shared.Configure(_settings, SaveAndApplySettings, () => _panel is not { IsSummoned: true });
        WindowsUpdater.Shared.Changed += () => Dispatcher.BeginInvoke(new Action(() =>
        {
            _trayIcon?.Refresh();
            _settingsWindow?.Rebuild();
        }));
        WindowsUpdater.Shared.Start();

        _trayIcon = new TrayIcon(
            onToggleSummon: () => _panel.SummonOrToggleFromTray(),
            isSummoned: () => _panel.IsSummoned,
            onSetPaused: paused =>
            {
                _settings.RecordingPaused = paused;
                _settingsStore.Save(_settings);
                if (_clipboardWatcher.IsEnabled) _clipboardWatcher.Start();
                else _clipboardWatcher.Stop();
                _screenshotCoordinator?.RefreshWatchers();
            },
            isPaused: () => _settings.RecordingPaused,
            getItemCount: () => _line.LineItems.Count,
            onSetKeepOnLine: keep =>
            {
                _settings.KeepOnLine = keep;
                _settingsStore.Save(_settings);
                _line.SetKeepOnLine(keep);
            },
            getKeepOnLine: () => _settings.NormalizedKeepOnLine,
            onSetTheme: theme =>
            {
                _settings.SetActiveTheme(theme);
                _settingsStore.Save(_settings);
                _line.Theme = theme;
                _settingsWindow?.Rebuild();
            },
            getTheme: () => _line.Theme,
            onSetZoomOnHover: zoom =>
            {
                _settings.ZoomOnHover = zoom;
                _settingsStore.Save(_settings);
                _settingsWindow?.Rebuild();
            },
            getZoomOnHover: () => _settings.ZoomOnHover,
            onHangAllBack: () => _heldManager.HangAllBack(),
            hasHeldItems: () => _heldManager.HasOpenWindows,
            onOpenShortcutRecorder: () => OpenShortcutRecorder(),
            getActiveShortcut: () => _settings.GetActiveShortcut(),
            onQuit: () => Shutdown(),
            onOpenCleanup: OpenCleanupWindow,
            onOpenSettings: OpenSettingsWindow,
            getAvailableUpdate: () => WindowsUpdater.Shared.Available,
            onInstallUpdate: () => _ = WindowsUpdater.Shared.ConfirmAndInstallAsync());

        var activeShortcut = _settings.GetActiveShortcut();
        if (activeShortcut is { } s && !ApplyHotKey(s))
        {
            _trayIcon.ShowHotKeyConflict(s);
        }

        _topHoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
        _topHoverTimer.Tick += (_, _) => PollTopEdgeHover();
        _topHoverTimer.Start();

        _foregroundTracker.ObserveLiveForeground();
        _winEventDelegate = (_, _, hwnd, _, _, _, _) => _foregroundTracker.ObserveWindow(hwnd);
        _foregroundHook = SetWinEventHook(0x0003u, 0x0003u, IntPtr.Zero, _winEventDelegate, 0, 0, 0x0000u | 0x0002u);

        _expiryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _expiryTimer.Tick += (_, _) =>
        {
            // 用户正在面板中挑选时暂不抽走脚下的卡片（对齐 AppDelegate.swift:100）
            if (_panel is { IsSummoned: true }) return;
            _line?.ClearExpired();
            _searchIndex?.ScanUnindexedImages();
            RunRetentionIfDue();
        };
        _expiryTimer.Start();

        if (!_settings.RecordingExplained && !IsInChecksRunner())
        {
            var welcomeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            welcomeTimer.Tick += (_, _) =>
            {
                welcomeTimer.Stop();
                ShowFirstLaunchOnboarding();
            };
            welcomeTimer.Start();
        }
        QueueWhatsNewWhenReady();
        WindowsUpdater.ConfirmStartup(!IsInChecksRunner());
    }

    private void ScheduleIndexRefresh()
    {
        if (_panel is not { IsSummoned: true } || _indexRefreshTimer is null || _indexRefreshTimer.IsEnabled)
        {
            return;
        }
        _indexRefreshTimer.Start();
    }

    private void FlushIndexRefresh()
    {
        _indexRefreshTimer?.Stop();
        if (_panel is { IsSummoned: true })
        {
            _line?.RefreshAfterIndexUpdate();
        }
    }

    private void HandleNotesFolderChanged(IReadOnlyList<string>? changedPaths)
    {
        if (_line is null) return;
        var missing = changedPaths is null ? _line.MissingNotePaths() : _line.MissingNotePaths(changedPaths);
        var refreshed = changedPaths is null ? _line.RefreshNotes() : _line.RefreshNotes(changedPaths);
        if (changedPaths is null)
        {
            _line.PruneMissingFromLine();
            _line.PruneMissingBasketNotes();
        }
        else
        {
            _line.PruneMissingFromLine(changedPaths);
            _line.PruneMissingBasketNotes(changedPaths);
        }
        if (missing.Count > 0)
        {
            _panel?.CloseQuickLookForPaths(missing);
        }
        if (refreshed.Count > 0)
        {
            _panel?.RefreshQuickLookNotes(refreshed);
        }
    }

    private void HandleNewCopiedItem(string path)
    {
        if (_line is null) return;
        _searchIndex?.Enqueue(path);
        _line.AddNew(path);
        if (_panel is { IsSummoned: true })
        {
            _panel.NotifyNewCardHung(path);
            _trayIcon?.Refresh();
            return;
        }

        _trayIcon?.TriggerCopySway();

        if (_settings.PeeksAtNew && _panel is not null)
        {
            var (cx, cy) = ScreenPlacement.CurrentCursorPhysical();
            var mon = ScreenPlacement.PickMonitor(cx, cy, ScreenPlacement.EnumerateMonitors());
            var selfHwnd = new WindowInteropHelper(_panel).Handle;
            if (!FullScreenDetector.BlocksLineOnMonitor(mon, _settings.ShowOverFullScreen, selfHwnd))
            {
                _panel.PeekNewItem(_settings.NormalizedPeekSeconds, path);
            }
        }
    }

    private void HandleRepeatedCopiedItem(string path, DateTime stampUtc)
    {
        if (_line is null) return;
        _searchIndex?.Enqueue(path);
        _line.Use(path, stampUtc);
        if (_panel is not { IsSummoned: true })
        {
            _trayIcon?.TriggerCopySway();
        }
    }

    private void PollTopEdgeHover()
    {
        _foregroundTracker.ObserveLiveForeground();
        if (_panel is null) return;
        if (!_settings.OpensFromTopEdge && !_panel.IsSummoned)
        {
            _hoverTracker.Reset();
            return;
        }

        var (cx, cy) = ScreenPlacement.CurrentCursorPhysical();
        var monitors = ScreenPlacement.EnumerateMonitors();
        var mon = _panel.IsSummoned ? _panel.ActiveMonitor : ScreenPlacement.PickMonitor(cx, cy, monitors);
        bool mouseDown = ((GetAsyncKeyState(VkLButton) & 0x8000) != 0) || ((GetAsyncKeyState(VkRButton) & 0x8000) != 0);

        if (_panel.IsPeeking && mon.Bounds.Contains(cx, cy) && cy <= _panel.PanelBottomPhysicalY)
        {
            _panel.PromotePeekToHover();
        }

        var action = _hoverTracker.Update(
            cx,
            cy,
            mon,
            mouseDown,
            isRevealed: _panel.IsSummoned,
            isPinnedBySummon: _panel.IsPinnedBySummon,
            keepOpenForMenuOrDrag: _panel.IsInteractionHoldActive || _panel.IsPeeking,
            panelBottomPhysicalY: _panel.PanelBottomPhysicalY,
            nowUtc: DateTime.UtcNow);

        if (action == HoverAction.RevealByHover && _settings.OpensFromTopEdge)
        {
            var selfHwnd = new WindowInteropHelper(_panel).Handle;
            if (!FullScreenDetector.BlocksLineOnMonitor(mon, _settings.ShowOverFullScreen, selfHwnd))
            {
                _panel.RevealByHover();
            }
        }
        else if (action == HoverAction.Retract)
        {
            _panel.Dismiss(restoreForeground: false, animateTuck: true);
        }
    }

    private void RefreshTrayState() => _trayIcon?.Refresh();

    /// <summary>
    /// 全应用唯一的热键实例化与切换入口，保证全局仅占用一个快捷键。
    /// </summary>
    internal Func<Shortcut, Action, HotKey>? HotKeyFactoryForChecks
    {
        get => _hotKeyFactoryForChecks;
        set => _hotKeyFactoryForChecks = value;
    }

    internal HotKey? ActiveHotKeyForChecks => _hotKey;

    internal void SuspendHotKeyForRecorder()
    {
        _recorderRestoreShortcut = _settings.GetActiveShortcut();
        _hotKey?.Dispose();
        _hotKey = null;
    }

    internal bool RestoreHotKeyAfterRecorder() => ApplyHotKey(_recorderRestoreShortcut);

    internal bool ApplyHotKey(Shortcut? shortcut)
    {
        _hotKey?.Dispose();
        _hotKey = null;

        if (shortcut is not { } s)
        {
            _panel?.SetConflictNotice(null);
            RefreshTrayState();
            return true;
        }

        // 全局唯一热键注册处；被占用时不崩溃，提醒用户并保留托盘唤起。
        _hotKey = _hotKeyFactoryForChecks?.Invoke(s, () => _panel?.SummonOrToggle())
                  ?? new HotKey(s, () => _panel?.SummonOrToggle());
        bool ok = _hotKey.IsRegistered;
        _panel?.SetConflictNotice(ok ? null : Localization.Format("Shortcut {0} is in use by another app.", s.Display));
        RefreshTrayState();
        return ok;
    }

    private void OpenShortcutRecorder(Action? onFinished = null)
    {
        if (_panel is not null && _panel.IsSummoned)
        {
            _panel.Dismiss(restoreForeground: false);
        }

        if (_recorder is { IsVisible: true })
        {
            _recorder.Activate();
            return;
        }

        var current = _settings.GetActiveShortcut();
        SuspendHotKeyForRecorder();

        _recorder = new ShortcutRecorderWindow(
            current,
            tryApplyOnly: ApplyHotKey,
            commitShortcut: chosen =>
            {
                _settings.SetActiveShortcut(chosen);
                _settingsStore?.Save(_settings);
        ScreenPlacement.SetLineSize(_settings.NormalizedLineSize);
                RefreshTrayState();
                _settingsWindow?.Rebuild();
            },
            conflictFor: shortcut => LineActionKeys.ConflictForSummon(shortcut, _settings));
        _recorder.Closed += (_, _) =>
        {
            _recorder = null;
            onFinished?.Invoke();
        };
        _recorder.Show();
        _recorder.Activate();
    }

    private void OpenLineActionRecorder(LineAction action, Action? onFinished = null)
    {
        if (_panel is { IsSummoned: true })
        {
            _panel.Dismiss(restoreForeground: false);
        }
        if (_recorder is { IsVisible: true })
        {
            _recorder.Activate();
            return;
        }

        var current = _settings.GetLineActionShortcut(action);
        SuspendHotKeyForRecorder();
        _recorder = new ShortcutRecorderWindow(
            current,
            tryApplyOnly: _ =>
            {
                RestoreHotKeyAfterRecorder();
                return true;
            },
            commitShortcut: chosen =>
            {
                _settings.SetLineActionShortcut(action, chosen);
                _settingsStore?.Save(_settings);
                _settingsWindow?.Rebuild();
            },
            conflictFor: shortcut => LineActionKeys.ConflictForAction(action, shortcut, _settings.GetActiveShortcut(), _settings));
        _recorder.Closed += (_, _) =>
        {
            _recorder = null;
            onFinished?.Invoke();
        };
        _recorder.Show();
        _recorder.Activate();
    }

    private void SaveAndApplySettings()
    {
        _settingsStore?.Save(_settings);
        ScreenPlacement.SetLineSize(_settings.NormalizedLineSize);
        if (_line is not null)
        {
            var (cx, cy) = ScreenPlacement.CurrentCursorPhysical();
            var strip = ScreenPlacement.TopLineStrip(cx, cy, ScreenPlacement.EnumerateMonitors(), 300.0);
            _line.SetVisibleCapacity(ScreenPlacement.ComputeVisibleCapacity(strip.Width));
        }
        if (_clipboardWatcher is not null)
        {
            if (_clipboardWatcher.IsEnabled) _clipboardWatcher.Start();
            else _clipboardWatcher.Stop();
        }
        _screenshotCoordinator?.RefreshWatchers();
        RefreshTrayState();
    }

    private void RunRetentionIfDue()
    {
        if (_line is null || _settingsStore is null) return;
        double nowSec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (nowSec - _settings.RetentionLastRunUnix < 86400.0) return;
        _settings.RetentionLastRunUnix = nowSec;
        _settingsStore.Save(_settings);
        _line.RunRetention(DateTime.UtcNow, _settings.NormalizedOriginalsCapBytes);
    }

    private void OpenSettingsWindow()
    {
        var frontApp = _foregroundTracker.ObserveLiveForeground();
        if (_panel is { IsSummoned: true })
        {
            _panel.Dismiss(restoreForeground: false);
        }

        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.RefreshWithFrontApp(frontApp);
            _settingsWindow.Show();
            _settingsWindow.Activate();
            return;
        }

        if (_line is null) return;
        _settingsWindow = new SettingsWindow(
            _settings,
            _line,
            new SettingsCallbacks(
                SaveAndApplySettings: SaveAndApplySettings,
                ChangeShortcut: after => OpenShortcutRecorder(after),
                ChangeLineKey: (action, after) => OpenLineActionRecorder(action, after),
                OpenCleanup: OpenCleanupWindow,
                OpenScreenshotsFolder: () => OpenFolderInExplorer(DataFolder.ScreenshotsFolder),
                OpenDataFolder: () => OpenFolderInExplorer(DataFolder.Root)),
            frontApp: frontApp,
            ocrStatus: _searchIndex?.LanguageStatus);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void OpenCleanupWindow()
    {
        if (_panel is { IsSummoned: true })
        {
            _panel.Dismiss(restoreForeground: false);
        }

        if (_cleanupWindow is { IsLoaded: true })
        {
            _cleanupWindow.RefreshPreviewAndBatches();
            _cleanupWindow.Show();
            _cleanupWindow.Activate();
            return;
        }

        if (_line is null) return;
        _cleanupWindow = new CleanupWindow(_line);
        _cleanupWindow.Closed += (_, _) => _cleanupWindow = null;
        _cleanupWindow.Show();
        _cleanupWindow.Activate();
    }

    private void QueueWhatsNewWhenReady()
    {
        if (_pendingWhatsNew is null || _onboardingPending || _whatsNewQueued) return;
        _whatsNewQueued = true;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ShowPendingWhatsNew();
        };
        timer.Start();
    }

    private void ShowPendingWhatsNew()
    {
        if (_pendingWhatsNew is not { } news || _line is null) return;
        _pendingWhatsNew = null;
        var win = new WhatsNewWindow(
            news,
            WindowsUpdater.CurrentVersion(),
            _line.Theme,
            theme =>
            {
                _settings.SetActiveTheme(theme);
                _settingsStore?.Save(_settings);
                _line.Theme = theme;
                _settingsWindow?.Rebuild();
            });
        _whatsNewWindow = win;
        win.Closed += (_, _) =>
        {
            if (ReferenceEquals(_whatsNewWindow, win)) _whatsNewWindow = null;
        };
        win.Show();
        win.Activate();
    }

    private void ShowFirstLaunchOnboarding()
    {
        if (_onboardingWindow is { IsLoaded: true } || _line is null) return;
        _onboardingWindow = new OnboardingWindow(
            _line.Theme,
            (paused, openAtLogin) =>
            {
                _onboardingPending = false;
                _settings.RecordingExplained = true;
                _settings.RecordingPaused = paused;
                LaunchAtLogin.SetEnabled(openAtLogin);
                SaveAndApplySettings();
            },
            screenshotsEnabled => _settings.ScreenshotsEnabled = screenshotsEnabled);
        _onboardingWindow.Closed += (_, _) =>
        {
            var closedWin = _onboardingWindow;
            _onboardingWindow = null;
            if (_onboardingPending && closedWin is not { ConfirmedByButton: true })
            {
                _onboardingPending = false;
                OnboardingWindow.ApplyDismissedWithoutAnswer(_settings, LaunchAtLogin.SetEnabled);
                SaveAndApplySettings();
            }
            QueueWhatsNewWhenReady();
        };
        _onboardingWindow.Show();
        _onboardingWindow.Activate();
    }

    private static void OpenFolderInExplorer(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }

    private static bool IsInChecksRunner() =>
        string.Equals(Environment.GetEnvironmentVariable(DataFolder.ChecksRunnerEnv), "1", StringComparison.Ordinal);

    private static void CleanupOrphanedDiscarded()
    {
        var dir = DataFolder.DiscardedFolder;
        if (!Directory.Exists(dir)) return;
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // 启动阶段最佳努力清理上次未撤销的暂存文件
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _topHoverTimer?.Stop();
        _expiryTimer?.Stop();
        if (_foregroundHook != IntPtr.Zero)
        {
            UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }
        _winEventDelegate = null;
        _recorder?.CloseSilently();
        _onboardingWindow?.Close();
        _whatsNewWindow?.Close();
        _cleanupWindow?.Close();
        _settingsWindow?.Close();
        _heldManager?.Dispose();
        _shareService?.Dispose();
        _hotKey?.Dispose();
        _screenshotCoordinator?.Dispose();
        _noteWatcher?.Dispose();
        _clipboardWatcher?.Dispose();
        _clipboardBackend?.Dispose();
        _searchIndex?.Dispose();
        _trayIcon?.Dispose();
        _history?.Dispose();
        _singleInstance?.Dispose();
        _singleInstance = null;
        WindowsUpdater.Shared.FinishPendingUpdate();
        base.OnExit(e);
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(
        uint eventMin,
        uint eventMax,
        IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);
}
