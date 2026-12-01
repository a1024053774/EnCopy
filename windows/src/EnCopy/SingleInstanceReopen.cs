namespace EnCopy;

/// <summary>
/// 单实例互斥与「再打开一次」信号：第二个进程不启动，向已运行实例发送自动复位事件后退出。
/// 事件名与互斥名一样按日常版 / 开发版分开。
/// </summary>
public sealed class SingleInstanceReopen : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _reopenEvent;
    private readonly Thread? _listenerThread;
    private volatile bool _stopping;

    public bool IsPrimary { get; }

    public SingleInstanceReopen(string mutexName, string reopenEventName, Action onReopen)
    {
        _mutex = new Mutex(initiallyOwned: true, mutexName, out bool createdNew);
        IsPrimary = createdNew;
        _reopenEvent = new EventWaitHandle(false, EventResetMode.AutoReset, reopenEventName);
        if (!IsPrimary) return;

        _listenerThread = new Thread(() => Listen(onReopen))
        {
            IsBackground = true,
            Name = "EnCopyReopenListener"
        };
        _listenerThread.Start();
    }

    public bool SignalExisting() => _reopenEvent.Set();

    private void Listen(Action onReopen)
    {
        while (!_stopping)
        {
            if (_reopenEvent.WaitOne(200) == true && !_stopping)
            {
                onReopen();
            }
        }
    }

    public void Dispose()
    {
        _stopping = true;
        try { _reopenEvent.Set(); } catch (ObjectDisposedException) { }
        if (_listenerThread is not null && !_listenerThread.Join(500))
        {
            // 后台线程最长再过一个 200ms 等待周期就会退出；退出路径不阻塞关机。
        }
        _reopenEvent.Dispose();
        if (IsPrimary)
        {
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
        }
        _mutex.Dispose();
    }
}
