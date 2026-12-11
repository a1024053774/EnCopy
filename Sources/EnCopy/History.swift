import AppKit
import CryptoKit
import SQLite3

/// Everything EnCopy keeps as text, on the line and in the basket: one row per note file in a SQLite
/// database, its words in an FTS5 index. The files stay in the notes folder; the line knows what
/// hangs, and the basket is the rest.
@MainActor
final class History {
    struct Found {
        /// Notes on the line that match, as the line gave them.
        var onLine: Set<URL> = []
        /// Matches in the basket, the most recently used first, at most `limit`.
        var basket: [URL] = []
        /// How many notes in the basket match in all.
        var basketTotal = 0
    }

    private struct Failure: Error, LocalizedError {
        let message: String
        var errorDescription: String? { message }
    }

    private let file: URL
    /// Every caller is on the main actor; deinit only needs the handle.
    nonisolated(unsafe) private var db: OpaquePointer?

    init(file: URL = DataFolder.url.appendingPathComponent("History.sqlite")) {
        self.file = file
        let fm = FileManager.default
        try? fm.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        if !fm.fileExists(atPath: file.path) {
            // It holds what the user copied: only they can read it.
            fm.createFile(atPath: file.path, contents: nil, attributes: [.posixPermissions: 0o600])
        }
        var handle: OpaquePointer?
        guard sqlite3_open(file.path, &handle) == SQLITE_OK, let handle else {
            let message = handle.map { String(cString: sqlite3_errmsg($0)) } ?? "out of memory"
            fatalError("EnCopy cannot open its history: \(message)")
        }
        db = handle
        for sql in [
            """
            CREATE TABLE IF NOT EXISTS item (
                id INTEGER PRIMARY KEY, path TEXT NOT NULL UNIQUE, hash BLOB NOT NULL,
                modified REAL NOT NULL, used REAL NOT NULL);
            """,
            "CREATE INDEX IF NOT EXISTS item_hash ON item(hash)",
            "CREATE VIRTUAL TABLE IF NOT EXISTS item_text USING fts5(text, tokenize='trigram')",
        ] {
            var error: UnsafeMutablePointer<Int8>?
            guard sqlite3_exec(db, sql, nil, nil, &error) == SQLITE_OK else {
                let message = error.map { String(cString: $0) } ?? "unknown"
                sqlite3_free(error)
                fatalError("EnCopy cannot set up its history: \(message)")
            }
        }
        // Histories from before the source app was kept get the column now.
        let columns = (try? strings("SELECT name FROM pragma_table_info('item')", bind: { _ in })) ?? []
        if !columns.contains("app") {
            attempt("add app column") { try run("ALTER TABLE item ADD COLUMN app TEXT", bind: { _ in }) }
        }
        // Seconds an item stays after its last use, for the hourly app rule and verification codes.
        if !columns.contains("ttl") {
            attempt("add ttl column") { try run("ALTER TABLE item ADD COLUMN ttl REAL", bind: { _ in }) }
        }
        // Whether a picture's original was shrunk to a thumbnail (T-031).
        if !columns.contains("shrunk") {
            attempt("add shrunk column") { try run("ALTER TABLE item ADD COLUMN shrunk INTEGER NOT NULL DEFAULT 0", bind: { _ in }) }
        }
        // The file modification time when a picture was last read. NULL means
        // it still waits for recognition; rows that already have words count as read.
        if !columns.contains("ocr_modified") {
            attempt("add OCR column") { try run("ALTER TABLE item ADD COLUMN ocr_modified REAL", bind: { _ in }) }
            attempt("mark rows with words as read") {
                try run("""
                    UPDATE item SET ocr_modified = modified
                    WHERE ocr_modified IS NULL AND EXISTS (
                        SELECT 1 FROM item_text WHERE item_text.rowid = item.id AND item_text.text != '')
                    """, bind: { _ in })
            }
        }
        // Recency is how the basket and every search show rows; one index
        // lets SQLite read the newest rows first instead of sorting them all.
        let indexes = (try? strings("SELECT name FROM sqlite_master WHERE type = 'index'", bind: { _ in })) ?? []
        if !indexes.contains("item_used") {
            attempt("add used index") {
                try run("CREATE INDEX item_used ON item(used DESC, id DESC)", bind: { _ in })
            }
        }
    }

    deinit { sqlite3_close(db) }

    /// How many notes are kept, on the line and in the basket.
    var count: Int {
        do { return Int(try scalar("SELECT COUNT(*) FROM item")) }
        catch {
            log.error("History count failed: \(error.localizedDescription, privacy: .public)")
            return 0
        }
    }

    /// The note already kept for exactly these words, if any.
    /// A copied picture's hash: of its bytes, kept apart from notes' hashes.
    static func pictureHash(_ contents: Data) -> Data {
        Data(SHA256.hash(data: Data("picture:".utf8) + contents))
    }

    /// The picture copied before with exactly these bytes, if its file is
    /// still the original. A shrunk one is a thumbnail now: a new copy keeps
    /// the full picture.
    func picture(holding contents: Data) -> URL? {
        let paths = (try? strings("SELECT path FROM item WHERE hash = ? AND shrunk = 0",
                                  bind: { bind($0, 1, Self.pictureHash(contents)) })) ?? []
        for path in paths {
            let url = absoluteURL(path)
            if FileManager.default.fileExists(atPath: url.path) { return url }
            remove(path: path)
        }
        return nil
    }

    func note(holding text: String) -> URL? {
        let hash = Data(SHA256.hash(data: Data(text.utf8)))
        let paths: [String]
        do {
            paths = try strings("SELECT path FROM item WHERE hash = ?", bind: { bind($0, 1, hash) })
        } catch {
            log.error("History lookup failed: \(error.localizedDescription, privacy: .public)")
            return nil
        }
        for path in paths {
            let url = absoluteURL(path)
            guard FileManager.default.fileExists(atPath: url.path) else {
                remove(path: path)
                continue
            }
            if let existing = row(path: path),
               let modified = Note.modificationDate(url)?.timeIntervalSince1970,
               existing.modified != modified {
                // Edited since the row was written: read it again and accept
                // it only if it still holds these words.
                record(url)
                guard let fresh = row(path: path), fresh.hash == hash else { continue }
            }
            return url
        }
        return nil
    }

    /// Keeps a note's row current: adds it, or reads its words again after an edit.
    /// `text` is what was copied, when it is known.
    func record(_ url: URL, text: String? = nil, app: String? = nil, ttl: TimeInterval? = nil) {
        guard isText(url), let path = relativePath(url),
              FileManager.default.fileExists(atPath: url.path),
              let modified = Note.modificationDate(url)?.timeIntervalSince1970 else { return }
        if let existing = row(path: path), existing.modified == modified {
            // Unchanged words; an app learned since is still worth keeping.
            if let app {
                attempt("fill app") {
                    try run("UPDATE item SET app = ? WHERE path = ? AND app IS NULL", bind: { stmt in
                        bind(stmt, 1, app)
                        bind(stmt, 2, path)
                    })
                }
            }
            return
        }
        guard let plain = text ?? readText(url) else { return }
        let hash = Data(SHA256.hash(data: Data(plain.utf8)))
        let used = (try? url.resourceValues(forKeys: [.creationDateKey]).creationDate)?
            .timeIntervalSince1970 ?? Date().timeIntervalSince1970
        let folded = SearchIndex.fold(plain)
        attempt("record") {
            try transaction {
                try run("""
                    INSERT INTO item (path, hash, modified, used, app, ttl) VALUES (?, ?, ?, ?, ?, ?)
                    ON CONFLICT(path) DO UPDATE SET hash = excluded.hash, modified = excluded.modified,
                        app = COALESCE(excluded.app, item.app), ttl = COALESCE(excluded.ttl, item.ttl)
                    """, bind: { stmt in
                        bind(stmt, 1, path)
                        bind(stmt, 2, hash)
                        bind(stmt, 3, modified)
                        bind(stmt, 4, used)
                        if let app { bind(stmt, 5, app) } else { sqlite3_bind_null(stmt, 5) }
                        if let ttl { bind(stmt, 6, ttl) } else { sqlite3_bind_null(stmt, 6) }
                    })
                let id = try scalar("SELECT id FROM item WHERE path = ?", bind: { bind($0, 1, path) })
                guard id != 0 else { throw Failure(message: "the note's row is missing after the upsert") }
                try run("DELETE FROM item_text WHERE rowid = ?", bind: { bind($0, 1, id) })
                try run("INSERT INTO item_text (rowid, text) VALUES (?, ?)", bind: { stmt in
                    bind(stmt, 1, id)
                    bind(stmt, 2, folded)
                })
            }
        }
    }

    /// The bundle id of the app a note was copied from, when it was known.
    func app(of url: URL) -> String? {
        guard let path = relativePath(url) else { return nil }
        return (try? strings("SELECT app FROM item WHERE path = ? AND app IS NOT NULL", bind: { bind($0, 1, path) }))?.first
    }

    /// How long an item stays after its last use, when it does not stay for good.
    func ttl(of url: URL) -> TimeInterval? {
        guard let path = relativePath(url), let row = try? strings("SELECT ttl FROM item WHERE path = ? AND ttl IS NOT NULL", bind: { bind($0, 1, path) }).first else { return nil }
        return TimeInterval(row)
    }

    /// Items whose time ran out by `now`: their last use plus their ttl.
    /// The app an item was copied from.
    func setApp(_ url: URL, _ app: String?) {
        guard let path = relativePath(url), let app else { return }
        attempt("set app") {
            try run("UPDATE item SET app = ? WHERE path = ?", bind: { stmt in
                bind(stmt, 1, app)
                bind(stmt, 2, path)
            })
        }
    }

    /// How long an item stays, set afresh: nil keeps it.
    func setTTL(_ url: URL, _ ttl: TimeInterval?) {
        guard let path = relativePath(url) else { return }
        attempt("set ttl") {
            try run("UPDATE item SET ttl = ? WHERE path = ?", bind: { stmt in
                if let ttl { bind(stmt, 1, ttl) } else { sqlite3_bind_null(stmt, 1) }
                bind(stmt, 2, path)
            })
        }
    }

    /// Whether this file has a row.
    func contains(_ url: URL) -> Bool {
        guard let path = relativePath(url) else { return false }
        return !((try? strings("SELECT path FROM item WHERE path = ?", bind: { bind($0, 1, path) })) ?? []).isEmpty
    }

    /// Copied again: an expiry can be taken away or renewed, but something
    /// kept for good never starts to expire (review 2 #2).
    func renewTTL(_ url: URL, _ ttl: TimeInterval?) {
        if ttl == nil || self.ttl(of: url) != nil { setTTL(url, ttl) }
    }

    /// When an item with a ttl clears by itself: its last use plus its ttl.
    func expiry(of url: URL) -> Date? {
        guard let path = relativePath(url),
              let row = try? strings("SELECT used + ttl FROM item WHERE path = ? AND ttl IS NOT NULL", bind: { bind($0, 1, path) }).first,
              let seconds = TimeInterval(row) else { return nil }
        return Date(timeIntervalSince1970: seconds)
    }

    func expired(at now: Date) -> [URL] {
        let paths = (try? strings("SELECT path FROM item WHERE ttl IS NOT NULL AND used + ttl <= ?", bind: { bind($0, 1, now.timeIntervalSince1970) })) ?? []
        return paths.map(absoluteURL)
    }

    /// That app's name as Finder shows it, or nil when it is not on this Mac.
    static func appName(_ bundleID: String) -> String? {
        guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else { return nil }
        let name = FileManager.default.displayName(atPath: url.path)
        return name.hasSuffix(".app") ? String(name.dropLast(4)) : name
    }

    /// One kept item, as the retention rules see it.
    struct Kept {
        let path: String
        let url: URL
        let used: Date
        let shrunk: Bool
        let app: String?
    }

    /// Long words as one FTS5 MATCH expression, exactly as the full search
    /// quotes them.
    private func ftsMatch(_ long: [String]) -> String {
        long.map { "\"\($0.replacingOccurrences(of: "\"", with: "\"\""))\"" }
            .joined(separator: " ")
    }

    /// One short-word search match with the metadata a first screen needs.
    struct SearchHit {
        let url: URL
        let used: Date
        let app: String?
        let text: String
    }

    /// The first page of a short-word search, newest first. Scanning the
    /// recency index and stopping after `limit` matches avoids reading and
    /// ordering every match; long words stay on the FTS path in `search`.
    /// Returns nil when any word is long, so callers keep the exact old path.
    func searchFirst(_ words: [String], excluding onLine: Set<String>, limit: Int) -> [SearchHit]? {
        guard !words.isEmpty, words.allSatisfy({ $0.unicodeScalars.count < 3 }) else { return nil }
        let keptPaths = onLine.compactMap { path -> String? in
            path.hasPrefix(Self.root) ? String(path.dropFirst(Self.root.count)) : nil
        }
        var conditions = ["item.ttl IS NULL"]
        if !keptPaths.isEmpty {
            conditions.append("item.path NOT IN (" + keptPaths.map { _ in "?" }.joined(separator: ",") + ")")
        }
        conditions += words.map { _ in "instr(item_text.text, ?) > 0" }
        let sql = """
            SELECT item.path, item.used, item.app, item_text.text
            FROM item CROSS JOIN item_text
            WHERE item.id = item_text.rowid AND \(conditions.joined(separator: " AND "))
            ORDER BY item.used DESC, item.id DESC LIMIT ?
            """
        guard let stmt = try? prepare(sql) else { return [] }
        defer { sqlite3_finalize(stmt) }
        var parameter: Int32 = 1
        for path in keptPaths { bind(stmt, parameter, path); parameter += 1 }
        for word in words { bind(stmt, parameter, word); parameter += 1 }
        bind(stmt, parameter, Int64(limit))
        var out: [SearchHit] = []
        while sqlite3_step(stmt) == SQLITE_ROW {
            guard let path = sqlite3_column_text(stmt, 0).map({ String(cString: $0) }) else { continue }
            out.append(SearchHit(url: absoluteURL(path),
                                 used: Date(timeIntervalSince1970: sqlite3_column_double(stmt, 1)),
                                 app: sqlite3_column_text(stmt, 2).map { String(cString: $0) },
                                 text: sqlite3_column_text(stmt, 3).map { String(cString: $0) } ?? ""))
        }
        return out
    }

    /// The first page of a pure long-word search. FTS already finds long
    /// trigram words quickly; limiting the answer avoids paying for exact
    /// totals, kind counts and grouping before the first screen can draw.
    func searchLongFirst(_ words: [String], excluding onLine: Set<String>, limit: Int) -> [SearchHit]? {
        let long = words.filter { $0.unicodeScalars.count >= 3 }
        guard !long.isEmpty, long.count == words.count else { return nil }
        let match = ftsMatch(long)
        let keptPaths = onLine.compactMap { path -> String? in
            path.hasPrefix(Self.root) ? String(path.dropFirst(Self.root.count)) : nil
        }
        var conditions = ["item_text MATCH ?", "item.ttl IS NULL"]
        if !keptPaths.isEmpty {
            conditions.append("item.path NOT IN (" + keptPaths.map { _ in "?" }.joined(separator: ",") + ")")
        }
        let sql = """
            SELECT item.path, item.used, item.app, item_text.text
            FROM item_text JOIN item ON item.id = item_text.rowid
            WHERE \(conditions.joined(separator: " AND "))
            ORDER BY item.used DESC, item.id DESC LIMIT ?
            """
        guard let stmt = try? prepare(sql) else { return nil }
        defer { sqlite3_finalize(stmt) }
        bind(stmt, 1, match)
        var parameter: Int32 = 2
        for path in keptPaths { bind(stmt, parameter, path); parameter += 1 }
        bind(stmt, parameter, Int64(limit))
        var out: [SearchHit] = []
        while sqlite3_step(stmt) == SQLITE_ROW {
            guard let path = sqlite3_column_text(stmt, 0).map({ String(cString: $0) }) else { continue }
            out.append(SearchHit(url: absoluteURL(path),
                                 used: Date(timeIntervalSince1970: sqlite3_column_double(stmt, 1)),
                                 app: sqlite3_column_text(stmt, 2).map { String(cString: $0) },
                                 text: sqlite3_column_text(stmt, 3).map { String(cString: $0) } ?? ""))
        }
        return out
    }

    /// Which of these few line URLs match a search, using the same SQLite
    /// text tests as the basket page. Returning the caller's URLs keeps URL
    /// identity exactly as the full search does.
    func matchingHistoryItems(_ words: [String], among urls: [URL]) -> Set<URL>? {
        guard !words.isEmpty else { return nil }
        let long = words.filter { $0.unicodeScalars.count >= 3 }
        let short = words.filter { $0.unicodeScalars.count < 3 }
        let byPath = Dictionary(urls.map { ($0.standardizedFileURL.path, $0) }, uniquingKeysWith: { first, _ in first })
        let paths = urls.compactMap { relativePath($0) }
        guard !paths.isEmpty else { return [] }
        var conditions = ["item.path IN (" + paths.map { _ in "?" }.joined(separator: ",") + ")"]
        if !long.isEmpty { conditions.append("item_text MATCH ?") }
        conditions += short.map { _ in "instr(item_text.text, ?) > 0" }
        let sql = """
            SELECT item.path FROM item CROSS JOIN item_text
            WHERE item.id = item_text.rowid AND \(conditions.joined(separator: " AND "))
            """
        guard let stmt = try? prepare(sql) else { return [] }
        defer { sqlite3_finalize(stmt) }
        var parameter: Int32 = 1
        for path in paths { bind(stmt, parameter, path); parameter += 1 }
        if !long.isEmpty { bind(stmt, parameter, ftsMatch(long)); parameter += 1 }
        for word in short { bind(stmt, parameter, word); parameter += 1 }
        var out: Set<URL> = []
        while sqlite3_step(stmt) == SQLITE_ROW {
            guard let path = sqlite3_column_text(stmt, 0).map({ String(cString: $0) }),
                  let url = byPath[Self.root + path] else { continue }
            out.insert(url)
        }
        return out
    }

    /// Every item kept for good (no ttl of its own), for the retention rules.
    func kept() -> [Kept] {
        guard let stmt = try? prepare("SELECT path, used, shrunk, app FROM item WHERE ttl IS NULL") else { return [] }
        defer { sqlite3_finalize(stmt) }
        var out: [Kept] = []
        while sqlite3_step(stmt) == SQLITE_ROW {
            guard let path = sqlite3_column_text(stmt, 0).map({ String(cString: $0) }) else { continue }
            let app = sqlite3_column_text(stmt, 3).map { String(cString: $0) }
            out.append(Kept(path: Self.root + path, url: absoluteURL(path), used: Date(timeIntervalSince1970: sqlite3_column_double(stmt, 1)),
                            shrunk: sqlite3_column_int(stmt, 2) != 0, app: app))
        }
        return out
    }

    /// The newest kept items off the line, without reading every row. The
    /// `item_used` index makes this a first-page query rather than a full
    /// sort of the history.
    func keptFirst(limit: Int, excluding onLine: Set<String>) -> [Kept] {
        let keptPaths = onLine.compactMap { path -> String? in
            path.hasPrefix(Self.root) ? String(path.dropFirst(Self.root.count)) : nil
        }
        var sql = "SELECT path, used, shrunk, app FROM item WHERE ttl IS NULL"
        if !keptPaths.isEmpty {
            sql += " AND path NOT IN (" + keptPaths.map { _ in "?" }.joined(separator: ",") + ")"
        }
        sql += " ORDER BY used DESC, id DESC LIMIT ?"
        guard let stmt = try? prepare(sql) else { return [] }
        defer { sqlite3_finalize(stmt) }
        for (index, path) in keptPaths.enumerated() { bind(stmt, Int32(index + 1), path) }
        bind(stmt, Int32(keptPaths.count + 1), Int64(limit))
        var out: [Kept] = []
        while sqlite3_step(stmt) == SQLITE_ROW {
            guard let path = sqlite3_column_text(stmt, 0).map({ String(cString: $0) }) else { continue }
            let app = sqlite3_column_text(stmt, 3).map { String(cString: $0) }
            out.append(Kept(path: Self.root + path, url: absoluteURL(path), used: Date(timeIntervalSince1970: sqlite3_column_double(stmt, 1)),
                            shrunk: sqlite3_column_int(stmt, 2) != 0, app: app))
        }
        return out
    }

    /// How many kept items are off the line: one count in SQLite, without
    /// reading the rows or their words.
    func countKept(excluding onLine: Set<String>) -> Int {
        guard let total = try? scalar("SELECT COUNT(*) FROM item WHERE ttl IS NULL") else { return 0 }
        let keptPaths = onLine.compactMap { path -> String? in
            path.hasPrefix(Self.root) ? String(path.dropFirst(Self.root.count)) : nil
        }
        guard !keptPaths.isEmpty else { return Int(total) }
        var onLineKept = 0
        if let stmt = try? prepare("SELECT 1 FROM item WHERE path = ? AND ttl IS NULL") {
            defer { sqlite3_finalize(stmt) }
            for path in keptPaths {
                sqlite3_reset(stmt)
                sqlite3_clear_bindings(stmt)
                bind(stmt, 1, path)
                if sqlite3_step(stmt) == SQLITE_ROW { onLineKept += 1 }
            }
        }
        return max(0, Int(total) - onLineKept)
    }

    /// The words kept for every item kept for good, by absolute path: how the
    /// basket list tells a link from a note without reading a file (T-047).
    func keptWords() -> [String: String] {
        guard let stmt = try? prepare("""
            SELECT item.path, item_text.text FROM item LEFT JOIN item_text ON item_text.rowid = item.id
            WHERE item.ttl IS NULL
            """) else { return [:] }
        defer { sqlite3_finalize(stmt) }
        var out: [String: String] = [:]
        while sqlite3_step(stmt) == SQLITE_ROW {
            guard let path = sqlite3_column_text(stmt, 0).map({ String(cString: $0) }) else { continue }
            out[Self.root + path] = sqlite3_column_text(stmt, 1).map { String(cString: $0) } ?? ""
        }
        return out
    }

    /// The picture's original is gone; a thumbnail stands in.
    func markShrunk(_ url: URL) {
        guard let path = relativePath(url) else { return }
        attempt("mark shrunk") { try run("UPDATE item SET shrunk = 1 WHERE path = ?", bind: { bind($0, 1, path) }) }
    }

    /// The words kept for an item, folded as the index keeps them.
    func words(of url: URL) -> String? {
        guard let path = relativePath(url) else { return nil }
        return (try? strings("SELECT item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE item.path = ?",
                             bind: { bind($0, 1, path) }))?.first
    }

    /// When an item was last used; put back from 「最近清掉」, it keeps the time it had.
    func setUsed(_ url: URL, _ date: Date) {
        guard let path = relativePath(url) else { return }
        attempt("set used") {
            try run("UPDATE item SET used = ? WHERE path = ?", bind: { stmt in
                bind(stmt, 1, date.timeIntervalSince1970)
                bind(stmt, 2, path)
            })
        }
    }

    func setShrunk(_ url: URL, _ shrunk: Bool) {
        guard let path = relativePath(url) else { return }
        attempt("set shrunk") {
            try run("UPDATE item SET shrunk = ? WHERE path = ?", bind: { stmt in
                bind(stmt, 1, Int64(shrunk ? 1 : 0))
                bind(stmt, 2, path)
            })
        }
    }

    /// The path inside the data folder, as the history and 「最近清掉」 store it.
    func relative(_ url: URL) -> String? { relativePath(url) }
    func absolute(_ path: String) -> URL { absoluteURL(path) }

    /// A picture EnCopy keeps (T-030): a row of its own, with the words read
    /// from it once they are ready. Nil text keeps whatever words it has.
    /// `contents` is a copied picture's bytes, kept as its hash so the same
    /// picture copied again finds this row (review 2, on #11).
    func recordImage(_ url: URL, text: String?, contents: Data? = nil, recognized: Bool? = nil) {
        guard !isText(url), let path = relativePath(url), FileManager.default.fileExists(atPath: url.path),
              let modified = Note.modificationDate(url)?.timeIntervalSince1970 else { return }
        let read = recognized ?? (text != nil)
        let hash = contents.map(Self.pictureHash) ?? Data(SHA256.hash(data: Data(("image:" + path).utf8)))
        let used = (try? url.resourceValues(forKeys: [.creationDateKey]).creationDate)?
            .timeIntervalSince1970 ?? Date().timeIntervalSince1970
        attempt("record image") {
            try transaction {
                try run("""
                    INSERT INTO item (path, hash, modified, used, ocr_modified) VALUES (?, ?, ?, ?, ?)
                    ON CONFLICT(path) DO UPDATE SET modified = excluded.modified,
                        ocr_modified = COALESCE(excluded.ocr_modified, item.ocr_modified)
                    """, bind: { stmt in
                        bind(stmt, 1, path)
                        bind(stmt, 2, hash)
                        bind(stmt, 3, modified)
                        bind(stmt, 4, used)
                        if read { bind(stmt, 5, modified) } else { sqlite3_bind_null(stmt, 5) }
                    })
                let id = try scalar("SELECT id FROM item WHERE path = ?", bind: { bind($0, 1, path) })
                guard id != 0 else { throw Failure(message: "the picture's row is missing after the upsert") }
                let hasWords = try scalar("SELECT COUNT(*) FROM item_text WHERE rowid = ? AND text != ''", bind: { bind($0, 1, id) }) > 0
                let shrunk = try scalar("SELECT shrunk FROM item WHERE id = ?", bind: { bind($0, 1, id) }) != 0
                // Words already kept are never replaced by nothing, and a shrunk
                // picture keeps the words read from its original, not its thumbnail's.
                if hasWords, (text ?? "").isEmpty || shrunk { return }
                try run("DELETE FROM item_text WHERE rowid = ?", bind: { bind($0, 1, id) })
                try run("INSERT INTO item_text (rowid, text) VALUES (?, ?)", bind: { stmt in
                    bind(stmt, 1, id)
                    bind(stmt, 2, SearchIndex.fold(text ?? ""))
                })
            }
        }
    }

    /// Used: pasted or copied out of EnCopy, or the same words copied again.
    /// Files copied in Finder, as the list EnCopy keeps of them (T-049): a row
    /// found by the files' names and folders, and a hash of the paths, so the
    /// same files copied again find this row.
    func recordFileList(_ url: URL, app: String? = nil, ttl: TimeInterval? = nil) {
        guard isFileList(url), let path = relativePath(url), FileManager.default.fileExists(atPath: url.path),
              let modified = Note.modificationDate(url)?.timeIntervalSince1970 else { return }
        let files = FileList.paths(url)
        let hash = Self.fileListHash(files)
        let used = Date().timeIntervalSince1970
        attempt("record files") {
            try transaction {
                try run("""
                    INSERT INTO item (path, hash, modified, used) VALUES (?, ?, ?, ?)
                    ON CONFLICT(path) DO UPDATE SET modified = excluded.modified
                    """, bind: { stmt in
                        bind(stmt, 1, path)
                        bind(stmt, 2, hash)
                        bind(stmt, 3, modified)
                        bind(stmt, 4, used)
                    })
                let id = try scalar("SELECT id FROM item WHERE path = ?", bind: { bind($0, 1, path) })
                guard id != 0 else { throw Failure(message: "the files' row is missing after the upsert") }
                try run("DELETE FROM item_text WHERE rowid = ?", bind: { bind($0, 1, id) })
                try run("INSERT INTO item_text (rowid, text) VALUES (?, ?)", bind: { stmt in
                    bind(stmt, 1, id)
                    bind(stmt, 2, SearchIndex.fold(FileList.words(files)))
                })
            }
        }
        if let app { setApp(url, app) }
        if let ttl { setTTL(url, ttl) }
    }

    /// The same files, in any order: one hash.
    static func fileListHash(_ files: [URL]) -> Data {
        Data(SHA256.hash(data: Data(("files:" + files.map(\.standardizedFileURL.path).sorted().joined(separator: "\n")).utf8)))
    }

    /// The list kept for exactly these files, if they were copied before.
    func fileList(holding files: [URL]) -> URL? {
        let paths = (try? strings("SELECT path FROM item WHERE hash = ?", bind: { bind($0, 1, Self.fileListHash(files)) })) ?? []
        return paths.map(absoluteURL).first { FileManager.default.fileExists(atPath: $0.path) }
    }

    func use(_ url: URL) {
        guard let path = relativePath(url) else { return }
        attempt("use") {
            try run("UPDATE item SET used = ? WHERE path = ?", bind: { stmt in
                bind(stmt, 1, Date().timeIntervalSince1970)
                bind(stmt, 2, path)
            })
        }
    }

    /// Taken down, or its file is gone: out of the history.
    func remove(_ url: URL) {
        guard let path = relativePath(url) else { return }
        remove(path: path)
    }

    /// Many rows taken down together: the same deletes, inside one transaction.
    func remove(_ urls: [URL]) {
        let paths = urls.compactMap { relativePath($0) }
        guard !paths.isEmpty else { return }
        attempt("remove batch") {
            try transaction {
                for path in paths {
                    try run("DELETE FROM item_text WHERE rowid IN (SELECT id FROM item WHERE path = ?)",
                            bind: { bind($0, 1, path) })
                    try run("DELETE FROM item WHERE path = ?", bind: { bind($0, 1, path) })
                }
            }
        }
    }

    private func remove(path: String) {
        attempt("remove") {
            try transaction {
                try run("DELETE FROM item_text WHERE rowid IN (SELECT id FROM item WHERE path = ?)",
                        bind: { bind($0, 1, path) })
                try run("DELETE FROM item WHERE path = ?", bind: { bind($0, 1, path) })
            }
        }
    }

    /// When this picture was last read to the end, or nil if it never was.
    func imageReadModified(_ url: URL) -> TimeInterval? {
        guard let path = relativePath(url), let stmt = try? prepare("SELECT ocr_modified FROM item WHERE path = ?") else { return nil }
        defer { sqlite3_finalize(stmt) }
        bind(stmt, 1, path)
        guard sqlite3_step(stmt) == SQLITE_ROW, sqlite3_column_type(stmt, 0) != SQLITE_NULL else { return nil }
        return sqlite3_column_double(stmt, 0)
    }

    /// Pictures in the history still waiting for recognition, newest first.
    /// Missing files are left to the same cleanup paths as before.
    func unreadImages() -> [URL] {
        let paths = (try? strings("""
            SELECT path FROM item
            WHERE ocr_modified IS NULL AND path NOT LIKE 'Notes/%' AND path NOT LIKE 'Files/%'
            ORDER BY used DESC, id DESC
            """, bind: { _ in })) ?? []
        return paths.map(absoluteURL).filter { !isText($0) && !isFileList($0) && !isFile($0) && !isRecording($0) }
    }

    /// The words already folded. Words of three characters or more go to the
    /// trigram index as quoted phrases; shorter ones — two Chinese
    /// characters are common — are substring checks on the folded text.
    ///
    /// `accept` sees each basket match with its indexed words. It applies
    /// before `limit`, so the basket and its total are of what passes,
    /// however far back it is (review 2, #7).
    func search(_ words: [String], onLine: [URL], limit: Int,
                accept: ((URL, String) -> Bool)? = nil) -> Found {
        var found = Found()
        let long = words.filter { $0.unicodeScalars.count >= 3 }
        let short = words.filter { $0.unicodeScalars.count < 3 }
        guard !long.isEmpty || !short.isEmpty else { return found }
        var conditions: [String] = []
        var params: [String] = []
        if !long.isEmpty {
            conditions.append("item_text MATCH ?")
            params.append(ftsMatch(long))
        }
        for word in short {
            conditions.append("instr(item_text.text, ?) > 0")
            params.append(word)
        }
        let sql = """
            SELECT item.path, item_text.text FROM item_text JOIN item ON item.id = item_text.rowid
            WHERE \(conditions.joined(separator: " AND "))
            ORDER BY item.used DESC, item.id DESC
            """
        let onLineByPath = Dictionary(onLine.map {
            ($0.standardizedFileURL.path, $0)
        }, uniquingKeysWith: { first, _ in first })
        var stale: [String] = []
        do {
            let stmt = try prepare(sql)
            defer { sqlite3_finalize(stmt) }
            for (index, param) in params.enumerated() { bind(stmt, Int32(index + 1), param) }
            var step = sqlite3_step(stmt)
            while step == SQLITE_ROW {
                if let cString = sqlite3_column_text(stmt, 0) {
                    let path = String(cString: cString)
                    let full = Self.root + path
                    if let passed = onLineByPath[full] {
                        found.onLine.insert(passed)
                    } else if let accept,
                              !accept(absoluteURL(path), sqlite3_column_text(stmt, 1).map { String(cString: $0) } ?? "") {
                        // Not of the kind asked for: neither shown nor counted.
                    } else if found.basket.count < limit {
                        // Only a row about to be appended is checked: its
                        // file may be gone. The rest are counted as they are.
                        if access(full, F_OK) == 0 {
                            found.basketTotal += 1
                            found.basket.append(absoluteURL(path))
                        } else {
                            stale.append(path)
                        }
                    } else {
                        found.basketTotal += 1
                    }
                }
                step = sqlite3_step(stmt)
            }
            if step != SQLITE_DONE {
                log.error("History search failed: \(String(cString: sqlite3_errmsg(self.db)), privacy: .public)")
            }
        } catch {
            log.error("History search failed: \(error.localizedDescription, privacy: .public)")
            return found
        }
        for path in stale { remove(path: path) }
        return found
    }

    // MARK: Rows and files

    private struct Row {
        let hash: Data
        let modified: Double
    }

    /// The note's whole plain text: a styled note reads as its words.
    private func readText(_ url: URL) -> String? {
        guard let data = try? Data(contentsOf: url) else { return nil }
        if url.pathExtension.lowercased() == "rtf" {
            return NSAttributedString(rtf: data, documentAttributes: nil)?.string
        }
        return String(decoding: data, as: UTF8.self)
    }

    static let root = DataFolder.url.standardizedFileURL.path + "/"

    private func relativePath(_ url: URL) -> String? {
        let base = DataFolder.url.standardizedFileURL.path
        let path = url.standardizedFileURL.path
        guard path.hasPrefix(base + "/") else { return nil }
        return String(path.dropFirst(base.count + 1))
    }

    private func absoluteURL(_ path: String) -> URL {
        URL(fileURLWithPath: Self.root + path, isDirectory: false)
    }

    private func row(path: String) -> Row? {
        guard let stmt = try? prepare("SELECT hash, modified FROM item WHERE path = ?") else { return nil }
        defer { sqlite3_finalize(stmt) }
        bind(stmt, 1, path)
        guard sqlite3_step(stmt) == SQLITE_ROW else { return nil }
        var hash = Data()
        if let bytes = sqlite3_column_blob(stmt, 0) {
            hash = Data(bytes: bytes, count: Int(sqlite3_column_bytes(stmt, 0)))
        }
        return Row(hash: hash, modified: sqlite3_column_double(stmt, 1))
    }

    // MARK: SQLite

    /// Bumped by every successful write, so cached views of the history know
    /// when their rows and words are stale.
    private(set) var revision = 0

    private func attempt(_ what: String, _ work: () throws -> Void) {
        do {
            try work()
            revision += 1
        } catch { log.error("History \(what, privacy: .public) failed: \(error.localizedDescription, privacy: .public)") }
    }

    private func transaction(_ body: () throws -> Void) throws {
        try run("BEGIN IMMEDIATE")
        do {
            try body()
            try run("COMMIT")
        } catch {
            try? run("ROLLBACK")
            throw error
        }
    }

    private func prepare(_ sql: String) throws -> OpaquePointer {
        var stmt: OpaquePointer?
        guard sqlite3_prepare_v2(db, sql, -1, &stmt, nil) == SQLITE_OK, let stmt else {
            throw Failure(message: String(cString: sqlite3_errmsg(db)))
        }
        return stmt
    }

    private func run(_ sql: String, bind applyBind: (OpaquePointer) -> Void = { _ in }) throws {
        let stmt = try prepare(sql)
        defer { sqlite3_finalize(stmt) }
        applyBind(stmt)
        guard sqlite3_step(stmt) == SQLITE_DONE else {
            throw Failure(message: String(cString: sqlite3_errmsg(db)))
        }
    }

    private func scalar(_ sql: String, bind applyBind: (OpaquePointer) -> Void = { _ in }) throws -> Int64 {
        let stmt = try prepare(sql)
        defer { sqlite3_finalize(stmt) }
        applyBind(stmt)
        guard sqlite3_step(stmt) == SQLITE_ROW else { return 0 }
        return sqlite3_column_int64(stmt, 0)
    }

    private func strings(_ sql: String, bind applyBind: (OpaquePointer) -> Void = { _ in }) throws -> [String] {
        let stmt = try prepare(sql)
        defer { sqlite3_finalize(stmt) }
        applyBind(stmt)
        var out: [String] = []
        while sqlite3_step(stmt) == SQLITE_ROW {
            if let cString = sqlite3_column_text(stmt, 0) { out.append(String(cString: cString)) }
        }
        return out
    }

    private func bind(_ stmt: OpaquePointer, _ index: Int32, _ text: String) {
        sqlite3_bind_text(stmt, index, text, -1, Self.transient)
    }

    private func bind(_ stmt: OpaquePointer, _ index: Int32, _ blob: Data) {
        _ = blob.withUnsafeBytes { sqlite3_bind_blob(stmt, index, $0.baseAddress, Int32($0.count), Self.transient) }
    }

    private func bind(_ stmt: OpaquePointer, _ index: Int32, _ value: Double) {
        sqlite3_bind_double(stmt, index, value)
    }

    private func bind(_ stmt: OpaquePointer, _ index: Int32, _ value: Int64) {
        sqlite3_bind_int64(stmt, index, value)
    }

    /// SQLITE_TRANSIENT: SQLite copies what it is given.
    private static let transient = unsafeBitCast(-1, to: sqlite3_destructor_type.self)
}
