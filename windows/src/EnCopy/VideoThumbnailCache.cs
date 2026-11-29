using System.Collections.Concurrent;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace EnCopy;

/// <summary>
/// 录屏首帧缩略图缓存：按路径 + 大小 + 写入时间做键，裁剪覆盖后自动失效；
/// 后台通过系统视频缩略图接口取首帧，取到后通知绳子重绘。
/// </summary>
public static class VideoThumbnailCache
{
    private static readonly ConcurrentDictionary<string, BitmapSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, byte> InFlight = new(StringComparer.OrdinalIgnoreCase);

    public static event Action<string>? Changed;

    public static BitmapSource? Get(string path)
    {
        var key = KeyFor(path);
        if (key is null) return null;
        if (Cache.TryGetValue(key, out var cached)) return cached;
        if (InFlight.TryAdd(key, 0))
        {
            var dispatcher = Application.Current?.Dispatcher;
            _ = Task.Run(async () =>
            {
                BitmapSource? bmp = null;
                try
                {
                    var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
                    using var thumb = await file.GetThumbnailAsync(ThumbnailMode.VideosView, 320, ThumbnailOptions.UseCurrentScale);
                    if (thumb is not null && dispatcher is not null)
                    {
                        using var stream = thumb.AsStreamForRead();
                        using var ms = new MemoryStream();
                        await stream.CopyToAsync(ms);
                        var bytes = ms.ToArray();
                        bmp = dispatcher.Invoke(() =>
                        {
                            var image = new BitmapImage();
                            image.BeginInit();
                            image.CacheOption = BitmapCacheOption.OnLoad;
                            image.StreamSource = new MemoryStream(bytes);
                            image.EndInit();
                            image.Freeze();
                            return (BitmapSource)image;
                        });
                    }
                }
                catch { }
                finally
                {
                    Cache[key] = bmp;
                    InFlight.TryRemove(key, out _);
                    if (bmp is not null) Changed?.Invoke(path);
                }
            });
        }
        return null;
    }

    private static string? KeyFor(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            return $"{Path.GetFullPath(path)}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        }
        catch { return null; }
    }
}
