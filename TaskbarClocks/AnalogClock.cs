using System.Windows;
using System.Windows.Media;

namespace TaskbarClocks;

public class AnalogClock : FrameworkElement
{
    private DateTime _time;
    private bool _showSeconds;

    public static bool IsNight(DateTime time) => time.Hour < 6 || time.Hour >= 18;

    public void SetTime(DateTime time, bool showSeconds)
    {
        _time = time;
        _showSeconds = showSeconds;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);

        // the dial itself shows day or night in that city
        bool night = IsNight(_time);
        var face = new SolidColorBrush(night ? Color.FromRgb(32, 39, 66) : Color.FromRgb(245, 245, 245));
        var ink = new SolidColorBrush(night ? Color.FromRgb(235, 238, 250) : Color.FromRgb(30, 30, 30));
        var rim = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128));

        dc.DrawEllipse(face, new Pen(rim, 1), center, r - 0.5, r - 0.5);

        for (int i = 0; i < 12; i += 3)
            dc.DrawLine(new Pen(rim, 1), PointAt(center, i * 30, r - 3.5), PointAt(center, i * 30, r - 1.5));

        DrawHand(dc, center, (_time.Hour % 12 + _time.Minute / 60.0) * 30, r * 0.5, ink, 2);
        DrawHand(dc, center, (_time.Minute + _time.Second / 60.0) * 6, r * 0.74, ink, 1.5);
        if (_showSeconds)
            DrawHand(dc, center, _time.Second * 6, r * 0.8, SystemColors.AccentColorBrush, 1);

        dc.DrawEllipse(ink, null, center, 1.5, 1.5);
    }

    private static void DrawHand(DrawingContext dc, Point center, double degrees, double length, Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(pen, center, PointAt(center, degrees, length));
    }

    // 0 degrees points at 12 o'clock
    private static Point PointAt(Point center, double degrees, double length)
    {
        double rad = degrees * Math.PI / 180;
        return new Point(center.X + Math.Sin(rad) * length, center.Y - Math.Cos(rad) * length);
    }
}
