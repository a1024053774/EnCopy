using System.IO;
using System.Windows.Input;

namespace EnCopy;

/// <summary>
/// 快速查看会话：只保存当前预览列表、位置与开闭状态；
/// 打开后 ←/→ 沿当前绳子或篮子的屏幕顺序行走，Ctrl+Y、Esc、Enter 关闭且全部由预览层吞掉。
/// </summary>
public sealed class QuickLookSession
{
    private readonly List<Note> _items;
    private Line? _basket;
    private Note? _member;

    private QuickLookSession(IReadOnlyList<Note> items, int index)
    {
        _items = items.ToList();
        Index = index;
        IsOpen = true;
    }

    public IReadOnlyList<Note> Items => _items;
    public int Index { get; private set; }
    public bool IsOpen { get; private set; }
    internal bool BrowsesFiles => _basket is not null &&
        Items[Index].Kind is ItemKind.File or ItemKind.Image or ItemKind.Video;
    public Note Current => _member ?? Items[Index];

    /// <summary>
    /// 外部保存只换同路径那张纸；返回 true 表示当前正在看的就是这张，窗口需要重绘。
    /// </summary>
    public bool ReplaceNote(Note note)
    {
        var full = Path.GetFullPath(note.FilePath);
        for (int i = 0; i < _items.Count; i++)
        {
            if (!string.Equals(Path.GetFullPath(_items[i].FilePath), full, StringComparison.OrdinalIgnoreCase)) continue;
            _items[i] = note;
            return i == Index;
        }
        return false;
    }

    public static QuickLookSession? Open(Line line, Note? target = null, bool? useBasket = null)
    {
        bool basket = useBasket ?? line.BasketOpen;
        IReadOnlyList<Note> items = basket
            ? line.BasketGroups.SelectMany(g => g.Rows.Select(r => r.Note)).ToList()
            : line.ShownItems.ToList();
        if (items.Count == 0) return null;

        target ??= basket ? line.BasketPicked : line.Picked;
        int index = 0;
        if (target is not null)
        {
            var full = Path.GetFullPath(target.FilePath);
            int found = -1;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(Path.GetFullPath(items[i].FilePath), full, StringComparison.OrdinalIgnoreCase))
                {
                    found = i;
                    break;
                }
            }
            if (found >= 0) index = found;
        }
        var session = new QuickLookSession(items, index);
        if (basket)
        {
            session._basket = line;
            var row = items[index];
            if (FileList.IsManifestPath(row.FilePath))
            {
                var files = FileList.PresentPaths(row.FilePath);
                var selected = row == line.BasketPicked ? line.BasketSubPickedFile : null;
                // A whole stack previews as a list. Only drill down when the
                // selection represents a single file to paste.
                var file = selected is not null && files.Contains(selected, StringComparer.OrdinalIgnoreCase)
                    ? selected : files.Count == 1 ? files[0] : null;
                if (file is not null) session._member = Note.Load(file, file, row.UsedAt);
            }
        }
        return session;
    }

    private void MoveFile(int step)
    {
        if (_basket is not { BasketOpen: true } basket) return;
        for (int i = Index; i >= 0 && i < Items.Count; i += step)
        {
            var row = Items[i];
            if (row.Kind is not (ItemKind.File or ItemKind.Image or ItemKind.Video)) continue;
            if (FileList.IsManifestPath(row.FilePath))
            {
                var files = FileList.PresentPaths(row.FilePath);
                int j = step > 0 ? 0 : files.Count - 1;
                // After horizontal browsing the row shows the stack summary.
                // Start at the nearest edge unless we are already inside it.
                if (i == Index && _member is not null)
                {
                    while (j >= 0 && j < files.Count && !StringComparer.OrdinalIgnoreCase.Equals(files[j], _member.FilePath)) j += step;
                    j += step;
                }
                for (; j >= 0 && j < files.Count; j += step)
                {
                    var file = files[j];
                    if (!Path.Exists(file) || Note.Load(file, file, row.UsedAt) is not { } member) continue;
                    if (!basket.PickBasketSubFile(row.FilePath, file))
                    {
                        // A one-file manifest has no expandable children. Only
                        // select its parent if pasting it still yields this file.
                        var current = FileList.PresentPaths(row.FilePath);
                        if (current.Count != 1 || !StringComparer.OrdinalIgnoreCase.Equals(current[0], file)) continue;
                        basket.SelectBasketRow(row);
                    }
                    _member = member;
                    Index = i;
                    return;
                }
            }
            else if (i != Index && Path.Exists(row.FilePath))
            {
                Index = i;
                _member = null;
                basket.SelectBasketRow(row);
                return;
            }
        }
    }

    public bool HandleKey(Key key, ModifierKeys modifiers, out bool closeRequested)
    {
        closeRequested = false;
        if (!IsOpen) return false;

        if (BrowsesFiles && modifiers == ModifierKeys.None && key is Key.Up or Key.Down)
        {
            MoveFile(key == Key.Up ? -1 : 1);
            return true;
        }

        bool closes =
            (BrowsesFiles && key == Key.Space && modifiers == ModifierKeys.None) ||
            (modifiers == ModifierKeys.Control && key == Key.Y) ||
            (modifiers == ModifierKeys.None && key is Key.Escape or Key.Enter or Key.Return);
        if (closes)
        {
            Close();
            closeRequested = true;
            return true;
        }

        if (modifiers == ModifierKeys.None && key is Key.Left or Key.Right)
        {
            int step = key == Key.Left ? -1 : 1;
            int next = Math.Clamp(Index + step, 0, Items.Count - 1);
            if (next != Index)
            {
                Index = next;
                _member = null;
                // Left/right browse without changing the caller’s paste target.
            }
            return true;
        }

        return false;
    }

    public void Close()
    {
        IsOpen = false;
    }
}

public enum QuickLookContentKind
{
    Image,
    Video,
    Text,
    Files,
    Missing
}

public sealed record QuickLookFileEntry(
    string Path,
    string Name,
    long? SizeBytes,
    bool Exists,
    bool IsDirectory);

public sealed record QuickLookContent(
    QuickLookContentKind Kind,
    string Title,
    string? MediaPath,
    string Text,
    IReadOnlyList<QuickLookFileEntry> Files);

/// <summary>
/// 把一张纸解析成预览窗内容模型；窗口只负责绘制，文件存在性与大小状态在这里统一判定。
/// </summary>
public static class QuickLookContentFactory
{
    public static QuickLookContent For(Note note)
    {
        var title = !string.IsNullOrWhiteSpace(note.SummaryLine)
            ? note.SummaryLine
            : FileList.NameOf(note.FilePath);

        if (note.Kind is ItemKind.Image or ItemKind.Video)
        {
            if (File.Exists(note.FilePath))
            {
                return new QuickLookContent(
                    note.Kind == ItemKind.Image ? QuickLookContentKind.Image : QuickLookContentKind.Video,
                    title,
                    note.FilePath,
                    string.Empty,
                    []);
            }
            return new QuickLookContent(QuickLookContentKind.Missing, title, null, string.Empty, []);
        }

        if (note.Kind == ItemKind.File)
        {
            var targets = note.FileTargets.Count > 0 ? note.FileTargets : [note.FilePath];
            var rows = new List<QuickLookFileEntry>(targets.Count);
            foreach (var target in targets)
            {
                bool isFile = File.Exists(target);
                bool isDir = Directory.Exists(target);
                rows.Add(new QuickLookFileEntry(
                    target,
                    FileList.NameOf(target),
                    isFile ? SafeFileLength(target) : null,
                    isFile || isDir,
                    isDir));
            }
            return new QuickLookContent(QuickLookContentKind.Files, title, null, string.Empty, rows);
        }

        return new QuickLookContent(QuickLookContentKind.Text, title, null, note.FullText, []);
    }

    private static long SafeFileLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (IOException)
        {
            return 0L;
        }
        catch (UnauthorizedAccessException)
        {
            return 0L;
        }
    }
}
