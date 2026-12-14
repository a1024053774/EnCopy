using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace EnCopy;

/// <summary>
/// 更新后第一次启动的小窗：真实主题小绳图、几行新内容、「知道了」和可选的换主题按钮。
/// </summary>
public sealed class WhatsNewWindow : Window
{
    private readonly Border _rootBackdrop;

    public WhatsNewWindow(WhatsNew.Entry entry, string version, LineTheme currentTheme, Action<LineTheme> putOnTheme)
    {
        Title = Localization.Format("New in EnCopy {0}", version);
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowCloseShortcut.Attach(this);
        Background = ThemePalette.Brush(ThemePalette.SettingsBackdropColor(currentTheme));

        var ink = ThemePalette.Brush(ThemePalette.CardInk(currentTheme, PaperKind.Receipt));
        var soft = ThemePalette.Brush(ThemePalette.CardSoft(currentTheme, PaperKind.Receipt));
        var font = ThemePalette.CardFont(currentTheme, code: false);

        var panel = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        if (entry.ShowPreview)
        {
            Background = ThemePalette.Brush(ThemePalette.CardFill(currentTheme, PaperKind.Receipt));
            panel.Children.Add(new TextBlock
            {
                Text = Localization.L("Pick a sample picture"), FontSize = 17, FontWeight = FontWeights.SemiBold,
                Foreground = ink, FontFamily = font
            });
            var sample = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 8) };
            var picture = new Border { Width = 164, Height = 104, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0) };
            sample.Children.Add(picture);
            var choices = new StackPanel();
            var samples = new List<Button>();
            void Select(int index)
            {
                picture.Background = Landscape(index);
                for (int i = 0; i < samples.Count; i++)
                {
                    samples[i].BorderBrush = i == index ? ink : Brushes.Transparent;
                    samples[i].FontWeight = i == index ? FontWeights.Bold : FontWeights.Normal;
                }
            }
            foreach (var title in new[] { "Lake.png", "Dusk.png" })
            {
                int index = samples.Count;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new Border { Background = Landscape(index), Width = 44, Height = 30, CornerRadius = new CornerRadius(4) });
                row.Children.Add(new TextBlock { Text = title, Foreground = ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
                var choice = new Button
                {
                    Content = row, Height = 48, Width = 148, Background = Background, BorderThickness = new Thickness(2),
                    Margin = new Thickness(0, index == 1 ? 8 : 0, 0, 0)
                };
                choice.Click += (_, _) => Select(index);
                samples.Add(choice);
                choices.Children.Add(choice);
            }
            Select(0);
            sample.Children.Add(choices);
            panel.Children.Add(sample);
            panel.Children.Add(new TextBlock
            {
                Text = Localization.L("Space  Preview   ·   ↑ ↓  Switch files   ·   Enter  Paste"),
                Foreground = ink, Margin = new Thickness(0, 2, 0, 12), FontSize = 13, FontWeight = FontWeights.SemiBold
            });

            static DrawingBrush Landscape(int index)
            {
                var image = new DrawingGroup();
                using (var canvas = image.Open())
                {
                    canvas.DrawRectangle(new LinearGradientBrush(index == 0 ? Colors.SteelBlue : Colors.Indigo,
                        index == 0 ? Colors.Aquamarine : Colors.Coral, 90), null, new Rect(0, 0, 160, 100));
                    canvas.DrawEllipse(Brushes.LemonChiffon, null, new Point(index == 0 ? 110 : 42, 30), 14, 14);
                    canvas.DrawGeometry(index == 0 ? Brushes.Teal : Brushes.MediumPurple, null,
                        Geometry.Parse("M0 68 L52 32 L160 78 L160 100 L0 100 Z"));
                    canvas.DrawGeometry(index == 0 ? Brushes.DarkSlateGray : Brushes.SlateBlue, null,
                        Geometry.Parse("M0 80 L125 48 L160 72 L160 100 L0 100 Z"));
                }
                return new DrawingBrush(image);
            }
        }
        if (entry.ShowTimings)
        {
            Background = ThemePalette.Brush(ThemePalette.CardFill(currentTheme, PaperKind.Receipt));
            panel.Children.Add(new TextBlock
            {
                Text = Localization.L("Less waiting with 50,000 test items"),
                FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = ink
            });
            var accent = ThemePalette.Brush(ThemePalette.PickedColor(currentTheme));
            AddComparison(Localization.L("Paged search for “a” (up to 200 results)"), 71.816, 39.704);
            AddComparison(Localization.L("Cleanup preview"), 1007.438, 601.043);
            panel.Children.Add(new TextBlock
            {
                Text = Localization.L("Median of 7 queries and 5 previews. Excludes drawing the window and deleting files."),
                Foreground = ink, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 14)
            });

            // Each operation has its own baseline. Times are rounded to milliseconds (T-135).
            void AddComparison(string title, double before, double after)
            {
                var heading = new DockPanel { Margin = new Thickness(0, 10, 0, 2) };
                var reduction = new TextBlock
                {
                    Text = $"−{Math.Round(100.0 * (before - after) / before)}%",
                    Foreground = ink, FontWeight = FontWeights.SemiBold
                };
                DockPanel.SetDock(reduction, Dock.Right);
                heading.Children.Add(reduction);
                heading.Children.Add(new TextBlock { Text = title, Foreground = ink, FontWeight = FontWeights.SemiBold });
                panel.Children.Add(heading);
                AddBar(Localization.L("Before"), before, soft);
                AddBar(Localization.L("After"), after, accent);

                void AddBar(string label, double ms, Brush brush)
                {
                    var row = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 2, 0, 0) };
                    var number = new TextBlock { Text = $"{ms:F0} ms", Foreground = ink, FontSize = 12 };
                    DockPanel.SetDock(number, Dock.Right);
                    row.Children.Add(number);
                    row.Children.Add(new TextBlock { Text = label, Width = 56, Foreground = ink, FontSize = 12 });
                    row.Children.Add(new Border
                    {
                        Background = brush, Width = 218.0 * ms / before, Height = 8,
                        CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center
                    });
                    panel.Children.Add(row);
                }
            }
        }
        if (entry.Theme is { } sceneTheme)
        {
            var sceneBorder = new Border
            {
                Width = 372,
                Height = 104,
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                BorderBrush = ThemePalette.Brush(Color.FromArgb(0x24, 0x00, 0x00, 0x00)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 14),
                Child = ThemeScene.Build(sceneTheme, 372, 104)
            };
            panel.Children.Add(sceneBorder);
        }

        foreach (var point in entry.Points)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock
            {
                Text = "•",
                FontSize = 13,
                FontFamily = font,
                Foreground = soft,
                Margin = new Thickness(0, 0, 7, 0)
            });
            var text = new TextBlock
            {
                Text = point,
                FontSize = 13,
                FontFamily = font,
                Foreground = ink,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            panel.Children.Add(row);
        }

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };
        var gotIt = new Button
        {
            Content = Localization.L("Got It"),
            Padding = new Thickness(14, 5, 14, 5),
            Margin = new Thickness(0, 0, 8, 0)
        };
        gotIt.Click += (_, _) => Close();
        buttons.Children.Add(gotIt);

        if (entry.Theme is { } offeredTheme && offeredTheme != currentTheme)
        {
            var use = new Button
            {
                Content = Localization.Format("Use {0}", ThemePalette.ThemeTitle(offeredTheme)),
                Padding = new Thickness(14, 5, 14, 5)
            };
            use.Click += (_, _) =>
            {
                putOnTheme(offeredTheme);
                Close();
            };
            buttons.Children.Add(use);
        }
        panel.Children.Add(buttons);

        _rootBackdrop = new Border
        {
            Background = Background,
            Child = panel,
            Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.18, Color = Colors.Black }
        };
        Content = _rootBackdrop;
    }

    public void RenderOffscreen(double width = 420, double height = 360)
    {
        Width = width;
        Height = height;
        SizeToContent = SizeToContent.Manual;
        _rootBackdrop.Measure(new Size(width, height));
        _rootBackdrop.Arrange(new Rect(0, 0, width, height));
        _rootBackdrop.UpdateLayout();
    }
}
