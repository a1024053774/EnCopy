using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;

namespace EnCopy.Perf;

/// <summary>
/// windows/scripts/perf.ps1 的数据与核心耗时测量助手。
/// 只读写 EnCopy Dev 自己的数据文件夹；它不是产品代码，也不参与发布包。
/// </summary>
public static class Program
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("usage: EnCopy.Perf <seed|search|ingest|ocr-settle|retention-setup|retention-run|cleanup-preview|db-count> [options]");
            return 2;
        }

        try
        {
            EnsureDevDataFolder();
            object result = args[0] switch
            {
                "seed" => Seed(IntOption(args, "--count", 10_000), StringOption(args, "--tag", DateTime.UtcNow.Ticks.ToString())),
                "search" => Search(IntOption(args, "--repeats", 5)),
                "ingest" => Ingest(),
                "ocr-settle" => OcrSettle(IntOption(args, "--timeout-seconds", 120)),
                "retention-setup" => RetentionSetup(IntOption(args, "--target-mb", 1100)),
                "retention-run" => RetentionRun(LongOption(args, "--cap-bytes", Retention.DefaultCapBytes)),
                "cleanup-preview" => CleanupPreview(),
            "note-refresh" => NoteRefresh(StringOption(args, "--mode", "targeted")),
                "db-count" => DbCount(),
                _ => throw new InvalidOperationException($"unknown command {args[0]}")
            };
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static int IntOption(string[] args, string name, int fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.Ordinal) && int.TryParse(args[i + 1], out var value)) return value;
        }
        return fallback;
    }

    private static string StringOption(string[] args, string name, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.Ordinal)) return args[i + 1];
        }
        return fallback;
    }

    private static long LongOption(string[] args, string name, long fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.Ordinal) && long.TryParse(args[i + 1], out var value)) return value;
        }
        return fallback;
    }

    private static string CanonicalDirectory(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

    private static void EnsureDevDataFolder()
    {
        var root = CanonicalDirectory(DataFolder.Root);
        var dev = CanonicalDirectory(DataFolder.DefaultRootForEdition("EnCopy Dev"));
        var daily = CanonicalDirectory(DataFolder.DefaultRootForEdition("EnCopy"));
        if (string.Equals(Environment.GetEnvironmentVariable(DataFolder.ChecksRunnerEnv), "1", StringComparison.Ordinal))
        {
            var isolated = Environment.GetEnvironmentVariable(DataFolder.ChecksDataDirEnv);
            if (!string.IsNullOrWhiteSpace(isolated) &&
                string.Equals(root, CanonicalDirectory(isolated), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(root, dev, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(root, daily, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }
        if (!string.Equals(root, dev, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(root, daily, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to write outside EnCopy Dev data folder or an isolated check data folder: {root}");
        }
    }

    private static void WritePerfSettings()
    {
        var store = new SettingsStore();
        var settings = store.Load();
        settings.RecordingExplained = true;
        settings.WhatsNewSeenVersion ??= "0.4.5";
        store.Save(settings);
    }

    private static object Seed(int count, string tag)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        var total = Stopwatch.StartNew();
        WritePerfSettings();
        using (var schema = new History())
        {
        }

        var root = DataFolder.Root;
        Directory.CreateDirectory(DataFolder.NotesFolder);
        Directory.CreateDirectory(DataFolder.FilesFolder);
        Directory.CreateDirectory(DataFolder.ScreenshotsFolder);
        var targetDir = Path.Combine(Path.GetTempPath(), "encopy-perf-targets");
        Directory.CreateDirectory(targetDir);
        var targetPool = new List<string>();
        for (int i = 0; i < 240; i++)
        {
            var target = Path.Combine(targetDir, $"perf-target-{i:000}.txt");
            if (!File.Exists(target)) File.WriteAllText(target, $"target {i}\n", Utf8NoBom);
            targetPool.Add(target);
        }

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DataFolder.HistoryDatabasePath }.ToString());
        db.Open();
        long existingCount;
        using (var countCmd = db.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM item";
            existingCount = Convert.ToInt64(countCmd.ExecuteScalar() ?? 0L);
        }
        using var tx = db.BeginTransaction();
        using var itemCmd = db.CreateCommand();
        itemCmd.Transaction = tx;
        itemCmd.CommandText = """
            INSERT INTO item (path, hash, modified, used, app, ttl, shrunk, ocr_text, path_key)
            VALUES (@path, @hash, @mod, @used, @app, NULL, 0, @ocr, @pathKey);
            SELECT last_insert_rowid();
            """;
        var pPath = itemCmd.Parameters.Add("@path", SqliteType.Text);
        var pHash = itemCmd.Parameters.Add("@hash", SqliteType.Blob);
        var pMod = itemCmd.Parameters.Add("@mod", SqliteType.Real);
        var pUsed = itemCmd.Parameters.Add("@used", SqliteType.Real);
        var pApp = itemCmd.Parameters.Add("@app", SqliteType.Text);
        var pOcr = itemCmd.Parameters.Add("@ocr", SqliteType.Text);
        var pPathKey = itemCmd.Parameters.Add("@pathKey", SqliteType.Text);

        using var ftsCmd = db.CreateCommand();
        ftsCmd.Transaction = tx;
        ftsCmd.CommandText = "INSERT INTO item_text (rowid, text) VALUES (@rowid, @text)";
        var pRowid = ftsCmd.Parameters.Add("@rowid", SqliteType.Integer);
        var pText = ftsCmd.Parameters.Add("@text", SqliteType.Text);

        string[] apps =
        [
            "Notepad", "WindowsTerminal", "Chrome", "Explorer", "Code", "Outlook", "Teams", "Excel",
            "PowerShell", "VisualStudio", "Edge", "Word", "Slack", "WeChat", "OneNote", "Paint",
            "SnippingTool", "TaskManager", "Excel", "Notepad", "Chrome", "Code", "WindowsTerminal", "Explorer"
        ];
        var rng = new Random(20261206);
        var now = DateTime.UtcNow;
        int textCount = 0, imageCount = 0, fileListCount = 0;

        int addedCount = 0;
        for (int i = 0; i < count; i++)
        {
            addedCount++;
            double ageDays = 365.0 * Math.Pow(rng.NextDouble(), 0.65);
            var usedUtc = now.AddDays(-ageDays).AddMinutes(-rng.Next(0, 24 * 60));
            double usedSec = new DateTimeOffset(usedUtc).ToUnixTimeMilliseconds() / 1000.0;
            string path;
            string indexText;
            byte[] hash;
            object? ocr = DBNull.Value;

            if (i % 50 == 4)
            {
                path = Path.Combine(DataFolder.ScreenshotsFolder, $"Perf image {tag} {i:00000}.png");
                var png = EncodePng(240, 160, noise: false, seed: i);
                File.WriteAllBytes(path, png);
                File.SetLastWriteTimeUtc(path, usedUtc);
                indexText = $"perfimage{i} screenshot sample 图中文字 晾衣绳 image";
                hash = SHA256.HashData(png);
                ocr = $"perfimage{i} screenshot sample 图中文字";
                imageCount++;
            }
            else if (i % 15 == 3)
            {
                int fileCount = 1 + rng.Next(4);
                var files = Enumerable.Range(0, fileCount).Select(n => targetPool[(i + n * 17) % targetPool.Count]).ToArray();
                path = Path.Combine(DataFolder.FilesFolder, $"Perf files {tag} {i:00000}.files");
                File.WriteAllText(path, string.Join('\n', files), Utf8NoBom);
                File.SetLastWriteTimeUtc(path, usedUtc);
                indexText = FileList.Words(files) + $"\nperffile{i}";
                hash = SHA256.HashData(Encoding.UTF8.GetBytes(indexText));
                fileListCount++;
            }
            else
            {
                var text = MakeText(i, rng);
                var ext = i % 11 == 0 ? ".md" : ".txt";
                path = Path.Combine(DataFolder.NotesFolder, $"Perf note {tag} {i:00000}{ext}");
                File.WriteAllText(path, text, Utf8NoBom);
                File.SetLastWriteTimeUtc(path, usedUtc);
                indexText = text;
                hash = History.TextHash(text);
                textCount++;
            }

            double modifiedSec = new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeMilliseconds() / 1000.0;
            string storedPath = Path.GetRelativePath(root, path).Replace('\\', '/');
            pPath.Value = storedPath;
            pPathKey.Value = storedPath.ToUpperInvariant();
            pHash.Value = hash;
            pMod.Value = modifiedSec;
            pUsed.Value = usedSec;
            pApp.Value = apps[i % apps.Length];
            pOcr.Value = ocr;
            long rowid = Convert.ToInt64(itemCmd.ExecuteScalar() ?? 0L);
            pRowid.Value = rowid;
            pText.Value = SearchText.Fold(indexText);
            ftsCmd.ExecuteNonQuery();
        }
        tx.Commit();
        total.Stop();

        return new
        {
            root,
            count,
            existingCount,
            addedCount,
            textCount,
            imageCount,
            fileListCount,
            elapsedMs = Math.Round(total.Elapsed.TotalMilliseconds, 3)
        };
    }

    private static string MakeText(int i, Random rng)
    {
        string unique = $"perfitem{i}";
        return (i % 10) switch
        {
            0 => $"public static int Add{i}(int a, int b)\n{{\n    return a + b; // {unique} csharp performance\n}}\n",
            1 => $"https://example.com/articles/{unique}?utm_source=clipboard\n链接 performance note",
            2 => $"{unique} 今天的发票、晾衣绳和购物清单：牛奶、纸张、电池。发票号码 FP-{i:00000}。",
            3 => $"Meeting notes {unique}\n- measure startup and idle CPU\n- compare search latency\n- write regression evidence",
            4 => $"def fib_{i}(n):\n    return n if n < 2 else fib_{i}(n-1) + fib_{i}(n-2)  # {unique} python br",
            5 => $"{unique} short br a xy 中文 搜索 词 performance",
            6 => $"Log excerpt {unique}\n2026-11-{1 + rng.Next(28):00}T12:00:00Z INFO retention worker finished batch {i}",
            7 => $"Markdown 笔记 {unique}\n\n## 项目\n\n- 性能\n- 搜索\n- 清理历史\n\n`dotnet build`",
            8 => $"Idea {unique}: clipboard history should stay quiet at idle, searchable with one or two characters, and inexpensive with large images.",
            _ => $"{unique}\n{new string('x', 200 + rng.Next(1200))}\ntrailing note {i}"
        };
    }

    private static object Search(int repeats)
    {
        using var history = new History();
        var queries = new[] { "performance", "晾衣绳", "发票", "br", "a", "https", "csharp", "zxq" };
        var rows = new List<object>();
        foreach (var query in queries)
        {
            var words = SearchText.Words(query);
            _ = history.Search(words, [], limit: 200);
            var times = new List<double>();
            int matches = 0;
            for (int i = 0; i < repeats; i++)
            {
                var sw = Stopwatch.StartNew();
                var found = history.Search(words, [], limit: 200);
                sw.Stop();
                times.Add(Math.Round(sw.Elapsed.TotalMilliseconds, 3));
                matches = found.BasketTotal;
            }
            rows.Add(new { query, matches, timesMs = times, medianMs = Median(times) });
        }
        return new { itemCount = history.Count, repeats, results = rows };
    }

    private static object Ingest()
    {
        WritePerfSettings();
        Directory.CreateDirectory(DataFolder.NotesFolder);
        Directory.CreateDirectory(DataFolder.FilesFolder);
        Directory.CreateDirectory(DataFolder.ScreenshotsFolder);
        using var history = new History();
        var results = new List<object>();

        string text100k = new string('x', 99_000) + " perf-ingest-text-100k";
        var textPath = Path.Combine(DataFolder.NotesFolder, "Perf ingest 100k.txt");
        var sw = Stopwatch.StartNew();
        File.WriteAllText(textPath, text100k, Utf8NoBom);
        history.Record(textPath, text100k, DateTime.UtcNow, "Perf");
        sw.Stop();
        results.Add(new
        {
            kind = "text100k",
            bytes = Encoding.UTF8.GetByteCount(text100k),
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            skippedByProductLimit = false
        });

        string text5mb = new string('y', 5 * 1024 * 1024) + " perf-ingest-text-5mb";
        sw.Restart();
        bool skipped5mb = text5mb.Length > 100_000;
        sw.Stop();
        results.Add(new
        {
            kind = "text5mb",
            bytes = Encoding.UTF8.GetByteCount(text5mb),
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            skippedByProductLimit = skipped5mb
        });

        var imageBytes = EncodePng(7680, 4320, noise: false, seed: 8_000);
        sw.Restart();
        var imageResult = history.IngestPrivateImage(imageBytes, "Clipboard", ".png", DateTime.UtcNow, "Perf", ttlSeconds: null, twinWindowSeconds: 0.0);
        sw.Stop();
        results.Add(new
        {
            kind = "image8k",
            bytes = imageBytes.Length,
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            ingested = imageResult is not null
        });

        var fileRoot = Path.Combine(Path.GetTempPath(), "encopy-perf-1000-files");
        Directory.CreateDirectory(fileRoot);
        var files = new List<string>(1000);
        for (int i = 0; i < 1000; i++)
        {
            var file = Path.Combine(fileRoot, $"copy-file-{i:0000}.txt");
            if (!File.Exists(file)) File.WriteAllText(file, $"file {i}\n", Utf8NoBom);
            files.Add(file);
        }
        sw.Restart();
        var manifest = FileList.Make(files);
        if (manifest is not null) history.RecordFileList(manifest, appName: "Perf");
        sw.Stop();
        results.Add(new
        {
            kind = "files1000",
            bytes = files.Count,
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            ingested = manifest is not null
        });

        return new { results };
    }

    private static object OcrSettle(int timeoutSeconds)
    {
        WritePerfSettings();
        using var history = new History();
        using var index = new SearchIndex(history);
        var sw = Stopwatch.StartNew();
        index.ScanUnindexedImages();
        index.FlushAsync(TimeSpan.FromSeconds(timeoutSeconds)).GetAwaiter().GetResult();
        sw.Stop();
        return new
        {
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            recognitions = index.BackendRecognitionCount,
            itemCount = history.Count
        };
    }

    private static object RetentionSetup(int targetMb)
    {
        var total = Stopwatch.StartNew();
        long targetBytes = targetMb * 1024L * 1024L;
        long bytesTotal = 0;
        int count = 0;
        var now = DateTime.UtcNow;
        WritePerfSettings();
        Directory.CreateDirectory(DataFolder.NotesFolder);
        Directory.CreateDirectory(DataFolder.FilesFolder);
        Directory.CreateDirectory(DataFolder.ScreenshotsFolder);
        using var history = new History();
        while (bytesTotal < targetBytes)
        {
            var png = EncodePng(1024, 1024, noise: true, seed: count);
            var path = Path.Combine(DataFolder.ScreenshotsFolder, $"Perf retention {count:000}.png");
            File.WriteAllBytes(path, png);
            File.SetLastWriteTimeUtc(path, now);
            history.RecordImage(path, ocrWords: "perf retention noise image", pngBytesForHash: null, usedAt: now, appName: "Photos");
            bytesTotal += png.Length;
            count++;
        }
        total.Stop();
        return new { count, bytesTotal, targetBytes, elapsedMs = Math.Round(total.Elapsed.TotalMilliseconds, 3) };
    }

    private static object RetentionRun(long capBytes)
    {
        using var history = new History();
        var line = new Line(history);
        var sw = Stopwatch.StartNew();
        var plan = line.RunRetention(DateTime.UtcNow, capBytes);
        sw.Stop();
        return new
        {
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            expired = plan.ExpiredPaths.Count,
            shrunk = plan.ShrunkPaths.Count,
            missing = plan.MissingPaths.Count,
            capBytes
        };
    }

    private static object CleanupPreview()
    {
        using var history = new History();
        var line = new Line(history);
        var sw = Stopwatch.StartNew();
        var preview = line.PreviewCleanup(new CleanupFilter(OlderThanDays: 30.0));
        sw.Stop();
        return new
        {
            elapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 3),
            candidates = preview.CandidatePaths.Count,
            estimatedFreedBytes = preview.EstimatedFreedBytes
        };
    }

    private static object NoteRefresh(string mode)
    {
        using var history = new History();
        var line = new Line(history);
        var probe = Directory.EnumerateFiles(DataFolder.NotesFolder).FirstOrDefault();
        if (probe is null)
        {
            Directory.CreateDirectory(DataFolder.NotesFolder);
            probe = Path.Combine(DataFolder.NotesFolder, "Perf note probe.txt");
            File.WriteAllText(probe, "perf note probe", Utf8NoBom);
            history.Record(probe, "perf note probe", DateTime.UtcNow, "Perf");
        }
        var probePaths = new[] { probe };
        var times = new List<double>();
        for (int i = 0; i < 5; i++)
        {
            var sw = Stopwatch.StartNew();
            if (string.Equals(mode, "full", StringComparison.OrdinalIgnoreCase))
            {
                line.MissingNotePaths();
                line.RefreshNotes();
                line.PruneMissingFromLine();
                line.PruneMissingBasketNotes();
            }
            else if (string.Equals(mode, "targeted", StringComparison.OrdinalIgnoreCase))
            {
                InvokeLineWithPaths(line, "MissingNotePaths", probePaths);
                InvokeLineWithPaths(line, "RefreshNotes", probePaths);
                InvokeLineWithPaths(line, "PruneMissingFromLine", probePaths);
                InvokeLineWithPaths(line, "PruneMissingBasketNotes", probePaths);
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }
            sw.Stop();
            times.Add(Math.Round(sw.Elapsed.TotalMilliseconds, 3));
        }
        return new { mode, itemCount = history.Count, timesMs = times, medianMs = Median(times) };
    }

    private static void InvokeLineWithPaths(Line line, string methodName, string[] paths)
    {
        var method = typeof(Line).GetMethods()
            .Where(m => m.Name == methodName && m.GetParameters().Length == 1)
            .FirstOrDefault(m => m.GetParameters()[0].ParameterType.IsAssignableFrom(paths.GetType()));
        if (method is null) throw new InvalidOperationException($"missing targeted line method {methodName}");
        method.Invoke(line, [paths]);
    }

    private static object DbCount()
    {
        using var history = new History();
        return new { count = history.Count };
    }

    private static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0) return 0.0;
        var sorted = values.OrderBy(v => v).ToArray();
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2.0;
    }

    private static byte[] EncodePng(int width, int height, bool noise, int seed)
    {
        int stride = width * 4;
        var pixels = new byte[stride * height];
        if (noise)
        {
            var rng = new Random(seed);
            rng.NextBytes(pixels);
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int idx = y * stride + x * 4;
                    pixels[idx + 0] = (byte)((x + seed) % 251);
                    pixels[idx + 1] = (byte)((y * 2 + seed) % 239);
                    pixels[idx + 2] = (byte)(((x / 16) ^ (y / 16)) == 0 ? 180 : 230);
                    pixels[idx + 3] = 255;
                }
            }
        }
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        using var ms = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        encoder.Save(ms);
        return ms.ToArray();
    }
}

