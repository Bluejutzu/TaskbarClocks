using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;

namespace TaskbarClocks;

// one city card in settings, painted with the sky it has right now
public class ClockTile(ClockEntry entry, Action onRenamed) : INotifyPropertyChanged
{
    // the sky through a day: hour, top color, bottom color. colors blend between these, so there's no hard switch
    private static readonly (double Hour, Color Top, Color Bottom)[] SkyKeys =
    [
        (0, Hex("#0D1330"), Hex("#1D2856")),
        (4.5, Hex("#0F1636"), Hex("#232F62")),
        (6, Hex("#3B3C72"), Hex("#C47A66")),
        (7.5, Hex("#3A72B6"), Hex("#6FA2D4")),
        (12, Hex("#2667B4"), Hex("#5592D0")),
        (16.5, Hex("#2F69AC"), Hex("#6496C8")),
        (18.5, Hex("#45346E"), Hex("#C86F55")),
        (20, Hex("#171E44"), Hex("#2A3668")),
        (24, Hex("#0D1330"), Hex("#1D2856")),
    ];

    public event PropertyChangedEventHandler? PropertyChanged;

    public ClockEntry Entry { get; } = entry;

    public ImageSource? Flag => Entry.Flag;

    public string Label
    {
        get => Entry.Label;
        set
        {
            if (Entry.Label == value) return;
            Entry.Label = value;
            Notify();
            onRenamed();
        }
    }

    public string Time { get; private set; } = "";
    public string Detail { get; private set; } = "";
    public string SkyGlyph { get; private set; } = "";
    public Brush Background { get; private set; } = Brushes.Gray;

    private int _skyMinute = -1;

    public void Tick()
    {
        var tz = Cities.FindZone(Entry.TimeZoneId);
        if (tz == null)
        {
            Set("--:--", "Unknown time zone", "");
            return;
        }

        var settings = SettingsStore.Current;
        var utcNow = DateTime.UtcNow;
        var cityNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);

        string format = settings.Use24Hour ? (settings.ShowSeconds ? "HH:mm:ss" : "HH:mm") : (settings.ShowSeconds ? "h:mm:ss tt" : "h:mm tt");
        string day = (cityNow.Date - DateTime.Now.Date).Days switch
        {
            0 => "Today",
            1 => "Tomorrow",
            -1 => "Yesterday",
            int d => d > 0 ? $"{d} days ahead" : $"{-d} days behind",
        };
        var diff = tz.GetUtcOffset(utcNow) - TimeZoneInfo.Local.GetUtcOffset(utcNow);

        Set(cityNow.ToString(format), $"{day}, {ClockStrip.DescribeDiff(diff)}", AnalogClock.IsNight(cityNow) ? "\uE708" : "\uE706");

        // the sky moves slowly, so repaint it once a minute
        int minute = cityNow.Hour * 60 + cityNow.Minute;
        if (minute != _skyMinute)
        {
            _skyMinute = minute;
            Background = SkyAt(minute / 60.0);
            Notify(nameof(Background));
        }
    }

    private static Brush SkyAt(double hour)
    {
        int i = 0;
        while (i < SkyKeys.Length - 2 && hour >= SkyKeys[i + 1].Hour) i++;
        var (h0, top0, bottom0) = SkyKeys[i];
        var (h1, top1, bottom1) = SkyKeys[i + 1];
        double t = Math.Clamp((hour - h0) / (h1 - h0), 0, 1);

        var brush = new LinearGradientBrush(Blend(top0, top1, t), Blend(bottom0, bottom1, t), new Point(0, 0), new Point(0.35, 1));
        brush.Freeze();
        return brush;
    }

    private static Color Blend(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));

    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private void Set(string time, string detail, string glyph)
    {
        if (Time != time) { Time = time; Notify(nameof(Time)); }
        if (Detail != detail) { Detail = detail; Notify(nameof(Detail)); }
        if (SkyGlyph != glyph) { SkyGlyph = glyph; Notify(nameof(SkyGlyph)); }
    }

    private void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
