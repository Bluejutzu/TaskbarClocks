using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TaskbarClocks;

// the row of clocks, shared by the taskbar widget and the preview in settings
public class ClockStrip : StackPanel
{
    private record ClockView(ClockEntry Entry, TextBlock Icon, TextBlock Label, TextBlock Time, TextBlock DayOffset, AnalogClock Face, TextBlock Tip);

    private readonly List<ClockView> _views = [];
    private bool _isLight;

    public ClockStrip()
    {
        Orientation = Orientation.Horizontal;
    }

    public int Count => _views.Count;

    public static bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    public void Build(bool light)
    {
        _isLight = light;
        Children.Clear();
        _views.Clear();

        var settings = SettingsStore.Current;
        bool showFace = settings.Style != ClockStyle.Digital;
        bool showTime = settings.Style != ClockStyle.Analog;

        var (labelSize, timeSize, faceSize) = settings.TextSize switch
        {
            TextSize.Small => (10.0, 12.0, 26.0),
            TextSize.Large => (12.0, 15.0, 32.0),
            _ => (11.0, 13.0, 30.0),
        };

        foreach (var entry in settings.Clocks)
        {
            if (_views.Count > 0 && settings.ShowSeparators)
            {
                Children.Add(new Rectangle
                {
                    Width = 1,
                    Height = 22,
                    Margin = new Thickness(2, 0, 2, 0),
                    Opacity = 0.18,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            var icon = new TextBlock
            {
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = labelSize - 2,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var label = new TextBlock { FontSize = labelSize, Opacity = 0.75 };
            var time = new TextBlock { FontSize = timeSize, FontWeight = FontWeights.SemiBold };
            var dayOffset = new TextBlock { FontSize = 9, Opacity = 0.7, Margin = new Thickness(2, 1, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            var face = new AnalogClock { Width = faceSize, Height = faceSize, VerticalAlignment = VerticalAlignment.Center };
            var tip = new TextBlock();

            var alignment = showFace ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = alignment };
            var timeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = alignment };

            // flag and sun/moon go beside the city name, or beside the time if names are off
            bool onLabelRow = settings.ShowLabels || !showTime;
            var lead = onLabelRow ? labelRow : timeRow;

            if (settings.ShowFlags && entry.Flag is { } flag)
            {
                var image = new Image { Source = flag, Height = labelSize - 1, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                lead.Children.Add(image);
            }
            if (settings.ShowLabels)
                labelRow.Children.Add(label);
            if (settings.ShowDayNight)
            {
                icon.Margin = settings.ShowLabels ? new Thickness(3, 0, 0, 0) : new Thickness(0, 0, 3, 0);
                lead.Children.Add(icon);
            }
            if (showTime)
                timeRow.Children.Add(time);
            (showTime ? timeRow : labelRow).Children.Add(dayOffset);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (labelRow.Children.Count > 0) text.Children.Add(labelRow);
            if (timeRow.Children.Count > 0) text.Children.Add(timeRow);

            var item = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent,
                ToolTip = new ToolTip { Content = tip },
            };
            if (showFace)
            {
                item.Children.Add(face);
                text.Margin = new Thickness(5, 0, 0, 0);
            }
            item.Children.Add(text);

            Children.Add(item);
            _views.Add(new ClockView(entry, icon, label, time, dayOffset, face, tip));
        }

        ApplyTheme(light);
        Tick();
    }

    public void ApplyTheme(bool light)
    {
        _isLight = light;
        var foreground = light ? Brushes.Black : Brushes.White;
        SetValue(TextElement.ForegroundProperty, foreground);

        foreach (var r in Children.OfType<Rectangle>())
            r.Fill = foreground;

        var accent = _isLight ? SystemColors.AccentColorDark1Brush : SystemColors.AccentColorLight2Brush;
        foreach (var v in _views)
            v.Time.Foreground = SettingsStore.Current.AccentTime ? accent : foreground;

        foreach (var v in _views)
            v.Icon.Foreground = v.Label.Foreground = v.DayOffset.Foreground = foreground;
    }

    public void Tick()
    {
        var settings = SettingsStore.Current;
        var utcNow = DateTime.UtcNow;
        var localNow = DateTime.Now;

        string format = (settings.Use24Hour, settings.ShowSeconds) switch
        {
            (true, false) => "HH:mm",
            (true, true) => "HH:mm:ss",
            (false, false) => "h:mm tt",
            (false, true) => "h:mm:ss tt",
        };

        foreach (var v in _views)
        {
            var tz = Cities.FindZone(v.Entry.TimeZoneId);
            string label = string.IsNullOrWhiteSpace(v.Entry.Label) ? v.Entry.TimeZoneId : v.Entry.Label;
            v.Label.Text = label;

            if (tz == null)
            {
                v.Time.Text = "--:--";
                v.DayOffset.Text = "";
                v.Icon.Text = "";
                v.Tip.Text = $"Unknown time zone: {v.Entry.TimeZoneId}";
                continue;
            }

            var cityNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
            int days = (cityNow.Date - localNow.Date).Days;

            v.Time.Text = cityNow.ToString(format);
            v.DayOffset.Text = settings.ShowDayOffset && days != 0 ? (days > 0 ? $"+{days}" : $"{days}") : "";
            v.Icon.Text = AnalogClock.IsNight(cityNow) ? "\uE708" : "\uE706"; // moon or sun
            v.Face.SetTime(cityNow, settings.ShowSeconds);

            var offset = tz.GetUtcOffset(utcNow);
            var diff = offset - TimeZoneInfo.Local.GetUtcOffset(utcNow);
            v.Tip.Text = $"{label} · {cityNow:dddd, d MMMM}\nUTC{FormatOffset(offset)} · {DescribeDiff(diff)}";
        }
    }

    private static string FormatOffset(TimeSpan offset)
    {
        string sign = offset < TimeSpan.Zero ? "-" : "+";
        return $"{sign}{Math.Abs(offset.Hours):00}:{Math.Abs(offset.Minutes):00}";
    }

    internal static string DescribeDiff(TimeSpan diff)
    {
        if (diff == TimeSpan.Zero) return "same time as you";

        var abs = diff.Duration();
        string amount = abs.Minutes == 0 ? $"{(int)abs.TotalHours}h" : $"{(int)abs.TotalHours}h {abs.Minutes}m";
        return diff > TimeSpan.Zero ? $"{amount} ahead" : $"{amount} behind";
    }
}
