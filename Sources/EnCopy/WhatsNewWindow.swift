import AppKit
import SwiftUI

/// The small window that tells what a version brings, once, after an update
/// (T-074): a picture when the version has a theme to show, a few lines, a
/// button to put that theme on, and one to open a page the version points to.
@MainActor
final class WhatsNewWindow {
    static let shared = WhatsNewWindow()
    private var window: NSWindow?

    func show(_ entry: WhatsNew.Entry, version: String, current: Theme, shortcut: Shortcut?, putOn: @escaping (Theme) -> Void) {
        window?.close()
        let w = NSWindow(contentRect: .zero, styleMask: [.titled, .closable], backing: .buffered, defer: false)
        w.title = String(format: L("New in EnCopy %@"), version)
        w.isReleasedWhenClosed = false
        w.contentView = NSHostingView(rootView: WhatsNewView(
            entry: entry, current: current, shortcut: shortcut,
            putOn: { [weak w] theme in putOn(theme); w?.close() },
            close: { [weak w] in w?.close() }))
        w.setContentSize(w.contentView?.fittingSize ?? NSSize(width: 420, height: 360))
        w.center()
        window = w
        NSApp.activate(ignoringOtherApps: true)
        w.makeKeyAndOrderFront(nil)
    }
}

private struct WhatsNewView: View {
    let entry: WhatsNew.Entry
    let current: Theme
    let shortcut: Shortcut?
    let putOn: (Theme) -> Void
    let close: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            if entry.showsBasket {
                BasketPreview(theme: current, shortcut: shortcut)
            }
            if let theme = entry.theme {
                ThemeScene(theme: theme, width: 372, height: 104, scale: 1.7)
                    .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
                    .overlay {
                        RoundedRectangle(cornerRadius: 10, style: .continuous).strokeBorder(.black.opacity(0.12), lineWidth: 1)
                    }
                    .accessibilityLabel(theme.title)
            }
            VStack(alignment: .leading, spacing: 8) {
                ForEach(entry.points, id: \.self) { point in
                    HStack(alignment: .firstTextBaseline, spacing: 6) {
                        Text("•").foregroundStyle(.secondary)
                        Text(point).fixedSize(horizontal: false, vertical: true)
                    }
                }
            }
            .font(.system(size: 13))
            HStack {
                Spacer()
                if let link = entry.link {
                    Button(link.title) { NSWorkspace.shared.open(link.url); close() }
                }
                Button(L("Got It"), action: close)
                    .keyboardShortcut(entry.theme == nil || entry.theme == current ? .defaultAction : .cancelAction)
                if let theme = entry.theme, theme != current {
                    Button(String(format: L("Use %@"), theme.title)) { putOn(theme) }
                        .keyboardShortcut(.defaultAction)
                }
            }
        }
        .padding(24)
        .frame(width: 420)
    }
}

/// A tiny basket with its own filter. No Line, history or pasteboard.
private struct BasketPreview: View {
    let theme: Theme
    let shortcut: Shortcut?
    @State private var filter: Line.Kind?

    var body: some View {
        VStack(spacing: 12) {
            HStack(spacing: 6) {
                Label(L("Open the basket"), systemImage: "basket")
                    .font(.headline)
                Spacer()
                if let shortcut, shortcut.hasReadableLabel {
                    key(shortcut.display)
                } else {
                    Label(L("Show line"), systemImage: "menubar.rectangle").font(.callout)
                }
                Image(systemName: "arrow.right").font(.caption).foregroundStyle(.secondary)
                key("↓")
            }
            VStack(spacing: 8) {
                HStack {
                    Text(L("Try a filter in this sample basket"))
                    Spacer()
                    Text(theme.title)
                }
                .font(theme.font(12, bold: true))
                .foregroundStyle(theme.basketAccent)
                HStack(spacing: 6) {
                    BasketKindButton(theme: theme, title: L("All"), dot: nil, count: "2",
                                     on: filter == nil) { filter = nil }
                    BasketKindButton(theme: theme, title: L("Text"), dot: KindTag.color(.text), count: "1",
                                     on: filter == .text) { filter = .text }
                    BasketKindButton(theme: theme, title: L("Links"), dot: KindTag.color(.link), count: "1",
                                     on: filter == .link) { filter = .link }
                }
                VStack(spacing: 6) {
                    if filter != .link {
                        row(.text, .text, L("Meet at the bookshop"), "14:30", picked: true)
                    }
                    if filter != .text {
                        row(.link, .link, "books.example", "14:26", picked: filter == .link)
                    }
                }
                .frame(height: 86, alignment: .top)
            }
            .padding(14)
            .background(BasketTray(theme: theme))
        }
    }

    private func key(_ symbol: String) -> some View {
        Text(verbatim: symbol)
            .font(.system(size: 13, weight: .semibold))
            .frame(minWidth: 22, minHeight: 22)
            .padding(.horizontal, 4)
            .background(.quaternary, in: RoundedRectangle(cornerRadius: 5))
    }

    private func row(_ tag: Line.Tag, _ card: Theme.Card, _ title: String, _ time: String, picked: Bool) -> some View {
        HStack(spacing: 8) {
            Image(systemName: KindTag.symbol(tag)).foregroundStyle(KindTag.color(tag))
                .frame(width: 16)
            Text(KindTag.label(tag)).font(.caption).frame(width: 36, alignment: .leading)
            Text(title).font(theme.font(13, bold: true, code: card == .link))
            Spacer()
            Text(time).font(theme.font(11, code: true)).opacity(0.8)
        }
        .lineLimit(1)
        .foregroundStyle(theme.ink(card))
        .padding(.horizontal, 14)
        .frame(height: 40)
        .background(PaperStrip(theme: theme, card: card))
        .basketSelection(picked, theme: theme)
        .accessibilityElement(children: .combine)
        .accessibilityAddTraits(picked ? .isSelected : [])
    }
}
