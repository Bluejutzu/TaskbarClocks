using System.Windows;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace TaskbarClocks;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private TaskbarClockWindow? _widget;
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
        CreateWidget();
    }

    private void CreateWidget()
    {
        _widget = new TaskbarClockWindow();
        _widget.Closed += (_, _) =>
        {
            // explorer restarting takes our window down with the taskbar, so bring it back
            if (_exiting) return;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (!_exiting) CreateWidget();
            };
            timer.Start();
        };
    }

    private void SetupTrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "Taskbar Clocks",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) OpenSettings();
        };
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
        _widget?.Close();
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
