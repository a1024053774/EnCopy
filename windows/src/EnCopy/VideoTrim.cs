using System.IO;
using Windows.Media.Editing;
using Windows.Storage;

namespace EnCopy;

/// <summary>首尾保留区间的纯契约；保存前统一经过它拒绝颠倒或过短的区间。</summary>
public sealed record VideoTrimPlan(TimeSpan Start, TimeSpan End)
{
    public static readonly TimeSpan MinimumDuration = TimeSpan.FromMilliseconds(150);

    public static bool TryCreate(TimeSpan duration, TimeSpan start, TimeSpan end, out VideoTrimPlan plan)
    {
        plan = new VideoTrimPlan(TimeSpan.Zero, TimeSpan.Zero);
        if (duration <= TimeSpan.Zero) return false;
        if (start < TimeSpan.Zero || end <= start || end > duration) return false;
        if (end - start < MinimumDuration) return false;
        plan = new VideoTrimPlan(start, end);
        return true;
    }
}

/// <summary>
/// 用 Windows.Media.Editing 导出首尾裁剪后的 MP4。导出文件以点开头，系统截图/录屏 watcher 会忽略它；
/// 完成后同目录替换原文件并恢复普通文件属性。
/// </summary>
public static class VideoTrimExporter
{
    public static async Task CreateSolidColorVideoAsync(string path, TimeSpan duration)
    {
        var composition = new MediaComposition();
        var clip = MediaClip.CreateFromColor(Windows.UI.Color.FromArgb(255, 24, 88, 180), duration);
        composition.Clips.Add(clip);
        try
        {
            await RenderCompositionToNewFile(composition, path).ConfigureAwait(false);
        }
        finally
        {
            CloseWinRtObject(composition);
            CloseWinRtObject(clip);
        }
    }

    public static async Task<TimeSpan> GetDurationAsync(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        try
        {
            var props = await file.Properties.GetVideoPropertiesAsync();
            if (props.Duration > TimeSpan.Zero) return props.Duration;
            var clip = await MediaClip.CreateFromFileAsync(file);
            try
            {
                return clip.OriginalDuration;
            }
            finally
            {
                CloseWinRtObject(clip);
            }
        }
        finally
        {
            CloseWinRtObject(file);
        }
    }

    public static async Task TrimInPlaceAsync(string path, TimeSpan start, TimeSpan end)
    {
        var full = Path.GetFullPath(path);
        var duration = await GetDurationAsync(full).ConfigureAwait(false);
        if (!VideoTrimPlan.TryCreate(duration, start, end, out var plan))
        {
            throw new InvalidOperationException($"Invalid trim range {start}..{end} for {duration} video.");
        }

        var dir = Path.GetDirectoryName(full)!;
        var tempName = $".trimming-{Guid.NewGuid():N}{Path.GetExtension(full)}";
        var tempPath = Path.Combine(dir, tempName);
        try
        {
            var sourceFile = await StorageFile.GetFileFromPathAsync(full);
            var clip = await MediaClip.CreateFromFileAsync(sourceFile);
            var composition = new MediaComposition();
            try
            {
                clip.TrimTimeFromStart = plan.Start;
                clip.TrimTimeFromEnd = duration - plan.End;
                composition.Clips.Add(clip);
                await RenderCompositionToNewFile(composition, tempPath).ConfigureAwait(false);
            }
            finally
            {
                CloseWinRtObject(composition);
                CloseWinRtObject(clip);
                CloseWinRtObject(sourceFile);
            }
            try { File.SetAttributes(tempPath, System.IO.FileAttributes.Hidden); } catch { }
            await MoveAfterRenderAsync(tempPath, full).ConfigureAwait(false);
            try { File.SetAttributes(full, System.IO.FileAttributes.Normal); } catch { }
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    private static void CloseWinRtObject(object? value)
    {
        (value as IDisposable)?.Dispose();
    }

    private static async Task MoveAfterRenderAsync(string tempPath, string fullPath)
    {
        const int maxAttempts = 20;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(tempPath, fullPath, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && (ex is UnauthorizedAccessException or IOException))
            {
                await Task.Delay(50).ConfigureAwait(false);
            }
        }
    }

    private static async Task RenderCompositionToNewFile(MediaComposition composition, string outputPath)
    {
        var full = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        if (File.Exists(full)) File.Delete(full);
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(full)!);
        var output = await folder.CreateFileAsync(Path.GetFileName(full), CreationCollisionOption.ReplaceExisting);
        var result = await composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise);
        if (result != Windows.Media.Transcoding.TranscodeFailureReason.None)
        {
            throw new InvalidOperationException($"Video render failed: {result}");
        }
    }
}
