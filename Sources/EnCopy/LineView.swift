import SwiftUI

enum Layout {
    /// How big the photos hang, from Size in the menu bar. The clip, the rope
    /// and the glass frame keep their size; the photos and the room they take
    /// grow or shrink. Medium is the original size.
    enum Size: String, CaseIterable {
        case small, medium, large

        var scale: CGFloat {
            switch self {
            case .small: 0.8
            case .medium: 1
            case .large: 1.35
            }
        }
    }

    static var size: Size {
        get { Size(rawValue: UserDefaults.standard.string(forKey: "lineSize") ?? "") ?? .medium }
        set { UserDefaults.standard.set(newValue.rawValue, forKey: "lineSize") }
    }

    static var photoMaxHeight: CGFloat { (104 * size.scale).rounded() }
    static var cardWidth: CGFloat { (150 * size.scale).rounded() }
    static var spacing: CGFloat { cardWidth + 24 }
    static var panelHeight: CGFloat { photoMaxHeight + 106 }
    static let ropeTop: CGFloat = 10
    static let pinAbove: CGFloat = 9.5

    /// The rope hangs as a parabola from edge to edge of the screen.
    static func sag(width: CGFloat) -> CGFloat { min(30, width * 0.018) }

    static func anchorsPinned(_ pinned: Int, visible: Int) -> Bool {
        pinned > 0 && pinned < visible - 1
    }

    /// On a line that scrolls with pinned photos anchored, where the photos
    /// scrolling behind them should have faded out. Nil otherwise.
    static func pinnedEdge(count: Int, width: CGFloat, visible: Int, pinned: Int, scrolls: Bool) -> CGFloat? {
        guard scrolls, count > visible, anchorsPinned(pinned, visible: visible) else { return nil }
        return first(width: width, visible: visible) + CGFloat(pinned - 1) * spacing
    }

    /// The room before the basket's papers past the line's end (T-087), for
    /// the 「篮子」 tag hanging between.
    static let trailGap: CGFloat = 52
    /// How far in from each end of the screen the bunches hang (T-087).
    static let bunchInset: CGFloat = 80

    /// How far along a scrolling line a place is from the first: its places,
    /// and the room before the basket's papers once past it.
    static func offset(_ place: CGFloat, trailFrom: Int?) -> CGFloat {
        place * spacing + (trailFrom.map { place >= CGFloat($0) ? trailGap : 0 } ?? 0)
    }

    /// The leftmost place on a line that scrolls.
    static func first(width: CGFloat, visible: Int) -> CGFloat {
        width / 2 - CGFloat(visible - 1) * spacing / 2
    }

    /// Which place, counting from the left, the item at `index` hangs in.
    /// Items are stored oldest first with the pinned ones at the front; on
    /// the line the pinned ones keep their order left of the knot, and the
    /// rest hang newest first from the knot, older ones further right.
    /// The mapping is its own inverse: the item in place `p` is at index
    /// `slot(p, …)`.
    static func slot(_ index: Int, count: Int, pinned: Int) -> Int {
        index < pinned ? index : pinned + (count - 1 - index)
    }

    /// `sagScale`: 1 hangs at rest; less is pulled straighter (T-038).
    static func ropeY(x: CGFloat, width: CGFloat, sagScale: CGFloat = 1) -> CGFloat {
        guard width > 0 else { return ropeTop }
        let f = x / width
        return ropeTop + 4 * sag(width: width) * sagScale * f * (1 - f)
    }

    /// Photos hang `spacing` apart, centred, in the places `slot` gives.
    /// When there are more than the `visible` that fit: with Keep on line
    /// set, or the basket hanging past the end (`scrolls`), they keep their
    /// spacing, the newest stays in the first place past the knot, and
    /// `scroll` brings older ones in from the right.
    /// Otherwise (a line hung on a wider screen) they move closer together
    /// so none is past the edge.
    ///
    /// On a line that scrolls the pinned photos stay put at its left end,
    /// and the rest scroll behind them, unless they would leave almost no
    /// room for the rest.
    static func x(index: Int, count: Int, width: CGFloat, visible: Int, scroll: CGFloat,
                  pinned: Int = 0, scrolls: Bool = Line.keepOnLine != nil, trailFrom: Int? = nil) -> CGFloat {
        let place = CGFloat(slot(index, count: count, pinned: pinned))
        if scrolls && count > visible {
            let stays = anchorsPinned(pinned, visible: visible) && index < pinned
            return first(width: width, visible: visible) + offset(place, trailFrom: trailFrom) - (stays ? 0 : scroll)
        }
        let gaps = CGFloat(max(count - 1, 0))
        let step = gaps > 0 ? min(spacing, max(0, width - 200) / gaps) : spacing
        return width / 2 - gaps * step / 2 + place * step
    }
}

struct LineView: View {
    @ObservedObject var line: Line

    /// While searching, only what matches hangs, from the left as on any
    /// line: no knot, no pinned end, no scroll.
    private var shown: [Pegged] { line.shown }
    private var pinned: Int { line.layoutPinned }
    private var scroll: CGFloat { line.narrowsLine ? 0 : line.scroll }
    private var narrowed: Bool { line.narrowsLine || (line.kindFilter != nil && !line.basketOpen) }

    var body: some View {
        GeometryReader { geo in
            let width = geo.size.width
            ZStack(alignment: .topLeading) {
                Rope(width: width, sagScale: line.sagScale, theme: line.theme, active: line.revealed)

                if line.items.isEmpty && !line.isSearching {
                    Hint()
                        .position(x: width / 2, y: Layout.ropeY(x: width / 2, width: width) + 34)
                        .transition(.opacity)
                }

                if line.layoutPinned > 0, let x = knotX(width: width) {
                    Knot()
                        .position(x: x, y: Layout.ropeY(x: x, width: width, sagScale: line.sagScale) + 0.5)
                        .transition(.opacity)
                }

                ForEach(Array(shown.enumerated()), id: \.element.id) { index, item in
                    let x = Layout.x(index: index, count: shown.count, width: width,
                                     visible: line.visibleCount, scroll: scroll, pinned: pinned,
                                     scrolls: line.scrolls, trailFrom: line.trailFrom)
                    // On a line that scrolls, a photo reaching the edge of the
                    // screen, or the knot it slips behind, dims and stops taking
                    // clicks as soon as it starts to.
                    let bounds = index >= pinned ? scrollBounds(width: width) : nil
                    let cardLeft = x - Layout.cardWidth / 2, cardRight = x + Layout.cardWidth / 2
                    let out = bounds.map { cardLeft < $0.lowerBound || cardRight > $0.upperBound } == true
                    // On the left it fades gradually: whole in the first place,
                    // gone once halfway behind the limit.
                    let fadeIn = bounds.map { bounds -> CGFloat in
                        let gone = bounds.lowerBound - Layout.cardWidth / 2
                        let rest = firstLooseX(width: width) - Layout.cardWidth / 2
                        return min(1, max(0, (cardLeft - gone) / max(1, rest - gone)))
                    } ?? 1
                    let ropeY = Layout.ropeY(x: x, width: width, sagScale: line.sagScale)
                    PeggedView(item: item, line: line, sweepDelay: Motion.sweepDelay(x: x, width: width))
                        .frame(width: Layout.cardWidth, height: Layout.panelHeight - ropeY, alignment: .top)
                        // Photos scrolled towards an edge fade out before they reach it.
                        .opacity(min(1, max(0, min(x, width - x) / 90)) * fadeIn
                                 * (bounds.map { cardRight > $0.upperBound } == true ? 0.35 : 1))
                        .animation(.easeOut(duration: 0.2), value: out)
                        .allowsHitTesting(!out)
                        .zIndex(index < pinned ? 1 : 0)
                        // Left out of a search, a photo rises out of sight
                        // instead of falling: it is still on the line.
                        .transition(.opacity.combined(with: .offset(y: -40)))
                        .position(x: x, y: ropeY - Layout.pinAbove + (Layout.panelHeight - ropeY) / 2)
                }

                // T-087: papers bunched at the ends, only their edges showing:
                // on the right what is still to come, the basket's included,
                // on the left what has slid past.
                let bunches = line.bunches(width: width)
                ForEach([(bunches.left, false), (bunches.right, true)], id: \.1) { count, right in
                    if count > 0 {
                        let bx = right ? width - Layout.bunchInset : Layout.bunchInset
                        let by = Layout.ropeY(x: bx, width: width, sagScale: line.sagScale)
                        Bunch(count: count, right: right, theme: line.theme)
                            .position(x: bx, y: by - Layout.pinAbove + Bunch.height / 2)
                            .transition(.opacity)
                    }
                }
                if let from = line.trailFrom {
                    // Between the line's oldest and the basket's first.
                    let tx = Layout.first(width: width, visible: line.visibleCount)
                        + Layout.offset(CGFloat(from), trailFrom: from) - Layout.spacing / 2 - Layout.trailGap / 2 - scroll
                    if tx > 0, tx < width {
                        BasketTag(theme: line.theme)
                            .position(x: tx, y: Layout.ropeY(x: tx, width: width, sagScale: line.sagScale) + BasketTag.drop / 2)
                            .opacity(min(1, max(0, min(tx, width - tx) / 90)))
                    }
                }

                // The basket hangs off the end of the line, under the papers,
                // on a short cord from the rope (T-044), under the bunch there
                // when there is one (T-087); for ⌥C and for the pointer, not
                // for a peek (T-046).
                if line.revealed, line.basketCount > 0, line.handleShown {
                    let hx = width - Layout.bunchInset
                    let top = Layout.ropeY(x: hx, width: width, sagScale: line.sagScale)
                        + (bunches.right > 0 ? Bunch.height - Layout.pinAbove : 0)
                    let hy = Layout.panelHeight - 22
                    Path { p in
                        p.move(to: CGPoint(x: hx, y: top))
                        p.addLine(to: CGPoint(x: hx, y: hy - 14))
                    }
                    .stroke(line.theme == .neon ? Color.cyan.opacity(0.6) : Color(red: 0.55, green: 0.42, blue: 0.24).opacity(0.7),
                            style: StrokeStyle(lineWidth: 1.2, dash: [3, 2]))
                    .allowsHitTesting(false)
                    .transition(.opacity)
                    BasketHandle(line: line)
                        .position(x: hx, y: hy)
                        .transition(.opacity)
                }
            }
            // A search, Tab or ↓ leaving papers out closes the gaps without a
            // bounce; a new paper hung makes the rest step aside.
            .animation(narrowed ? Motion.slide : Motion.makeWay, value: shown.map(\.id))
            .animation(.easeInOut(duration: 0.3), value: line.items.isEmpty)
            .animation(Motion.makeWay, value: line.items.map(\.kept))
            // Tucked away, the whole line waits above the top edge and slides
            // out from under the menu bar, the way an auto-hiding Dock does.
            // With Reduce motion it only fades.
            .offset(y: line.revealed || Motion.reduced ? 0 : -(Layout.panelHeight + 12))
            .opacity(line.revealed || !Motion.reduced ? 1 : 0)
            .animation(Motion.panel(revealed: line.revealed, bySummon: line.cameBySummon), value: line.revealed)
        }
        .onPreferenceChange(HitRectsKey.self) { rects in
            line.hitRects = rects
        }
    }

    /// Where the first photo past the pinned ones hangs at rest on a
    /// scrolling line: the first place, or the one just past the knot.
    private func firstLooseX(width: CGFloat) -> CGFloat {
        let lead = Layout.anchorsPinned(pinned, visible: line.visibleCount) ? pinned : 0
        return Layout.first(width: width, visible: line.visibleCount) + CGFloat(lead) * Layout.spacing
    }

    /// Where a photo on a scrolling line stops being whole in view: the
    /// knot when pinned photos stay put, or else the left edge of the screen,
    /// and the right edge. Nil on a line that does not scroll.
    private func scrollBounds(width: CGFloat) -> ClosedRange<CGFloat>? {
        guard line.scrolls, shown.count > line.visibleCount else { return nil }
        let pinnedStay = Layout.pinnedEdge(count: shown.count, width: width,
                                           visible: line.visibleCount, pinned: pinned, scrolls: true) != nil
        let start = pinnedStay ? knotX(width: width) ?? 0 : 0
        return start...width
    }

    /// Halfway between the last pinned photo and the place past it, where
    /// the newest hangs. The empty place a pinned photo leaves still counts,
    /// so the knot stays put until the gaps close.
    private func knotX(width: CGFloat) -> CGFloat? {
        guard pinned > 0 else { return nil }
        let last = pinned - 1
        let count = shown.count
        let x = { (i: Int) in Layout.x(index: i, count: count, width: width,
                                       visible: line.visibleCount, scroll: scroll, pinned: pinned,
                                       scrolls: line.scrolls, trailFrom: line.trailFrom) }
        // On a line that scrolls, the pinned photos stay put, and the knot with them.
        if Layout.pinnedEdge(count: count, width: width, visible: line.visibleCount, pinned: pinned, scrolls: line.scrolls) != nil {
            return x(last) + Layout.spacing / 2
        }
        let next = pinned < count ? x(Layout.slot(pinned, count: count, pinned: pinned)) : x(last) + Layout.spacing
        return (x(last) + next) / 2
    }
}

/// Papers bunched at an end of the line (T-087), as on a real line when the
/// washing is pushed along: only their edges show. A thicker bunch, more
/// past that end. Its peg is the theme's own.
struct Bunch: View {
    let count: Int
    /// The bunch at the right end; its edges fan out towards the screen's edge.
    let right: Bool
    let theme: Theme

    static let height: CGFloat = 86

    /// One sheet, three, nine, 27, 81 and more: five at the most.
    static func sheets(_ count: Int) -> Int {
        guard count > 0 else { return 0 }
        var sheets = 1, next = 3
        while count >= next && sheets < 5 { sheets += 1; next *= 3 }
        return sheets
    }

    var body: some View {
        let n = Self.sheets(count)
        let away: CGFloat = right ? 1 : -1
        VStack(spacing: -12) {
            ThemePeg(theme: theme).scaleEffect(0.85, anchor: .top).zIndex(1)
            ZStack(alignment: .top) {
                ForEach(0..<n, id: \.self) { i in
                    let shape = RoundedRectangle(cornerRadius: min(theme.corner, 3), style: .continuous)
                    shape.fill(theme.fill(.text))
                        .overlay { if let (color, width) = theme.edge(.text) { shape.strokeBorder(color, lineWidth: width) } }
                        .frame(width: 18, height: 66 - CGFloat(i) * 6)
                        .shadow(color: .black.opacity(0.18), radius: 2, x: away, y: 1.5)
                        .rotationEffect(.degrees(Double(away) * Double(i) * 3), anchor: .top)
                        .offset(x: away * CGFloat(i) * 5)
                        .zIndex(Double(-i))
                }
            }
        }
        .frame(width: 56, height: Self.height, alignment: .top)
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }
}

/// The small tag between the line's oldest paper and the basket's first,
/// when you slide on past the end (T-087).
private struct BasketTag: View {
    let theme: Theme
    /// From the rope to the bottom of the tag.
    static let drop: CGFloat = 40

    var body: some View {
        VStack(spacing: 0) {
            Rectangle().fill(theme.soft(.text).opacity(0.6)).frame(width: 1, height: 12)
            HStack(spacing: 3) {
                Image(systemName: "basket").font(.system(size: 9, weight: .semibold))
                Text(L("Basket")).font(theme.font(10, bold: true))
            }
            .foregroundStyle(theme.ink(.link))
            .padding(.horizontal, 6).padding(.vertical, 4)
            .background(RoundedRectangle(cornerRadius: 3, style: .continuous).fill(theme.fill(.link)))
            .overlay { if let (color, width) = theme.edge(.link) { RoundedRectangle(cornerRadius: 3).strokeBorder(color, lineWidth: width) } }
            .shadow(color: .black.opacity(0.15), radius: 1.5, y: 1)
            .rotationEffect(.degrees(-4), anchor: .top)
        }
        .frame(height: Self.drop, alignment: .top)
        .allowsHitTesting(false)
    }
}

/// Where the line is tied: what hangs left of it is pinned and stays.
private struct Knot: View {
    var body: some View {
        ZStack {
            Ellipse()
                .fill(Color(white: 0.5))
                .frame(width: 7, height: 5.5)
                .shadow(color: .black.opacity(0.25), radius: 1, y: 1)
            // Two short loose ends hanging from it.
            Path { p in
                p.move(to: CGPoint(x: 3.5, y: 3))
                p.addQuadCurve(to: CGPoint(x: 1.5, y: 11), control: CGPoint(x: 3.8, y: 7))
                p.move(to: CGPoint(x: 4, y: 3))
                p.addQuadCurve(to: CGPoint(x: 6.5, y: 10), control: CGPoint(x: 4.5, y: 7))
            }
            .stroke(Color(white: 0.55), style: StrokeStyle(lineWidth: 1, lineCap: .round))
            .frame(width: 8, height: 12)
            .offset(y: 5)
        }
        .allowsHitTesting(false)
    }
}

/// The rope's curve. Its sag animates with the same spring that moves the
/// pegs, so they stay on it while it bounces; when the spring settles,
/// nothing is redrawn.
struct RopeCurve: Shape {
    let width: CGFloat
    var sagScale: CGFloat
    var animatableData: CGFloat {
        get { sagScale }
        set { sagScale = newValue }
    }

    func path(in rect: CGRect) -> Path {
        Path { p in
            let top = Layout.ropeTop
            p.move(to: CGPoint(x: -20, y: top))
            p.addQuadCurve(
                to: CGPoint(x: width + 20, y: top),
                control: CGPoint(x: width / 2, y: top + 2 * Layout.sag(width: width) * sagScale))
        }
    }
}

private struct Hint: View {
    var body: some View {
        Text(L("Take a screenshot and it will hang here"))
            .font(.system(size: 12, weight: .medium, design: .rounded))
            .foregroundStyle(.secondary)
            .padding(.horizontal, 12)
            .padding(.vertical, 6)
            .background(.regularMaterial, in: Capsule())
    }
}

/// Twine (T-034): two strands of brown twisted together, with a soft shadow
/// so it reads on any background. It fades out at both ends so it seems to
/// come from beyond the screen.
struct Rope: View {
    let width: CGFloat
    var sagScale: CGFloat = 1
    var theme: Theme = .paper
    var active = true
    @Environment(\.colorScheme) private var scheme

    private var path: RopeCurve { RopeCurve(width: width, sagScale: sagScale) }

    var body: some View {
        if theme != .paper {
            ThemeRopeStroke(theme: theme, curve: path, scheme: scheme, active: active)
                .mask(LinearGradient(stops: [
                    .init(color: .clear, location: 0),
                    .init(color: .black, location: 0.08),
                    .init(color: .black, location: 0.92),
                    .init(color: .clear, location: 1),
                ], startPoint: .leading, endPoint: .trailing))
                .allowsHitTesting(false)
        } else {
            paperRope
        }
    }

    private var paperRope: some View {
        ZStack {
            path.stroke(Color.black.opacity(0.24), lineWidth: 2.4).offset(y: 1.4).blur(radius: 1.3)
            path.stroke(scheme == .dark ? Color(red: 0.663, green: 0.541, blue: 0.369) : Color(red: 0.541, green: 0.427, blue: 0.271), lineWidth: 2.2)
            path.stroke(scheme == .dark ? Color(red: 0.831, green: 0.725, blue: 0.545) : Color(red: 0.788, green: 0.671, blue: 0.486),
                        style: StrokeStyle(lineWidth: 2.2, dash: [1.6, 3.4]))
        }
        .mask(
            LinearGradient(stops: [
                .init(color: .clear, location: 0),
                .init(color: .black, location: 0.08),
                .init(color: .black, location: 0.92),
                .init(color: .clear, location: 1),
            ], startPoint: .leading, endPoint: .trailing)
        )
        .allowsHitTesting(false)
    }
}

struct HitRectsKey: PreferenceKey {
    static var defaultValue: [UUID: CGRect] = [:]
    static func reduce(value: inout [UUID: CGRect], nextValue: () -> [UUID: CGRect]) {
        value.merge(nextValue()) { $1 }
    }
}
