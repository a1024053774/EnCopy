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
