using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace EnCopy;

/// <summary>
/// 内置图片标注窗：画笔、矩形/圆框、箭头、荧光笔、马赛克、文字、裁剪、撤销/重做。
/// 标注以矢量模型保留，保存时才无损合图并按原格式原子写回。
/// </summary>
public sealed class MarkupWindow : Window
{
    private readonly string _path;
    private readonly BitmapSource _original;
    private BitmapSource _sourceImage;
    private readonly MarkupDocument _document = new();
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly Grid _surface = new();
    private readonly Canvas _overlay = new();
    private readonly TextBox _textInput;
    private readonly ComboBox _colorBox;
    private readonly ComboBox _sizeBox;
    private readonly Button _undoButton;
    private readonly Button _redoButton;

    private MarkupShapeKind _tool = MarkupShapeKind.Brush;
    private bool _cropTool;
    private Point? _startImage;
    private readonly List<Point> _stroke = [];
    private FrameworkElement? _preview;

    public bool Saved { get; private set; }

    public MarkupWindow(string path)
    {
        _path = System.IO.Path.GetFullPath(path);
        _original = MarkupImageIO.LoadFrozen(_path);
        _sourceImage = _original;
        Title = Localization.L("Markup");
        Width = Math.Min(1180, Math.Max(760, _original.PixelWidth + 120));
        Height = Math.Min(860, Math.Max(560, _original.PixelHeight + 180));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = ThemePalette.Brush(ThemePalette.ChromeFill(ThemePalette.IsDarkMode()));

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var bar = new WrapPanel { Margin = new Thickness(12, 10, 12, 8), VerticalAlignment = VerticalAlignment.Center };
        foreach (var (kind, label) in new[]
        {
            (MarkupShapeKind.Brush, Localization.L("Brush")), (MarkupShapeKind.Highlighter, Localization.L("Highlighter")),
            (MarkupShapeKind.Rectangle, Localization.L("Rectangle")), (MarkupShapeKind.Ellipse, Localization.L("Ellipse")),
            (MarkupShapeKind.Arrow, Localization.L("Arrow")), (MarkupShapeKind.Mosaic, Localization.L("Mosaic")),
            (MarkupShapeKind.Text, Localization.L("Text"))
        })
        {
            var b = new Button { Content = label, Margin = new Thickness(0, 0, 6, 4), Padding = new Thickness(9, 4, 9, 4) };
            b.Click += (_, _) => { _tool = kind; _cropTool = false; };
            bar.Children.Add(b);
        }
        var cropButton = new Button { Content = Localization.L("Crop"), Margin = new Thickness(0, 0, 12, 4), Padding = new Thickness(9, 4, 9, 4) };
        cropButton.Click += (_, _) => { _tool = MarkupShapeKind.Rectangle; _cropTool = true; };
        bar.Children.Add(cropButton);

        _colorBox = new ComboBox { Width = 82, Margin = new Thickness(0, 0, 6, 4) };
        foreach (var (name, color) in new[] { ("红", Colors.Red), ("黄", Colors.Yellow), ("蓝", Colors.Blue), ("绿", Colors.LimeGreen), ("黑", Colors.Black), ("白", Colors.White) })
            _colorBox.Items.Add(new ComboBoxItem { Content = name, Tag = color });
        _colorBox.SelectedIndex = 0;
        bar.Children.Add(_colorBox);

        _sizeBox = new ComboBox { Width = 62, Margin = new Thickness(0, 0, 6, 4) };
        foreach (var n in new[] { 2.0, 4.0, 8.0, 14.0, 22.0 }) _sizeBox.Items.Add(new ComboBoxItem { Content = n.ToString("0"), Tag = n });
        _sizeBox.SelectedIndex = 1;
        bar.Children.Add(_sizeBox);

        _textInput = new TextBox { Width = 150, Margin = new Thickness(0, 0, 6, 4), Text = Localization.L("Text") };
        bar.Children.Add(_textInput);
        _undoButton = MakeBottomishButton(Localization.L("Undo"), () => { if (_document.Undo()) RenderComposite(); });
        _redoButton = MakeBottomishButton(Localization.L("Redo"), () => { if (_document.Redo()) RenderComposite(); });
        bar.Children.Add(_undoButton);
        bar.Children.Add(_redoButton);
        Grid.SetRow(bar, 0);
        root.Children.Add(bar);

        _surface.Background = Brushes.Black;
        _surface.Children.Add(_image);
        _surface.Children.Add(_overlay);
        _surface.MouseLeftButtonDown += SurfaceDown;
        _surface.MouseMove += SurfaceMove;
        _surface.MouseLeftButtonUp += SurfaceUp;
        _image.Source = _original;
        Grid.SetRow(_surface, 1);
        root.Children.Add(_surface);

        var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 8, 12, 12) };
        var cancel = new Button { Content = Localization.L("Cancel"), Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => Close();
        var save = new Button { Content = Localization.L("Done and Save"), Padding = new Thickness(14, 5, 14, 5) };
        save.Click += (_, _) => Save();
        bottom.Children.Add(cancel);
        bottom.Children.Add(save);
        Grid.SetRow(bottom, 2);
        root.Children.Add(bottom);
        Content = root;
    }

    private Button MakeBottomishButton(string label, Action action)
    {
        var b = new Button { Content = label, Margin = new Thickness(0, 0, 6, 4), Padding = new Thickness(8, 4, 8, 4) };
        b.Click += (_, _) => action();
        return b;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z && _document.Undo()) { RenderComposite(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y && _document.Redo()) { RenderComposite(); e.Handled = true; return; }
        if (e.Key == Key.Escape) { Close(); e.Handled = true; return; }
        base.OnKeyDown(e);
    }

    private Color CurrentColor => _colorBox.SelectedItem is ComboBoxItem { Tag: Color c } ? c : Colors.Red;
    private double CurrentSize => _sizeBox.SelectedItem is ComboBoxItem { Tag: double n } ? n : 4.0;
    private bool CropTool => _cropTool;

    private Rect ImageDisplayRect()
    {
        double sw = _surface.ActualWidth, sh = _surface.ActualHeight;
        double iw = _sourceImage.PixelWidth, ih = _sourceImage.PixelHeight;
        if (sw <= 1 || sh <= 1) return new Rect(0, 0, iw, ih);
        double scale = Math.Min(sw / iw, sh / ih);
        double w = iw * scale, h = ih * scale;
        return new Rect((sw - w) / 2, (sh - h) / 2, w, h);
    }

    private Point ToImagePoint(Point surface)
    {
        var r = ImageDisplayRect();
        double x = (surface.X - r.X) / Math.Max(0.01, r.Width) * _original.PixelWidth;
        double y = (surface.Y - r.Y) / Math.Max(0.01, r.Height) * _original.PixelHeight;
        return new Point(Math.Clamp(x, 0, _original.PixelWidth), Math.Clamp(y, 0, _original.PixelHeight));
    }

    private Point ToSurfacePoint(Point image)
    {
        var r = ImageDisplayRect();
        return new Point(r.X + image.X / _sourceImage.PixelWidth * r.Width, r.Y + image.Y / _sourceImage.PixelHeight * r.Height);
    }

    private void SurfaceDown(object sender, MouseButtonEventArgs e)
    {
        var p = ToImagePoint(e.GetPosition(_surface));
        _surface.CaptureMouse();
        if (_tool == MarkupShapeKind.Text)
        {
            _document.Add(MarkupShape.Label(p, _textInput.Text, CurrentColor, Math.Max(14, CurrentSize * 3)));
            RenderComposite();
            return;
        }
        _startImage = p;
        _stroke.Clear();
        if (_tool is MarkupShapeKind.Brush or MarkupShapeKind.Highlighter) _stroke.Add(p);
        e.Handled = true;
    }

    private void SurfaceMove(object sender, MouseEventArgs e)
    {
        if (_startImage is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
        var p = ToImagePoint(e.GetPosition(_surface));
        if (_tool is MarkupShapeKind.Brush or MarkupShapeKind.Highlighter)
        {
            _stroke.Add(p);
            DrawPreviewPolyline();
        }
        else
        {
            DrawPreviewBox(start, p);
        }
    }

    private void SurfaceUp(object sender, MouseButtonEventArgs e)
    {
        if (_startImage is not { } start) return;
        _surface.ReleaseMouseCapture();
        var end = ToImagePoint(e.GetPosition(_surface));
        RemovePreview();
        if (CropTool)
        {
            var r = new Rect(start, end);
            if (r.Width >= 8 && r.Height >= 8)
            {
                _document.CropRect = new Int32Rect((int)Math.Floor(r.X), (int)Math.Floor(r.Y), (int)Math.Ceiling(r.Width), (int)Math.Ceiling(r.Height));
                _sourceImage = MarkupRenderer.Render(_sourceImage, _document.Shapes.ToArray(), _document.CropRect);
                _document.ClearAfterCropCommit();
                _document.CropRect = null;
                _cropTool = false;
                _image.Source = _sourceImage;
            }
        }
        else if (_tool is MarkupShapeKind.Brush or MarkupShapeKind.Highlighter)
        {
            if (_stroke.Count > 1) _document.Add(MarkupShape.Stroke(_tool, _stroke.ToArray(), CurrentColor, CurrentSize));
        }
        else if ((end - start).Length > 4)
        {
            _document.Add(MarkupShape.Box(_tool, start, end, CurrentColor, CurrentSize));
        }
        _startImage = null;
        RenderComposite();
    }

    private void DrawPreviewPolyline()
    {
        RemovePreview();
        var line = new Polyline { Stroke = new SolidColorBrush(CurrentColor), StrokeThickness = CurrentSize, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        foreach (var p in _stroke.Select(ToSurfacePoint)) line.Points.Add(p);
        _preview = line;
        _overlay.Children.Add(line);
    }

    private void DrawPreviewBox(Point a, Point b)
    {
        RemovePreview();
        var sa = ToSurfacePoint(a); var sb = ToSurfacePoint(b);
        var r = new Rect(sa, sb);
        Shape shape = _tool == MarkupShapeKind.Ellipse ? new Ellipse() : new Rectangle();
        shape.Stroke = new SolidColorBrush(CurrentColor);
        shape.StrokeThickness = Math.Max(1, CurrentSize);
        if (_tool == MarkupShapeKind.Mosaic || CropTool) shape.StrokeDashArray = new DoubleCollection { 4, 3 };
        shape.Width = r.Width; shape.Height = r.Height;
        Canvas.SetLeft(shape, r.X); Canvas.SetTop(shape, r.Y);
        _preview = shape;
        _overlay.Children.Add(shape);
    }

    private void RemovePreview()
    {
        if (_preview is not null) _overlay.Children.Remove(_preview);
        _preview = null;
    }

    private void RenderComposite()
    {
        _image.Source = MarkupRenderer.Render(_sourceImage, _document.Shapes.ToArray(), null);
    }

    private void Save()
    {
        var final = MarkupRenderer.Render(_sourceImage, _document.Shapes.ToArray(), null);
        MarkupImageIO.WriteAtomic(_path, final);
        Saved = true;
        DialogResult = true;
        Close();
    }
}
