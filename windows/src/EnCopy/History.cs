using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace EnCopy;

public static class SearchText
{
    public static IReadOnlyList<string> Words(string query) =>
        Fold(query)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// 大小写、重音与全半角折叠（对齐 Mac 版 SearchIndex.fold）："Menú" / "ＭＥＮＵ" 均折成 "menu"。
    /// </summary>
    public static string Fold(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var compat = text.Normalize(NormalizationForm.FormKC);
        var decomposed = compat.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}

/// <summary>
/// 全部剪贴板历史条目与 FTS5 trigram 全文索引（对应 Mac 版 History.swift）。
/// </summary>
public sealed class History : IDisposable
{
    public sealed class Found
    {
        public HashSet<string> OnLine { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Basket { get; } = [];
        public List<StoredEntry> Entries { get; } = [];
        public int BasketTotal { get; set; }
    }

    public sealed record StoredEntry(string FullPath, string RelativePath, double UsedUnix, string? AppName);

    public sealed record KeptEntry(
        string FullPath,
        string RelativePath,
        double UsedUnix,
        string? AppName,
        bool Shrunk,
        double? TtlSeconds,
        bool OcrIndexed,
        bool HasOcrWords);

    private readonly string _rootDir;
    private readonly SqliteConnection _db;
    private readonly object _dbLock = new();

    public History(string? databasePath = null)
    {
        var dbPath = databasePath ?? DataFolder.HistoryDatabasePath;
        _rootDir = Path.GetDirectoryName(Path.GetFullPath(dbPath))
            ?? throw new InvalidOperationException("History database path must have a directory.");
        Directory.CreateDirectory(_rootDir);

        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString());
        _db.Open();

        Execute("""
            CREATE TABLE IF NOT EXISTS item (
                id INTEGER PRIMARY KEY,
                path TEXT NOT NULL UNIQUE,
                hash BLOB NOT NULL,
                modified REAL NOT NULL,
                used REAL NOT NULL,
                app TEXT,
                ttl REAL,
                shrunk INTEGER NOT NULL DEFAULT 0,
                ocr_text TEXT,
                path_key TEXT
            );
            CREATE INDEX IF NOT EXISTS item_hash ON item(hash);
            CREATE VIRTUAL TABLE IF NOT EXISTS item_text USING fts5(text, tokenize='trigram');
            """);
        EnsureColumnExists("item", "ocr_text", "TEXT");
        EnsureColumnExists("item", "path_key", "TEXT");
        EnsurePathKeys();
        Execute("CREATE INDEX IF NOT EXISTS item_path_key ON item(path_key)");
        MigrateLegacyPictureHashesIfNeeded();
    }

    public void Dispose()
    {
        lock (_dbLock)
        {
            _db.Dispose();
        }
    }

    public long Count
    {
        get
        {
            lock (_dbLock)
            {
                using var cmd = _db.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM item";
                return (long)(cmd.ExecuteScalar() ?? 0L);
            }
        }
    }

    public static byte[] TextHash(string plainText) => SHA256.HashData(Encoding.UTF8.GetBytes(plainText));

    public static byte[] PictureHash(byte[] pngBytes)
    {
        // 解码为规范 BGRA32 像素计算 SHA-256，确保 Win+Shift+S 剪贴板（WPF 重编码）与系统截图文件夹（WIC 编码）同一张图哈希完全一致
        try
        {
            using var ms = new MemoryStream(pngBytes, writable: false);
            var dec = System.Windows.Media.Imaging.BitmapDecoder.Create(
                ms,
                System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            if (dec.Frames.Count > 0)
            {
                var frame = dec.Frames[0];
                int w = frame.PixelWidth;
                int h = frame.PixelHeight;
                if (w > 0 && h > 0 && (long)w * h <= 64_000_000L)
                {
                    System.Windows.Media.Imaging.BitmapSource bgra = frame.Format == System.Windows.Media.PixelFormats.Bgra32
                        ? frame
                        : new System.Windows.Media.Imaging.FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);
                    int stride = w * 4;
                    var pixels = new byte[stride * h];
                    bgra.CopyPixels(pixels, stride, 0);

                    using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    sha.AppendData("picture-px:"u8);
                    Span<byte> dims = stackalloc byte[8];
                    BitConverter.TryWriteBytes(dims[..4], w);
                    BitConverter.TryWriteBytes(dims[4..], h);
                    sha.AppendData(dims);
                    sha.AppendData(pixels);
                    return sha.GetHashAndReset();
                }
            }
        }
        catch (Exception)
        {
            // 非位图格式回退按原始字节哈希
        }

        return LegacyBytePictureHash(pngBytes);
    }

    public static byte[] LegacyBytePictureHash(byte[] rawBytes)
    {
        var prefix = "picture:"u8;
        var buf = new byte[prefix.Length + rawBytes.Length];
        prefix.CopyTo(buf);
        Buffer.BlockCopy(rawBytes, 0, buf, prefix.Length, rawBytes.Length);
        return SHA256.HashData(buf);
    }

    public sealed record ImageIngestResult(string FullPath, bool IsNewFile, bool MergedWithinTwinWindow);

    /// <summary>
    /// 在数据库同一把互斥锁内原子完成「像素/旧字节哈希查重 → 合并双通道窗口或落盘新副本 → 写入 item 记录」，
    /// 彻底消除 Win+Shift+S 剪贴板通道与文件夹监测通道并发写入产生双份副本的竞态（T-063）。
    /// </summary>
    public ImageIngestResult? IngestPrivateImage(
        byte[] rawBytes,
        string filePrefix,
        string extension,
        DateTime recordedUtc,
        string? appName,
        double? ttlSeconds,
        double twinWindowSeconds)
    {
        if (rawBytes is not { Length: > 0 }) return null;

        var pxHash = PictureHash(rawBytes);
        var legHash = LegacyBytePictureHash(rawBytes);
        lock (_dbLock)
        {
            if (FindPictureHolding(pxHash, legHash) is { } existingPath)
            {
                var prevUsed = LastUsedUtcOf(existingPath);
                bool mergedTwin = twinWindowSeconds > 0 &&
                                  prevUsed.HasValue &&
                                  Math.Abs((recordedUtc.ToUniversalTime() - prevUsed.Value).TotalSeconds) <= twinWindowSeconds;

                if (!string.IsNullOrWhiteSpace(appName))
                {
                    SetApp(existingPath, appName);
                }
                RenewTtl(existingPath, ttlSeconds);

                if (!mergedTwin && StoredKeyFor(existingPath) is { } existingKey)
                {
                    double usedSec = new DateTimeOffset(recordedUtc.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0;
                    using var touchCmd = _db.CreateCommand();
                    touchCmd.CommandText = "UPDATE item SET used = @used WHERE path = @path";
                    touchCmd.Parameters.AddWithValue("@used", usedSec);
                    touchCmd.Parameters.AddWithValue("@path", existingKey);
                    touchCmd.ExecuteNonQuery();
                }

                return new ImageIngestResult(existingPath, IsNewFile: false, MergedWithinTwinWindow: mergedTwin);
            }

            Directory.CreateDirectory(DataFolder.ScreenshotsFolder);
            var ext = string.IsNullOrWhiteSpace(extension)
                ? ".png"
                : (extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant());
            var stamp = recordedUtc.ToLocalTime().ToString("yyyy-MM-dd HH.mm.ss.fff", CultureInfo.InvariantCulture);
            var destPath = Path.Combine(DataFolder.ScreenshotsFolder, $"{filePrefix} {stamp}{ext}");
            int disambig = 2;
            while (File.Exists(destPath))
            {
                destPath = Path.Combine(DataFolder.ScreenshotsFolder, $"{filePrefix} {stamp} {disambig}{ext}");
                disambig++;
            }

            var tmp = $"{destPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllBytes(tmp, rawBytes);
                File.Move(tmp, destPath, overwrite: false);
            }
            catch (IOException)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return null;
            }

            RecordImage(
                destPath,
                ocrWords: null,
                pngBytesForHash: rawBytes,
                usedAt: recordedUtc,
                appName: appName,
                ttlSeconds: ttlSeconds,
                pictureHash: pxHash);
            return new ImageIngestResult(destPath, IsNewFile: true, MergedWithinTwinWindow: false);
        }
    }

    public static byte[] FileListHash(IReadOnlyList<string> rawPaths)
    {
        var sorted = FileList.NormalizePaths(rawPaths)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        var payload = "files:" + string.Join('\n', sorted);
        return SHA256.HashData(Encoding.UTF8.GetBytes(payload));
    }

    public string? FindPictureHolding(byte[] pngBytes)
    {
        var pxHash = PictureHash(pngBytes);
        var legHash = LegacyBytePictureHash(pngBytes);
        return FindPictureHolding(pxHash, legHash);
    }

    private string? FindPictureHolding(byte[] pxHash, byte[] legHash)
    {
        lock (_dbLock)
        {
            var rows = new List<(long Id, string Rel, byte[] Hash)>();
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT id, path, hash FROM item WHERE (hash = @px OR hash = @leg) AND shrunk = 0";
                cmd.Parameters.AddWithValue("@px", pxHash);
                cmd.Parameters.AddWithValue("@leg", legHash);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    rows.Add((reader.GetInt64(0), reader.GetString(1), (byte[])reader["hash"]));
                }
            }

            foreach (var (id, rel, rowHash) in rows)
            {
                var abs = AbsolutePath(rel);
                if (!File.Exists(abs))
                {
                    RemoveByRelativePath(rel);
                    continue;
                }
                // 私有图片查重只命中本数据目录内的私有副本，绝不把系统截图复用指向外部监视目录文件
                if (RelativePath(abs) is null)
                {
                    continue;
                }
                if (!rowHash.AsSpan().SequenceEqual(pxHash))
                {
                    using var up = _db.CreateCommand();
                    up.CommandText = "UPDATE item SET hash = @px WHERE id = @id";
                    up.Parameters.AddWithValue("@px", pxHash);
                    up.Parameters.AddWithValue("@id", id);
                    up.ExecuteNonQuery();
                }
                return abs;
            }
            return null;
        }
    }

    public string? FindFileListHolding(IReadOnlyList<string> rawPaths)
    {
        lock (_dbLock)
        {
            var hash = FileListHash(rawPaths);
            var paths = new List<string>();
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT path FROM item WHERE hash = @hash";
                cmd.Parameters.AddWithValue("@hash", hash);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    paths.Add(reader.GetString(0));
                }
            }

            foreach (var rel in paths)
            {
                var abs = AbsolutePath(rel);
                if (File.Exists(abs)) return abs;
                RemoveByRelativePath(rel);
            }
            return null;
        }
    }

    public string? NoteHolding(string plainText)
    {
        lock (_dbLock)
        {
            var hash = TextHash(plainText);
            var paths = new List<string>();
            using (var cmd = _db.CreateCommand())
            {
                cmd.CommandText = "SELECT path FROM item WHERE hash = @hash";
                cmd.Parameters.AddWithValue("@hash", hash);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    paths.Add(reader.GetString(0));
                }
            }

            foreach (var rel in paths)
            {
                var abs = AbsolutePath(rel);
                if (!ExistsOnDisk(abs))
                {
                    RemoveByRelativePath(rel);
                    continue;
                }
                return abs;
            }
            return null;
        }
    }

    public void Record(
        string fullPath,
        string? plainText = null,
        DateTime? usedAt = null,
        string? appName = null,
        double? ttlSeconds = null)
    {
        lock (_dbLock)
        {
            var storagePath = StoredKeyFor(fullPath);
            if (storagePath is null || !ExistsOnDisk(fullPath)) return;

            var text = plainText ?? Note.ReadPlainText(fullPath) ?? Path.GetFileName(fullPath);

            var modified = File.Exists(fullPath)
                ? new DateTimeOffset(File.GetLastWriteTimeUtc(fullPath)).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            var used = usedAt.HasValue
                ? new DateTimeOffset(usedAt.Value.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

            var hash = TextHash(text);
            var folded = SearchText.Fold(text);

            using var tx = _db.BeginTransaction();
            using (var upsert = _db.CreateCommand())
            {
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO item (path, hash, modified, used, app, ttl, path_key) VALUES (@path, @hash, @mod, @used, @app, @ttl, @pathKey)
                    ON CONFLICT(path) DO UPDATE SET hash = excluded.hash, modified = excluded.modified, used = excluded.used,
                        app = COALESCE(excluded.app, item.app), ttl = COALESCE(excluded.ttl, item.ttl)
                    """;
                upsert.Parameters.AddWithValue("@path", storagePath);
                upsert.Parameters.AddWithValue("@pathKey", StoredPathKey(storagePath));
                upsert.Parameters.AddWithValue("@hash", hash);
                upsert.Parameters.AddWithValue("@mod", modified);
                upsert.Parameters.AddWithValue("@used", used);
                upsert.Parameters.AddWithValue("@app", (object?)appName ?? DBNull.Value);
                upsert.Parameters.AddWithValue("@ttl", ttlSeconds.HasValue ? ttlSeconds.Value : DBNull.Value);
                upsert.ExecuteNonQuery();
            }

            long id = GetRowIdInTransaction(tx, storagePath);
            ReplaceItemTextInTransaction(tx, id, folded);
            tx.Commit();
        }
    }

    /// <summary>
    /// 外部编辑器保存文本笔记后，仅更新已有历史条目的内容哈希、修改时间与 FTS 索引；
    /// 不触碰 used / app / ttl，因此一次保存不会被误当成重新复制或重新使用。
    /// </summary>
    public bool RefreshTextContent(string fullPath)
    {
        lock (_dbLock)
        {
            var storagePath = ExistingStoredKeyFor(fullPath);
            if (storagePath is null || !ExistsOnDisk(fullPath)) return false;
            var text = Note.ReadPlainText(fullPath);
            if (text is null) return false;

            var hash = TextHash(text);
            var modified = File.Exists(fullPath)
                ? new DateTimeOffset(File.GetLastWriteTimeUtc(fullPath)).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

            using var tx = _db.BeginTransaction();
            long id = 0;
            byte[]? existingHash = null;
            double existingModified = 0;
            using (var read = _db.CreateCommand())
            {
                read.Transaction = tx;
                read.CommandText = "SELECT id, hash, modified FROM item WHERE path = @path";
                read.Parameters.AddWithValue("@path", storagePath);
                using var reader = read.ExecuteReader();
                if (reader.Read())
                {
                    id = reader.GetInt64(0);
                    existingHash = reader.GetFieldValue<byte[]>(1);
                    existingModified = reader.GetDouble(2);
                }
            }
            if (id == 0)
            {
                tx.Rollback();
                return false;
            }
            if (existingHash is not null && existingHash.SequenceEqual(hash) && Math.Abs(existingModified - modified) < 0.000001)
            {
                tx.Rollback();
                return false;
            }

            using (var upd = _db.CreateCommand())
            {
                upd.Transaction = tx;
                upd.CommandText = "UPDATE item SET hash = @hash, modified = @mod WHERE id = @id";
                upd.Parameters.AddWithValue("@hash", hash);
                upd.Parameters.AddWithValue("@mod", modified);
                upd.Parameters.AddWithValue("@id", id);
                upd.ExecuteNonQuery();
            }
            ReplaceItemTextInTransaction(tx, id, SearchText.Fold(text));
            tx.Commit();
            return true;
        }
    }

    /// <summary>
    /// 外部资源管理器复制的图片保留文件名与父目录名可搜；EnCopy 自己文件夹内的图片/截图仅按图中文字搜（T-062）。
    /// </summary>
    public static string ExternalImageNameWords(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || DataFolder.Contains(fullPath))
        {
            return string.Empty;
        }
        var fileName = Path.GetFileName(fullPath);
        var stem = Path.GetFileNameWithoutExtension(fullPath);
        var parentDir = Path.GetDirectoryName(fullPath);
        var parentName = string.IsNullOrEmpty(parentDir) ? string.Empty : Path.GetFileName(parentDir);
        return $"{fileName} {stem} {parentName}".Trim();
    }

    public void RecordImage(
        string fullPath,
        string? ocrWords = null,
        byte[]? pngBytesForHash = null,
        DateTime? usedAt = null,
        string? appName = null,
        double? ttlSeconds = null,
        byte[]? pictureHash = null)
    {
        lock (_dbLock)
        {
            var storagePath = StoredKeyFor(fullPath);
            if (storagePath is null || !ExistsOnDisk(fullPath)) return;

            var modified = File.Exists(fullPath)
                ? new DateTimeOffset(File.GetLastWriteTimeUtc(fullPath)).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            var used = usedAt.HasValue
                ? new DateTimeOffset(usedAt.Value.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            var hash = pngBytesForHash is not null
                ? (pictureHash ?? PictureHash(pngBytesForHash))
                : SHA256.HashData(Encoding.UTF8.GetBytes("image:" + storagePath));

            using var tx = _db.BeginTransaction();
            using (var upsert = _db.CreateCommand())
            {
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO item (path, hash, modified, used, app, ttl, path_key) VALUES (@path, @hash, @mod, @used, @app, @ttl, @pathKey)
                    ON CONFLICT(path) DO UPDATE SET modified = excluded.modified, used = excluded.used,
                        app = COALESCE(excluded.app, item.app), ttl = COALESCE(excluded.ttl, item.ttl)
                    """;
                upsert.Parameters.AddWithValue("@path", storagePath);
                upsert.Parameters.AddWithValue("@pathKey", StoredPathKey(storagePath));
                upsert.Parameters.AddWithValue("@hash", hash);
                upsert.Parameters.AddWithValue("@mod", modified);
                upsert.Parameters.AddWithValue("@used", used);
                upsert.Parameters.AddWithValue("@app", (object?)appName ?? DBNull.Value);
                upsert.Parameters.AddWithValue("@ttl", ttlSeconds.HasValue ? ttlSeconds.Value : DBNull.Value);
                upsert.ExecuteNonQuery();
            }

            long id = GetRowIdInTransaction(tx, storagePath);
            bool shrunk;
            string? existingOcr = null;
            using (var metaCmd = _db.CreateCommand())
            {
                metaCmd.Transaction = tx;
                metaCmd.CommandText = "SELECT shrunk, ocr_text FROM item WHERE id = @id";
                metaCmd.Parameters.AddWithValue("@id", id);
                using var reader = metaCmd.ExecuteReader();
                if (reader.Read())
                {
                    shrunk = reader.GetInt64(0) != 0;
                    existingOcr = reader.IsDBNull(1) ? null : reader.GetString(1);
                }
                else
                {
                    shrunk = false;
                }
            }

            // 已识别出的图中文字绝不被空串或缩图重录覆盖（History.swift:350 / T-062）
            string? effectiveOcr = existingOcr;
            if (ocrWords is not null)
            {
                bool protectExisting = !string.IsNullOrWhiteSpace(existingOcr) && (string.IsNullOrWhiteSpace(ocrWords) || shrunk);
                if (!protectExisting)
                {
                    effectiveOcr = ocrWords;
                    using var setOcr = _db.CreateCommand();
                    setOcr.Transaction = tx;
                    setOcr.CommandText = "UPDATE item SET ocr_text = @ocr WHERE id = @id";
                    setOcr.Parameters.AddWithValue("@ocr", effectiveOcr);
                    setOcr.Parameters.AddWithValue("@id", id);
                    setOcr.ExecuteNonQuery();
                }
            }

            var extWords = ExternalImageNameWords(fullPath);
            var indexText = ComposeImageIndexText(effectiveOcr, extWords);
            ReplaceItemTextInTransaction(tx, id, SearchText.Fold(indexText));
            tx.Commit();
        }
    }

    public bool UpdateImageOcr(string fullPath, string ocrWords)
    {
        lock (_dbLock)
        {
            var storagePath = StoredKeyFor(fullPath);
            if (storagePath is null) return false;

            using var tx = _db.BeginTransaction();
            long id = 0;
            bool shrunk = false;
            string? existingOcr = null;
            using (var cmd = _db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT id, shrunk, ocr_text FROM item WHERE path = @path";
                cmd.Parameters.AddWithValue("@path", storagePath);
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    id = reader.GetInt64(0);
                    shrunk = reader.GetInt64(1) != 0;
                    existingOcr = reader.IsDBNull(2) ? null : reader.GetString(2);
                }
            }

            if (id == 0)
            {
                tx.Rollback();
                return false;
            }

            if (shrunk && !string.IsNullOrWhiteSpace(existingOcr))
            {
                tx.Rollback();
                return false;
            }

            using (var upd = _db.CreateCommand())
            {
                upd.Transaction = tx;
                upd.CommandText = "UPDATE item SET ocr_text = @ocr WHERE id = @id";
                upd.Parameters.AddWithValue("@ocr", ocrWords);
                upd.Parameters.AddWithValue("@id", id);
                upd.ExecuteNonQuery();
            }

            var extWords = ExternalImageNameWords(fullPath);
            var indexText = ComposeImageIndexText(ocrWords, extWords);
            ReplaceItemTextInTransaction(tx, id, SearchText.Fold(indexText));
            tx.Commit();
            return true;
        }
    }

    private static string ComposeImageIndexText(string? ocrWords, string externalNameWords)
    {
        bool hasOcr = !string.IsNullOrWhiteSpace(ocrWords);
        bool hasExt = !string.IsNullOrWhiteSpace(externalNameWords);
        if (hasOcr && hasExt) return $"{ocrWords}\n{externalNameWords}";
        if (hasOcr) return ocrWords!;
        if (hasExt) return externalNameWords;
        return string.Empty;
    }

    public void RecordFileList(
        string manifestPath,
        string? appName = null,
        double? ttlSeconds = null,
        DateTime? usedAt = null)
    {
        lock (_dbLock)
        {
            if (!FileList.IsManifestPath(manifestPath) || !File.Exists(manifestPath)) return;
            var storagePath = StoredKeyFor(manifestPath);
            if (storagePath is null) return;

            var files = FileList.ReadPaths(manifestPath);
            var hash = FileListHash(files);
            var modified = new DateTimeOffset(File.GetLastWriteTimeUtc(manifestPath)).ToUnixTimeMilliseconds() / 1000.0;
            var used = usedAt.HasValue
                ? new DateTimeOffset(usedAt.Value.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

            using var tx = _db.BeginTransaction();
            using (var upsert = _db.CreateCommand())
            {
                upsert.Transaction = tx;
                upsert.CommandText = """
                    INSERT INTO item (path, hash, modified, used, app, ttl, path_key) VALUES (@path, @hash, @mod, @used, @app, @ttl, @pathKey)
                    ON CONFLICT(path) DO UPDATE SET hash = excluded.hash, modified = excluded.modified, used = excluded.used,
                        app = COALESCE(excluded.app, item.app), ttl = COALESCE(excluded.ttl, item.ttl)
                    """;
                upsert.Parameters.AddWithValue("@path", storagePath);
                upsert.Parameters.AddWithValue("@pathKey", StoredPathKey(storagePath));
                upsert.Parameters.AddWithValue("@hash", hash);
                upsert.Parameters.AddWithValue("@mod", modified);
                upsert.Parameters.AddWithValue("@used", used);
                upsert.Parameters.AddWithValue("@app", (object?)appName ?? DBNull.Value);
                upsert.Parameters.AddWithValue("@ttl", ttlSeconds.HasValue ? ttlSeconds.Value : DBNull.Value);
                upsert.ExecuteNonQuery();
            }

            long id = GetRowIdInTransaction(tx, storagePath);
            ReplaceItemTextInTransaction(tx, id, SearchText.Fold(FileList.Words(files)));
            tx.Commit();
        }
    }

    public bool Contains(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return false;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM item WHERE path = @path";
            cmd.Parameters.AddWithValue("@path", key);
            return ((long)(cmd.ExecuteScalar() ?? 0L)) > 0;
        }
    }

    public string? AppOf(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return null;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT app FROM item WHERE path = @path AND app IS NOT NULL";
            cmd.Parameters.AddWithValue("@path", key);
            var raw = cmd.ExecuteScalar();
            return raw is null or DBNull ? null : Convert.ToString(raw, CultureInfo.InvariantCulture);
        }
    }

    public void SetApp(string fullPath, string? appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return;
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "UPDATE item SET app = @app WHERE path = @path";
            cmd.Parameters.AddWithValue("@app", appName);
            cmd.Parameters.AddWithValue("@path", key);
            cmd.ExecuteNonQuery();
        }
    }

    public double? GetTtl(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return null;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT ttl FROM item WHERE path = @path AND ttl IS NOT NULL";
            cmd.Parameters.AddWithValue("@path", key);
            var raw = cmd.ExecuteScalar();
            return raw is null or DBNull ? null : Convert.ToDouble(raw, CultureInfo.InvariantCulture);
        }
    }

    public void SetTtl(string fullPath, double? ttlSeconds)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "UPDATE item SET ttl = @ttl WHERE path = @path";
            cmd.Parameters.AddWithValue("@ttl", ttlSeconds.HasValue ? ttlSeconds.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@path", key);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// 重复复制同一内容时更新其有效时长：永久保留过的条目不会因再次作为验证码复制而开始倒计时（History.swift:223）。
    /// </summary>
    public void RenewTtl(string fullPath, double? ttlSeconds)
    {
        lock (_dbLock)
        {
            if (ttlSeconds is null || GetTtl(fullPath) is not null)
            {
                SetTtl(fullPath, ttlSeconds);
            }
        }
    }

    public IReadOnlyList<string> ExpiredPaths(DateTime nowUtc)
    {
        lock (_dbLock)
        {
            double nowSec = new DateTimeOffset(nowUtc.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0;
            var list = new List<string>();
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT path FROM item WHERE ttl IS NOT NULL AND used + ttl <= @now";
            cmd.Parameters.AddWithValue("@now", nowSec);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(AbsolutePath(reader.GetString(0)));
            }
            return list;
        }
    }

    public IReadOnlyList<KeptEntry> KeptEntries() => QueryEntriesWithMeta("WHERE ttl IS NULL");

    public IReadOnlyList<KeptEntry> AllEntriesWithMeta() => QueryEntriesWithMeta("");

    public StoredEntry? EntryFor(string fullPath)
    {
        lock (_dbLock)
        {
            var key = ExistingStoredKeyFor(fullPath);
            if (key is null) return null;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT path, used, app FROM item WHERE path = @path";
            cmd.Parameters.AddWithValue("@path", key);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;
            var rel = reader.GetString(0);
            var abs = AbsolutePath(rel);
            if (!ExistsOnDisk(abs)) return null;
            var app = reader.IsDBNull(2) ? null : reader.GetString(2);
            return new StoredEntry(abs, rel, reader.GetDouble(1), app);
        }
    }

    public string? WordsOf(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return null;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT item_text.text FROM item_text JOIN item ON item.id = item_text.rowid WHERE item.path = @path";
            cmd.Parameters.AddWithValue("@path", key);
            var raw = cmd.ExecuteScalar();
            return raw is null or DBNull ? null : Convert.ToString(raw, CultureInfo.InvariantCulture);
        }
    }

    public string? OcrWordsOf(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return null;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT ocr_text FROM item WHERE path = @path";
            cmd.Parameters.AddWithValue("@path", key);
            var raw = cmd.ExecuteScalar();
            return raw is null or DBNull ? null : Convert.ToString(raw, CultureInfo.InvariantCulture);
        }
    }

    public DateTime? LastUsedUtcOf(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return null;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT used FROM item WHERE path = @path";
            cmd.Parameters.AddWithValue("@path", key);
            var raw = cmd.ExecuteScalar();
            if (raw is null or DBNull) return null;
            double sec = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
            return DateTimeOffset.FromUnixTimeMilliseconds((long)(sec * 1000.0)).UtcDateTime;
        }
    }

    /// <summary>
    /// 判断搜索词是否凭借「图中文字」命中图片：
    /// 自有图片仅按 OCR 建索引，任意命中词即标「图中文字」；外部图片若存在至少一个搜索词未出现在其文件名但命中 OCR 文字，同样标「图中文字」。
    /// </summary>
    public bool HasImageTextHit(string fullPath, IReadOnlyList<string> foldedQueryWords)
    {
        if (foldedQueryWords.Count == 0 || !SearchIndex.IsRecognizableImagePath(fullPath))
        {
            return false;
        }
        var ocr = OcrWordsOf(fullPath);
        if (string.IsNullOrWhiteSpace(ocr)) return false;

        var foldedOcr = SearchText.Fold(ocr);
        if (string.IsNullOrWhiteSpace(foldedOcr)) return false;

        var foldedMeta = SearchText.Fold(ExternalImageNameWords(fullPath));
        foreach (var word in foldedQueryWords)
        {
            if (word.Length == 0) continue;
            if (foldedOcr.Contains(word, StringComparison.Ordinal) &&
                (string.IsNullOrEmpty(foldedMeta) || !foldedMeta.Contains(word, StringComparison.Ordinal)))
            {
                return true;
            }
        }
        return false;
    }

    public void MarkShrunk(string fullPath) => SetShrunk(fullPath, true);

    public void SetShrunk(string fullPath, bool shrunk)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "UPDATE item SET shrunk = @shrunk WHERE path = @path";
            cmd.Parameters.AddWithValue("@shrunk", shrunk ? 1 : 0);
            cmd.Parameters.AddWithValue("@path", key);
            cmd.ExecuteNonQuery();
        }
    }

    public bool IsShrunk(string fullPath)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return false;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT shrunk FROM item WHERE path = @path";
            cmd.Parameters.AddWithValue("@path", key);
            return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L) != 0;
        }
    }

    private IReadOnlyList<KeptEntry> QueryEntriesWithMeta(string whereClause)
    {
        lock (_dbLock)
        {
            var list = new List<KeptEntry>();
            using var cmd = _db.CreateCommand();
            cmd.CommandText = $"SELECT path, used, shrunk, app, ttl, (ocr_text IS NOT NULL), (ocr_text IS NOT NULL AND TRIM(ocr_text) <> '') FROM item {whereClause} ORDER BY used DESC, id DESC";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var rel = reader.GetString(0);
                var abs = AbsolutePath(rel);
                double used = reader.GetDouble(1);
                bool shrunk = reader.GetInt64(2) != 0;
                var app = reader.IsDBNull(3) ? null : reader.GetString(3);
                double? ttl = reader.IsDBNull(4) ? null : reader.GetDouble(4);
                bool ocrIndexed = reader.GetInt64(5) != 0;
                bool hasOcrWords = reader.GetInt64(6) != 0;
                list.Add(new KeptEntry(abs, rel, used, app, shrunk, ttl, ocrIndexed, hasOcrWords));
            }
            return list;
        }
    }

    private long GetRowIdInTransaction(SqliteTransaction tx, string storagePath)
    {
        using var idCmd = _db.CreateCommand();
        idCmd.Transaction = tx;
        idCmd.CommandText = "SELECT id FROM item WHERE path = @path";
        idCmd.Parameters.AddWithValue("@path", storagePath);
        long id = (long)(idCmd.ExecuteScalar() ?? 0L);
        if (id == 0) throw new InvalidOperationException("Row missing after upsert.");
        return id;
    }

    private void ReplaceItemTextInTransaction(SqliteTransaction tx, long rowId, string foldedText)
    {
        using (var del = _db.CreateCommand())
        {
            del.Transaction = tx;
            del.CommandText = "DELETE FROM item_text WHERE rowid = @id";
            del.Parameters.AddWithValue("@id", rowId);
            del.ExecuteNonQuery();
        }
        using (var ins = _db.CreateCommand())
        {
            ins.Transaction = tx;
            ins.CommandText = "INSERT INTO item_text (rowid, text) VALUES (@id, @text)";
            ins.Parameters.AddWithValue("@id", rowId);
            ins.Parameters.AddWithValue("@text", foldedText);
            ins.ExecuteNonQuery();
        }
    }

    public void Use(string fullPath, DateTime? usedAt = null)
    {
        lock (_dbLock)
        {
            var key = StoredKeyFor(fullPath);
            if (key is null) return;
            var used = usedAt.HasValue
                ? new DateTimeOffset(usedAt.Value.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "UPDATE item SET used = @used WHERE path = @path";
            cmd.Parameters.AddWithValue("@used", used);
            cmd.Parameters.AddWithValue("@path", key);
            cmd.ExecuteNonQuery();
        }
    }

    public bool Remove(string fullPath, bool requireMissing = false)
    {
        lock (_dbLock)
        {
            var requestedKey = StoredKeyFor(fullPath);
            var key = ExistingStoredKeyFor(fullPath);
            if (key is null) return false;
            if (requireMissing && requestedKey is not null &&
                !string.Equals(key, requestedKey, StringComparison.Ordinal) &&
                ExistsOnDisk(AbsolutePath(key)))
            {
                return false;
            }
            return RemoveByRelativePath(key);
        }
    }

    public IReadOnlyList<StoredEntry> RecentEntries(int limit = 200)
    {
        lock (_dbLock)
        {
            var list = new List<StoredEntry>();
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT path, used, app FROM item ORDER BY used DESC, id DESC LIMIT @limit";
            cmd.Parameters.AddWithValue("@limit", limit);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var rel = reader.GetString(0);
                var abs = AbsolutePath(rel);
                if (ExistsOnDisk(abs))
                {
                    var app = reader.IsDBNull(2) ? null : reader.GetString(2);
                    list.Add(new StoredEntry(abs, rel, reader.GetDouble(1), app));
                }
            }
            return list;
        }
    }

    public IReadOnlyList<StoredEntry> AllEntries() => RecentEntries(limit: int.MaxValue);

    public Found Search(IReadOnlyList<string> words, IReadOnlyList<string> onLinePaths, int limit)
    {
        lock (_dbLock)
        {
            var found = new Found();
            var longWords = words.Where(w => w.EnumerateRunes().Count() >= 3).ToList();
            var shortWords = words.Where(w => w.EnumerateRunes().Count() < 3 && w.Length > 0).ToList();
            if (longWords.Count == 0 && shortWords.Count == 0)
            {
                return found;
            }

            var conditions = new List<string>();
            var parameters = new List<(string Name, string Value)>();
            if (longWords.Count > 0)
            {
                var matchQuery = string.Join(" ", longWords.Select(w => $"\"{w.Replace("\"", "\"\"", StringComparison.Ordinal)}\""));
                conditions.Add("item_text MATCH @p0");
                parameters.Add(("@p0", matchQuery));
            }
            foreach (var sw in shortWords)
            {
                string pName = $"@p{parameters.Count}";
                conditions.Add($"instr(item_text.text, {pName}) > 0");
                parameters.Add((pName, sw));
            }

            var whereSql = string.Join(" AND ", conditions);
            var onlineKeys = onLinePaths
                .Select(StoredKeyFor)
                .Where(key => key is not null)
                .Select(key => key!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (limit == int.MaxValue)
            {
                var onlineKeySet = new HashSet<string>(onlineKeys, StringComparer.OrdinalIgnoreCase);
                var unlimitedStale = new List<string>();
                using (var cmd = _db.CreateCommand())
                {
                    cmd.CommandText = $"""
                        SELECT item.path, item.used, item.app
                        FROM item_text
                        JOIN item ON item.id = item_text.rowid
                        WHERE {whereSql}
                        ORDER BY item.used DESC, item.id DESC
                        """;
                    foreach (var (name, value) in parameters)
                    {
                        cmd.Parameters.AddWithValue(name, value);
                    }
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        var rel = reader.GetString(0);
                        var usedUnix = reader.GetDouble(1);
                        var app = reader.IsDBNull(2) ? null : reader.GetString(2);
                        var abs = AbsolutePath(rel);
                        if (onlineKeySet.Contains(rel))
                        {
                            found.OnLine.Add(Path.GetFullPath(abs));
                        }
                        else if (ExistsOnDisk(abs))
                        {
                            found.Basket.Add(abs);
                            found.Entries.Add(new StoredEntry(abs, rel, usedUnix, app));
                        }
                        else
                        {
                            unlimitedStale.Add(rel);
                        }
                    }
                }
                found.BasketTotal = found.Basket.Count;
                foreach (var rel in unlimitedStale)
                {
                    RemoveByRelativePath(rel);
                }
                return found;
            }

            var onlineCandidates = new Dictionary<long, string>();
            foreach (var keyChunk in onlineKeys.Chunk(500))
            {
                var keyParameterNames = new List<string>();
                using var lookupCmd = _db.CreateCommand();
                for (int i = 0; i < keyChunk.Length; i++)
                {
                    var name = $"@lookup{i}";
                    keyParameterNames.Add(name);
                    lookupCmd.Parameters.AddWithValue(name, StoredPathKey(keyChunk[i]));
                }
                lookupCmd.CommandText = $"SELECT id, path FROM item WHERE path_key IN ({string.Join(", ", keyParameterNames)})";
                using var lookupReader = lookupCmd.ExecuteReader();
                while (lookupReader.Read())
                {
                    var path = lookupReader.GetString(1);
                    if (keyChunk.Any(key => string.Equals(path, key, StringComparison.OrdinalIgnoreCase)))
                    {
                        onlineCandidates[lookupReader.GetInt64(0)] = path;
                    }
                }
            }

            long totalMatches = 0;
            var matches = new List<(long Id, long UsedMillis)>();
            using (var countCmd = _db.CreateCommand())
            {
                countCmd.CommandText = $"""
                    SELECT COUNT(*), GROUP_CONCAT(printf('%x:%x', item.id, CAST(ROUND(item.used * 1000) AS INTEGER)), char(31))
                    FROM item_text
                    JOIN item ON item.id = item_text.rowid
                    WHERE {whereSql}
                    """;
                foreach (var (name, value) in parameters)
                {
                    countCmd.Parameters.AddWithValue(name, value);
                }
                using var countReader = countCmd.ExecuteReader();
                if (countReader.Read())
                {
                    totalMatches = countReader.GetInt64(0);
                    if (!countReader.IsDBNull(1))
                    {
                        var packed = countReader.GetString(1).AsSpan();
                        while (packed.Length > 0)
                        {
                            var end = packed.IndexOf('\u001f');
                            var part = end < 0 ? packed : packed[..end];
                            var colon = part.IndexOf(':');
                            matches.Add((ParseHex(part[..colon]), ParseHex(part[(colon + 1)..])));
                            if (end < 0)
                            {
                                break;
                            }
                            packed = packed[(end + 1)..];
                        }
                    }
                }
            }
            if (totalMatches == 0)
            {
                return found;
            }

            matches.Sort((a, b) =>
            {
                var byUsed = b.UsedMillis.CompareTo(a.UsedMillis);
                return byUsed != 0 ? byUsed : b.Id.CompareTo(a.Id);
            });

            var matchedIds = new HashSet<long>(matches.Select(match => match.Id));
            var onlineRows = new List<(long Id, string Path)>();
            foreach (var (id, path) in onlineCandidates)
            {
                if (matchedIds.Contains(id))
                {
                    onlineRows.Add((id, path));
                    found.OnLine.Add(Path.GetFullPath(AbsolutePath(path)));
                }
            }

            var stale = new List<string>();
            long staleBeforeFilled = 0;
            void ProcessRow(string rel, double usedUnix, string? app)
            {
                var abs = AbsolutePath(rel);
                if (ExistsOnDisk(abs))
                {
                    found.Basket.Add(abs);
                    found.Entries.Add(new StoredEntry(abs, rel, usedUnix, app));
                }
                else
                {
                    staleBeforeFilled++;
                    stale.Add(rel);
                }
            }

            var onlineIds = new HashSet<long>(onlineRows.Select(row => row.Id));
            var position = 0;
            while (found.Basket.Count < limit && position < matches.Count)
            {
                var batchIds = new List<long>(Math.Min(500, matches.Count - position));
                for (int i = position; i < matches.Count && batchIds.Count < 500; i++)
                {
                    batchIds.Add(matches[i].Id);
                }
                var rowsRead = 0;
                using (var cmd = _db.CreateCommand())
                {
                    cmd.CommandText = $"""
                        SELECT id, path, used, app
                        FROM item
                        WHERE id IN ({string.Join(", ", batchIds)})
                        ORDER BY used DESC, id DESC
                        """;
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        rowsRead++;
                        var id = reader.GetInt64(0);
                        if (!onlineIds.Contains(id))
                        {
                            ProcessRow(reader.GetString(1), reader.GetDouble(2), reader.IsDBNull(3) ? null : reader.GetString(3));
                        }
                        if (found.Basket.Count >= limit)
                        {
                            break;
                        }
                    }
                }
                position += batchIds.Count;
                if (rowsRead < batchIds.Count)
                {
                    break;
                }
            }

            found.BasketTotal = (int)Math.Max(0, totalMatches - onlineRows.Count - staleBeforeFilled);

            foreach (var rel in stale)
            {
                RemoveByRelativePath(rel);
            }

            return found;
        }

        static long ParseHex(ReadOnlySpan<char> text)
        {
            long value = 0;
            foreach (var ch in text)
            {
                var digit = ch switch
                {
                    >= '0' and <= '9' => ch - '0',
                    >= 'a' and <= 'f' => ch - 'a' + 10,
                    >= 'A' and <= 'F' => ch - 'A' + 10,
                    _ => 0
                };
                value = (value << 4) | (long)digit;
            }
            return value;
        }
    }

    public string? RelativePath(string fullPath)
    {
        var baseFull = Path.GetFullPath(_rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var pathFull = Path.GetFullPath(fullPath);
        var prefix = baseFull + Path.DirectorySeparatorChar;
        if (!pathFull.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        return pathFull[prefix.Length..].Replace('\\', '/');
    }

    public string? StoredKeyFor(string fullPath) =>
        RelativePath(fullPath) ?? (Path.IsPathRooted(fullPath) ? Path.GetFullPath(fullPath) : null);

    private static string StoredPathKey(string storedPath) => storedPath.ToUpperInvariant();

    private string? ExistingStoredKeyFor(string fullPath)
    {
        var desired = StoredKeyFor(fullPath);
        if (desired is null) return null;
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT path FROM item WHERE path_key = @pathKey";
        cmd.Parameters.AddWithValue("@pathKey", StoredPathKey(desired));
        using var reader = cmd.ExecuteReader();
        string? caseInsensitiveMatch = null;
        while (reader.Read())
        {
            var stored = reader.GetString(0);
            if (string.Equals(stored, desired, StringComparison.Ordinal))
            {
                return stored;
            }
            if (caseInsensitiveMatch is null && string.Equals(stored, desired, StringComparison.OrdinalIgnoreCase))
            {
                caseInsensitiveMatch = stored;
            }
        }
        return caseInsensitiveMatch;
    }

    private void EnsurePathKeys()
    {
        var missing = new List<(long Id, string Path)>();
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = "SELECT id, path FROM item WHERE path_key IS NULL";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                missing.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }
        if (missing.Count == 0)
        {
            return;
        }

        using var tx = _db.BeginTransaction();
        using var update = _db.CreateCommand();
        update.Transaction = tx;
        update.CommandText = "UPDATE item SET path_key = @key WHERE id = @id";
        var keyParam = update.Parameters.Add("@key", SqliteType.Text);
        var idParam = update.Parameters.Add("@id", SqliteType.Integer);
        foreach (var (id, path) in missing)
        {
            keyParam.Value = StoredPathKey(path);
            idParam.Value = id;
            update.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public string AbsolutePath(string storedPath)
    {
        if (Path.IsPathRooted(storedPath))
        {
            return storedPath;
        }
        var parts = storedPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Aggregate(_rootDir, Path.Combine);
    }

    private static bool ExistsOnDisk(string fullPath) => File.Exists(fullPath) || Directory.Exists(fullPath);

    private bool RemoveByRelativePath(string rel)
    {
        using var tx = _db.BeginTransaction();
        using (var delFts = _db.CreateCommand())
        {
            delFts.Transaction = tx;
            delFts.CommandText = "DELETE FROM item_text WHERE rowid IN (SELECT id FROM item WHERE path = @path)";
            delFts.Parameters.AddWithValue("@path", rel);
            delFts.ExecuteNonQuery();
        }
        int removed;
        using (var delItem = _db.CreateCommand())
        {
            delItem.Transaction = tx;
            delItem.CommandText = "DELETE FROM item WHERE path = @path";
            delItem.Parameters.AddWithValue("@path", rel);
            removed = delItem.ExecuteNonQuery();
        }
        tx.Commit();
        return removed > 0;
    }

    private void Execute(string sql)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private void EnsureColumnExists(string table, string column, string columnType)
    {
        bool found = false;
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = $"PRAGMA table_info({table})";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
        }
        if (!found)
        {
            Execute($"ALTER TABLE {table} ADD COLUMN {column} {columnType}");
        }
    }

    private void MigrateLegacyPictureHashesIfNeeded()
    {
        long userVer;
        using (var verCmd = _db.CreateCommand())
        {
            verCmd.CommandText = "PRAGMA user_version";
            userVer = Convert.ToInt64(verCmd.ExecuteScalar() ?? 0L);
        }
        if (userVer >= 2) return;

        var rows = new List<(long Id, string Rel)>();
        using (var q = _db.CreateCommand())
        {
            q.CommandText = "SELECT id, path FROM item WHERE shrunk = 0";
            using var reader = q.ExecuteReader();
            while (reader.Read())
            {
                rows.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }

        bool allMigrated = true;
        using var tx = _db.BeginTransaction();
        foreach (var (id, rel) in rows)
        {
            var abs = AbsolutePath(rel);
            if (!SearchIndex.IsRecognizableImagePath(abs) || !File.Exists(abs)) continue;
            try
            {
                using var fs = new FileStream(abs, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var bytes = new byte[fs.Length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int r = fs.Read(bytes, offset, bytes.Length - offset);
                    if (r <= 0) break;
                    offset += r;
                }
                var pxHash = PictureHash(offset == bytes.Length ? bytes : bytes[..offset]);
                using var up = _db.CreateCommand();
                up.Transaction = tx;
                up.CommandText = "UPDATE item SET hash = @h WHERE id = @id";
                up.Parameters.AddWithValue("@h", pxHash);
                up.Parameters.AddWithValue("@id", id);
                up.ExecuteNonQuery();
            }
            catch (IOException)
            {
                if (File.Exists(abs)) allMigrated = false;
            }
            catch (UnauthorizedAccessException)
            {
                if (File.Exists(abs)) allMigrated = false;
            }
            catch (Exception)
            {
            }
        }
        if (allMigrated)
        {
            using var setVer = _db.CreateCommand();
            setVer.Transaction = tx;
            setVer.CommandText = "PRAGMA user_version = 2";
            setVer.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
