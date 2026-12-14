import AppKit
import Carbon
import Combine
import SwiftUI

/// Searching the line: a small glass field under it. What does not match
/// leaves the line for as long as the search lasts; nothing is taken down.
@MainActor
final class SearchBar: NSObject, NSWindowDelegate {
    fileprivate static let basketWidth: CGFloat = 600
    private let panel: SearchPanel
    private let line: Line
    /// Return: the newest match is copied and the search ends.
    var onReturn: () -> Void = {}
    /// Escape with nothing typed, or a click outside the line: the search
    /// ends and the line goes up. Clicking a photo on the line is not
    /// outside: the line never takes the keyboard from the field.
    var onEnd: () -> Void = {}
    /// ← and → while summoned: -1 left, +1 right along the pick.
    var onMove: (Int) -> Void = { _ in }
    /// ⇧⏎: paste the pick as plain text.
    var onPlainReturn: () -> Void = {}
    /// ⌘P: pin or unpin the pick.
    var onPin: () -> Void = {}
    /// ⌘Y: Quick Look on the pick.
    var onQuickLook: () -> Void = {}
    /// Tab and ⇧Tab: the next or previous kind of item.
    var onTab: (Int) -> Void = { _ in }
    /// ↓ and ↑: open the basket list, and move along it (T-044).
    var onVertical: (Int) -> Void = { _ in }
    /// ⌘↓ in the list: open or close the picked stack of files (T-050).
    var onToggleStack: () -> Void = {}
    /// ⌘,: the line goes up and Settings opens, as the menu's item says (T-086).
    var onSettings: () -> Void = {}
    /// A key of your own (T-085): what it is the key of, for the pick.
    var onAction: (LineAction) -> Void = { _ in }

    fileprivate func resumeTyping() { line.resumeBasketTyping() }
    var screen: NSScreen? { panel.screen }
    var isShown: Bool { panel.isVisible }
    /// Whether `window` is the search field's own panel.
    func owns(_ window: NSWindow?) -> Bool { window === panel }
    /// The line's frame it was last shown under, to grow from when the
    /// basket list opens.
    private var lineFrame = NSRect.zero
    private var watching: AnyCancellable?

    private let preview = NSPanel(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel],
                                  backing: .buffered, defer: false)
    private var selection: AnyCancellable?
    private var previewQueued = false
    private var loading: Task<Void, Never>?

    private func updatePreview() {
        loading?.cancel()
        preview.orderOut(nil)
        preview.contentView = nil
        guard panel.isVisible, line.basketHasPreview, let row = line.basketPick,
              let screen = panel.screen else { return }
        let width = min(308, panel.frame.minX - screen.visibleFrame.minX - 24)
        guard width >= 112 else { return }
        let file = line.basketSubPick
        loading = Task { [weak self] in
            // Coalesce repeats before touching the disk. The serial decoder also
            // drops cancelled work queued behind a large photo.
            try? await Task.sleep(for: .milliseconds(60))
            guard !Task.isCancelled, let result = await BasketImages.shared.load(row: row, file: file),
                  !Task.isCancelled, let self, panel.isVisible, line.basketOpen,
                  line.basketPick == row, line.basketSubPick == file else { return }
            let height = min(panel.frame.height, max(120, width * CGFloat(result.image.height) / CGFloat(result.image.width) + 42))
            preview.setFrame(NSRect(x: panel.frame.minX - width - 10, y: panel.frame.maxY - height,
                                    width: width, height: height), display: false)
            preview.contentView = NSHostingView(rootView: BasketPhoto(image: result.image, title: result.name, theme: line.theme))
            preview.orderFront(nil)
        }
    }

    init(line: Line) {
        self.line = line
        panel = SearchPanel()
        super.init()
        preview.animationBehavior = .none
        preview.isOpaque = false
        preview.isReleasedWhenClosed = false
        preview.ignoresMouseEvents = true
        preview.backgroundColor = .clear
        preview.hidesOnDeactivate = false
        preview.level = .floating
        preview.collectionBehavior = panel.collectionBehavior
        selection = Publishers.CombineLatest4(line.$basketPick, line.$basketSubPick, line.$theme, line.$basketMediaRevision)
            .sink { [weak self] _ in
                guard let self, !previewQueued else { return }
                previewQueued = true
                DispatchQueue.main.async { [weak self] in
                    self?.previewQueued = false
                    self?.updatePreview()
                }
            }
        panel.delegate = self
        panel.owner = self
        panel.contentView = NSHostingView(rootView: SearchField(
            line: line,
            onSubmit: { [weak self] in self?.onReturn() },
            onEscape: { [weak self] in self?.escape() }))
        panel.onEscape = { [weak self] in self?.escape() }
        // The basket list opens under the field: the panel grows down.
        watching = line.$basketOpen.dropFirst().removeDuplicates().sink { [weak self] open in
            DispatchQueue.main.async { self?.place(open: open) }
        }
    }

    /// Under the line, in the middle of its screen.
    func show(below lineFrame: NSRect) {
        self.lineFrame = lineFrame
        place(open: line.basketOpen)
        panel.makeKeyAndOrderFront(nil)
        updatePreview()
    }

    /// Just the field, or the field with the basket list under it, its top
    /// edge staying just under the line.
    private func place(open: Bool) {
        guard lineFrame != .zero else { return }
        let screenHeight = (panel.screen ?? NSScreen.main)?.visibleFrame.height ?? 900
        let size = open ? NSSize(width: Self.basketWidth, height: min(480, max(240, screenHeight - lineFrame.height - 60)))
                        : NSSize(width: 340, height: 40)
        panel.setFrame(NSRect(x: lineFrame.midX - size.width / 2, y: lineFrame.minY - size.height - 6,
                              width: size.width, height: size.height), display: true)
        updatePreview()
    }

    func hide() {
        panel.orderOut(nil)
        updatePreview()
    }

    /// Takes the keyboard back, after Quick Look had it.
    func refocus() {
        guard panel.isVisible else { return }
        panel.makeKeyAndOrderFront(nil)
    }

    /// The first Escape clears what was typed; the next one ends the search.
    private func escape() {
        if line.query.isEmpty { onEnd() } else { line.query = "" }
    }

    /// ← and → pick along the line instead of moving the caret; ⇧⏎, ⌘P and
    /// ⌘Y act on the pick; ⌘W tucks the line away and ⌘, opens Settings;
    /// a key you gave an action does it (T-085). Returns
    /// whether the key was taken. Not while an input method is composing:
    /// the arrows then belong to it. Nor while the caret is inside what was
    /// typed (`caretAtEnd` false: put there with a click, ⌥← or ⌘←): the
    /// arrows then move it, and once → brings it back to the end they pick
    /// again (T-070).
    func takes(_ event: NSEvent, composing: Bool, caretAtEnd: Bool = true) -> Bool {
        guard event.type == .keyDown, !composing else { return false }
        let mods = event.modifierFlags.intersection([.command, .option, .control, .shift])
        let key = event.charactersIgnoringModifiers?.lowercased()
        if mods == .shift, event.keyCode == UInt16(kVK_Return) || event.keyCode == UInt16(kVK_ANSI_KeypadEnter) { onPlainReturn(); return true }
        if mods == .command, key == "p" { onPin(); return true }
        if mods == .command, key == "y" { onQuickLook(); return true }
        // T-086: ⌘W tucks the line away, as Escape does with nothing typed.
        if mods == .command, key == "w" { onEnd(); return true }
        if mods == .command, key == "," { onSettings(); return true }
        if mods == .command, event.keyCode == UInt16(kVK_DownArrow), line.basketOpen { onToggleStack(); return true }
        if event.keyCode == UInt16(kVK_Tab), mods.isEmpty || mods == .shift { onTab(mods == .shift ? -1 : 1); return true }
        if let action = LineAction.matching(event) { onAction(action); return true }
        guard mods.isEmpty else { return false }
        switch event.keyCode {
        case UInt16(kVK_Space) where caretAtEnd && line.spacePreviews:
            if !event.isARepeat { onQuickLook() }
        case UInt16(kVK_LeftArrow) where caretAtEnd: onMove(-1)
        case UInt16(kVK_RightArrow) where caretAtEnd: onMove(1)
        case UInt16(kVK_DownArrow): onVertical(1)
        case UInt16(kVK_UpArrow): onVertical(-1)
        default: return false
        }
        return true
    }

    /// True while something borrows the keyboard and gives it back, as
    /// Quick Look does: the search waits instead of ending (review 2 #3).
    var keepsOpen: () -> Bool = { false }

    func windowDidResignKey(_ notification: Notification) {
        guard panel.isVisible, !keepsOpen() else { return }
        onEnd()
    }
}

/// Takes the keyboard without bringing EnCopy to the front, the way
/// Spotlight does, and floats over every app and Space.
private final class SearchPanel: NSPanel {
    var onEscape: () -> Void = {}
    weak var owner: SearchBar?

    init() {
        super.init(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel],
                   backing: .buffered, defer: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        level = .floating
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        hidesOnDeactivate = false
        isReleasedWhenClosed = false
    }

    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }
    override func cancelOperation(_ sender: Any?) { onEscape() }

    override func sendEvent(_ event: NSEvent) {
        if event.type == .leftMouseDown, let editor = firstResponder as? NSTextView,
           editor.bounds.contains(editor.convert(event.locationInWindow, from: nil)) {
            owner?.resumeTyping()
        }
        if event.type == .keyDown {
            let taken = MainActor.assumeIsolated {
                let editor = firstResponder as? NSTextView
                let caret = editor?.selectedRange()
                let atEnd = caret.map { $0.length == 0 && $0.location == (editor!.string as NSString).length } ?? true
                return owner?.takes(event, composing: editor?.hasMarkedText() ?? false, caretAtEnd: atEnd) ?? false
            }
            if taken { return }
        }
        super.sendEvent(event)
    }
}

private struct SearchField: View {
    @ObservedObject var line: Line
    let onSubmit: () -> Void
    let onEscape: () -> Void
    @FocusState private var focused: Bool
    @Environment(\.colorScheme) private var scheme

    var body: some View {
        // The model changes a turn before AppKit widens the panel. Keep
        // the field in place until the filters have their full width.
        GeometryReader { geometry in
            content(open: line.basketOpen && geometry.size.width >= SearchBar.basketWidth)
        }
        .onAppear { focused = true }
    }

    private func content(open: Bool) -> some View {
        let theme = line.theme
        return VStack(spacing: 0) {
            field(open: open).frame(height: 36)
                .background {
                    if open {
                        let inset = RoundedRectangle(cornerRadius: theme.basketCorner * 0.65, style: .continuous)
                        inset.fill(theme.fill(.text))
                            .overlay(inset.strokeBorder(theme.basketAccent.opacity(0.32), lineWidth: 1))
                    }
                }
                .padding(.horizontal, open ? 12 : 0)
                .padding(.top, open ? 12 : 0)
            if open {
                BasketKindChips(line: line).padding(.top, 7).padding(.bottom, 2)
                BasketListView(line: line).padding(.bottom, 8)
            }
        }
        .environment(\.colorScheme, open ? (theme == .neon ? .dark : .light) : scheme)
        .background {
            if open {
                BasketTray(theme: theme)
            } else {
                Color.clear.glassFrame(capsule: true)
            }
        }
        .overlay {
            if open {
                RoundedRectangle(cornerRadius: theme.basketCorner, style: .continuous)
                    .strokeBorder(theme.basketAccent.opacity(theme == .pixel ? 1 : 0.32),
                                  lineWidth: theme == .pixel ? 2 : 1)
                    .allowsHitTesting(false)
            }
        }
        .padding(2)
        // The rope springs on the next turn. Keep its animation from
        // resizing the panel or sliding results through the selection.
        .transaction { if line.basketOpen { $0.animation = nil } }
    }

    private func field(open: Bool) -> some View {
        HStack(spacing: 8) {
            Image(systemName: "magnifyingglass")
                .font(.system(size: 13, weight: .medium))
                .foregroundStyle(.secondary)
            // With the list open the chips under the field show the kind.
            if let kind = line.kindFilter, !open {
                Text(kind == .text ? L("Text") : kind == .link ? L("Links") : kind == .image ? L("Images") : L("Files"))
                    .font(.system(size: 11, weight: .semibold))
                    .padding(.horizontal, 7).padding(.vertical, 2)
                    .background(Capsule().fill(Color.accentColor.opacity(0.18)))
                    .fixedSize()
            }
            TextField(open ? L("Type to search the line and the basket") : L("Search all history"), text: $line.query)
                .textFieldStyle(.plain)
                .font(open ? line.theme.font(14) : .system(size: 14))
                .focused($focused)
                .onSubmit(onSubmit)
                .onExitCommand(perform: onEscape)
            if open && line.basketHasPreview { PreviewKeys(theme: line.theme, space: line.spacePreviews) }
            if line.isSearching && !open {
                Text(String(format: L("%d of %d"), line.matchCount, line.totalCount))
                    .font(.system(size: 11, weight: .medium).monospacedDigit())
                    .foregroundStyle(.secondary)
                    .fixedSize()
            }
        }
        .padding(.horizontal, 14)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

struct BasketPhoto: View {
    let image: CGImage
    let title: String
    let theme: Theme

    var body: some View {
        VStack(spacing: 7) {
            Image(decorative: image, scale: 1).resizable().scaledToFit()
                .clipShape(RoundedRectangle(cornerRadius: theme.basketCorner * 0.5, style: .continuous))
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            Text(title).font(theme.font(12, bold: true)).foregroundStyle(theme.basketAccent)
                .lineLimit(1).truncationMode(.middle)
        }
        .padding(10)
        .background(BasketTray(theme: theme))
        .overlay(RoundedRectangle(cornerRadius: theme.basketCorner, style: .continuous)
            .strokeBorder(theme.basketAccent.opacity(0.36)))
    }
}

struct PreviewKeys: View {
    let theme: Theme
    let space: Bool

    var body: some View {
        HStack(spacing: 5) {
            cap(space ? L("Space") : "⌘Y")
            Text(L("Quick Look"))
            cap("↑↓").padding(.leading, 4)
            Text(L("Switch files"))
        }
        .font(theme.font(11)).foregroundStyle(theme.basketAccent)
        .fixedSize().allowsHitTesting(false)
    }

    private func cap(_ value: String) -> some View {
        Text(value).font(theme.font(11, bold: true)).padding(.horizontal, 5).padding(.vertical, 2)
            .background(RoundedRectangle(cornerRadius: theme == .pixel ? 0 : 4).fill(theme.basketAccent.opacity(0.12)))
    }
}
