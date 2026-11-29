using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace EnCopy;

/// <summary>
/// 录屏首尾裁剪窗：实时播放原视频但只在选定区间内循环；首尾滑块与 0.1 秒微调决定保存范围。
/// </summary>
public sealed class TrimWindow : Window
{
    private readonly string _path;
    private TimeSpan _duration;
    private readonly MediaElement _media;
    private readonly Slider _startSlider;
    private readonly Slider _endSlider;
    private readonly TextBlock _startText;
    private readonly TextBlock _endText;
    private readonly TextBlock _positionText;
    private readonly Button _saveButton;
    private readonly DispatcherTimer _timer;
    private bool _syncing;
    private bool _saving;

    public bool Saved { get; private set; }

    public TrimWindow(string path)
    {
        _path = Path.GetFullPath(path);
        _duration = TimeSpan.Zero;
        Title = Localization.L("Trim");
        Width = 860;
        Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = ThemePalette.Brush(ThemePalette.ChromeFill(ThemePalette.IsDarkMode()));

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _media = new MediaElement
        {
            Source = new Uri(_path),
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Close,
            Stretch = Stretch.Uniform,
            ScrubbingEnabled = true
        };
        _media.MediaEnded += (_, _) => _media.Position = Start;
        var videoHost = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = _media };
        Grid.SetRow(videoHost, 0);
        root.Children.Add(videoHost);

        double seconds = Math.Max(0.1, _duration.TotalSeconds);
        _startSlider = new Slider { Minimum = 0, Maximum = seconds, Value = 0, TickFrequency = 0.1, IsMoveToPointEnabled = true, IsEnabled = false, Margin = new Thickness(0, 12, 0, 2) };
        _endSlider = new Slider { Minimum = 0, Maximum = seconds, Value = seconds, TickFrequency = 0.1, IsMoveToPointEnabled = true, IsEnabled = false, Margin = new Thickness(0, 4, 0, 2) };
        _startSlider.ValueChanged += (_, _) => SliderChanged(start: true);
        _endSlider.ValueChanged += (_, _) => SliderChanged(start: false);
        _startText = Label();
        _endText = Label();
        root.Children.Add(ControlRow(1, Localization.L("Start"), _startSlider, _startText, delta => Nudge(start: true, delta)));
        root.Children.Add(ControlRow(2, Localization.L("End"), _endSlider, _endText, delta => Nudge(start: false, delta)));

        var bottom = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _positionText = new TextBlock
        {
            Foreground = ThemePalette.Brush(ThemePalette.ChromeSubText(ThemePalette.IsDarkMode())),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_positionText, 0);
        bottom.Children.Add(_positionText);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var cancel = new Button { Content = Localization.L("Cancel"), Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => Close();
        _saveButton = new Button { Content = Localization.L("Done and Save"), Padding = new Thickness(14, 5, 14, 5), IsEnabled = false };
        _saveButton.Click += async (_, _) => await SaveAsync();
        buttons.Children.Add(cancel);
        buttons.Children.Add(_saveButton);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);
        Grid.SetRow(bottom, 3);
        root.Children.Add(bottom);

        _media.MediaFailed += (_, e) => _positionText.Text = e.ErrorException.Message;
        Content = root;
        UpdateLabels();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _timer.Tick += (_, _) => KeepInsideSelection();
        _timer.Start();
        Loaded += async (_, _) => await InitializeAsync();
        Closed += (_, _) => { _timer.Stop(); _media.Stop(); };
    }

    private async Task InitializeAsync()
    {
        try
        {
            _duration = await VideoTrimExporter.GetDurationAsync(_path);
            if (_duration <= TimeSpan.Zero) throw new InvalidOperationException("Video duration is zero.");
            double seconds = Math.Max(0.1, _duration.TotalSeconds);
            _syncing = true;
            _startSlider.Maximum = seconds;
            _endSlider.Maximum = seconds;
            _startSlider.Value = 0;
            _endSlider.Value = seconds;
            _syncing = false;
            _startSlider.IsEnabled = true;
            _endSlider.IsEnabled = true;
            _saveButton.IsEnabled = true;
            UpdateLabels();
            _media.Play();
        }
        catch (Exception ex)
        {
            _positionText.Text = ex.Message;
        }
    }

    private TimeSpan Start => TimeSpan.FromSeconds(_startSlider.Value);
    private TimeSpan End => TimeSpan.FromSeconds(_endSlider.Value);

    private static TextBlock Label() => new()
    {
        Width = 68,
        TextAlignment = TextAlignment.Right,
        VerticalAlignment = VerticalAlignment.Center,
        Foreground = ThemePalette.Brush(ThemePalette.ChromeSubText(ThemePalette.IsDarkMode()))
    };

    private UIElement ControlRow(int row, string label, Slider slider, TextBlock value, Action<double> nudge)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = new TextBlock
        {
            Text = label,
            Width = 48,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ThemePalette.Brush(ThemePalette.ChromeText(ThemePalette.IsDarkMode()))
        };
        var minus = new Button { Content = "−0.1", Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(4, 0, 2, 0) };
        minus.Click += (_, _) => nudge(-0.1);
        var plus = new Button { Content = "+0.1", Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(2, 0, 6, 0) };
        plus.Click += (_, _) => nudge(0.1);
        var tune = new StackPanel { Orientation = Orientation.Horizontal };
        tune.Children.Add(minus);
        tune.Children.Add(plus);
        Grid.SetColumn(name, 0); Grid.SetColumn(slider, 1); Grid.SetColumn(tune, 2); Grid.SetColumn(value, 3);
        grid.Children.Add(name); grid.Children.Add(slider); grid.Children.Add(tune); grid.Children.Add(value);
        Grid.SetRow(grid, row);
        return grid;
    }

    private void SliderChanged(bool start)
    {
        if (_syncing) return;
        _syncing = true;
        const double minGap = 0.15;
        if (_startSlider.Value > _endSlider.Value - minGap)
        {
            if (start) _endSlider.Value = Math.Min(_endSlider.Maximum, _startSlider.Value + minGap);
            else _startSlider.Value = Math.Max(0, _endSlider.Value - minGap);
        }
        _syncing = false;
        UpdateLabels();
    }

    private void Nudge(bool start, double delta)
    {
        var slider = start ? _startSlider : _endSlider;
        slider.Value = Math.Clamp(slider.Value + delta, slider.Minimum, slider.Maximum);
        SliderChanged(start);
    }

    private void UpdateLabels()
    {
        _startText.Text = Format(Start);
        _endText.Text = Format(End);
    }

    private static string Format(TimeSpan t) => $"{(int)t.TotalMinutes}:{t.Seconds:00}.{t.Milliseconds / 100}";

    private void KeepInsideSelection()
    {
        if (_saving || _duration <= TimeSpan.Zero) return;
        if (_media.Position < Start || _media.Position >= End)
        {
            _media.Position = Start;
        }
        _positionText.Text = $"{Format(_media.Position)} / {Format(End - Start)}";
    }

    private async Task SaveAsync()
    {
        if (_saving || _duration <= TimeSpan.Zero) return;
        _saving = true;
        _saveButton.IsEnabled = false;
        _media.Pause();
        _media.Stop();
        _media.Source = null;
        try
        {
            await Task.Delay(150);
            await VideoTrimExporter.TrimInPlaceAsync(_path, Start, End);
            Saved = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Localization.L("Trim"), MessageBoxButton.OK, MessageBoxImage.Error);
            _saveButton.IsEnabled = true;
            _saving = false;
        }
    }
}
