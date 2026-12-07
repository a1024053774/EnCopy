import AppKit
import SwiftUI
import SQLite3
import CryptoKit
import UniformTypeIdentifiers

// Read-only study harness. Isolated home (CFFIXED_USER_HOME), private pasteboard.
enum Inbox { static var folder: URL! }

@MainActor func ms(_ n: Int = 7, _ body: () -> Void) -> (Double, Double) {
    body()   // warm
    var t: [Double] = []
    for _ in 0..<n { let a = DispatchTime.now().uptimeNanoseconds; body(); t.append(Double(DispatchTime.now().uptimeNanoseconds - a) / 1e6) }
    t.sort(); return (t[n / 2], t[n - 1])
}
@MainActor func row(_ name: String, _ n: Int = 7, _ body: () -> Void) {
    let r = ms(n, body); print(String(format: "%@\t%.1f\t%.1f", name, r.0, r.1)); fflush(stdout)
}
func cpu() -> Double { var r = rusage(); getrusage(RUSAGE_SELF, &r)
    func s(_ t: timeval) -> Double { Double(t.tv_sec) + Double(t.tv_usec) / 1e6 }
    return s(r.ru_utime) + s(r.ru_stime) }
@MainActor func pump(_ s: Double) { RunLoop.main.run(until: Date().addingTimeInterval(s)) }

nonisolated(unsafe) var dump: [String] = []
let zh = ["晾衣绳", "发票", "会议纪要", "今天下午三点", "性能优化", "历史记录", "剪贴板", "登机牌", "项目计划", "这是一段比较长的中文说明文字"]
let en = ["performance", "invoice", "let value = compute()", "the quick brown fox", "meeting notes", "branch", "release", "func main() {", "return nil", "database"]

func noisyPNG(_ width: Int, _ height: Int) throws -> Data {
    let context = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
                            space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    context.setFillColor(CGColor(red: 0.12, green: 0.14, blue: 0.18, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    let block = 64
    for y in stride(from: 0, to: height, by: block) {
        for x in stride(from: 0, to: width, by: block) {
            let r = CGFloat(arc4random_uniform(180) + 40) / 255
            let g = CGFloat(arc4random_uniform(180) + 40) / 255
            let b = CGFloat(arc4random_uniform(180) + 40) / 255
            context.setFillColor(CGColor(red: r, green: g, blue: b, alpha: 1))
            context.fill(CGRect(x: x, y: y, width: min(block, width - x), height: min(block, height - y)))
        }
    }
    let data = NSMutableData()
    let output = CGImageDestinationCreateWithData(data, UTType.png.identifier as CFString, 1, nil)!
    CGImageDestinationAddImage(output, context.makeImage()!, nil)
    guard CGImageDestinationFinalize(output) else { throw NSError(domain: "perf", code: 1) }
    return data as Data
}

func randomPNG(_ width: Int, _ height: Int) throws -> Data {
    var bytes = [UInt8](repeating: 0, count: width * height * 4)
    arc4random_buf(&bytes, bytes.count)
    for i in stride(from: 3, to: bytes.count, by: 4) { bytes[i] = 255 }
    let context = CGContext(data: &bytes, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
                            space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    let data = NSMutableData()
    let output = CGImageDestinationCreateWithData(data, UTType.png.identifier as CFString, 1, nil)!
    CGImageDestinationAddImage(output, context.makeImage()!, nil)
    guard CGImageDestinationFinalize(output) else { throw NSError(domain: "perf", code: 1) }
    return data as Data
}

@MainActor func seed(_ n: Int) -> History {
    let h = History()
    let notes = DataFolder.url.appendingPathComponent("Notes", isDirectory: true)
    try! FileManager.default.createDirectory(at: notes, withIntermediateDirectories: true)
    var db: OpaquePointer?; sqlite3_open(DataFolder.url.appendingPathComponent("History.sqlite").path, &db)
    sqlite3_exec(db, "PRAGMA synchronous=OFF; BEGIN", nil, nil, nil)
    var a: OpaquePointer?, b: OpaquePointer?
    sqlite3_prepare_v2(db, "INSERT INTO item (id,path,hash,modified,used,app) VALUES (?,?,?,?,?,?)", -1, &a, nil)
    sqlite3_prepare_v2(db, "INSERT INTO item_text (rowid,text) VALUES (?,?)", -1, &b, nil)
    let T = unsafeBitCast(-1, to: sqlite3_destructor_type.self)
    let now = Date().timeIntervalSince1970
    var rng: UInt64 = 42
    func r(_ m: Int) -> Int { rng = rng &* 6364136223846793005 &+ 1442695040888963407; return Int((rng >> 33) % UInt64(m)) }
    for i in 1...n {
        var text = "item \(i) "
        if i % 10 == 0 { text = "https://example.com/page/\(i)?q=\(r(9999))" }
        else { for _ in 0..<(3 + r(25)) { text += (r(2) == 0 ? zh[r(zh.count)] : en[r(en.count)]) + " " } }
        let name = String(format: "Text 2026-01-01 at %08d.txt", i)
        FileManager.default.createFile(atPath: notes.appendingPathComponent(name).path, contents: Data(text.utf8))
        sqlite3_bind_int64(a, 1, Int64(i)); sqlite3_bind_text(a, 2, "Notes/" + name, -1, T)
        var hash = UInt64(i); sqlite3_bind_blob(a, 3, &hash, 8, T)
        sqlite3_bind_double(a, 4, now); sqlite3_bind_double(a, 5, now - Double(r(300 * 86400)))
        sqlite3_bind_text(a, 6, "com.apple.Safari", -1, T); sqlite3_step(a); sqlite3_reset(a)
        sqlite3_bind_int64(b, 1, Int64(i)); sqlite3_bind_text(b, 2, SearchIndex.fold(text), -1, T); sqlite3_step(b); sqlite3_reset(b)
    }
    sqlite3_finalize(a); sqlite3_finalize(b); sqlite3_exec(db, "COMMIT", nil, nil, nil); sqlite3_close(db)
    return h
}

@main struct Bench {
    @MainActor static func main() {
        _ = NSApplication.shared; NSApp.setActivationPolicy(.accessory)
        let args = CommandLine.arguments
        precondition(ProcessInfo.processInfo.environment["CFFIXED_USER_HOME"].map { DataFolder.url.path.contains("/" + URL(fileURLWithPath: $0).lastPathComponent + "/Library/") } ?? false, "not isolated: \(DataFolder.url.path)")
        Inbox.folder = DataFolder.url.appendingPathComponent("Screenshots", isDirectory: true)
        let pb = NSPasteboard.withUniqueName()
        switch args[1] {
        case "db":
            let n = Int(args[2])!
            let h = seed(n)
            let line = Line(pasteboard: pb, desktop: DataFolder.url, history: h)
            print("# \(n) items: name, median ms, max ms")
            row("come down: countBasket") { line.countBasket() }
            for q in ["a", "发票", "performance", "zxqv"] {
                let w = SearchIndex.words(q)
                let f = h.search(w, onLine: [], limit: 12); dump.append("search \(q) \(f.basketTotal) " + f.basket.map(\.path).joined(separator: "|"))
                row("search \(q)") { _ = h.search(w, onLine: [], limit: 12) }
            }
            row("open basket list", 5) { line.openBasket(); line.closeBasket() }
            line.openBasket()
            for q in ["a", "发票", "performance"] { row("type in basket \(q)", 5) { line.query = q }; dump.append("basket \(q) \(line.basketMatchCount) \(line.basketCount) \(line.basketKindCounts.map { "\($0)" }.sorted()) " + line.basketRows.map(\.url.path).joined(separator: "\n")) }
            line.query = ""; line.closeBasket()
            var f = CleanupFilter(); f.olderThanDays = 30
            row("cleanup preview, >30 days", 5) { _ = f.candidates(history: h, onLine: [], isKeptImage: { _ in false }) }
            f.kind = .text
            row("cleanup preview, >30 days + text", 3) { _ = f.candidates(history: h, onLine: [], isKeptImage: { _ in false }) }
            for k in [nil, Line.Kind.text, .link] { for t in ["", "发票"] { var g = CleanupFilter(); g.olderThanDays = 30; g.kind = k; g.text = t
                dump.append("cleanup " + g.candidates(history: h, onLine: [], isKeptImage: { _ in false }).map(\.path).joined(separator: "\n")) } }
        case "idle":
            // The line down for a moment, then tucked away as AppDelegate does it.
            UserDefaults.standard.set(args[2], forKey: "theme")
            let h = seed(12)
            let line = Line(pasteboard: pb, desktop: DataFolder.url, history: h)
            for k in h.kept().prefix(8) { line.hang(k.url, quietly: true) }
            let host = NSHostingView(rootView: LineView(line: line)); host.sizingOptions = []
            let panel = LinePanel(content: host)
            panel.setFrame(NSRect(x: -30000, y: 0, width: 1920, height: Layout.panelHeight), display: true)
            line.revealed = true; panel.orderFrontRegardless(); pump(2)
            line.revealed = false; pump(0.4); panel.orderOut(nil); pump(4)
            let a = cpu(); pump(40); let d = cpu() - a
            print(String(format: "tucked away, theme %@, window visible %d: %.3f s CPU per 40 s = %.3f%%", args[2], panel.isVisible ? 1 : 0, d, d / 40 * 100))
        case "hotspots":
            let png8k = try! noisyPNG(7680, 4320)
            row("8K copied PNG, SHA-256 twice", 5) {
                _ = SHA256.hash(data: png8k); _ = SHA256.hash(data: png8k)
            }
            print("8K PNG bytes\t\(png8k.count)")

            let h = seed(10000)
            let clearing = Clearing()
            let urls = h.kept().prefix(500).map(\.url)
            let clearStart = DispatchTime.now().uptimeNanoseconds
            _ = clearing.clear(urls, reason: "manual", history: h)
            print(String(format: "clear 500 of 10000 once ms\t%.1f", Double(DispatchTime.now().uptimeNanoseconds - clearStart) / 1e6))

            let folder = DataFolder.url.appendingPathComponent("Screenshots", isDirectory: true)
            try? FileManager.default.removeItem(at: folder)
            try! FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
            let one = try! randomPNG(2000, 2000)
            let first = folder.appendingPathComponent("Shot 000.png")
            try! one.write(to: first)
            for i in 1..<36 { try! FileManager.default.copyItem(at: first, to: folder.appendingPathComponent(String(format: "Shot %03d.png", i))) }
            let h2 = History()
            var db: OpaquePointer?; sqlite3_open(DataFolder.url.appendingPathComponent("History.sqlite").path, &db)
            var ins: OpaquePointer?
            sqlite3_prepare_v2(db, "INSERT INTO item (path,hash,modified,used) VALUES (?,?,?,?)", -1, &ins, nil)
            let T = unsafeBitCast(-1, to: sqlite3_destructor_type.self)
            let now = Date().timeIntervalSince1970
            for i in 0..<36 {
                let rel = String(format: "Screenshots/Shot %03d.png", i)
                var hash = UInt64(i + 1)
                sqlite3_bind_text(ins, 1, rel, -1, T); sqlite3_bind_blob(ins, 2, &hash, 8, T)
                sqlite3_bind_double(ins, 3, now); sqlite3_bind_double(ins, 4, now)
                sqlite3_step(ins); sqlite3_reset(ins)
            }
            sqlite3_finalize(ins); sqlite3_close(db)
            let bytes = ((try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: [.fileSizeKey])) ?? []).reduce(Int64(0)) { $0 + Int64((try? $1.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0) }
            print("retention original bytes\t\(bytes)")
            let t0 = DispatchTime.now().uptimeNanoseconds
            let c0 = cpu()
            _ = Retention.run(history: h2, clearing: Clearing(), onLine: [], isKeptImage: { _ in true }, cap: 1, inBackground: true)
            let deadline = Date().addingTimeInterval(300)
            while h2.kept().filter(\.shrunk).count < 36, Date() < deadline { pump(0.1) }
            let wall = Double(DispatchTime.now().uptimeNanoseconds - t0) / 1e6
            print(String(format: "retention shrink 500MB wall ms\t%.1f\tcpu ms %.1f", wall, (cpu() - c0) * 1000))
        case "tick":
            // AppDelegate.tick()'s path while tucked away, 30 times a second.
            func band(_ s: NSScreen) -> NSRect { var h = s.frame.maxY - s.visibleFrame.maxY
                if h < 1 { h = max(NSStatusBar.system.thickness, s.safeAreaInsets.top) }
                return NSRect(x: s.frame.minX, y: s.frame.maxY - h, width: s.frame.width, height: h) }
            var last = NSPoint(x: -1, y: -1), sink = 0
            let skip = args[2] == "skip-still"
            let t = Timer(timeInterval: args[2] == "none" ? 3600 : 1.0 / 30, repeats: true) { _ in
                MainActor.assumeIsolated {
                    let m = NSEvent.mouseLocation
                    if skip, m == last { return }
                    last = m
                    let s = NSScreen.screens.first { NSMouseInRect(m, $0.frame, false) }
                    if s.map({ NSMouseInRect(m, band($0), false) }) ?? false { sink += 1 }
                    if s.map({ let b = band($0); return NSMouseInRect(m, NSRect(x: b.midX - b.width / 6, y: b.minY, width: b.width / 3, height: b.height), false) }) ?? false { sink += 1 }
                }
            }
            RunLoop.main.add(t, forMode: .common); pump(2)
            let a = cpu(); pump(40); let d = cpu() - a
            print(String(format: "mouse timer %@: %.3f s CPU per 40 s = %.3f%%", args[2], d, d / 40 * 100))
        default: break
        }
        try? dump.joined(separator: "\n").write(toFile: ProcessInfo.processInfo.environment["OUT"] ?? "/dev/null", atomically: false, encoding: .utf8)
        pb.releaseGlobally(); exit(0)
    }
}
