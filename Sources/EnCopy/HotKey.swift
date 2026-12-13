import AppKit
import Carbon

/// A global shortcut through the Carbon hot key API. Unlike a global key
/// monitor, it needs no Accessibility permission. It lasts as long as the
/// object.
final class HotKey {
    private var ref: EventHotKeyRef?
    private let id: UInt32
    private static var actions: [UInt32: () -> Void] = [:]
    private static var nextID: UInt32 = 1
    private static var handlerInstalled = false

    /// Nil when the combination cannot be registered, for example because
    /// another app already took it.
    init?(_ shortcut: Shortcut, action: @escaping () -> Void) {
        // One handler for the app, whatever the shortcuts. It finds which one
        // was pressed by its id.
        if !HotKey.handlerInstalled {
            var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
            InstallEventHandler(GetApplicationEventTarget(), { _, event, _ in
                var pressed = EventHotKeyID()
                GetEventParameter(event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
                                  nil, MemoryLayout<EventHotKeyID>.size, nil, &pressed)
                DispatchQueue.main.async { HotKey.actions[pressed.id]?() }
                return noErr
            }, 1, &spec, nil, nil)
            HotKey.handlerInstalled = true
        }
        id = HotKey.nextID
        HotKey.nextID += 1
        let hotKeyID = EventHotKeyID(signature: OSType(0x454E_4350), id: id) // "ENCP"
        let status = RegisterEventHotKey(UInt32(shortcut.keyCode), UInt32(shortcut.carbonModifiers), hotKeyID,
                                         GetApplicationEventTarget(), 0, &ref)
        guard status == noErr, ref != nil else { return nil }
        HotKey.actions[id] = action
    }

    deinit {
        if let ref { UnregisterEventHotKey(ref) }
        HotKey.actions[id] = nil
    }
}

/// A global shortcut: ⌥C summons the line. It can be changed or removed.
struct Shortcut: Equatable {
    var keyCode: Int
    var modifiers: NSEvent.ModifierFlags
    /// The key as typed, for the menu: "c", " ", "1".
    var key: String

    static let standard = Shortcut(keyCode: kVK_ANSI_C, modifiers: [.option], key: "c")

    /// The key that types this letter with Command held, in a keyboard
    /// layout, by default the one in use.
    static func keyCode(typing letter: String,
                        in source: TISInputSource? = TISCopyCurrentKeyboardLayoutInputSource()?.takeRetainedValue()) -> Int? {
        guard let source, let data = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData) else { return nil }
        let layout = Unmanaged<CFData>.fromOpaque(data).takeUnretainedValue() as Data
        return layout.withUnsafeBytes { bytes -> Int? in
            guard let keys = bytes.baseAddress?.assumingMemoryBound(to: UCKeyboardLayout.self) else { return nil }
            let command = UInt32((cmdKey >> 8) & 0xFF)
            for code in 0..<128 {
                var dead: UInt32 = 0
                var chars = [UniChar](repeating: 0, count: 4)
                var length = 0
                let status = UCKeyTranslate(keys, UInt16(code), UInt16(kUCKeyActionDown), command,
                                            UInt32(LMGetKbdType()), OptionBits(kUCKeyTranslateNoDeadKeysBit),
                                            &dead, chars.count, &length, &chars)
                if status == noErr, String(utf16CodeUnits: chars, count: length).lowercased() == letter { return code }
            }
            return nil
        }
    }

    /// The user's choice for summoning the line. Nil means no shortcut at all.
    static var current: Shortcut? {
        get { saved("shortcut") ?? standard }
        set { save(newValue, "shortcut") }
    }

    /// Nil when never changed, so the standard one applies; `.some(nil)`
    /// when removed.
    fileprivate static func saved(_ defaultsKey: String) -> Shortcut?? {
        guard let saved = UserDefaults.standard.dictionary(forKey: defaultsKey) else { return nil }
        guard let code = saved["keyCode"] as? Int, let flags = saved["modifiers"] as? UInt,
              let key = saved["key"] as? String else { return .some(nil) }
        return Shortcut(keyCode: code, modifiers: NSEvent.ModifierFlags(rawValue: flags), key: key)
    }

    fileprivate static func save(_ shortcut: Shortcut?, _ defaultsKey: String) {
        UserDefaults.standard.set(shortcut.map {
            ["keyCode": $0.keyCode, "modifiers": $0.modifiers.rawValue, "key": $0.key] as [String: Any]
        } ?? [:], forKey: defaultsKey)
    }

    /// From a key press, if it makes a usable global shortcut: it needs
    /// Command, Control or Option, so typing alone never triggers it.
    init?(event: NSEvent) {
        let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
        guard !flags.intersection([.command, .control, .option]).isEmpty,
              let key = event.charactersIgnoringModifiers?.lowercased(), !key.isEmpty else { return nil }
        self.init(keyCode: Int(event.keyCode), modifiers: flags, key: key)
    }

    init(keyCode: Int, modifiers: NSEvent.ModifierFlags, key: String) {
        self.keyCode = keyCode
        self.modifiers = modifiers
        self.key = key
    }

    /// A key press is this shortcut: the same key, the same modifiers, by
    /// where the key is, so an input method in use does not change it.
    func matches(_ event: NSEvent) -> Bool {
        event.type == .keyDown && Int(event.keyCode) == keyCode
            && event.modifierFlags.intersection([.command, .control, .option, .shift]) == modifiers
    }

    /// Why this cannot bring the line down, or nil when it can: a key given
    /// to something on the line would never reach it (T-085).
    static func conflictForSummon(_ shortcut: Shortcut) -> String? {
        LineAction.allCases.first { $0.shortcut.map(shortcut.sameKey) == true }
            .map { String(format: L("%@ is already the key for “%@”"), shortcut.display, $0.title) }
    }

    /// The same key and modifiers, whatever the key typed when recorded.
    fileprivate func sameKey(_ other: Shortcut) -> Bool { keyCode == other.keyCode && modifiers == other.modifiers }

    var carbonModifiers: Int {
        var carbon = 0
        if modifiers.contains(.command) { carbon |= cmdKey }
        if modifiers.contains(.control) { carbon |= controlKey }
        if modifiers.contains(.option) { carbon |= optionKey }
        if modifiers.contains(.shift) { carbon |= shiftKey }
        return carbon
    }

    /// As macOS writes it in menus: ⌃⌥⇧⌘ and the key.
    var display: String {
        var text = ""
        if modifiers.contains(.control) { text += "⌃" }
        if modifiers.contains(.option) { text += "⌥" }
        if modifiers.contains(.shift) { text += "⇧" }
        if modifiers.contains(.command) { text += "⌘" }
        return text + keyName
    }

    /// AppKit encodes special keys as controls or private-use characters.
    /// Only translate for display. Registration and matching use the original key.
    private var keyName: String {
        guard key.unicodeScalars.count == 1, let scalar = key.unicodeScalars.first else { return key.uppercased() }
        let value = Int(scalar.value)
        switch value {
        case NSF1FunctionKey...NSF35FunctionKey: return "F\(value - NSF1FunctionKey + 1)"
        case NSUpArrowFunctionKey: return "↑"
        case NSDownArrowFunctionKey: return "↓"
        case NSLeftArrowFunctionKey: return "←"
        case NSRightArrowFunctionKey: return "→"
        case NSHomeFunctionKey: return "↖"
        case NSEndFunctionKey: return "↘"
        case NSPageUpFunctionKey: return "⇞"
        case NSPageDownFunctionKey: return "⇟"
        case NSDeleteFunctionKey: return "⌦"
        case NSClearLineFunctionKey: return "⌧"
        case 0x03: return "⌤"
        case 0x09, 0x19: return "⇥"
        case 0x0D: return "↩"
        case 0x1B: return "⎋"
        case 0x20: return L("Space")
        case 0x7F: return "⌫"
        default: return key.uppercased()
        }
    }

    /// An unlabelled key is no help as an instruction. The update window
    /// can show the menu command instead.
    var hasReadableLabel: Bool {
        !key.isEmpty && !display.unicodeScalars.contains {
            $0.properties.generalCategory == .privateUse || CharacterSet.controlCharacters.contains($0)
        }
    }
}

/// What a key of your own does while the line is down (T-085): what the
/// item of the same name in a card's menu does, to the pick — the list's
/// when it is open. None has a key until you give it one in Settings, and
/// they are never global: only the search field under the line hears them.
enum LineAction: String, CaseIterable {
    case copy, copyPath, open, openLink, hold, markup, showInFinder, saveToDesktop, takeDown, moveToTrash

    /// The card menu's own words for it.
    var title: String {
        switch self {
        case .copy: L("Copy")
        case .copyPath: L("Copy Path")
        case .open: L("Open")
        case .openLink: L("Open Link")
        case .hold: L("Hold")
        case .markup: L("Markup")
        case .showInFinder: L("Show in Finder")
        case .saveToDesktop: L("Save to Desktop")
        case .takeDown: L("Take down")
        case .moveToTrash: L("Move to Trash")
        }
    }

    /// Its key, or nil: none until set, and none again once removed.
    var shortcut: Shortcut? {
        get { Shortcut.saved("lineKey." + rawValue) ?? nil }
        nonmutating set { Shortcut.save(newValue, "lineKey." + rawValue) }
    }

    /// The action a key press is the key of, if any.
    static func matching(_ event: NSEvent) -> LineAction? {
        allCases.first { $0.shortcut?.matches(event) == true }
    }

    /// Keys that move along the line and edit the search field, whatever
    /// the modifiers: arrows, Return, Tab, Delete, Escape.
    private static let lineKeys: Set<Int> = [kVK_LeftArrow, kVK_RightArrow, kVK_UpArrow, kVK_DownArrow, kVK_Return,
                                             kVK_ANSI_KeypadEnter, kVK_Tab, kVK_Delete, kVK_ForwardDelete, kVK_Escape]
    /// What the line and the field already do with ⌘: pin, Quick Look,
    /// close, Settings (T-086), and the field's own editing.
    private static let taken: [(NSEvent.ModifierFlags, String)] = [
        (.command, "p"), (.command, "y"), (.command, "w"), (.command, ","),
        (.command, "a"), (.command, "c"), (.command, "v"), (.command, "x"), (.command, "z"), ([.command, .shift], "z"),
    ]

    /// Why a combination cannot be this action's key, or nil when it can.
    func conflict(_ shortcut: Shortcut) -> String? {
        if Self.lineKeys.contains(shortcut.keyCode) { return L("Arrows, Return, Tab, Delete and Escape stay with the line") }
        if Self.taken.contains(where: { $0.0 == shortcut.modifiers && $0.1 == shortcut.key }) {
            return String(format: L("%@ already does something while the line is down"), shortcut.display)
        }
        if let summon = Shortcut.current, summon.sameKey(shortcut) {
            return String(format: L("%@ brings the line down"), shortcut.display)
        }
        if let other = Self.allCases.first(where: { $0 != self && $0.shortcut.map(shortcut.sameKey) == true }) {
            return String(format: L("%@ is already the key for “%@”"), shortcut.display, other.title)
        }
        return nil
    }
}

/// ⌘W in EnCopy's own windows (T-086). An app that lives in the menu bar
/// has no File menu to give it, so EnCopy closes them itself: the ones with
/// a close button — Settings, Clean Up History, What's New — and never a
/// borderless panel such as the line or its search field.
enum CommandW {
    static func closes(_ event: NSEvent, in window: NSWindow?) -> Bool {
        guard event.type == .keyDown, let window, window.styleMask.contains(.closable) else { return false }
        return event.modifierFlags.intersection([.command, .option, .control, .shift]) == .command
            && event.charactersIgnoringModifiers?.lowercased() == "w"
    }
}

/// Asks for a new shortcut in a small window: the next key press with
/// Command, Control or Option becomes it. Escape cancels and Delete leaves
/// the line without a shortcut.
@MainActor
final class ShortcutRecorder: NSObject, NSWindowDelegate {
    static let shared = ShortcutRecorder()

    private var window: NSWindow?
    private var monitor: Any?
    private var done: ((Shortcut??) -> Void)?

    /// Calls back with the new shortcut, `.some(nil)` for none, or nil if
    /// cancelled. `check` says why a key cannot be taken; the window then
    /// says so and waits for another (T-085).
    func record(prompt: String, check: @escaping (Shortcut) -> String? = { _ in nil },
                _ done: @escaping (Shortcut??) -> Void) {
        finish(nil)
        self.done = done

        let title = NSTextField(labelWithString: prompt)
        title.font = .systemFont(ofSize: 15, weight: .semibold)
        let hint = NSTextField(labelWithString: L("Escape cancels. Delete removes the shortcut."))
        hint.font = .systemFont(ofSize: 12)
        hint.textColor = .secondaryLabelColor
        let stack = NSStackView(views: [title, hint])
        stack.orientation = .vertical
        stack.spacing = 6
        stack.edgeInsets = NSEdgeInsets(top: 22, left: 28, bottom: 22, right: 28)

        let window = NSWindow(contentRect: .zero, styleMask: [.titled, .closable], backing: .buffered, defer: false)
        window.title = L("Change Shortcut")
        window.contentView = stack
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.center()
        self.window = window
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)

        monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self, event.window === self.window else { return event }
            let plain = event.modifierFlags.intersection([.command, .control, .option, .shift]).isEmpty
            if event.keyCode == UInt16(kVK_Escape) && plain {
                self.finish(nil)
            } else if (event.keyCode == UInt16(kVK_Delete) || event.keyCode == UInt16(kVK_ForwardDelete)) && plain {
                self.finish(.some(nil))
            } else if let shortcut = Shortcut(event: event) {
                if let reason = check(shortcut) {
                    hint.stringValue = reason
                    hint.textColor = .systemRed
                    self.window?.setContentSize(stack.fittingSize)
                    NSSound.beep()
                } else {
                    self.finish(.some(shortcut))
                }
            } else {
                NSSound.beep()
            }
            return nil
        }
    }

    func windowWillClose(_ notification: Notification) {
        guard (notification.object as? NSWindow) === window else { return }
        window = nil
        finish(nil)
    }

    private func finish(_ result: Shortcut??) {
        if let monitor { NSEvent.removeMonitor(monitor) }
        monitor = nil
        let done = self.done
        self.done = nil
        window?.close()
        window = nil
        done?(result)
    }
}
