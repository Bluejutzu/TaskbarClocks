using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace TaskbarClocks;

public partial class SettingsWindow : Window
{
    private readonly ObservableCollection<ClockTile> _tiles;
    private readonly DispatcherTimer _timer;
    private bool _loading = true;

    public SettingsWindow()
    {
        InitializeComponent();

        var s = SettingsStore.Current;
        _tiles = new ObservableCollection<ClockTile>(s.Clocks.Select(MakeTile));
        Tiles.ItemsSource = _tiles;
        CityList.ItemsSource = Cities.All;

        Use24HourBox.IsChecked = s.Use24Hour;
        DayOffsetBox.IsChecked = s.ShowDayOffset;
        SecondsBox.IsChecked = s.ShowSeconds;
        LabelsBox.IsChecked = s.ShowLabels;
        FlagsBox.IsChecked = s.ShowFlags;
        DayNightBox.IsChecked = s.ShowDayNight;
        SeparatorsBox.IsChecked = s.ShowSeparators;
        AccentBox.IsChecked = s.AccentTime;
        AutostartBox.IsChecked = Autostart.IsEnabled;
        StyleBox.SelectedIndex = (int)s.Style;
        SizeBox.SelectedIndex = (int)s.TextSize;
        PositionBox.SelectedIndex = (int)s.Position;
        LoadMonitors();
        Nav.SelectedIndex = 0;
        ShowNoClocks();
        _tiles.CollectionChanged += (_, _) => ShowNoClocks();
        OffsetSlider.Value = s.ManualOffset;
        OffsetText.Text = $"{s.ManualOffset} px";

        BuildPreview();
        SettingsStore.Changed += BuildPreview;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        Tick();

        _loading = false;
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        SettingsStore.Changed -= BuildPreview;
        base.OnClosed(e);
    }

    private ClockTile MakeTile(ClockEntry entry) => new(entry, Save);

    private void Tick()
    {
        foreach (var tile in _tiles)
            tile.Tick();
        Preview.Tick();
    }

    private void BuildPreview()
    {
        bool light = ClockStrip.IsTaskbarLight();
        PreviewBar.Background = new SolidColorBrush(light ? Color.FromRgb(238, 238, 238) : Color.FromRgb(28, 28, 28));
        foreach (var icon in MockIcons.Children.OfType<Border>())
            icon.Background = light ? Brushes.Black : Brushes.White;

        var position = SettingsStore.Current.Position;
        Preview.HorizontalAlignment = position switch
        {
            WidgetPosition.Left => HorizontalAlignment.Left,
            WidgetPosition.Center => HorizontalAlignment.Center,
            _ => HorizontalAlignment.Right,
        };
        MockIcons.Visibility = position == WidgetPosition.Center ? Visibility.Hidden : Visibility.Visible;
        Preview.Build(light);

        // the list shows each city's time, so redo it when 12/24 hour changes
        CityList.Items.Refresh();
    }

    private void ShowNoClocks() => NoClocks.Visibility = _tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void Nav_Changed(object sender, SelectionChangedEventArgs e)
    {
        string[] titles = ["Clocks", "Appearance", "Taskbar"];
        UIElement[] pages = [ClocksPage, AppearancePage, TaskbarPage];
        int index = Math.Max(0, Nav.SelectedIndex);

        PageTitle.Text = titles[index];
        for (int i = 0; i < pages.Length; i++)
            pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;

        // the city cards already show the times, so the taskbar preview is only for the other pages
        PreviewCard.Visibility = index == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private record MonitorOption(string Name, string Value);

    private void LoadMonitors()
    {
        List<MonitorOption> options = [new("Main taskbar", ""), new("All taskbars", "*")];

        foreach (var screen in Forms.Screen.AllScreens.Where(x => !x.Primary))
        {
            string number = screen.DeviceName.Replace(@"\\.\DISPLAY", "");
            options.Add(new($"Display {number} ({screen.Bounds.Width}×{screen.Bounds.Height})", screen.DeviceName));
        }

        MonitorBox.ItemsSource = options;
        // a saved monitor that is unplugged right now shows as main
        MonitorBox.SelectedIndex = Math.Max(0, options.FindIndex(o => o.Value == SettingsStore.Current.Monitor));
    }

    private void Monitor_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MonitorBox.SelectedItem is not MonitorOption option) return;
        SettingsStore.Current.Monitor = option.Value;
        Save();
    }

    private void Autostart_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loading) Autostart.Set(AutostartBox.IsChecked == true);
    }

    private void Save()
    {
        if (_loading) return;
        SettingsStore.Current.Clocks = [.. _tiles.Select(t => t.Entry)];
        SettingsStore.Save();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string q = SearchBox.Text.Trim();
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var results = q.Length == 0
            ? Cities.All
            : Cities.All.Concat(Cities.Zones).Where(c => c.Display.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        CityList.ItemsSource = results;
        NoResults.Visibility = results.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddCity(City city)
    {
        // time zone entries read like "(UTC+01:00) Amsterdam, Berlin, ...", so keep just the first place
        string label = city.Country.Length == 0 ? city.Name.Split(") ")[^1].Split(',')[0] : city.Name;
        var tile = MakeTile(new ClockEntry { Label = label, TimeZoneId = city.TimeZoneId });
        tile.Tick();
        _tiles.Add(tile);
        Save();
    }

    private void AddCity_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is City city) AddCity(city);
    }

    private void CityList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (CityList.SelectedItem is City city) AddCity(city);
    }

    private void CityList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && CityList.SelectedItem is City city) AddCity(city);
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e) => Move(sender, -1);

    private void MoveDown_Click(object sender, RoutedEventArgs e) => Move(sender, 1);

    private void Move(object sender, int delta)
    {
        if ((sender as FrameworkElement)?.Tag is not ClockTile tile) return;
        int i = _tiles.IndexOf(tile);
        int j = i + delta;
        if (i < 0 || j < 0 || j >= _tiles.Count) return;
        _tiles.Move(i, j);
        Save();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not ClockTile tile) return;
        _tiles.Remove(tile);
        Save();
    }

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var s = SettingsStore.Current;
        s.Use24Hour = Use24HourBox.IsChecked == true;
        s.ShowDayOffset = DayOffsetBox.IsChecked == true;
        s.ShowSeconds = SecondsBox.IsChecked == true;
        s.ShowLabels = LabelsBox.IsChecked == true;
        s.ShowFlags = FlagsBox.IsChecked == true;
        s.ShowDayNight = DayNightBox.IsChecked == true;
        s.ShowSeparators = SeparatorsBox.IsChecked == true;
        s.AccentTime = AccentBox.IsChecked == true;
        s.Style = (ClockStyle)Math.Max(0, StyleBox.SelectedIndex);
        s.TextSize = (TextSize)Math.Max(0, SizeBox.SelectedIndex);
        s.Position = (WidgetPosition)Math.Max(0, PositionBox.SelectedIndex);
        Save();
        Tick();
    }

    private void Offset_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        SettingsStore.Current.ManualOffset = (int)OffsetSlider.Value;
        OffsetText.Text = $"{SettingsStore.Current.ManualOffset} px";
        Save();
    }
}
