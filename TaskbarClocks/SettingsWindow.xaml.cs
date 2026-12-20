using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TaskbarClocks;

public partial class SettingsWindow : Window
{
    private readonly ObservableCollection<ClockEntry> _clocks;
    private bool _loading = true;

    public SettingsWindow()
    {
        InitializeComponent();

        var s = SettingsStore.Current;
        _clocks = new ObservableCollection<ClockEntry>(s.Clocks);
        ClocksList.ItemsSource = _clocks;
        CityList.ItemsSource = Cities.All;

        Use24HourBox.IsChecked = s.Use24Hour;
        DayOffsetBox.IsChecked = s.ShowDayOffset;
        PositionBox.SelectedIndex = (int)s.Position;
        OffsetSlider.Value = s.ManualOffset;
        OffsetText.Text = $"{s.ManualOffset} px";
        AutostartBox.IsChecked = Autostart.IsEnabled;

        _loading = false;
    }

    private void Autostart_Click(object sender, RoutedEventArgs e) => Autostart.Set(AutostartBox.IsChecked == true);

    private void Save()
    {
        if (_loading) return;
        SettingsStore.Current.Clocks = [.. _clocks];
        SettingsStore.Save();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string q = SearchBox.Text.Trim();
        CityList.ItemsSource = q.Length == 0
            ? Cities.All
            : Cities.All.Where(c => c.Display.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToArray();
    }

    private void AddSelectedCity()
    {
        if (CityList.SelectedItem is not City city) return;
        _clocks.Add(new ClockEntry { Label = city.Name, TimeZoneId = city.TimeZoneId });
        Save();
    }

    private void Add_Click(object sender, RoutedEventArgs e) => AddSelectedCity();

    private void CityList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => AddSelectedCity();

    private void MoveUp_Click(object sender, RoutedEventArgs e) => Move(sender, -1);

    private void MoveDown_Click(object sender, RoutedEventArgs e) => Move(sender, 1);

    private void Move(object sender, int delta)
    {
        if ((sender as FrameworkElement)?.Tag is not ClockEntry entry) return;
        int i = _clocks.IndexOf(entry);
        int j = i + delta;
        if (i < 0 || j < 0 || j >= _clocks.Count) return;
        _clocks.Move(i, j);
        Save();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not ClockEntry entry) return;
        _clocks.Remove(entry);
        Save();
    }

    private void Label_TextChanged(object sender, TextChangedEventArgs e) => Save();

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var s = SettingsStore.Current;
        s.Use24Hour = Use24HourBox.IsChecked == true;
        s.ShowDayOffset = DayOffsetBox.IsChecked == true;
        s.Position = (WidgetPosition)Math.Max(0, PositionBox.SelectedIndex);
        Save();
    }

    private void Offset_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        SettingsStore.Current.ManualOffset = (int)OffsetSlider.Value;
        OffsetText.Text = $"{SettingsStore.Current.ManualOffset} px";
        Save();
    }
}
