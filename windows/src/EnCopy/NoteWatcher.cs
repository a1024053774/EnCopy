using System.IO;

namespace EnCopy;

/// <summary>
/// 监听 EnCopy 自己的 Notes 文件夹。编辑器直接写或替换保存都会先聚成一次变更，
/// 350ms 防抖后由调用方刷新绳子、快速查看与全文索引。
/// </summary>
public sealed class NoteWatcher : IDisposable
{
    public const int DebounceMilliseconds = 350;

    private readonly string _folderPath;
    private readonly Action _onChange;
    private readonly object _sync = new();
    private FileSystemWatcher? _fsw;
    private Timer? _debounceTimer;
    private bool _disposed;

    public NoteWatcher(string folderPath, Action onChange)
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
            watcher.Created += (_, _) => ScheduleDebouncedChange();
            watcher.Changed += (_, _) => ScheduleDebouncedChange();
            watcher.Renamed += (_, _) => ScheduleDebouncedChange();
            watcher.Deleted += (_, _) => ScheduleDebouncedChange();
            watcher.Error += (_, _) => ScheduleDebouncedChange();
            watcher.EnableRaisingEvents = true;
            _fsw = watcher;
        }
    }

    private void ScheduleDebouncedChange()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(_ => FireChange(), null, DebounceMilliseconds, Timeout.Infinite);
        }
    }

    private void FireChange()
    {
        lock (_sync)
        {
            if (_disposed) return;
        }
        _onChange();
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
        }
    }
}
