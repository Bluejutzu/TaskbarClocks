using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace TaskbarClocks;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private readonly Dictionary<IntPtr, TaskbarClockWindow> _widgets = []; // one per taskbar
    private DispatcherTimer? _syncTimer;
    private SettingsWindow? _settingsWindow;
    private Forms.NotifyIcon? _trayIcon;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(true, "TaskbarClocks.SingleInstance", out bool isNew);
        var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, "TaskbarClocks.ShowSettings");
        if (!isNew)
        {
            // already running, so launching again just opens its settings
            showSettings.Set();
            Shutdown();
            return;
        }

        new Thread(() =>
        {
            while (showSettings.WaitOne())
                Dispatcher.BeginInvoke(OpenSettings);
        }) { IsBackground = true }.Start();

        SettingsStore.Load();
        SetupTrayIcon();
        SyncWidgets();

        // picks up monitors being plugged in, and explorer restarting (which takes our windows down with it)
        _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _syncTimer.Tick += (_, _) => SyncWidgets();
        _syncTimer.Start();
        SettingsStore.Changed += () => Dispatcher.BeginInvoke(SyncWidgets);
    }

    private void SyncWidgets()
    {
        if (_exiting) return;
        var wanted = Taskbars.Selected(SettingsStore.Current.Monitor);

        foreach (var taskbar in _widgets.Keys.Except(wanted).ToList())
        {
            var old = _widgets[taskbar];
            _widgets.Remove(taskbar);
            old.Close();
        }

        foreach (var taskbar in wanted)
        {
            if (_widgets.ContainsKey(taskbar)) continue;

            var widget = new TaskbarClockWindow(taskbar);
            widget.Closed += (_, _) =>
            {
                if (_widgets.GetValueOrDefault(taskbar) == widget)
                    _widgets.Remove(taskbar);
            };
            _widgets[taskbar] = widget;
        }
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "Taskbar Clocks",
            Visible = true,
        };
        _trayIcon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) OpenSettings();
            else if (e.Button == Forms.MouseButtons.Right) ShowMenu(null);
        };
    }

    // same menu for the widget and the tray icon, using the built-in Windows 11 look for the current theme
    public void ShowMenu(UIElement? target)
    {
        string theme = ClockStrip.IsTaskbarLight() ? "Light" : "Dark";
        var fluent = new ResourceDictionary { Source = new Uri($"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.{theme}.xaml") };

        var menu = new ContextMenu
        {
            PlacementTarget = target,
            Placement = PlacementMode.MousePoint,
        };
        menu.Resources.MergedDictionaries.Add(fluent);
        if (fluent[typeof(ContextMenu)] is Style menuStyle)
            menu.Style = menuStyle;

        MenuItem Item(string text, string glyph, Action action)
        {
            var item = new MenuItem
            {
                Header = text,
                Icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 14 },
            };
            item.Click += (_, _) => action();
            return item;
        }

        menu.Items.Add(Item("Settings", "\uE713", OpenSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Exit", "\uE7E8", ExitApp));
        menu.IsOpen = true;
    }

    public void OpenSettings()
    {
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow();
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }

        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    public void ExitApp()
    {
        _exiting = true;
        _syncTimer?.Stop();
        foreach (var widget in _widgets.Values.ToList())
            widget.Close();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static Drawing.Icon CreateTrayIcon()
    {
        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var face = new Drawing.SolidBrush(Drawing.Color.FromArgb(76, 194, 255));
            using var hand = new Drawing.Pen(Drawing.Color.FromArgb(20, 20, 20), 3f)
            {
                StartCap = Drawing.Drawing2D.LineCap.Round,
                EndCap = Drawing.Drawing2D.LineCap.Round,
            };
            g.FillEllipse(face, 2, 2, 28, 28);
            g.DrawLine(hand, 16, 16, 16, 8);
            g.DrawLine(hand, 16, 16, 22, 19);
        }

        IntPtr hIcon = bmp.GetHicon();
        var icon = (Drawing.Icon)Drawing.Icon.FromHandle(hIcon).Clone();
        NativeMethods.DestroyIcon(hIcon);
        return icon;
    }
}
