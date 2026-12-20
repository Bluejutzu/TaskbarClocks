using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using static TaskbarClocks.NativeMethods;

namespace TaskbarClocks;

public partial class TaskbarClockWindow : Window
{
    private record ClockView(ClockEntry Entry, TextBlock Label, TextBlock Time, TextBlock DayOffset, TextBlock Tip);

    private const double WidgetHeight = 40; // matches the native taskbar buttons

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _positionTimer;
    private readonly List<ClockView> _views = [];
    private bool _isLight;
    private bool _isHovered;
    private bool _closing;

    // where the Windows "Widgets" (weather) button sits, so we don't cover it when docked left
    private Rect _widgetsButtonRect = Rect.Empty;
    private DateTime _lastWidgetsLookup = DateTime.MinValue;
    private bool _widgetsLookupRunning;

    public TaskbarClockWindow()
    {
        // warm up text services before we live inside explorer's taskbar,
        // otherwise the first context menu can hang (same trick FluentFlyout uses)
        try { _ = InputMethod.Current.HandwritingState; } catch (COMException) { }

        ShowActivated = false;
        InitializeComponent();

        _isLight = IsTaskbarLight();
        BuildClocks();

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateClocks();
        _clockTimer.Start();

        _positionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _positionTimer.Tick += (_, _) => Refresh();
        _positionTimer.Start();

        SettingsStore.Changed += OnSettingsChanged;

        Show();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = (HwndSource)PresentationSource.FromVisual(this);
        source.AddHook(WndProc);

        IntPtr hwnd = source.Handle;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
        int style = GetWindowLong(hwnd, GWL_STYLE);
        SetWindowLong(hwnd, GWL_STYLE, (style & ~WS_POPUP) | WS_CHILD);

        Dispatcher.BeginInvoke(Refresh, DispatcherPriority.Loaded);
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // these can freeze the whole taskbar when a child window from another process answers them
        switch (msg)
        {
            case 0x003D: // WM_GETOBJECT
            case 0x0018: // WM_SHOWWINDOW
            case 0x0046: // WM_WINDOWPOSCHANGING
            case 0x0083: // WM_NCCALCSIZE
            case 0x0281: // WM_IME_SETCONTEXT
            case 0x0282: // WM_IME_NOTIFY
                handled = true;
                break;
        }
        return IntPtr.Zero;
    }

    private void OnSettingsChanged()
    {
        Dispatcher.BeginInvoke(() =>
        {
            BuildClocks();
            Refresh();
        });
    }

    private void BuildClocks()
    {
        ClocksPanel.Children.Clear();
        _views.Clear();

        var clocks = SettingsStore.Current.Clocks;
        for (int i = 0; i < clocks.Count; i++)
        {
            if (i > 0)
            {
                ClocksPanel.Children.Add(new Rectangle
                {
                    Width = 1,
                    Height = 22,
                    Margin = new Thickness(2, 0, 2, 0),
                    Fill = Foreground,
                    Opacity = 0.18,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            var label = new TextBlock { FontSize = 11, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center };
            var time = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold };
            var dayOffset = new TextBlock { FontSize = 9, Opacity = 0.7, Margin = new Thickness(2, 1, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            var tip = new TextBlock();

            var timeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            timeRow.Children.Add(time);
            timeRow.Children.Add(dayOffset);

            var item = new StackPanel
            {
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = new ToolTip { Content = tip },
            };
            item.Children.Add(label);
            item.Children.Add(timeRow);

            ClocksPanel.Children.Add(item);
            _views.Add(new ClockView(clocks[i], label, time, dayOffset, tip));
        }

        ApplyTheme();
        UpdateClocks();
    }

    private void UpdateClocks()
    {
        var settings = SettingsStore.Current;
        var utcNow = DateTime.UtcNow;
        var localNow = DateTime.Now;
        bool sizeMayChange = false;

        foreach (var v in _views)
        {
            var tz = Cities.FindZone(v.Entry.TimeZoneId);
            string label = string.IsNullOrWhiteSpace(v.Entry.Label) ? v.Entry.TimeZoneId : v.Entry.Label;

            if (tz == null)
            {
                SetText(v.Label, label, ref sizeMayChange);
                SetText(v.Time, "--:--", ref sizeMayChange);
                SetText(v.DayOffset, "", ref sizeMayChange);
                v.Tip.Text = $"Unknown time zone: {v.Entry.TimeZoneId}";
                continue;
            }

            var cityNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
            int days = (cityNow.Date - localNow.Date).Days;

            SetText(v.Label, label, ref sizeMayChange);
            SetText(v.Time, cityNow.ToString(settings.Use24Hour ? "HH:mm" : "h:mm tt"), ref sizeMayChange);
            SetText(v.DayOffset, settings.ShowDayOffset && days != 0 ? (days > 0 ? $"+{days}" : $"{days}") : "", ref sizeMayChange);

            var offset = tz.GetUtcOffset(utcNow);
            var diff = offset - TimeZoneInfo.Local.GetUtcOffset(utcNow);
            v.Tip.Text = $"{label} · {cityNow:dddd, d MMMM}\nUTC{FormatOffset(offset)} · {DescribeDiff(diff)}";
        }

        if (sizeMayChange)
            Dispatcher.BeginInvoke(Refresh, DispatcherPriority.Background);
    }

    private static void SetText(TextBlock tb, string text, ref bool changed)
    {
        if (tb.Text == text) return;
        tb.Text = text;
        changed = true;
    }

    private static string FormatOffset(TimeSpan offset)
    {
        string sign = offset < TimeSpan.Zero ? "-" : "+";
        return $"{sign}{Math.Abs(offset.Hours):00}:{Math.Abs(offset.Minutes):00}";
    }

    private static string DescribeDiff(TimeSpan diff)
    {
        if (diff == TimeSpan.Zero) return "same time as you";

        var abs = diff.Duration();
        string amount = abs.Minutes == 0 ? $"{(int)abs.TotalHours}h" : $"{(int)abs.TotalHours}h {abs.Minutes}m";
        return diff > TimeSpan.Zero ? $"{amount} ahead" : $"{amount} behind";
    }

    private static bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    private void ApplyTheme()
    {
        Foreground = _isLight ? Brushes.Black : Brushes.White;
        foreach (var r in ClocksPanel.Children.OfType<Rectangle>())
            r.Fill = Foreground;
        AnimateBackground(_isHovered);
    }

    private void Root_MouseEnter(object sender, MouseEventArgs e)
    {
        _isHovered = true;
        AnimateBackground(true);
    }

    private void Root_MouseLeave(object sender, MouseEventArgs e)
    {
        _isHovered = false;
        AnimateBackground(false);
    }

    private void AnimateBackground(bool hovered)
    {
        Color target = !hovered
            ? Color.FromArgb(1, 0, 0, 0)
            : _isLight ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(22, 255, 255, 255);

        RootBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation
        {
            To = target,
            Duration = TimeSpan.FromMilliseconds(150),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => ((App)Application.Current).OpenSettings();

    private void Exit_Click(object sender, RoutedEventArgs e) => ((App)Application.Current).ExitApp();

    // keeps us parented to the taskbar and sized/placed correctly
    private void Refresh()
    {
        if (_closing) return;

        bool light = IsTaskbarLight();
        if (light != _isLight)
        {
            _isLight = light;
            ApplyTheme();
        }

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        if (hwnd == IntPtr.Zero || taskbar == IntPtr.Zero || !IsWindow(taskbar))
            return;

        if (GetParent(hwnd) != taskbar)
        {
            SetParent(hwnd, taskbar);
            if (GetParent(hwnd) != taskbar)
            {
                // explorer can refuse for a bit right after it starts, keep trying
                ShowWindow(hwnd, SW_HIDE);
                return;
            }
        }

        if (_views.Count == 0)
        {
            ShowWindow(hwnd, SW_HIDE);
            return;
        }

        double dpi = GetDpiForWindow(taskbar) / 96.0;
        if (dpi <= 0) return;

        GetWindowRect(taskbar, out RECT tb);
        int tbWidth = tb.Right - tb.Left;
        int tbHeight = tb.Bottom - tb.Top;

        Root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        int width = (int)Math.Ceiling(Root.DesiredSize.Width * dpi);
        int height = (int)Math.Min(tbHeight, Math.Ceiling(WidgetHeight * dpi));

        int x = SettingsStore.Current.Position switch
        {
            WidgetPosition.Left => LeftEdge(taskbar, tb, dpi),
            WidgetPosition.Center => (tbWidth - width) / 2,
            _ => RightEdge(taskbar, tb, width, dpi),
        };
        x += (int)(SettingsStore.Current.ManualOffset * dpi);
        int y = (tbHeight - height) / 2;

        // SetWindowPos wants coordinates relative to the taskbar's client area
        var origin = new POINT { X = tb.Left, Y = tb.Top };
        ScreenToClient(taskbar, ref origin);

        SetWindowPos(hwnd, HWND_TOP, origin.X + x, origin.Y + y, width, height,
            SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);
    }

    private int LeftEdge(IntPtr taskbar, RECT tb, double dpi)
    {
        LookupWidgetsButton(taskbar);

        // sit right after the weather/widgets button if it's on the left
        if (_widgetsButtonRect != Rect.Empty && _widgetsButtonRect.Right < (tb.Left + tb.Right) / 2.0)
            return (int)(_widgetsButtonRect.Right - tb.Left) + 4;

        return (int)(12 * dpi);
    }

    private static int RightEdge(IntPtr taskbar, RECT tb, int width, double dpi)
    {
        IntPtr tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (tray != IntPtr.Zero && GetWindowRect(tray, out RECT trayRect))
            return trayRect.Left - tb.Left - width - (int)(4 * dpi);

        return tb.Right - tb.Left - width - (int)(200 * dpi);
    }

    private void LookupWidgetsButton(IntPtr taskbar)
    {
        // UI Automation is slow, so run it off the UI thread and only every so often
        if (_widgetsLookupRunning || DateTime.UtcNow - _lastWidgetsLookup < TimeSpan.FromSeconds(10))
            return;

        _widgetsLookupRunning = true;
        _lastWidgetsLookup = DateTime.UtcNow;

        Task.Run(() =>
        {
            try
            {
                var el = AutomationElement.FromHandle(taskbar)
                    .FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "WidgetsButton"));
                return el?.Current.BoundingRectangle ?? Rect.Empty;
            }
            catch { return Rect.Empty; }
        }).ContinueWith(t =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                bool changed = _widgetsButtonRect != t.Result;
                _widgetsButtonRect = t.Result;
                _widgetsLookupRunning = false;
                if (changed) Refresh();
            });
        });
    }

    protected override void OnClosed(EventArgs e)
    {
        _closing = true;
        _clockTimer.Stop();
        _positionTimer.Stop();
        SettingsStore.Changed -= OnSettingsChanged;
        base.OnClosed(e);
    }
}
