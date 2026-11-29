using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EnCopy;

public enum MarkupEditAction { Open, Trim, Markup, QuickLook }

public static class MarkupEditBoundary
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".tif", ".tiff" };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".webm", ".avi" };

    public static bool IsSupportedImage(string path) =>
        !string.IsNullOrWhiteSpace(path) && ImageExtensions.Contains(Path.GetExtension(path));

    public static bool IsPrivateScreenshot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var root = Path.GetFullPath(DataFolder.ScreenshotsFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOnDesktop(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var desktop = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
        var parent = Path.GetDirectoryName(Path.GetFullPath(path));
        return string.Equals(parent, desktop, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsInSystemCaptures(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var root = Path.GetFullPath(ScreenshotFolders.GetSystemCapturesFolder()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    public static MarkupEditAction ActionForPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return MarkupEditAction.QuickLook;
        var ext = Path.GetExtension(path);
        if (ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) || ext.Equals(".md", StringComparison.OrdinalIgnoreCase) || ext.Equals(".rtf", StringComparison.OrdinalIgnoreCase)) return MarkupEditAction.Open;
        bool videoWritable = IsPrivateScreenshot(path) || IsInSystemCaptures(path);
        if (VideoExtensions.Contains(ext)) return videoWritable ? MarkupEditAction.Trim : MarkupEditAction.QuickLook;
        if (!IsPrivateScreenshot(path) && !IsOnDesktop(path)) return MarkupEditAction.QuickLook;
        return IsSupportedImage(path) ? MarkupEditAction.Markup : MarkupEditAction.QuickLook;
    }
}

public enum MarkupShapeKind { Brush, Highlighter, Rectangle, Ellipse, Arrow, Mosaic, Text }

public sealed record MarkupShape(MarkupShapeKind Kind, IReadOnlyList<Point> Points, Color Color, double Thickness, string? Text = null)
{
    public static MarkupShape Stroke(MarkupShapeKind kind, IReadOnlyList<Point> points, Color color, double thickness) => new(kind, points, color, thickness);
    public static MarkupShape Box(MarkupShapeKind kind, Point start, Point end, Color color, double thickness) => new(kind, [start, end], color, thickness);
    public static MarkupShape Label(Point at, string text, Color color, double size) => new(MarkupShapeKind.Text, [at], color, size, text);
}

public sealed class MarkupDocument
{
    private readonly List<MarkupShape> _redo = [];
    private readonly List<MarkupShape> _shapes = [];
    public IReadOnlyList<MarkupShape> Shapes => _shapes;
    public Int32Rect? CropRect { get; set; }
    public bool CanUndo => _shapes.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public void Add(MarkupShape shape) { _shapes.Add(shape); _redo.Clear(); }
    public bool Undo()
    {
        if (_shapes.Count == 0) return false;
        var shape = _shapes[^1]; _shapes.RemoveAt(_shapes.Count - 1); _redo.Add(shape); return true;
    }
    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        var shape = _redo[^1]; _redo.RemoveAt(_redo.Count - 1); _shapes.Add(shape); return true;
    }
    public void ClearAfterCropCommit() { _shapes.Clear(); _redo.Clear(); }
}

public static class MarkupRenderer
{
    public static BitmapSource Render(BitmapSource source, IReadOnlyList<MarkupShape> shapes, Int32Rect? crop)
    {
        var bgra = source.Format == PixelFormats.Bgra32 ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        if (!bgra.IsFrozen && bgra.CanFreeze) bgra.Freeze();
        BitmapSource baseImage = ApplyMosaics(bgra, shapes.Where(s => s.Kind == MarkupShapeKind.Mosaic).ToArray());

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(baseImage, new Rect(0, 0, bgra.PixelWidth, bgra.PixelHeight));
            foreach (var shape in shapes.Where(s => s.Kind != MarkupShapeKind.Mosaic)) DrawShape(dc, shape);
        }
        var full = new RenderTargetBitmap(bgra.PixelWidth, bgra.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        full.Render(visual);
        full.Freeze();
        if (crop is not { } c) return full;

        int x = Math.Clamp(c.X, 0, bgra.PixelWidth - 1), y = Math.Clamp(c.Y, 0, bgra.PixelHeight - 1);
        int w = Math.Clamp(c.Width, 1, bgra.PixelWidth - x), h = Math.Clamp(c.Height, 1, bgra.PixelHeight - y);
        var cropped = new CroppedBitmap(full, new Int32Rect(x, y, w, h));
        cropped.Freeze();
        return cropped;
    }

    private static void DrawShape(DrawingContext dc, MarkupShape shape)
    {
        switch (shape.Kind)
        {
            case MarkupShapeKind.Brush or MarkupShapeKind.Highlighter:
                if (shape.Points.Count < 2) return;
                var color = shape.Kind == MarkupShapeKind.Highlighter ? Color.FromArgb(105, shape.Color.R, shape.Color.G, shape.Color.B) : shape.Color;
                var pen = new Pen(new SolidColorBrush(color), shape.Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                var geom = new StreamGeometry();
                using (var ctx = geom.Open()) { ctx.BeginFigure(shape.Points[0], false, false); ctx.PolyLineTo(shape.Points.Skip(1).ToArray(), true, true); }
                geom.Freeze(); dc.DrawGeometry(null, pen, geom); break;
            case MarkupShapeKind.Rectangle:
                dc.DrawRectangle(null, new Pen(new SolidColorBrush(shape.Color), shape.Thickness), BoxRect(shape)); break;
            case MarkupShapeKind.Ellipse:
                var er = BoxRect(shape); dc.DrawEllipse(null, new Pen(new SolidColorBrush(shape.Color), shape.Thickness), new Point(er.X + er.Width / 2, er.Y + er.Height / 2), er.Width / 2, er.Height / 2); break;
            case MarkupShapeKind.Arrow:
                if (shape.Points.Count >= 2) DrawArrow(dc, shape.Points[0], shape.Points[1], shape.Color, shape.Thickness); break;
            case MarkupShapeKind.Text:
                if (!string.IsNullOrWhiteSpace(shape.Text) && shape.Points.Count > 0)
                {
                    var ft = new FormattedText(shape.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), Math.Max(8, shape.Thickness), new SolidColorBrush(shape.Color), 1.0);
                    dc.DrawText(ft, shape.Points[0]);
                }
                break;
        }
    }

    private static Rect BoxRect(MarkupShape shape) => shape.Points.Count < 2 ? Rect.Empty : new Rect(shape.Points[0], shape.Points[1]);

    private static void DrawArrow(DrawingContext dc, Point start, Point end, Color color, double thickness)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawLine(new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, start, end);
        var v = end - start; if (v.Length < 4) return; v.Normalize();
        double head = Math.Max(8, thickness * 3.2); var n = new Vector(-v.Y, v.X);
        var p1 = end - v * head + n * head * .55; var p2 = end - v * head - n * head * .55;
        var geom = new StreamGeometry();
        using (var ctx = geom.Open()) { ctx.BeginFigure(end, true, true); ctx.LineTo(p1, true, true); ctx.LineTo(p2, true, true); }
        geom.Freeze(); dc.DrawGeometry(brush, null, geom);
    }

    private static BitmapSource ApplyMosaics(BitmapSource source, IReadOnlyList<MarkupShape> shapes)
    {
        if (shapes.Count == 0) return source;
        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height]; source.CopyPixels(pixels, stride, 0);
        foreach (var shape in shapes)
        {
            var r = BoxRect(shape);
            int x0 = Math.Clamp((int)Math.Floor(r.X), 0, width - 1), y0 = Math.Clamp((int)Math.Floor(r.Y), 0, height - 1);
            int x1 = Math.Clamp((int)Math.Ceiling(r.Right), x0 + 1, width), y1 = Math.Clamp((int)Math.Ceiling(r.Bottom), y0 + 1, height);
            int block = Math.Max(6, Math.Min(18, Math.Max(x1 - x0, y1 - y0) / 12));
            for (int by = y0; by < y1; by += block) for (int bx = x0; bx < x1; bx += block)
            {
                int bw = Math.Min(block, x1 - bx), bh = Math.Min(block, y1 - by), count = 0;
                long sr = 0, sg = 0, sb = 0, sa = 0;
                for (int yy = by; yy < by + bh; yy++) for (int xx = bx; xx < bx + bw; xx++)
                { int i = yy * stride + xx * 4; sb += pixels[i]; sg += pixels[i + 1]; sr += pixels[i + 2]; sa += pixels[i + 3]; count++; }
                byte bb = (byte)(sb / count), gg = (byte)(sg / count), rr = (byte)(sr / count), aa = (byte)(sa / count);
                for (int yy = by; yy < by + bh; yy++) for (int xx = bx; xx < bx + bw; xx++)
                { int i = yy * stride + xx * 4; pixels[i] = bb; pixels[i + 1] = gg; pixels[i + 2] = rr; pixels[i + 3] = aa; }
            }
        }
        var result = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze(); return result;
    }
}

public static class MarkupImageIO
{
    public static BitmapEncoder CreateEncoderForPath(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = 92 },
        ".bmp" => new BmpBitmapEncoder(),
        ".gif" => new GifBitmapEncoder(),
        ".tif" or ".tiff" => new TiffBitmapEncoder(),
        ".wmp" or ".jxr" => new WmpBitmapEncoder(),
        _ => new PngBitmapEncoder()
    };

    public static void WriteAtomic(string path, BitmapSource bitmap)
    {
        var full = Path.GetFullPath(path); var dir = Path.GetDirectoryName(full)!; Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, $".{Path.GetFileName(full)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var encoder = CreateEncoderForPath(full); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) encoder.Save(fs);
            File.Move(tmp, full, overwrite: true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    public static BitmapSource LoadFrozen(string path)
    {
        var bmp = new BitmapImage(); bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute); bmp.EndInit(); bmp.Freeze(); return bmp;
    }
}
