import AppKit
import ServiceManagement
import SwiftUI

/// What the Settings window asks of the app for the choices that need more
/// than storing a value: re-registering watchers, resizing the line.
struct SettingsActions {
    var setInbox: (Bool) -> Void
    var refreshClipboardWatcher: () -> Void
    var chooseExtraFolder: () -> Void
    var removeExtraFolder: (URL) -> Void
    var openScreenshotsFolder: () -> Void
    var setKeep: (Int?) -> Void
    var setSize: (Layout.Size) -> Void
    var hideZoom: () -> Void
    var refresh: () -> Void
    /// Records a new shortcut; calls back once recording ends, whatever
    /// came of it, so the row can show the one now in use (T-068).
    var changeShortcut: (@escaping () -> Void) -> Void
    /// The same for a key of your own while the line is down (T-085).
    var changeLineKey: (LineAction, @escaping () -> Void) -> Void
    var toggleLaunchAtLogin: () -> Void
    var soundOn: () -> Bool
    var setSoundOn: (Bool) -> Void
    var theme: () -> Theme
    var setTheme: (Theme) -> Void
    /// What the 「保留」 page shows (T-051).
    var retention: () -> Retention.Status
    var openCleanup: () -> Void
}

/// 设置 (T-039): the choices made once and rarely changed, out of the
/// menu bar menu, which keeps what you reach for every day.
@MainActor
final class SettingsWindow {
    static let shared = SettingsWindow()
    private var window: NSWindow?
    private var model: SettingsModel?

    /// `frontApp`: the app in front before the window opened, offered first
    /// under By app, since it is the one you are most likely deciding about.
    func show(actions: SettingsActions, frontApp: String?) {
        if window == nil {
            let model = SettingsModel(actions: actions)
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 580, height: 600),
                             styleMask: [.titled, .closable], backing: .buffered, defer: false)
            w.title = L("Settings")
            w.isReleasedWhenClosed = false
            w.contentView = NSHostingView(rootView: SettingsView(model: model))
            w.center()
            window = w
            self.model = model
            Updater.shared.onChange = { [weak model] in model?.reload() }
        }
        model?.frontApp = frontApp
        model?.reload()
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }
}

@MainActor
final class SettingsModel: ObservableObject {
    let actions: SettingsActions
    @Published var frontApp: String?
    /// Bumped to redraw after a change made outside SwiftUI's bindings.
    @Published private(set) var version = 0

    let updater = Updater.shared

    init(actions: SettingsActions) { self.actions = actions }

    /// The version this is, and what the last look for a newer one found.
    var updateStatus: String {
        _ = version
        let current = String(format: L("This is version %@"), Updater.currentVersion)
        guard Updater.isOffered else { return current + " · " + L("The development copy doesn't check for updates") }
        switch updater.state {
        case .idle: return current
        case .checking: return current + " · " + L("Checking…")
        case .upToDate: return current + " · " + L("Up to date")
        case .available(let release): return current + " · " + String(format: L("Version %@ is out"), release.version)
        case .installing: return current + " · " + L("Updating…")
        case .failed(let message): return current + " · " + message
        }
    }

    func reload() { version += 1 }

    /// A binding to a stored setting that runs `then` after it changes.
    func binding(_ get: @escaping () -> Bool, _ set: @escaping (Bool) -> Void,
                 then: (() -> Void)? = nil) -> Binding<Bool> {
        Binding(get: { _ = self.version; return get() },
                set: { set($0); then?(); self.reload() })
    }

    var ruleApps: [String] {
        _ = version
        return ClipboardWatcher.listedApps(front: frontApp == Bundle.main.bundleIdentifier ? nil : frontApp)
    }

    func rule(_ id: String) -> Binding<ClipboardWatcher.AppRule> {
        Binding(get: { _ = self.version; return ClipboardWatcher.rule(for: id) },
                set: { rule in
                    var rules = ClipboardWatcher.appRules
                    rules[id] = rule
                    ClipboardWatcher.appRules = rules
                    self.reload()
                })
    }
}

/// 设置 in EnCopy's own look (T-051): tabs are paper tags, each part of a
/// page is a sheet of the line's paper, in the theme the line wears, and the
/// window changes with it. The controls inside stay the system's own, so the
/// keyboard, VoiceOver and Reduce Motion work as everywhere else.
struct SettingsView: View {
    @ObservedObject var model: SettingsModel
    @State private var tab: Int
    /// 保留's long note on storage starts folded (T-071).
    @State private var showsStorage = false

    init(model: SettingsModel, initialTab: Int = 0) {
        self.model = model
        _tab = State(initialValue: initialTab)
    }

    private var theme: Theme { _ = model.version; return model.actions.theme() }

    private var tabs: [(String, String)] {
        [(L("General"), "gearshape"), (L("Appearance"), "paintpalette"), (L("Hang what you copy"), "doc.on.clipboard"),
         (L("Screenshots"), "camera.viewfinder"), (L("The line"), "line.diagonal"), (L("Keeping"), "archivebox")]
    }

    var body: some View {
        let theme = self.theme
        VStack(spacing: 0) {
            HStack(spacing: 8) {
                ForEach(Array(tabs.enumerated()), id: \.offset) { i, item in
                    SettingsTag(title: item.0, symbol: item.1, selected: tab == i, theme: theme) { tab = i }
                }
            }
            .padding(.horizontal, 18).padding(.top, 14).padding(.bottom, 10)
            ScrollView {
                VStack(spacing: 14) {
                    switch tab {
                    case 0: general; updates
                    case 1: appearance
                    case 2: recording
                    case 3: screenshots
                    case 4: lineTab
                    default: keeping
                    }
                }
                .padding(.horizontal, 18).padding(.bottom, 18).padding(.top, 4)
            }
        }
        .frame(width: 580, height: 600)
        .background(SettingsBackdrop(theme: theme))
        .tint(theme.picked)
        .environment(\.colorScheme, theme == .neon ? .dark : .light)
        .environment(\.settingsTheme, theme)
    }

    private var general: some View {
        SettingsSheet(title: nil) {
            SettingsRow(L("Open at login")) {
                Toggle("", isOn: model.binding({ SMAppService.mainApp.status == .enabled },
                                               { _ in model.actions.toggleLaunchAtLogin() })).labelsHidden()
            }
            SettingsRow(L("Sounds")) {
                Toggle("", isOn: model.binding(model.actions.soundOn, model.actions.setSoundOn)).labelsHidden()
            }
            SettingsRow(L("Shortcut"), detail: { _ = model.version; return Shortcut.current?.display ?? L("None") }()) {
                Button(L("Change Shortcut…")) { model.actions.changeShortcut { model.reload() } }
            }
        }
    }

    /// T-053: 更新 and 自动更新, on the General page under the rest.
    private var updates: some View {
        SettingsSheet(title: nil) {
            SettingsRow(L("Updates"), detail: model.updateStatus) {
                if let release = model.updater.available {
                    Button(String(format: L("Update to %@ and Restart…"), release.version)) { model.updater.confirmAndInstall() }
                } else {
                    Button(L("Check for Updates")) { model.updater.check(manual: true) }
                        .disabled(!Updater.isOffered || [.checking, .installing].contains(model.updater.state))
                }
            }
            SettingsRow(L("Update automatically"),
                        detail: L("Installs a new version and restarts by itself; when off, EnCopy only tells you"), last: true) {
                Toggle("", isOn: model.binding({ Updater.autoUpdate }, { Updater.autoUpdate = $0 })).labelsHidden()
                    .disabled(!Updater.isOffered)
            }
        }
    }

    private var recording: some View {
        Group {
            SettingsSheet(title: nil) {
                SettingsRow(L("Images"), detail: L("Images you copy hang on the line too")) {
                    Toggle("", isOn: model.binding({ ClipboardWatcher.imagesEnabled }, { ClipboardWatcher.imagesEnabled = $0 },
                                                   then: model.actions.refreshClipboardWatcher)).labelsHidden()
                }
                SettingsRow(L("Text"), detail: L("Text you copy hangs on the line too")) {
                    Toggle("", isOn: model.binding({ ClipboardWatcher.textEnabled }, { ClipboardWatcher.textEnabled = $0 },
                                                   then: model.actions.refreshClipboardWatcher)).labelsHidden()
                }
                SettingsRow(L("Links"), detail: L("Links you copy hang on the line too")) {
                    Toggle("", isOn: model.binding({ ClipboardWatcher.linksEnabled }, { ClipboardWatcher.linksEnabled = $0 },
                                                   then: model.actions.refreshClipboardWatcher)).labelsHidden()
                }
                SettingsRow(L("Files"), detail: L("Files you copy in Finder hang on the line, where they are"), last: true) {
                    Toggle("", isOn: model.binding({ ClipboardWatcher.filesEnabled }, { ClipboardWatcher.filesEnabled = $0 },
                                                   then: model.actions.refreshClipboardWatcher)).labelsHidden()
                }
            }
            SettingsSheet(title: L("By app")) {
                let apps = model.ruleApps
                ForEach(Array(apps.enumerated()), id: \.element) { i, id in
                    SettingsRow(History.appName(id) ?? id,
                                detail: id == model.frontApp ? L("The app you were using before Settings") : nil,
                                last: i == apps.count - 1) {
                        Picker("", selection: model.rule(id)) {
                            Text(L("Record normally")).tag(ClipboardWatcher.AppRule.normal)
                            Text(L("Clear after an hour")).tag(ClipboardWatcher.AppRule.hourly)
                            Text(L("Don't record")).tag(ClipboardWatcher.AppRule.skip)
                        }
                        .labelsHidden().fixedSize()
                    }
                }
            }
        }
    }

    private var screenshots: some View {
        Group {
            SettingsSheet(title: nil) {
                SettingsRow(L("Handle screenshots"), detail: L("Screenshots hang instantly and skip the Desktop")) {
                    Toggle("", isOn: model.binding({ Inbox.isEnabled }, model.actions.setInbox)).labelsHidden()
                }
                SettingsRow(L("Copy each screenshot"), detail: L("Each new screenshot goes to the clipboard as it hangs")) {
                    Toggle("", isOn: model.binding({ AppDelegate.copiesScreenshots }, { AppDelegate.copiesScreenshots = $0 })).labelsHidden()
                }
                SettingsRow(nil, last: true) {
                    Button(L("Open screenshots folder")) { model.actions.openScreenshotsFolder() }
                }
            }
            SettingsSheet(title: L("Also watch folders")) {
                let folders = { _ = model.version; return AppDelegate.extraFolders }()
                ForEach(folders, id: \.self) { folder in
                    SettingsRow(FileManager.default.displayName(atPath: folder.path)) {
                        HStack {
                            Button(String(format: L("Show “%@” in Finder"), FileManager.default.displayName(atPath: folder.path))) {
                                NSWorkspace.shared.open(folder)
                            }
                            Button(L("Stop watching")) { model.actions.removeExtraFolder(folder); model.reload() }
                        }
                    }
                }
                SettingsRow(nil, last: true) {
                    Button(L("Add Folder…")) { model.actions.chooseExtraFolder(); model.reload() }
                        .disabled(folders.count >= AppDelegate.maxExtraFolders)
                }
            }
        }
    }

    private var lineTab: some View {
        Group {
            SettingsSheet(title: L("Bring the line down")) {
                SettingsRow(L("When the pointer rests in the menu bar")) {
                    Toggle("", isOn: model.binding({ AppDelegate.opensFromMenuBar }, { AppDelegate.opensFromMenuBar = $0 })).labelsHidden()
                }
                SettingsRow(L("When something new hangs")) {
                    Toggle("", isOn: model.binding({ AppDelegate.peeksAtNew }, { AppDelegate.peeksAtNew = $0 })).labelsHidden()
                }
                SettingsRow(L("Show it for")) {
                    Picker("", selection: Binding(
                        get: { _ = model.version; return Line.peekSeconds },
                        set: { Line.peekSeconds = $0; model.reload() })) {
                        ForEach(Line.peekChoices, id: \.self) { s in
                            Text(String(format: L("%@ seconds"), s.formatted(.number.precision(.fractionLength(0...1))))).tag(s)
                        }
                    }
                    .labelsHidden().fixedSize()
                    .disabled({ _ = model.version; return !AppDelegate.peeksAtNew }())
                }
                SettingsRow(L("Over full screen apps"), last: true) {
                    Toggle("", isOn: model.binding({ FullScreen.showLineOver }, { FullScreen.showLineOver = $0 },
                                                   then: model.actions.refresh)).labelsHidden()
                }
            }
            SettingsSheet(title: nil) {
                SettingsRow(L("Keep on line"), last: true) {
                    Picker("", selection: Binding(
                        get: { _ = model.version; return Line.keepOnLine ?? 0 },
                        set: { model.actions.setKeep($0 == 0 ? nil : $0); model.reload() })) {
                        Text(L("As many as fit")).tag(0)
                        ForEach(Line.keepChoices, id: \.self) { n in Text(String(format: L("%d photos"), n)).tag(n) }
                    }
                    .labelsHidden().fixedSize()
                }
            }
            lineKeys
        }
    }

    /// T-085: keys of your own for what a card's menu does, none until you
    /// give one; they work only while the line is down, on the pick.
    private var lineKeys: some View {
        SettingsSheet(title: L("Keys while the line is down")) {
            SettingsRow(nil, detail: L("None has a key until you give it one. They work only after you bring the line down, on the picked item.")) {
                EmptyView()
            }
            ForEach(LineAction.allCases, id: \.self) { action in
                SettingsRow(action.title, detail: { _ = model.version; return action.shortcut?.display ?? L("None") }(),
                            last: action == LineAction.allCases.last) {
                    Button(L("Set…")) { model.actions.changeLineKey(action) { model.reload() } }
                }
            }
        }
    }

    /// 外观 (T-071): the theme, picked from scraps of each, and how the
    /// cards look. It used to be a menu halfway down 晾衣绳, and people
    /// could not find it.
    private var appearance: some View {
        let current = theme
        return Group {
            SettingsSheet(title: L("Theme")) {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 12), count: 3), spacing: 14) {
                    ForEach(Theme.allCases) { t in
                        ThemeSwatch(theme: t, selected: t == current) {
                            model.actions.setTheme(t)
                            model.reload()
                        }
                    }
                }
                .padding(.horizontal, 16).padding(.top, 6).padding(.bottom, 16)
            }
            SettingsSheet(title: nil) {
                SettingsRow(L("Size")) {
                    Picker("", selection: Binding(
                        get: { _ = model.version; return Layout.size },
                        set: { model.actions.setSize($0); model.reload() })) {
                        Text(L("Small")).tag(Layout.Size.small)
                        Text(L("Medium")).tag(Layout.Size.medium)
                        Text(L("Large")).tag(Layout.Size.large)
                    }
                    .labelsHidden().pickerStyle(.segmented).fixedSize()
                }
                SettingsRow(L("Show the app it came from")) {
                    Toggle("", isOn: model.binding({ Line.showsSourceApp }, { Line.showsSourceApp = $0 })).labelsHidden()
                }
                SettingsRow(L("Zoom on hover"), last: true) {
                    Toggle("", isOn: model.binding({ Zoom.isEnabled }, { Zoom.isEnabled = $0 },
                                                   then: { if !Zoom.isEnabled { model.actions.hideZoom() } })).labelsHidden()
                }
            }
        }
    }

    /// 保留 (T-051): T-004's rules as they run, with the cap to choose.
    private var keeping: some View {
        let status = { _ = model.version; return model.actions.retention() }()
        // Binary units, as the caps are counted: 1 << 30 reads "1 GB", as in the picker.
        let size = { (b: Int64) in ByteCountFormatter.string(fromByteCount: b, countStyle: .memory) }
        return Group {
            SettingsSheet(title: L("Room for originals")) {
                SettingsRow(L("Originals may use up to"),
                            detail: L("Past it, the oldest originals shrink first")) {
                    Picker("", selection: Binding(
                        get: { _ = model.version; return Line.originalsCap },
                        set: { Line.originalsCap = $0; model.reload() })) {
                        ForEach(Self.caps, id: \.0) { Text($0.1).tag($0.0) }
                    }
                    .labelsHidden().fixedSize()
                }
                SettingsRow(String(format: L("Originals use %@ of %@"), size(status.originalsBytes), size(status.cap))) {
                    ProgressView(value: Double(min(status.originalsBytes, status.cap)), total: Double(max(status.cap, 1)))
                        .frame(width: 140)
                }
                SettingsRow(String(format: L("Next run: %d expire, %d originals shrink."), status.willExpire, status.willShrink),
                            detail: L("What expires waits 7 days in Recently Cleared, and can be put back"), last: true) {
                    Button(L("Clean Up History…")) { model.actions.openCleanup() }
                }
            }
            SettingsSheet(title: L("What EnCopy keeps")) {
                SettingsRow(L("Text"), detail: L("Kept a year after its last use")) { EmptyView() }
                SettingsRow(L("Screenshots and images"),
                            detail: L("Originals shrink to thumbnails after 30 days; the words in them can still be found")) { EmptyView() }
                SettingsRow(L("Files from Finder"), detail: L("Their paths are kept a year; the files themselves are never moved")) { EmptyView() }
                SettingsRow(L("On the line and pinned"), detail: L("Never expire"), last: true) { EmptyView() }
            }
            // T-052: how each kind is stored, as the code does it, so nobody
            // has to wonder whether a copied file takes room twice. Folded
            // until asked for (T-071): the page opens on what can be set.
            SettingsSheet(title: L("How EnCopy stores things")) {
                SettingsRow(L("All on this Mac"),
                            detail: L("EnCopy goes online only to ask GitHub for a newer version; nothing you copy leaves this Mac"),
                            last: !showsStorage) {
                    HStack(spacing: 8) {
                        Button(showsStorage ? L("Hide Details") : L("Show Details")) { showsStorage.toggle() }
                        Button(L("Show in Finder")) { NSWorkspace.shared.open(DataFolder.url) }
                    }
                }
                if showsStorage {
                    SettingsRow(L("Text, links and code"),
                                detail: L("Each is a small file in EnCopy's folder; copying the same thing again adds nothing")) { EmptyView() }
                    SettingsRow(L("Screenshots and copied images"),
                                detail: L("The original is kept in EnCopy's folder until it shrinks to a thumbnail")) { EmptyView() }
                    SettingsRow(L("Screen recordings"),
                                detail: L("Kept in EnCopy's folder; off the line, they go to the Trash")) { EmptyView() }
                    SettingsRow(L("Files from Finder"),
                                detail: L("Never copied and never linked: EnCopy writes their paths in a short list, and the files stay where they are, untouched. Clearing one deletes only the list")) { EmptyView() }
                    SettingsRow(L("Pictures and videos from Finder"),
                                detail: L("Shown from where they are, not copied; when they leave the line, the files stay put"), last: true) { EmptyView() }
                }
            }
        }
    }

    static let caps: [(Int64, String)] = [(512 << 20, "512 MB"), (1 << 30, "1 GB"), (2 << 30, "2 GB"), (5 << 30, "5 GB")]
}

// MARK: The paper look

private struct SettingsThemeKey: EnvironmentKey { static let defaultValue: Theme = .paper }
extension EnvironmentValues {
    var settingsTheme: Theme {
        get { self[SettingsThemeKey.self] }
        set { self[SettingsThemeKey.self] = newValue }
    }
}

/// What the window's paper lies on, per theme.
private struct SettingsBackdrop: View {
    let theme: Theme
    var body: some View {
        switch theme {
        case .paper: Color(red: 0.90, green: 0.85, blue: 0.76)
        case .pixel: Color(red: 0.36, green: 0.58, blue: 0.93)
        case .skeuo: LinearGradient(colors: [Color(red: 0.60, green: 0.45, blue: 0.30), Color(red: 0.48, green: 0.35, blue: 0.22)],
                                    startPoint: .top, endPoint: .bottom)
        case .minimal: Color(white: 0.95)
        case .neon: Color(red: 0.04, green: 0.04, blue: 0.09)
        case .washi: Color(red: 0.96, green: 0.93, blue: 0.86)
        case .christmas: LinearGradient(colors: [Color(red: 0.07, green: 0.30, blue: 0.18), Color(red: 0.04, green: 0.20, blue: 0.12)],
                                        startPoint: .top, endPoint: .bottom)
        }
    }
}

/// One page tab, a small paper tag; the chosen one is the theme's pick colour.
private struct SettingsTag: View {
    let title: String
    let symbol: String
    let selected: Bool
    let theme: Theme
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            HStack(spacing: 5) {
                Image(systemName: symbol).font(.system(size: 11, weight: .semibold))
                Text(title).font(theme.font(11.5, bold: true)).lineLimit(1)
            }
            .padding(.horizontal, 9).padding(.vertical, 6)
            .foregroundStyle(selected ? Color.white : theme.ink(.text))
            .background {
                if selected {
                    RoundedRectangle(cornerRadius: max(4, theme.corner), style: .continuous).fill(theme.picked)
                } else {
                    ThemeCardBackground(theme: theme, card: .text, decorated: false)
                }
            }
            // On the paper, not the label: a shadow on the whole tab falls
            // behind every letter too, which the pixel theme's hard one smears.
            .background { Color.clear.shadow(color: .black.opacity(selected ? 0.25 : 0.12), radius: 2, y: 1) }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .focusEffectDisabled()
        .accessibilityAddTraits(selected ? .isSelected : [])
    }
}

/// One theme on the 外观 page (T-071): a scrap of its line with two papers
/// on it, over what the window lies on in that theme, and its name. The
/// one in use is ringed in the current theme's pick colour.
private struct ThemeSwatch: View {
    let theme: Theme
    let selected: Bool
    let action: () -> Void
    @Environment(\.settingsTheme) private var current

    var body: some View {
        Button(action: action) {
            VStack(spacing: 6) {
                ThemeScene(theme: theme)
                    .overlay { if theme.isSeasonal { SeasonRibbon() } }
                .clipShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
                .overlay {
                    RoundedRectangle(cornerRadius: 8, style: .continuous)
                        .strokeBorder(selected ? current.picked : Color.black.opacity(0.15), lineWidth: selected ? 3 : 1)
                }
                Text(theme.title)
                    .font(current.font(11.5, bold: selected))
                    // Ink, not the pick colour: pixel's yellow is unreadable on its cream paper.
                    .foregroundStyle(current.ink(.text))
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .focusEffectDisabled()
        .accessibilityLabel(theme.title)
        .accessibilityAddTraits(selected ? [.isButton, .isSelected] : .isButton)
    }

}

/// A scrap of a theme's line (T-071, T-074): what the window lies on in that
/// theme, a length of its rope and two papers on its pegs. The 外观 cards and
/// the new-version window draw it; `scale` grows the papers, not the rope.
struct ThemeScene: View {
    let theme: Theme
    var width: CGFloat = 150
    var height: CGFloat = 70
    var scale: CGFloat = 1

    var body: some View {
        ZStack(alignment: .top) {
            SettingsBackdrop(theme: theme)
            Rope(width: width, theme: theme).frame(width: width, height: height)
            HStack(alignment: .top, spacing: 16 * scale) {
                paper(.text, tilt: -4)
                paper(.link, tilt: 3)
            }
            .padding(.top, 12)
        }
        .frame(width: width, height: height)
        .environment(\.colorScheme, theme == .neon ? .dark : .light)
    }

    private func paper(_ card: Theme.Card, tilt: Double) -> some View {
        ThemeCardBackground(theme: theme, card: card)
            .frame(width: 44 * scale, height: 38 * scale)
            .overlay(alignment: .topLeading) {
                VStack(alignment: .leading, spacing: 4 * scale) {
                    Capsule().fill(theme.ink(card).opacity(0.75)).frame(width: 28 * scale, height: 3 * scale)
                    Capsule().fill(theme.soft(card).opacity(0.75)).frame(width: 20 * scale, height: 3 * scale)
                }
                .padding(.top, 12 * scale).padding(.leading, 7 * scale)
            }
            .overlay(alignment: .top) { ThemePeg(theme: theme).scaleEffect(0.55 * scale).offset(y: -9 * scale) }
            .rotationEffect(.degrees(tilt), anchor: .top)
    }
}

/// A gift ribbon across the corner of a seasonal theme's card (T-072):
/// red with gold edges, reading 季节限定.
private struct SeasonRibbon: View {
    var body: some View {
        Text(L("Seasonal"))
            .font(.system(size: 9, weight: .heavy))
            .foregroundStyle(.white)
            .frame(width: 100, height: 15)
            .background(Theme.christmasRed)
            .overlay(alignment: .top) { Rectangle().fill(Color(red: 0.98, green: 0.80, blue: 0.30)).frame(height: 1.5) }
            .overlay(alignment: .bottom) { Rectangle().fill(Color(red: 0.98, green: 0.80, blue: 0.30)).frame(height: 1.5) }
            .rotationEffect(.degrees(35))
            .shadow(color: .black.opacity(0.3), radius: 1.5, y: 1)
            .offset(x: 28, y: 9)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topTrailing)
            .allowsHitTesting(false)
    }
}

/// One part of a page: a sheet of the theme's paper with an optional title.
private struct SettingsSheet<Content: View>: View {
    let title: String?
    @ViewBuilder let content: Content
    @Environment(\.settingsTheme) private var theme

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let title {
                Text(title).font(theme.font(13, bold: true)).foregroundStyle(theme.ink(.text))
                    .padding(.horizontal, 16).padding(.top, 14).padding(.bottom, 4)
            }
            content
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        // The shadow goes on the paper alone: put on the sheet, it falls
        // behind every line of text as well, and the pixel theme's hard,
        // offset one doubles each letter.
        .background(ThemeCardBackground(theme: theme, card: .text, decorated: false)
            .shadow(color: theme.shadow(hovering: false).0.opacity(0.7), radius: theme.shadow(hovering: false).1 / 2,
                    x: theme.shadow(hovering: false).2, y: theme.shadow(hovering: false).3 / 2))
    }
}

/// A setting: its name and one line on what it does, the control at the right.
private struct SettingsRow<Control: View>: View {
    let title: String?
    let detail: String?
    let last: Bool
    @ViewBuilder let control: Control
    @Environment(\.settingsTheme) private var theme

    init(_ title: String?, detail: String? = nil, last: Bool = false, @ViewBuilder control: () -> Control) {
        self.title = title
        self.detail = detail
        self.last = last
        self.control = control()
    }

    var body: some View {
        VStack(spacing: 0) {
            HStack(alignment: .center, spacing: 12) {
                VStack(alignment: .leading, spacing: 2) {
                    if let title { Text(title).font(theme.font(12.5, bold: true)).foregroundStyle(theme.ink(.text)) }
                    if let detail { Text(detail).font(theme.font(11)).foregroundStyle(theme.soft(.text)).fixedSize(horizontal: false, vertical: true) }
                }
                Spacer(minLength: 8)
                control
            }
            .padding(.horizontal, 16).padding(.vertical, 10)
            if !last {
                Rectangle().fill(theme.soft(.text).opacity(0.25)).frame(height: 0.5).padding(.horizontal, 16)
            }
        }
    }
}
