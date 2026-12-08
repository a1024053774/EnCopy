import AppKit
import Vision

/// Text recognition in a short-lived child process. Vision can wedge inside
/// one process; the child is where that can happen, so the line can end it
/// and read the next picture.
enum ImageTextRecognition {
    static let childArgument = "--encopy-ocr"

    /// The OCR child does one file and writes one line: `ok:` plus the
    /// text's UTF-8 bytes in base64, or `fail:`. It never opens the history.
    nonisolated static func runChildIfNeeded(_ arguments: [String]) -> Bool {
        guard let index = arguments.firstIndex(of: childArgument), index + 1 < arguments.count else { return false }
        let parent = getppid()
        DispatchQueue.global(qos: .utility).async {
            while true {
                if getppid() != parent || kill(parent, 0) != 0 { _Exit(0) }
                Thread.sleep(forTimeInterval: 0.5)
            }
        }
        let url = URL(fileURLWithPath: arguments[index + 1])
        guard let text = recognizeInProcess(url) else {
            print("fail:")
            return true
        }
        print("ok:" + Data(text.utf8).base64EncodedString())
        return true
    }

    /// The text in a picture, or in a recording's first frame.
    nonisolated static func recognizeInProcess(_ url: URL) -> String? {
        guard let image = makeThumbnail(url, maxPixels: 2400)?
            .cgImage(forProposedRect: nil, context: nil, hints: nil) else { return nil }
        let request = VNRecognizeTextRequest()
        request.recognitionLevel = .accurate
        request.usesLanguageCorrection = true
        request.automaticallyDetectsLanguage = true
        do {
            try VNImageRequestHandler(cgImage: image).perform([request])
        } catch {
            return nil
        }
        return (request.results ?? []).compactMap { $0.topCandidates(1).first?.string }.joined(separator: "\n")
    }
}

/// One child process at a time per reader. The reader blocks in the worker
/// that launched it; `cancel` ends a wedged child so no process outlives it.
final class ImageTextProcess {
    private final class OutputBox: @unchecked Sendable {
        private let lock = NSLock()
        private var data = Data()
        func append(_ piece: Data) {
            lock.lock()
            data.append(piece)
            lock.unlock()
        }
        func take() -> Data {
            lock.lock()
            defer { lock.unlock() }
            return data
        }
    }

    private let executable: URL
    private let argumentsForURL: (URL) -> [String]
    private let lock = NSLock()
    private var running: [Int32: Process] = [:]
    private var stopped = false
    private var generation = 0

    init(executable: URL? = nil, arguments: ((URL) -> [String])? = nil) {
        self.executable = executable ?? Bundle.main.executableURL ?? URL(fileURLWithPath: CommandLine.arguments[0])
        self.argumentsForURL = arguments ?? { [ImageTextRecognition.childArgument, $0.path] }
    }

    func runningProcessIDs() -> [Int32] {
        lock.lock()
        defer { lock.unlock() }
        return Array(running.keys)
    }

    func stop() {
        lock.lock()
        stopped = true
        lock.unlock()
        cancel()
    }

    func cancel() {
        lock.lock()
        generation += 1
        let processes = Array(running.values)
        lock.unlock()
        terminate(processes)
    }

    private func terminate(_ processes: [Process]) {
        for process in processes where process.isRunning { process.terminate() }
        let deadline = Date().addingTimeInterval(1)
        while Date() < deadline, processes.contains(where: \.isRunning) {
            Thread.sleep(forTimeInterval: 0.01)
        }
        for process in processes where process.isRunning { kill(process.processIdentifier, SIGKILL) }
    }

    func recognize(_ url: URL) -> String? {
        lock.lock()
        if stopped {
            lock.unlock()
            return nil
        }
        let gen = generation
        lock.unlock()
        let process = Process()
        process.executableURL = executable
        process.arguments = argumentsForURL(url)
        let output = Pipe()
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        do { try process.run() } catch { return nil }
        lock.lock()
        let aborted = stopped || generation != gen
        if !aborted { running[process.processIdentifier] = process }
        lock.unlock()
        if aborted {
            terminate([process])
            return nil
        }
        defer {
            lock.lock()
            running[process.processIdentifier] = nil
            lock.unlock()
        }
        let box = OutputBox()
        let drained = DispatchSemaphore(value: 0)
        DispatchQueue.global(qos: .utility).async {
            while true {
                let piece = output.fileHandleForReading.availableData
                if piece.isEmpty { break }
                box.append(piece)
            }
            drained.signal()
        }
        process.waitUntilExit()
        drained.wait()
        let data = box.take()
        guard process.terminationReason == .exit, process.terminationStatus == 0,
              let line = String(decoding: data, as: UTF8.self)
                .split(whereSeparator: \.isNewline)
                .last(where: { $0.hasPrefix("ok:") || $0 == "fail:" }) else { return nil }
        guard line.hasPrefix("ok:"), let decoded = Data(base64Encoded: String(line.dropFirst(3))) else { return nil }
        return String(decoding: decoded, as: UTF8.self)
    }
}

/// The words on the non-text items that hang, so the line can be searched.
/// A screenshot's or a recording's are read once with the system's text
/// recognition when it hangs, on this Mac and in the background, and kept
/// on disk with the date of the file they came from. A note's words are
/// the history's, not this index's.
///
/// Recognition settings follow JOHN-AMAO's search in #3.
@MainActor
final class SearchIndex {
    private struct Entry: Codable, Equatable {
        var modified: Double
        var text: String
        /// False when only a copied picture's name was indexed because its
        /// recognition failed or has not finished; it is tried again the next
        /// time EnCopy starts.
        var complete: Bool?
    }

    private struct RecognitionResult {
        var text: String
        var complete = true
    }

    private struct Job {
        let url: URL
        let path: String
        let modified: Double
        /// Live items stay in `entries` (`SearchIndex.json`); off-line history
        /// backfill writes only through `onRead` into `History`.
        let storeInIndex: Bool
    }

    private final class RecognitionBox: @unchecked Sendable {
        private var result: String??
        private let lock = NSLock()
        func finish(_ text: String?) {
            lock.lock()
            result = .some(text)
            lock.unlock()
        }
        func take() -> String?? {
            lock.lock()
            defer { lock.unlock() }
            return result
        }
    }

    private var entries: [String: Entry] = [:]
    private var livePending: [Job] = []
    private var backfillPending: [Job] = []
    private var activePath: String?
    private var activeStoreInIndex = false
    private var stopped = false
    /// Failed or timed out here: not queued again until EnCopy starts again.
    private var failed: Set<String> = []
    private var saveWork: DispatchWorkItem?
    private let queue = DispatchQueue(label: "app.encopy.read-text", qos: .utility)
    nonisolated private static let workers = DispatchQueue(label: "app.encopy.read-text-worker", qos: .utility, attributes: .concurrent)
    nonisolated private let recognizeImage: (URL) -> String?
    nonisolated private let cancelRecognition: () -> Void
    nonisolated private let stopRecognition: () -> Void
    nonisolated private let recognitionTimeout: TimeInterval
    nonisolated private let firstRecognitionTimeout: TimeInterval
    /// Vision's first load in a launch can take much longer than the warm
    /// reads after it. Only the first picture that really reaches Vision gets
    /// this longer allowance; files never spend it.
    private var coldRecognitionPending = true
    nonisolated static let defaultRecognitionTimeout: TimeInterval = 120
    nonisolated static let coldRecognitionTimeout: TimeInterval = 300
    /// Called when new words arrive, so a search under way sees them.
    var onChange: () -> Void = {}
    /// The words read from one picture, when they are ready.
    var onRead: (URL, String) -> Void = { _, _ in }

    private static let file = DataFolder.url.appendingPathComponent("SearchIndex.json")

    init(recognitionTimeout: TimeInterval = defaultRecognitionTimeout,
         firstRecognitionTimeout: TimeInterval = coldRecognitionTimeout,
         recognizeImage: ((URL) -> String?)? = nil,
         cancelRecognition: (() -> Void)? = nil) {
        if let recognizeImage {
            self.recognizeImage = recognizeImage
            let cancel = cancelRecognition ?? {}
            self.cancelRecognition = cancel
            self.stopRecognition = cancel
            self.recognitionTimeout = recognitionTimeout
            self.firstRecognitionTimeout = firstRecognitionTimeout
        } else {
            let process = ImageTextProcess()
            self.recognizeImage = { process.recognize($0) }
            self.cancelRecognition = { process.cancel() }
            self.stopRecognition = { process.stop() }
            self.recognitionTimeout = recognitionTimeout
            self.firstRecognitionTimeout = firstRecognitionTimeout
        }
        if let data = try? Data(contentsOf: Self.file),
           let saved = try? JSONDecoder().decode([String: Entry].self, from: data) {
            entries = saved
        }
    }

    /// Ends the child reading now, when EnCopy is going away, and keeps queued
    /// pictures from starting another child during shutdown.
    func stop() {
        stopped = true
        livePending.removeAll()
        backfillPending.removeAll()
        stopRecognition()
    }

    /// Keeps the words of exactly what hangs: reads what is new or changed,
    /// forgets what left. Cheap when nothing changed.
    func update(_ urls: [URL]) {
        let live = Set(urls.map(\.path))
        let before = entries.count
        entries = entries.filter { live.contains($0.key) }
        if entries.count != before { scheduleSave() }
        for url in urls where !isText(url) { read(url, backfill: false) }
    }

    /// A history picture being caught up with. Its cached entry is not
    /// enough: the history needs its own completion mark, and it waits behind
    /// anything hanging on the line.
    func readAgain(_ url: URL) { read(url, backfill: true) }

    private func read(_ url: URL, backfill: Bool) {
        let path = url.path
        guard !stopped, !failed.contains(path),
              let modified = Note.modificationDate(url)?.timeIntervalSince1970 else { return }
        if !backfill, entries[path]?.modified == modified, entries[path]?.complete != false { return }
        // A Finder picture or video is searchable by its name before Vision
        // answers. Recognition can take many seconds on a cold start, and it
        // can wedge outright; neither may hide the name.
        if !backfill, Self.indexesName(url) {
            let named = Entry(modified: modified, text: Self.fold(Self.nameAndFolder(url)), complete: false)
            if entries[path] != named {
                entries[path] = named
                scheduleSave()
                onChange()
            }
        }
        if activePath == path {
            if !backfill { activeStoreInIndex = true }
            return
        }
        if backfill {
            guard !livePending.contains(where: { $0.path == path }),
                  !backfillPending.contains(where: { $0.path == path }) else { return }
            backfillPending.append(Job(url: url, path: path, modified: modified, storeInIndex: false))
        } else {
            backfillPending.removeAll { $0.path == path }
            guard !livePending.contains(where: { $0.path == path }) else { return }
            livePending.append(Job(url: url, path: path, modified: modified, storeInIndex: true))
        }
        drainNext()
    }

    private func drainNext() {
        guard !stopped, activePath == nil else { return }
        let job: Job
        if !livePending.isEmpty {
            job = livePending.removeFirst()
        } else if !backfillPending.isEmpty {
            job = backfillPending.removeFirst()
        } else {
            return
        }
        let reachesVision = !isFileList(job.url) && !isFile(job.url)
        let timeout = reachesVision && coldRecognitionPending ? firstRecognitionTimeout : recognitionTimeout
        if reachesVision { coldRecognitionPending = false }
        activePath = job.path
        activeStoreInIndex = job.storeInIndex
        queue.async { [weak self] in
            guard let self else { return }
            let result = self.recognize(job.url, timeout: timeout)
            DispatchQueue.main.async {
                MainActor.assumeIsolated {
                    let store = self.activeStoreInIndex
                    self.activePath = nil
                    self.activeStoreInIndex = false
                    guard !self.stopped else { return }
                    if let result {
                        if !result.complete { self.failed.insert(job.path) }
                        if store || self.entries[job.path] != nil {
                            self.entries[job.path] = Entry(modified: job.modified, text: Self.fold(result.text), complete: result.complete)
                            self.scheduleSave()
                        }
                        if result.complete { self.onRead(job.url, result.text) }
                        self.onChange()
                    } else {
                        self.failed.insert(job.path)
                    }
                    self.drainNext()
                }
            }
        }
    }

    /// The text in a picture, or in a recording's first frame. Files and
    /// lists are found by name without involving Vision or the child.
    nonisolated private func recognize(_ url: URL, timeout: TimeInterval) -> RecognitionResult? {
        // A file is found by its name and its folder, not by reading a picture of it.
        let name = Self.nameAndFolder(url)
        if isFileList(url) { return RecognitionResult(text: FileList.words(FileList.paths(url))) }
        if isFile(url) { return RecognitionResult(text: name) }
        // A picture or video copied in Finder is found by its name too, as
        // in Finder; EnCopy's own screenshots only by what they show (review 2, on #4).
        let named = Self.indexesName(url) ? name : nil
        guard let seen = recognizeWithTimeout(url, timeout: timeout) else {
            return named.map { RecognitionResult(text: $0, complete: false) }
        }
        return RecognitionResult(text: named.map { $0 + "\n" + seen } ?? seen)
    }

    /// Even a recognizer that never returns only occupies its own worker;
    /// after the timeout the serial queue goes on to the next picture. The
    /// production recognizer's child is terminated by `cancelRecognition`.
    nonisolated private func recognizeWithTimeout(_ url: URL, timeout: TimeInterval) -> String? {
        let semaphore = DispatchSemaphore(value: 0)
        let box = RecognitionBox()
        Self.workers.async {
            box.finish(self.recognizeImage(url))
            semaphore.signal()
        }
        guard semaphore.wait(timeout: .now() + timeout) == .success else {
            cancelRecognition()
            return nil
        }
        if let result = box.take() { return result }
        return nil
    }

    nonisolated private static func nameAndFolder(_ url: URL) -> String {
        url.lastPathComponent + " " + url.deletingLastPathComponent().lastPathComponent
    }

    /// Pictures and videos outside EnCopy's own folder are Finder things:
    /// their visible names are searchable before and regardless of Vision.
    nonisolated private static func indexesName(_ url: URL) -> Bool {
        !isFileList(url) && !isFile(url)
            && !url.standardizedFileURL.path.hasPrefix(DataFolder.url.standardizedFileURL.path + "/")
    }

    /// Whether an item has every word of the search, ignoring case, accents
    /// and width: "menu" finds "Menú". Only non-text items are asked: a
    /// note's words are the history's.
    func matches(_ url: URL, _ words: [String]) -> Bool {
        let text = entries[url.path]?.text ?? ""
        return words.allSatisfy { text.contains($0) }
    }

    /// The words of a search, folded the same way as what is searched.
    static func words(_ query: String) -> [String] {
        fold(query).split(whereSeparator: \.isWhitespace).map(String.init)
    }

    nonisolated static func fold(_ text: String) -> String {
        text.folding(options: [.caseInsensitive, .diacriticInsensitive, .widthInsensitive], locale: nil)
    }

    /// Written a moment after the last change, private to the user, like the
    /// screenshots it comes from.
    private func scheduleSave() {
        saveWork?.cancel()
        let work = DispatchWorkItem { [weak self] in
            guard let self, let data = try? JSONEncoder().encode(self.entries) else { return }
            try? FileManager.default.createDirectory(at: Self.file.deletingLastPathComponent(), withIntermediateDirectories: true)
            try? data.write(to: Self.file, options: .atomic)
            try? FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: Self.file.path)
        }
        saveWork = work
        DispatchQueue.main.asyncAfter(deadline: .now() + 1, execute: work)
    }
}
