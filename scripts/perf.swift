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
func cpu(children: Bool = false) -> Double {
    var r = rusage(); getrusage(children ? RUSAGE_CHILDREN : RUSAGE_SELF, &r)
    func s(_ t: timeval) -> Double { Double(t.tv_sec) + Double(t.tv_usec) / 1e6 }
    return s(r.ru_utime) + s(r.ru_stime)
}
func totalCPU() -> Double { cpu() + cpu(children: true) }

func rssBytes() -> UInt64 {
    var info = mach_task_basic_info()
    var count = mach_msg_type_number_t(MemoryLayout<mach_task_basic_info>.size / MemoryLayout<integer_t>.size)
    let result = withUnsafeMutablePointer(to: &info) { pointer in
        pointer.withMemoryRebound(to: integer_t.self, capacity: 1) {
            task_info(mach_task_self_, task_flavor_t(MACH_TASK_BASIC_INFO), $0, &count)
        }
    }
    return result == KERN_SUCCESS ? info.resident_size : 0
}

func ocrProcessLines() -> [String] {
    let process = Process()
    let output = Pipe()
    process.executableURL = URL(fileURLWithPath: "/bin/ps")
    process.arguments = ["-axo", "command"]
    process.standardOutput = output
    process.standardError = FileHandle.nullDevice
    guard (try? process.run()) != nil else { return [] }
    let data = output.fileHandleForReading.readDataToEndOfFile()
    process.waitUntilExit()
    let text = String(decoding: data, as: UTF8.self)
    return text.split(whereSeparator: \.isNewline).map(String.init).filter {
        $0.contains("--encopy-ocr") && !$0.contains("ps -axo command")
    }
}

func removeContents(of folder: URL) {
    let fm = FileManager.default
    for url in (try? fm.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)) ?? [] {
        try? fm.removeItem(at: url)
    }
}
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

func textPNG(_ text: String, width: Int = 640, height: Int = 180) throws -> Data {
    let image = NSImage(size: NSSize(width: width, height: height))
    image.lockFocus()
    NSColor.white.setFill()
    NSRect(x: 0, y: 0, width: width, height: height).fill()
    let attributes: [NSAttributedString.Key: Any] = [
        .font: NSFont.monospacedSystemFont(ofSize: 34, weight: .bold),
        .foregroundColor: NSColor.black,
    ]
    NSAttributedString(string: text, attributes: attributes).draw(at: NSPoint(x: 24, y: height / 2 - 24))
    image.unlockFocus()
    guard let tiff = image.tiffRepresentation,
          let bitmap = NSBitmapImageRep(data: tiff),
          let data = bitmap.representation(using: .png, properties: [:]) else { throw NSError(domain: "perf", code: 2) }
    return data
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

/// Measurements are separate: a quick return with no hits is not a fast
/// search. A late heartbeat also exposes a stall during the rest of the load.
@MainActor func measureBasket(_ line: Line, history: History, count: Int) {
    precondition(count > 500 && history.count == count)
    let old = history.kept().min { $0.used < $1.used }!
    let rare = NoteFolder.url.appendingPathComponent("Only oldest.txt")
    try! Data("稀珠".utf8).write(to: rare)
    history.record(rare)
    history.setUsed(rare, old.used.addingTimeInterval(-1))
    func now() -> Double { Double(DispatchTime.now().uptimeNanoseconds) / 1e6 }
    // Optional rendering on the named screen. The bitmap is a verifiable
    // SwiftUI frame, not a measurement of the display hardware's scanout.
    var window: NSWindow?
    let env = ProcessInfo.processInfo.environment
    if let name = env["ENCOPY_CHECKS_SCREEN"] {
        guard let screen = NSScreen.screens.first(where: { $0.localizedName == name }) else {
            fatalError("Requested measurement screen is unavailable")
        }
        let rect = NSRect(x: screen.frame.midX - 300, y: screen.frame.midY - 240, width: 600, height: 480)
        let panel = NSWindow(contentRect: rect, styleMask: .borderless, backing: .buffered, defer: false)
        let host = NSHostingView(rootView: VStack {
            BasketKindChips(line: line)
            BasketListView(line: line)
        })
        host.sizingOptions = []
        panel.contentView = host
        panel.setFrame(rect, display: true)
        panel.orderFrontRegardless()
        pump(0.2)
        window = panel
    }
    defer { window?.orderOut(nil) }
    print("query | returned ms | initial rows | first hit or confirmed empty ms | complete ms | worst heartbeat delay ms | final rows")
    for q in ["", "a", "发票", "performance", "稀珠", "龘"] {
        let start = now()
        if q.isEmpty { line.openBasket() } else { line.query = q }
        let returned = now() - start
        let initial = line.basketGroups.reduce(0) { $0 + $1.rows.count }
        var hit = initial > 0 ? returned : nil
        if let host = window?.contentView {
            host.layoutSubtreeIfNeeded()
            host.displayIfNeeded()
            let bitmap = host.bitmapImageRepForCachingDisplay(in: host.bounds)!
            host.cacheDisplay(in: host.bounds, to: bitmap)
            print(String(format: "%@ initial SwiftUI bitmap ms %.2f", q.isEmpty ? "open" : q, now() - start))
            if let folder = env["ENCOPY_FRAMES"] {
                let file = URL(fileURLWithPath: folder).appendingPathComponent((q.isEmpty ? "open" : q) + ".png")
                try! bitmap.representation(using: .png, properties: [:])!.write(to: file, options: .withoutOverwriting)
            }
        }
        var previous = now(), worst = 0.0, beats = 0
        let timer = Timer.scheduledTimer(withTimeInterval: 0.005, repeats: true) { _ in
            MainActor.assumeIsolated {
                let time = now()
                worst = max(worst, time - previous - 5)
                previous = time
                beats += 1
            }
        }
        while line.basketFilling && now() - start < 30000 {
            pump(0.002)
            if hit == nil && !line.basketGroups.isEmpty { hit = now() - start }
        }
        let complete = now() - start
        pump(0.02)
        timer.invalidate()
        let rows = line.basketRows
        precondition(!line.basketFilling && beats > 0)
        precondition(!line.basketLoadFailed, "A failed read cannot confirm an empty result")
        if q.isEmpty { precondition(rows.count == count + 1) }
        if q == "稀珠" { precondition(rows.map(\.url) == [rare]) }
        if q == "龘" { precondition(rows.isEmpty) }
        if !q.isEmpty && q != "龘" { precondition(!rows.isEmpty) }
        print(String(format: "%@ | %.2f | %d | %.2f | %.2f | %.2f | %d",
                     q.isEmpty ? "open" : q, returned, initial, hit ?? complete, complete, worst, rows.count))
        fflush(stdout)
    }
}

@main struct Bench {
    @MainActor static func main() {
        if ImageTextRecognition.runChildIfNeeded(CommandLine.arguments) { exit(0) }
        _ = NSApplication.shared; NSApp.setActivationPolicy(.accessory)
        let args = CommandLine.arguments
        precondition(ProcessInfo.processInfo.environment["CFFIXED_USER_HOME"].map { DataFolder.url.path.contains("/" + URL(fileURLWithPath: $0).lastPathComponent + "/Library/") } ?? false, "not isolated: \(DataFolder.url.path)")
        Inbox.folder = DataFolder.url.appendingPathComponent("Screenshots", isDirectory: true)
        let pb = NSPasteboard.withUniqueName()
        switch args[1] {
        case "basket":
            let n = Int(args[2])!
            let h = seed(n)
            measureBasket(Line(pasteboard: pb, desktop: DataFolder.url, history: h), history: h, count: n)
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
            row("open basket first batch", 5) { line.openBasket(); line.closeBasket() }
            row("open basket list complete", 5) {
                line.openBasket()
                while line.basketFilling { pump(0.01) }
                line.closeBasket()
            }
            line.openBasket()
            while line.basketFilling { pump(0.01) }
            for q in ["a", "发票", "performance"] {
                row("type in basket \(q) first batch", 5) { line.query = q }
                row("type in basket \(q) complete", 5) {
                    line.query = q
                    while line.basketFilling { pump(0.01) }
                }
                line.query = q
                while line.basketFilling { pump(0.01) }
                dump.append("basket \(q) \(line.basketMatchCount) \(line.basketCount) \(line.basketKindCounts.map { "\($0)" }.sorted()) " + line.basketRows.map(\.url.path).joined(separator: "\n"))
            }
            line.query = ""; line.closeBasket()
            var f = CleanupFilter(); f.olderThanDays = 30
            row("cleanup preview, >30 days", 5) { _ = f.candidates(history: h, onLine: [], isKeptImage: { _ in false }) }
            f.kind = .text
            row("cleanup preview, >30 days + text", 3) { _ = f.candidates(history: h, onLine: [], isKeptImage: { _ in false }) }
            for k in [nil, Line.Kind.text, .link] { for t in ["", "发票"] { var g = CleanupFilter(); g.olderThanDays = 30; g.kind = k; g.text = t
                dump.append("cleanup " + g.candidates(history: h, onLine: [], isKeptImage: { _ in false }).map(\.path).joined(separator: "\n")) } }
        case "migrate-stress":
            let imageFolder = Inbox.folder!
            try! FileManager.default.createDirectory(at: imageFolder, withIntermediateDirectories: true)
            let wordsImage = imageFolder.appendingPathComponent("Old words.png")
            let blankImage = imageFolder.appendingPathComponent("Old blank.png")
            try! textPNG("OLD WORDS IMAGE").write(to: wordsImage)
            try! textPNG("OLD BLANK IMAGE").write(to: blankImage)
            let documents = DataFolder.url.appendingPathComponent("Documents", isDirectory: true)
            try! FileManager.default.createDirectory(at: documents, withIntermediateDirectories: true)
            let document = documents.appendingPathComponent("Old manual.pdf")
            try! Data("%PDF-1.4 synthetic".utf8).write(to: document)
            let target = documents.appendingPathComponent("Old target.txt")
            try! Data("old target".utf8).write(to: target)
            let list = FileList.make([target])!
            let recording = imageFolder.appendingPathComponent("Old recording.mov")
            try! Data("synthetic movie".utf8).write(to: recording)

            let historyFile = DataFolder.url.appendingPathComponent("History.sqlite")
            var db: OpaquePointer?; sqlite3_open(historyFile.path, &db)
            sqlite3_exec(db, "CREATE TABLE item (id INTEGER PRIMARY KEY, path TEXT NOT NULL UNIQUE, hash BLOB NOT NULL, modified REAL NOT NULL, used REAL NOT NULL)", nil, nil, nil)
            sqlite3_exec(db, "CREATE VIRTUAL TABLE item_text USING fts5(text, tokenize='trigram')", nil, nil, nil)
            let base = DataFolder.url.standardizedFileURL.path + "/"
            func rel(_ url: URL) -> String { String(url.standardizedFileURL.path.dropFirst(base.count)) }
            let T = unsafeBitCast(-1, to: sqlite3_destructor_type.self)
            func addOld(_ id: Int, _ url: URL, _ text: String) {
                var stmt: OpaquePointer?
                sqlite3_prepare_v2(db, "INSERT INTO item (id,path,hash,modified,used) VALUES (?,?,?,?,?)", -1, &stmt, nil)
                let now = Date().timeIntervalSince1970
                var hash = UInt64(id)
                sqlite3_bind_int64(stmt, 1, Int64(id)); sqlite3_bind_text(stmt, 2, rel(url), -1, T)
                sqlite3_bind_blob(stmt, 3, &hash, 8, T); sqlite3_bind_double(stmt, 4, now); sqlite3_bind_double(stmt, 5, now)
                sqlite3_step(stmt); sqlite3_finalize(stmt)
                sqlite3_prepare_v2(db, "INSERT INTO item_text (rowid,text) VALUES (?,?)", -1, &stmt, nil)
                sqlite3_bind_int64(stmt, 1, Int64(id)); sqlite3_bind_text(stmt, 2, text, -1, T)
                sqlite3_step(stmt); sqlite3_finalize(stmt)
            }
            addOld(1, wordsImage, "already read words")
            addOld(2, blankImage, "")
            addOld(3, document, "")
            addOld(4, list, SearchIndex.fold(FileList.words([target])))
            addOld(5, recording, "")
            sqlite3_close(db)

            let h = History()
            let initialStates = [wordsImage, blankImage, document, list, recording].map { "\($0.lastPathComponent)=\(h.imageReadModified($0) == nil ? "unread" : "read")" }
            let lock = NSLock()
            var firstCalls: [String] = []
            let firstReader = SearchIndex(recognitionTimeout: 2, firstRecognitionTimeout: 2, recognizeImage: { url in
                lock.lock(); firstCalls.append(url.lastPathComponent); lock.unlock()
                return "migration backfill words"
            }, cancelRecognition: {})
            let firstLine = Line(pasteboard: pb, desktop: documents, history: h, search: firstReader)
            firstLine.recognizeHistoryImages()
            for _ in 0..<100 where !h.unreadImages().isEmpty { pump(0.05) }
            let firstUnread = h.unreadImages().count

            let secondHistory = History()
            var secondCalls: [String] = []
            let secondReader = SearchIndex(recognitionTimeout: 2, firstRecognitionTimeout: 2, recognizeImage: { url in
                lock.lock(); secondCalls.append(url.lastPathComponent); lock.unlock()
                return "must not happen"
            }, cancelRecognition: {})
            let secondLine = Line(pasteboard: pb, desktop: documents, history: secondHistory, search: secondReader)
            secondLine.recognizeHistoryImages()
            pump(0.5)
            print("migration stress: initial " + initialStates.joined(separator: ", ")); fflush(stdout)
            print("migration stress: first recognition calls [\(firstCalls.joined(separator: ", "))], unread after first \(firstUnread), second recognition calls \(secondCalls.count)"); fflush(stdout)
            precondition(firstCalls == [blankImage.lastPathComponent] && firstUnread == 0 && secondCalls.isEmpty, "migration stress failed")
            withExtendedLifetime((firstLine, secondLine)) {}
        case "clear5000":
            let h = seed(4800)
            let noteURLs = Array(h.kept().map(\.url).filter(isText).prefix(4800))
            let imageFolder = Inbox.folder!
            try! FileManager.default.createDirectory(at: imageFolder, withIntermediateDirectories: true)
            var imageURLs: [URL] = []
            for i in 0..<100 {
                let url = imageFolder.appendingPathComponent(String(format: "Clear stress %03d.png", i))
                try! textPNG("CLEAR STRESS \(i)").write(to: url)
                h.recordImage(url, text: "clear stress \(i)", recognized: true)
                imageURLs.append(url)
            }
            let target = DataFolder.url.deletingLastPathComponent().appendingPathComponent("clear stress target.txt")
            try! Data("clear stress target".utf8).write(to: target)
            var listURLs: [URL] = []
            for i in 0..<100 {
                guard let list = FileList.make([target], now: Date().addingTimeInterval(Double(i) / 1000)) else { continue }
                h.recordFileList(list)
                listURLs.append(list)
            }
            let urls = noteURLs + imageURLs + listURLs
            precondition(urls.count == 5000 && h.count == 5000, "clear5000 fixture count wrong")
            func kinds(_ words: [String: String]) -> [String: String] {
                var out: [String: String] = [:]
                for url in urls {
                    let path = url.standardizedFileURL.path
                    out[path] = isFile(url) ? "file" : isText(url) ? (Note.isLink(url, words: words[path]) ? "link" : "text") : "image"
                }
                return out
            }
            let beforeWords = h.keptWords()
            let beforeKinds = kinds(beforeWords)
            let clearing = Clearing()
            let start = DispatchTime.now().uptimeNanoseconds
            let cpuStart = totalCPU()
            guard let batch = clearing.clear(urls, reason: "manual", history: h) else { preconditionFailure("nothing cleared") }
            let clearWall = Double(DispatchTime.now().uptimeNanoseconds - start) / 1e9
            let afterClearMissing = urls.filter { FileManager.default.fileExists(atPath: $0.path) }.count
            let batchFiles = batch.entries.map { clearing.folder.appendingPathComponent(batch.id).appendingPathComponent($0.path) }
            let batchPresent = batchFiles.filter { FileManager.default.fileExists(atPath: $0.path) }.count
            precondition(batch.entries.count == 5000 && h.count == 0 && afterClearMissing == 0 && batchPresent == 5000, "clear5000 did not move the whole batch")
            let backStart = DispatchTime.now().uptimeNanoseconds
            let back = clearing.putBack(batch.id, history: h)
            let backWall = Double(DispatchTime.now().uptimeNanoseconds - backStart) / 1e9
            let usedCPU = totalCPU() - cpuStart
            let afterWords = h.keptWords()
            let afterKinds = kinds(afterWords)
            let batchDir = clearing.folder.appendingPathComponent(batch.id, isDirectory: true)
            let orphans = (try? FileManager.default.contentsOfDirectory(at: batchDir, includingPropertiesForKeys: nil))?.count ?? 0
            let parentOrphans = (try? FileManager.default.contentsOfDirectory(at: clearing.folder, includingPropertiesForKeys: nil))?.count ?? 0
            print(String(format: "clear5000: cleared %d, put back %d, clear wall %.2f s, putback wall %.2f s, total cpu %.2f s, words equal %d, kinds equal %d, batch orphans %d, folder entries %d", batch.entries.count, back.count, clearWall, backWall, usedCPU, beforeWords == afterWords ? 1 : 0, beforeKinds == afterKinds ? 1 : 0, orphans, parentOrphans))
            precondition(back.count == 5000 && h.count == 5000 && beforeWords == afterWords && beforeKinds == afterKinds && orphans == 0 && parentOrphans == 0, "clear5000 putback failed")
        case "stress-ocr":
            let n = 200, wedgedIndex = 49
            let folder = Inbox.folder!
            try! FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
            var urls: [URL] = []
            for i in 0..<n {
                let url = folder.appendingPathComponent(String(format: "OCR stress %03d.png", i + 1))
                try! textPNG(String(format: "STRESSITEM NUMBER %03d", i + 1)).write(to: url)
                urls.append(url)
            }
            let process = ImageTextProcess()
            let lock = NSLock()
            var outcomes: [String: String] = [:]
            let reader = SearchIndex(recognizeImage: { url in
                if url == urls[wedgedIndex] {
                    while true { Thread.sleep(forTimeInterval: 1) }
                }
                let text = process.recognize(url) ?? ""
                lock.lock(); outcomes[url.path] = text; lock.unlock()
                return text
            }, cancelRecognition: { process.cancel() })
            reader.update(urls)
            let start = Date()
            var rssSamples: [(Int, UInt64)] = [(0, rssBytes())]
            var nextMinute = 60
            func laterRecognized() -> Int {
                lock.lock(); defer { lock.unlock() }
                return urls[(wedgedIndex + 1)...].filter { !(outcomes[$0.path] ?? "").isEmpty }.count
            }
            while laterRecognized() < 150, Date().timeIntervalSince(start) < 600 {
                pump(0.2)
                let elapsed = Int(Date().timeIntervalSince(start))
                if elapsed >= nextMinute {
                    rssSamples.append((elapsed, rssBytes()))
                    nextMinute += 60
                }
            }
            let completedAt = Int(Date().timeIntervalSince(start))
            // Recognition itself adds bounded index entries. Keep watching for
            // three more minutes so growth caused by filling that index is not
            // mistaken for a leak after the work is done.
            while Date().timeIntervalSince(start) < TimeInterval(completedAt + 180) {
                pump(0.2)
                let elapsed = Int(Date().timeIntervalSince(start))
                if elapsed >= nextMinute {
                    rssSamples.append((elapsed, rssBytes()))
                    nextMinute += 60
                }
            }
            pump(0.5)
            lock.lock()
            let normalRecognized = urls.enumerated().filter { $0.offset != wedgedIndex && !((outcomes[$0.element.path] ?? "").isEmpty) }.count
            let wedgedAnswered = outcomes[urls[wedgedIndex].path] != nil
            lock.unlock()
            let wall = Date().timeIntervalSince(start)
            let residual = ocrProcessLines()
            var rising = true
            if rssSamples.count > 1 {
                for i in 1..<rssSamples.count where rssSamples[i].1 <= rssSamples[i - 1].1 { rising = false }
            } else { rising = false }
            let tail = rssSamples.filter { $0.0 >= completedAt + 60 }
            var tailRising = true
            if tail.count > 1 {
                for i in 1..<tail.count where tail[i].1 <= tail[i - 1].1 { tailRising = false }
            } else { tailRising = false }
            for (second, rss) in rssSamples { print("ocr stress rss minute \(second / 60): \(rss) bytes at \(second) s") }
            print(String(format: "ocr stress: normal recognized %d/199, later after wedge %d/150, wedged answered %d, wall %.1f s, recognition done at %d s, residual --encopy-ocr %d, rss strictly rising %d, post-completion rss strictly rising %d", normalRecognized, laterRecognized(), wedgedAnswered ? 1 : 0, wall, completedAt, residual.count, rising ? 1 : 0, tailRising ? 1 : 0))
            if !residual.isEmpty { print("residual processes:\n" + residual.joined(separator: "\n")) }
            precondition(normalRecognized == 199 && laterRecognized() == 150 && !wedgedAnswered && residual.isEmpty, "OCR stress failed")
        case "stress-cache":
            let sequences = 500, steps = 24
            var rng: UInt64 = 0x5eed5eed5eed5eed
            func r(_ m: Int) -> Int { rng = rng &* 6364136223846793005 &+ 1442695040888963407; return Int((rng >> 33) % UInt64(m)) }
            let externalRoot = DataFolder.url.deletingLastPathComponent().appendingPathComponent("stress external", isDirectory: true)
            var checkedSteps = 0
            for sequence in 0..<sequences {
                removeContents(of: DataFolder.url)
                try? FileManager.default.removeItem(at: externalRoot)
                try! FileManager.default.createDirectory(at: externalRoot, withIntermediateDirectories: true)
                UserDefaults.standard.removePersistentDomain(forName: Bundle.main.bundleIdentifier!)
                UserDefaults.standard.set(true, forKey: "soundOff")
                ClipboardWatcher.imagesEnabled = true
                ClipboardWatcher.textEnabled = true
                ClipboardWatcher.linksEnabled = true
                ClipboardWatcher.filesEnabled = true
                ClipboardWatcher.isPaused = false
                let h = History()
                let reader = SearchIndex(recognitionTimeout: 1, firstRecognitionTimeout: 1,
                                         recognizeImage: { _ in "stress image words" }, cancelRecognition: {})
                let line = Line(pasteboard: pb, desktop: externalRoot, history: h, search: reader)
                line.maxItems = 40; line.visibleCount = 8; line.revealed = true
                let watcher = ClipboardWatcher(pasteboard: pb, history: h,
                                               isSecureInput: { false }, frontApp: { "com.example.stress" },
                                               onNew: { url in line.hang(url, quietly: true) },
                                               onAgain: { url in line.rehang(url) })
                watcher.isOnLine = { url in line.items.contains { $0.url == url && !$0.falling } }
                watcher.fileLife = { url, ttl in h.setTTL(url, ttl) }
                line.openBasket()
                var opLog: [String] = []
                func noteURL(_ n: Int) -> URL {
                    let folder = NoteFolder.url
                    try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
                    return folder.appendingPathComponent(String(format: "Stress %d-%d.txt", sequence, n))
                }
                func copyText(_ step: Int) {
                    let link = r(5) == 0
                    let text = link ? "https://example.com/stress/\(sequence)/\(step)"
                        : "stress \(sequence) \(step) " + (r(2) == 0 ? zh[r(zh.count)] : en[r(en.count)])
                    pb.clearContents(); pb.setString(text, forType: .string)
                    watcher.check()
                }
                func copyFiles(_ step: Int) {
                    var files: [URL] = []
                    for j in 0..<(1 + r(3)) {
                        let url = externalRoot.appendingPathComponent(String(format: "Document %d-%d-%d.txt", sequence, step, j))
                        try? Data("document \(sequence) \(step) \(j)".utf8).write(to: url)
                        files.append(url)
                    }
                    pb.clearContents(); pb.writeObjects(files.map { $0 as NSURL })
                    watcher.check()
                }
                func hangOne(_ step: Int) {
                    if r(4) == 0 {
                        let folder = Inbox.folder!
                        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
                        let url = folder.appendingPathComponent(String(format: "Stress shot %d-%d.png", sequence, step))
                        try? textPNG("STRESS SHOT \(sequence) \(step)").write(to: url)
                        h.recordImage(url, text: "stress shot \(sequence) \(step)", recognized: true)
                        _ = line.hang(url, quietly: true)
                    } else {
                        let url = noteURL(step)
                        let text = "hung stress \(sequence) \(step) " + en[r(en.count)]
                        try? Data(text.utf8).write(to: url)
                        h.record(url, text: text)
                        _ = line.hang(url, quietly: true)
                    }
                }
                func audit(_ step: Int, _ op: String) {
                    pump(0.01)
                    let now = Date()
                    let cached = line.basketAuditForCheck(resetCache: false, now: now)
                    let fresh = line.basketAuditForCheck(resetCache: true, now: now)
                    checkedSteps += 1
                    if cached != fresh {
                        print("cache mismatch seed 0x5eed5eed5eed5eed sequence \(sequence) step \(step) op \(op)")
                        print("operations: " + opLog.joined(separator: ","))
                        print("cached:\n\(cached)\nfresh:\n\(fresh)")
                        exit(1)
                    }
                }
                for step in 0..<steps {
                    let choice = r(11)
                    let op: String
                    switch choice {
                    case 0:
                        op = "copy-text"; copyText(step)
                    case 1:
                        op = "copy-files"; copyFiles(step)
                    case 2:
                        op = "hang"; hangOne(step)
                    case 3:
                        op = "drop"
                        let live = line.items.filter { !$0.falling && !$0.kept }
                        if !live.isEmpty { line.drop(live[r(live.count)].id, quietly: true) }
                    case 4:
                        op = "clear"
                        let candidates = h.kept().map(\.url).filter { !line.onLinePaths.contains($0.standardizedFileURL.path) }
                        if !candidates.isEmpty { _ = line.cleanUp(Array(candidates.prefix(1 + r(4)))) }
                    case 5:
                        op = "putback"
                        if let batch = line.clearing.batches().first { line.putBack(batch: batch.id) }
                    case 6:
                        op = "edit-note"
                        let notes = h.kept().map(\.url).filter(isText)
                        if !notes.isEmpty {
                            let url = notes[r(notes.count)]
                            let text = "edited stress \(sequence) \(step) " + zh[r(zh.count)]
                            try? Data(text.utf8).write(to: url)
                            try? FileManager.default.setAttributes([.modificationDate: Date().addingTimeInterval(1)], ofItemAtPath: url.path)
                            h.record(url, text: text)
                        }
                    case 7:
                        op = "retention"
                        let all = h.kept().map(\.url)
                        if !all.isEmpty { h.setTTL(all[r(all.count)], r(3) == 0 ? nil : TimeInterval([60, 3600, 86400][r(3)])) }
                    case 8, 9:
                        op = "search"
                        line.query = ["", "stress", "发票", "example", "edited", "zz-no-hit"][r(6)]
                    default:
                        op = "tab"
                        line.cycleKind(r(2) == 0 ? 1 : -1)
                    }
                    opLog.append(op)
                    audit(step, op)
                }
                line.closeBasket()
            }
            print("cache stress: seed 0x5eed5eed5eed5eed, \(sequences) sequences x \(steps) steps, \(checkedSteps) cached/recomputed basket comparisons matched")
        case "backfill":
            let n = args.count > 2 ? Int(args[2])! : 1000
            let folder = Inbox.folder!
            try! FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
            var modified: [URL: Date] = [:]
            for i in 0..<n {
                let url = folder.appendingPathComponent(String(format: "Backfill %04d.png", i))
                try! textPNG(String(format: "BACKFILL ITEM %04d", i)).write(to: url)
                let date = Date().addingTimeInterval(-Double(n - i))
                try! FileManager.default.setAttributes([.modificationDate: date], ofItemAtPath: url.path)
                modified[url] = date
            }
            let historyFile = DataFolder.url.appendingPathComponent("History.sqlite")
            var db: OpaquePointer?; sqlite3_open(historyFile.path, &db)
            sqlite3_exec(db, "CREATE TABLE item (id INTEGER PRIMARY KEY, path TEXT NOT NULL UNIQUE, hash BLOB NOT NULL, modified REAL NOT NULL, used REAL NOT NULL)", nil, nil, nil)
            sqlite3_exec(db, "CREATE VIRTUAL TABLE item_text USING fts5(text, tokenize='trigram')", nil, nil, nil)
            var ins: OpaquePointer?
            sqlite3_prepare_v2(db, "INSERT INTO item (id,path,hash,modified,used) VALUES (?,?,?,?,?)", -1, &ins, nil)
            let T = unsafeBitCast(-1, to: sqlite3_destructor_type.self)
            let base = DataFolder.url.standardizedFileURL.path + "/"
            for (i, url) in modified.keys.sorted(by: { $0.path < $1.path }).enumerated() {
                let rel = String(url.standardizedFileURL.path.dropFirst(base.count))
                let stamp = modified[url]!.timeIntervalSince1970
                var hash = UInt64(i + 1)
                sqlite3_bind_int64(ins, 1, Int64(i + 1)); sqlite3_bind_text(ins, 2, rel, -1, T)
                sqlite3_bind_blob(ins, 3, &hash, 8, T); sqlite3_bind_double(ins, 4, stamp); sqlite3_bind_double(ins, 5, stamp)
                sqlite3_step(ins); sqlite3_reset(ins)
            }
            sqlite3_finalize(ins); sqlite3_close(db)

            let h = History()
            precondition(h.unreadImages().count == n, "backfill fixture did not leave every old image unread")
            let process = ImageTextProcess()
            let lock = NSLock()
            var active = 0, mostActive = 0
            let reader = SearchIndex(recognizeImage: { url in
                lock.lock(); active += 1; mostActive = max(mostActive, active); lock.unlock()
                defer { lock.lock(); active -= 1; lock.unlock() }
                return process.recognize(url)
            }, cancelRecognition: { process.cancel() })
            let line = Line(pasteboard: pb, desktop: DataFolder.url, history: h, search: reader)
            var mainTicks = 0
            func beat() {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) {
                    MainActor.assumeIsolated {
                        mainTicks += 1
                        beat()
                    }
                }
            }
            beat()
            let start = DispatchTime.now().uptimeNanoseconds
            let cpuStart = totalCPU()
            line.recognizeHistoryImages()
            let deadline = Date().addingTimeInterval(7200)
            while !h.unreadImages().isEmpty, Date() < deadline { pump(0.1) }
            let wall = Double(DispatchTime.now().uptimeNanoseconds - start) / 1e9
            let usedCPU = totalCPU() - cpuStart
            print(String(format: "backfill %d old images: wall %.1f s, total cpu %.1f s, concurrent recognizers %d, unread %d", n, wall, usedCPU, mostActive, h.unreadImages().count))
            print(String(format: "main thread timer: %d of about %d half-second ticks", mainTicks, Int(wall * 2)))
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
            let seconds = args.count > 3 ? TimeInterval(args[3])! : 40
            let a = cpu(); pump(seconds); let d = cpu() - a
            print(String(format: "tucked away, theme %@, window visible %d: %.3f s CPU per %.0f s = %.3f%%", args[2], panel.isVisible ? 1 : 0, d, seconds, d / seconds * 100))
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
