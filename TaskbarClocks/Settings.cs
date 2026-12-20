using System.IO;
using System.Text.Json;

namespace TaskbarClocks;

public enum WidgetPosition { Left, Center, Right }

public class ClockEntry
{
    public string Label { get; set; } = "";
    public string TimeZoneId { get; set; } = "";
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
