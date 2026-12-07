using System.IO;

namespace EnCopy;

/// <summary>
/// 监听 EnCopy 自己的 Notes 文件夹。编辑器直接写或替换保存都会先聚成一次变更，
/// 350ms 防抖后由调用方按本批路径刷新绳子、快速查看与全文索引；watcher 缓冲区错误回退全量刷新。
/// </summary>
public sealed class NoteWatcher : IDisposable
{
    public const int DebounceMilliseconds = 350;

    private readonly string _folderPath;
    private readonly Action<IReadOnlyList<string>?> _onChange;
    private readonly object _sync = new();
    private readonly HashSet<string> _pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    private FileSystemWatcher? _fsw;
    private Timer? _debounceTimer;
    private bool _pendingFullScan;
    private bool _disposed;

    public NoteWatcher(string folderPath, Action<IReadOnlyList<string>?> onChange)
    {
        _folderPath = Path.GetFullPath(folderPath);
        _onChange = onChange;
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed || _fsw is not null) return;
            Directory.CreateDirectory(_folderPath);
            var watcher = new FileSystemWatcher(_folderPath)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.CreationTime
            };
            watcher.Created += (_, e) => ScheduleDebouncedChange(e.FullPath);
            watcher.Changed += (_, e) => ScheduleDebouncedChange(e.FullPath);
            watcher.Renamed += (_, e) => ScheduleDebouncedChange(e.OldFullPath, e.FullPath);
            watcher.Deleted += (_, e) => ScheduleDebouncedChange(e.FullPath);
            watcher.Error += (_, _) => ScheduleDebouncedFullScan();
            watcher.EnableRaisingEvents = true;
            _fsw = watcher;
        }
    }

    private void ScheduleDebouncedChange(params string[] paths)
    {
        lock (_sync)
        {
            if (_disposed) return;
            foreach (var path in paths)
            {
                _pendingPaths.Add(Path.GetFullPath(path));
            }
            ResetDebounceTimer();
        }
    }

    private void ScheduleDebouncedFullScan()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _pendingFullScan = true;
            ResetDebounceTimer();
        }
    }

    private void ResetDebounceTimer()
    {
        _debounceTimer?.Dispose();
        _debounceTimer = new Timer(_ => FireChange(), null, DebounceMilliseconds, Timeout.Infinite);
    }

    private void FireChange()
    {
        IReadOnlyList<string>? paths;
        lock (_sync)
        {
            if (_disposed) return;
            paths = _pendingFullScan ? null : _pendingPaths.ToArray();
            _pendingPaths.Clear();
            _pendingFullScan = false;
        }
        _onChange(paths);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _disposed = true;
            _debounceTimer?.Dispose();
            _debounceTimer = null;
            if (_fsw is not null)
            {
                _fsw.EnableRaisingEvents = false;
                _fsw.Dispose();
                _fsw = null;
            }
            _pendingPaths.Clear();
            _pendingFullScan = false;
        }
    }
}
