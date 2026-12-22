using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using static TaskbarClocks.NativeMethods;

namespace TaskbarClocks;

public partial class TaskbarClockWindow : Window
{
    private const double WidgetHeight = 40; // matches the native taskbar buttons

    private readonly IntPtr _taskbar;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _positionTimer;
    private bool _isLight;
    private bool _isHovered;
    private bool _closing;
    private double _contentWidth;

    // where the Windows "Widgets" (weather) button and the tray icons sit, so we don't cover them
    private Rect _widgetsButtonRect = Rect.Empty;
    private Rect _trayRect = Rect.Empty;
    private DateTime _lastLookup = DateTime.MinValue;
    private bool _lookupRunning;

    public TaskbarClockWindow(IntPtr taskbar)
    {
        _taskbar = taskbar;

        // warm up text services before we live inside explorer's taskbar,
        // otherwise the first context menu can hang (same trick FluentFlyout uses)
        try { _ = InputMethod.Current.HandwritingState; } catch (COMException) { }

        ShowActivated = false;
        InitializeComponent();

        _isLight = ClockStrip.IsTaskbarLight();
        ClocksPanel.Build(_isLight);

        _clockTimer = new DispatcherTimer { Interval = UntilNextSecond() };
        _clockTimer.Tick += (_, _) =>
        {
            _clockTimer.Interval = UntilNextSecond();
            UpdateClocks();
        };
        _clockTimer.Start();

        _positionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _positionTimer.Tick += (_, _) => Refresh();
        _positionTimer.Start();

        SettingsStore.Changed += OnSettingsChanged;

        Show();
    }

    private static TimeSpan UntilNextSecond() => TimeSpan.FromMilliseconds(1005 - DateTime.Now.Millisecond);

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
            ClocksPanel.Build(_isLight);
            Refresh();
        });
    }

    private void UpdateClocks()
    {
        ClocksPanel.Tick();

        // only move the window around when the text actually got wider or narrower
        Root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (Math.Abs(Root.DesiredSize.Width - _contentWidth) > 0.5)
            Dispatcher.BeginInvoke(Refresh, DispatcherPriority.Background);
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

    private void Root_RightClick(object sender, MouseButtonEventArgs e)
    {
        ((App)Application.Current).ShowMenu(Root);
        e.Handled = true;
    }

    // keeps us parented to the taskbar and sized/placed correctly
    private void Refresh()
    {
        if (_closing) return;

        bool light = ClockStrip.IsTaskbarLight();
        if (light != _isLight)
        {
            _isLight = light;
            ClocksPanel.ApplyTheme(light);
            AnimateBackground(_isHovered);
        }

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !IsWindow(_taskbar))
            return;

        if (GetParent(hwnd) != _taskbar)
        {
            SetParent(hwnd, _taskbar);
            if (GetParent(hwnd) != _taskbar)
            {
                // explorer can refuse for a bit right after it starts, keep trying
                ShowWindow(hwnd, SW_HIDE);
                return;
            }
        }

        if (ClocksPanel.Count == 0)
        {
            ShowWindow(hwnd, SW_HIDE);
            return;
        }

        double dpi = GetDpiForWindow(_taskbar) / 96.0;
        if (dpi <= 0) return;

        GetWindowRect(_taskbar, out RECT tb);
        int tbWidth = tb.Right - tb.Left;
        int tbHeight = tb.Bottom - tb.Top;

        Root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _contentWidth = Root.DesiredSize.Width;
        int width = (int)Math.Ceiling(_contentWidth * dpi);
        int height = (int)Math.Min(tbHeight, Math.Ceiling(WidgetHeight * dpi));

        int x = SettingsStore.Current.Position switch
        {
            WidgetPosition.Left => LeftEdge(tb, dpi),
            WidgetPosition.Center => (tbWidth - width) / 2,
            _ => RightEdge(tb, width, dpi),
        };
        x += (int)(SettingsStore.Current.ManualOffset * dpi);
        int y = (tbHeight - height) / 2;

        // SetWindowPos wants coordinates relative to the taskbar's client area
        var origin = new POINT { X = tb.Left, Y = tb.Top };
        ScreenToClient(_taskbar, ref origin);

        SetWindowPos(hwnd, HWND_TOP, origin.X + x, origin.Y + y, width, height,
            SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS | SWP_SHOWWINDOW);
    }

    private int LeftEdge(RECT tb, double dpi)
    {
        LookupTaskbarButtons();

        // sit right after the weather/widgets button if it's on the left
        if (_widgetsButtonRect != Rect.Empty && _widgetsButtonRect.Right < (tb.Left + tb.Right) / 2.0)
            return (int)(_widgetsButtonRect.Right - tb.Left) + 4;

        return (int)(12 * dpi);
    }

    private int RightEdge(RECT tb, int width, double dpi)
    {
        IntPtr tray = FindWindowEx(_taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (tray != IntPtr.Zero && GetWindowRect(tray, out RECT trayRect))
            return trayRect.Left - tb.Left - width - (int)(4 * dpi);

        // taskbars on other monitors have no tray window, so ask UI Automation where it starts
        LookupTaskbarButtons();
        if (_trayRect != Rect.Empty)
            return (int)(_trayRect.Left - tb.Left) - width - (int)(4 * dpi);

        return tb.Right - tb.Left - width - (int)(200 * dpi);
    }

    private void LookupTaskbarButtons()
    {
        // UI Automation is slow, so run it off the UI thread and only every so often
        if (_lookupRunning || DateTime.UtcNow - _lastLookup < TimeSpan.FromSeconds(10))
            return;

        _lookupRunning = true;
        _lastLookup = DateTime.UtcNow;

        Task.Run(() => (FindButton("WidgetsButton"), FindButton("SystemTrayIcon"))).ContinueWith(t =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                var (widgets, tray) = t.Result;
                bool changed = _widgetsButtonRect != widgets || _trayRect != tray;
                _widgetsButtonRect = widgets;
                _trayRect = tray;
                _lookupRunning = false;
                if (changed) Refresh();
            });
        });
    }

    private Rect FindButton(string automationId)
    {
        try
        {
            var el = AutomationElement.FromHandle(_taskbar)
                .FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));
            return el?.Current.BoundingRectangle ?? Rect.Empty;
        }
        catch { return Rect.Empty; }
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
