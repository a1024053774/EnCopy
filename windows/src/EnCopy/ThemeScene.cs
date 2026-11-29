using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace EnCopy;

/// <summary>
/// 主题小绳景：设置页主题卡与「新东西」窗口共用同一份真实主题画法。
/// </summary>
public static class ThemeScene
{
    public static FrameworkElement Build(LineTheme theme, double width, double height, bool includeSeasonalRibbon = false)
    {
        double sx = width / 152.0;
        double sy = height / 68.0;
        double s = Math.Min(sx, sy);

        var scene = new Canvas
        {
            Width = width,
            Height = height,
            ClipToBounds = true,
            Background = ThemePalette.Brush(ThemePalette.SettingsBackdropColor(theme))
        };

        double ropeY = 12.0 * sy;
        var ropeFig = new PathFigure { StartPoint = new Point(0, ropeY), IsClosed = false };
        ropeFig.Segments.Add(new QuadraticBezierSegment(new Point(width / 2.0, 22.0 * sy), new Point(width, ropeY), true));
        var ropeGeometry = new PathGeometry([ropeFig]);
        scene.Children.Add(new System.Windows.Shapes.Path
        {
            Data = ropeGeometry,
            Stroke = ThemePalette.Brush(theme switch
            {
                LineTheme.Neon => Color.FromRgb(0x33, 0xF2, 0xFF),
                LineTheme.Christmas => Color.FromRgb(0x0D, 0x4D, 0x26),
                _ => Color.FromRgb(0x8A, 0x6D, 0x45)
            }),
            StrokeThickness = (theme == LineTheme.Christmas ? 2.6 : 2.0) * s
        });
        if (theme == LineTheme.Christmas)
        {
            scene.Children.Add(new System.Windows.Shapes.Path
            {
                Data = ropeGeometry,
                Stroke = ThemePalette.Brush(Color.FromRgb(0x33, 0x94, 0x4D)),
                StrokeThickness = 2.6 * s,
                StrokeDashArray = [3.0, 4.0]
            });
            Color[] bulbColors =
            [
                Color.FromRgb(0xFF, 0x40, 0x40),
                Color.FromRgb(0xFF, 0xD1, 0x33),
                Color.FromRgb(0x4D, 0xD9, 0x66),
                Color.FromRgb(0x59, 0x99, 0xFF)
            ];
            int bulbCount = Math.Max(6, (int)(width / 62.0));
            for (int i = 0; i < bulbCount; i++)
            {
                double t = 0.08 + i * (0.84 / Math.Max(1, bulbCount - 1));
                double u = 1.0 - t;
                double x = 2.0 * u * t * (width / 2.0) + t * t * width;
                double y = u * u * ropeY + 2.0 * u * t * (22.0 * sy) + t * t * ropeY + 2.0 * sy;
                var bulb = new Ellipse
                {
                    Width = 3.6 * s,
                    Height = 4.6 * s,
                    Fill = ThemePalette.Brush(bulbColors[i % bulbColors.Length])
                };
                Canvas.SetLeft(bulb, x - bulb.Width / 2.0);
                Canvas.SetTop(bulb, y - 1.0 * sy);
                scene.Children.Add(bulb);
            }
        }

        double cardW = 38.0 * sx;
        double cardH = 40.0 * sy;
        var leftCard = BuildMiniCard(theme, PaperKind.Receipt, -4.0, cardW, cardH);
        Canvas.SetLeft(leftCard, 30.0 * sx);
        Canvas.SetTop(leftCard, 15.0 * sy);
        scene.Children.Add(leftCard);

        var rightCard = BuildMiniCard(theme, PaperKind.Tag, 3.5, cardW, cardH);
        Canvas.SetLeft(rightCard, 84.0 * sx);
        Canvas.SetTop(rightCard, 15.0 * sy);
        scene.Children.Add(rightCard);

        if (includeSeasonalRibbon && ThemePalette.IsSeasonal(theme))
        {
            var ribbon = BuildSeasonRibbon(100.0 * sx, 15.0 * sy, 8.5 * s);
            Canvas.SetLeft(ribbon, 78.0 * sx);
            Canvas.SetTop(ribbon, 7.0 * sy);
            Panel.SetZIndex(ribbon, 20);
            scene.Children.Add(ribbon);
        }

        return scene;
    }

    private static FrameworkElement BuildSeasonRibbon(double width, double height, double fontSize)
    {
        var ribbon = new Grid
        {
            Width = width,
            Height = height,
            Background = ThemePalette.Brush(ThemePalette.ChristmasRed),
            IsHitTestVisible = false,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(35),
            Effect = new DropShadowEffect { BlurRadius = 1.5, ShadowDepth = 1, Opacity = 0.3, Color = Colors.Black }
        };
        var gold = ThemePalette.Brush(Color.FromRgb(0xFA, 0xCC, 0x4D));
        ribbon.Children.Add(new Rectangle
        {
            Height = Math.Max(1.0, height * 0.1),
            Fill = gold,
            VerticalAlignment = VerticalAlignment.Top
        });
        ribbon.Children.Add(new Rectangle
        {
            Height = Math.Max(1.0, height * 0.1),
            Fill = gold,
            VerticalAlignment = VerticalAlignment.Bottom
        });
        ribbon.Children.Add(new TextBlock
        {
            Text = Localization.L("Seasonal"),
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        return ribbon;
    }

    private static Border BuildMiniCard(LineTheme theme, PaperKind paper, double tilt, double width, double height)
    {
        var edge = ThemePalette.CardEdge(theme, paper);
        return new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(Math.Max(1.5, ThemePalette.CardCorner(theme) * 0.6)),
            Background = ThemePalette.Brush(ThemePalette.CardFill(theme, paper)),
            BorderBrush = edge is { } e ? ThemePalette.Brush(e.Color) : ThemePalette.Brush(Color.FromArgb(0x30, 0x00, 0x00, 0x00)),
            BorderThickness = new Thickness(1),
            RenderTransformOrigin = new Point(0.5, 0.0),
            RenderTransform = new RotateTransform(tilt)
        };
    }
}
