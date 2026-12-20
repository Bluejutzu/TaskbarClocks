using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace TaskbarClocks;

public enum WidgetPosition { Left, Center, Right }

public enum ClockStyle { Digital, Analog, Both }

public enum TextSize { Small, Normal, Large }

public class ClockEntry
{
    public string Label { get; set; } = "";
    public string TimeZoneId { get; set; } = "";

    [JsonIgnore]
    public ImageSource? Flag => Cities.FlagFor(this);
}

public class AppSettings
{
    public List<ClockEntry> Clocks { get; set; } =
    [
        new() { Label = "New York", TimeZoneId = "America/New_York" },
        new() { Label = "London", TimeZoneId = "Europe/London" },
        new() { Label = "Tokyo", TimeZoneId = "Asia/Tokyo" },
    ];

    public bool Use24Hour { get; set; } = true;
    public bool ShowDayOffset { get; set; } = true;
    public WidgetPosition Position { get; set; } = WidgetPosition.Right;
    public int ManualOffset { get; set; }
    public ClockStyle Style { get; set; } = ClockStyle.Digital;
    public TextSize TextSize { get; set; } = TextSize.Normal;
    public bool ShowSeconds { get; set; }
    public bool ShowLabels { get; set; } = true;
    public bool ShowDayNight { get; set; } = true;
    public bool ShowFlags { get; set; } = true;
    public bool ShowSeparators { get; set; } = true;
    public bool AccentTime { get; set; }
    // which taskbar to sit on: "" is the main one, "*" is all of them, otherwise a screen's device name
    public string Monitor { get; set; } = "";
}

// lives in the registry rather than settings.json, so the checkbox always shows what windows will really do
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TaskbarClocks";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) != null;
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        else
            key.DeleteValue(ValueName, false);
    }
}

public static class SettingsStore
{
    private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarClocks");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Current { get; private set; } = new();

    public static event Action? Changed;

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch
        {
            Current = new();
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch { }

        Changed?.Invoke();
    }
}
