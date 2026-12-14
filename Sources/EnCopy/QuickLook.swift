import AppKit
import Quartz

/// A quick look at a photo without opening it: the same Quick Look window
/// Finder shows. Space with the pointer on a photo, a force click, or Quick
/// Look from its menu. The arrow keys go through the rest of the line, and
/// Space or Escape closes it.
///
/// The line never takes the keyboard from the app you are in: Space is only
/// borrowed while the pointer rests on a photo, and the window takes the
/// keyboard once it is open.
@MainActor
final class QuickLook: NSObject, QLPreviewPanelDataSource, QLPreviewPanelDelegate {
    static let shared = QuickLook()

    private weak var basketScreen: NSScreen?
    private var moveInBasket: ((Int, Bool) -> URL?)?
    private var urls: [URL] = []

    /// Called when the window closes, to give the keyboard back.
    var onClosed: () -> Void = {}

    /// From opening until it closes again: the line's search waits meanwhile.
    private(set) var isLending = false
    /// The app in front before Quick Look took over, given the front back after.
    private var before: NSRunningApplication?
    /// Waiting for EnCopy to resign active before the keyboard goes back.
    private var resigned: NSObjectProtocol?

    var isOpen: Bool { QLPreviewPanel.sharedPreviewPanelExists() && QLPreviewPanel.shared()?.isVisible == true }

    func close() { QLPreviewPanel.shared()?.orderOut(nil) }

    func show(_ urls: [URL], at index: Int, screen: NSScreen? = nil, moveInBasket: ((Int, Bool) -> URL?)? = nil) {
        guard !urls.isEmpty, let panel = QLPreviewPanel.shared() else { return }
        self.urls = urls
        self.moveInBasket = moveInBasket
        basketScreen = screen
        isLending = true
        let front = NSWorkspace.shared.frontmostApplication
        if front?.processIdentifier != ProcessInfo.processInfo.processIdentifier { before = front }
        NSApp.activate(ignoringOtherApps: true)
        // Quick Look asks the responder chain who controls it; with no
        // window of ours that is the app delegate, which hands it to us.
        panel.updateController()
        panel.reloadData()
        panel.currentPreviewItemIndex = index
        panel.makeKeyAndOrderFront(nil)
        // Nonactivating search panels do not change the system's main screen.
        // Keep Quick Look beside the basket even when it opens on a second display.
        followBasket(panel, on: screen)
    }

    // Quick Look adjusts its frame again when the next document has loaded.
    // A deliberate drag chooses the screen for subsequent documents instead.
    func windowDidChangeScreen(_ notification: Notification) {
        guard basketScreen != nil, let panel = notification.object as? QLPreviewPanel, panel.isVisible else { return }
        if NSEvent.pressedMouseButtons != 0 { basketScreen = panel.screen }
        followBasket(panel, on: basketScreen)
    }

    private func followBasket(_ panel: QLPreviewPanel, on screen: NSScreen?) {
        if let screen, screen != panel.screen {
            let area = screen.visibleFrame
            panel.setFrameOrigin(NSPoint(x: area.midX - panel.frame.width / 2,
                                         y: area.midY - panel.frame.height / 2))
        }
    }

    func take(_ panel: QLPreviewPanel) {
        panel.dataSource = self
        panel.delegate = self
    }

    func release(_ panel: QLPreviewPanel) {
        panel.dataSource = nil
        panel.delegate = nil
        urls = []
        moveInBasket = nil
        basketScreen = nil
        // The app you were in comes back to the front, so ⏎ pastes into it.
        // As it does, EnCopy stops being the active app and the line's search
        // loses the keyboard; were the lending over by then, the search would
        // end (seen on the T-047 walk: ⌘Y to close tucked the line away). So
        // the lending ends, and the search gets the keyboard back, once EnCopy
        // has resigned active.
        guard let app = before, !app.isTerminated, NSApp.isActive else {
            before = nil
            isLending = false
            onClosed()
            return
        }
        before = nil
        resigned = NotificationCenter.default.addObserver(
            forName: NSApplication.didResignActiveNotification, object: NSApp, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated {
                guard let self, let waiting = self.resigned else { return }
                NotificationCenter.default.removeObserver(waiting)
                self.resigned = nil
                self.isLending = false
                self.onClosed()
            }
        }
        app.activate()
    }

    // MARK: QLPreviewPanelDataSource

    nonisolated func numberOfPreviewItems(in panel: QLPreviewPanel!) -> Int {
        MainActor.assumeIsolated { urls.count }
    }

    nonisolated func previewPanel(_ panel: QLPreviewPanel!, previewItemAt index: Int) -> QLPreviewItem! {
        MainActor.assumeIsolated { urls.indices.contains(index) ? urls[index] as NSURL : nil }
    }

    // MARK: QLPreviewPanelDelegate

    /// Left and right go to the photo before or after it on the line.
    nonisolated func previewPanel(_ panel: QLPreviewPanel!, handle event: NSEvent!) -> Bool {
        guard event.type == .keyDown, let panel else { return false }
        // ⌘Y again, Return or Escape closes it; the keyboard goes back to
        // the line's search, so ⏎ never lands in Quick Look (review #12).
        let closes = (event.modifierFlags.contains(.command) && event.charactersIgnoringModifiers?.lowercased() == "y")
            || event.keyCode == 36 || event.keyCode == 53 || event.keyCode == 49
        if closes {
            if event.keyCode == 49 && event.isARepeat { return true }
            MainActor.assumeIsolated { panel.orderOut(nil) }
            return true
        }
        let step: Int
        switch Int(event.keyCode) {
        case 123, 126: step = -1 // left arrow
        case 124, 125: step = 1 // right arrow
        default: return false
        }
        return MainActor.assumeIsolated {
            let vertical = event.keyCode >= 125
            if let moveInBasket {
                if let url = moveInBasket(step, vertical) {
                    urls = [url]
                    panel.reloadData()
                    panel.currentPreviewItemIndex = 0
                    followBasket(panel, on: basketScreen)
                }
                return true
            }
            if vertical { return false }
            let next = panel.currentPreviewItemIndex + step
            guard urls.indices.contains(next) else { return true }
            panel.currentPreviewItemIndex = next
            return true
        }
    }
}
