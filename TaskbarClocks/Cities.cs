using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TaskbarClocks;

public record City(string Name, string Country, string TimeZoneId)
{
    public string Display => Country.Length == 0 ? Name : $"{Name}, {Country}";
    public ImageSource? Flag => Cities.FlagOf(Country);

    public string LocalTime => Cities.FindZone(TimeZoneId) is { } tz
        ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString(SettingsStore.Current.Use24Hour ? "HH:mm" : "h:mm tt")
        : "";
}

public static class Cities
{
    public static readonly City[] All =
    [
        new("Abu Dhabi", "United Arab Emirates", "Asia/Dubai"),
        new("Accra", "Ghana", "Africa/Accra"),
        new("Addis Ababa", "Ethiopia", "Africa/Addis_Ababa"),
        new("Adelaide", "Australia", "Australia/Adelaide"),
        new("Algiers", "Algeria", "Africa/Algiers"),
        new("Almaty", "Kazakhstan", "Asia/Almaty"),
        new("Amsterdam", "Netherlands", "Europe/Amsterdam"),
        new("Anchorage", "United States", "America/Anchorage"),
        new("Ankara", "Turkey", "Europe/Istanbul"),
        new("Athens", "Greece", "Europe/Athens"),
        new("Atlanta", "United States", "America/New_York"),
        new("Auckland", "New Zealand", "Pacific/Auckland"),
        new("Austin", "United States", "America/Chicago"),
        new("Baghdad", "Iraq", "Asia/Baghdad"),
        new("Bangkok", "Thailand", "Asia/Bangkok"),
        new("Barcelona", "Spain", "Europe/Madrid"),
        new("Beijing", "China", "Asia/Shanghai"),
        new("Beirut", "Lebanon", "Asia/Beirut"),
        new("Belgrade", "Serbia", "Europe/Belgrade"),
        new("Bengaluru", "India", "Asia/Kolkata"),
        new("Berlin", "Germany", "Europe/Berlin"),
        new("Bogotá", "Colombia", "America/Bogota"),
        new("Boston", "United States", "America/New_York"),
        new("Brisbane", "Australia", "Australia/Brisbane"),
        new("Brussels", "Belgium", "Europe/Brussels"),
        new("Bucharest", "Romania", "Europe/Bucharest"),
        new("Budapest", "Hungary", "Europe/Budapest"),
        new("Buenos Aires", "Argentina", "America/Argentina/Buenos_Aires"),
        new("Cairo", "Egypt", "Africa/Cairo"),
        new("Calgary", "Canada", "America/Edmonton"),
        new("Cape Town", "South Africa", "Africa/Johannesburg"),
        new("Caracas", "Venezuela", "America/Caracas"),
        new("Casablanca", "Morocco", "Africa/Casablanca"),
        new("Chicago", "United States", "America/Chicago"),
        new("Copenhagen", "Denmark", "Europe/Copenhagen"),
        new("Dallas", "United States", "America/Chicago"),
        new("Delhi", "India", "Asia/Kolkata"),
        new("Denver", "United States", "America/Denver"),
        new("Dhaka", "Bangladesh", "Asia/Dhaka"),
        new("Doha", "Qatar", "Asia/Qatar"),
        new("Dubai", "United Arab Emirates", "Asia/Dubai"),
        new("Dublin", "Ireland", "Europe/Dublin"),
        new("Edinburgh", "United Kingdom", "Europe/London"),
        new("Frankfurt", "Germany", "Europe/Berlin"),
        new("Geneva", "Switzerland", "Europe/Zurich"),
        new("Hamburg", "Germany", "Europe/Berlin"),
        new("Hanoi", "Vietnam", "Asia/Ho_Chi_Minh"),
        new("Havana", "Cuba", "America/Havana"),
        new("Helsinki", "Finland", "Europe/Helsinki"),
        new("Ho Chi Minh City", "Vietnam", "Asia/Ho_Chi_Minh"),
        new("Hong Kong", "China", "Asia/Hong_Kong"),
        new("Honolulu", "United States", "Pacific/Honolulu"),
        new("Houston", "United States", "America/Chicago"),
        new("Istanbul", "Turkey", "Europe/Istanbul"),
        new("Jakarta", "Indonesia", "Asia/Jakarta"),
        new("Jerusalem", "Israel", "Asia/Jerusalem"),
        new("Johannesburg", "South Africa", "Africa/Johannesburg"),
        new("Kabul", "Afghanistan", "Asia/Kabul"),
        new("Karachi", "Pakistan", "Asia/Karachi"),
        new("Kathmandu", "Nepal", "Asia/Kathmandu"),
        new("Kyiv", "Ukraine", "Europe/Kiev"),
        new("Kolkata", "India", "Asia/Kolkata"),
        new("Kuala Lumpur", "Malaysia", "Asia/Kuala_Lumpur"),
        new("Kuwait City", "Kuwait", "Asia/Kuwait"),
        new("Lagos", "Nigeria", "Africa/Lagos"),
        new("Las Vegas", "United States", "America/Los_Angeles"),
        new("Lima", "Peru", "America/Lima"),
        new("Lisbon", "Portugal", "Europe/Lisbon"),
        new("London", "United Kingdom", "Europe/London"),
        new("Los Angeles", "United States", "America/Los_Angeles"),
        new("Madrid", "Spain", "Europe/Madrid"),
        new("Manila", "Philippines", "Asia/Manila"),
        new("Melbourne", "Australia", "Australia/Melbourne"),
        new("Mexico City", "Mexico", "America/Mexico_City"),
        new("Miami", "United States", "America/New_York"),
        new("Milan", "Italy", "Europe/Rome"),
        new("Minsk", "Belarus", "Europe/Minsk"),
        new("Montevideo", "Uruguay", "America/Montevideo"),
        new("Montreal", "Canada", "America/Toronto"),
        new("Moscow", "Russia", "Europe/Moscow"),
        new("Mumbai", "India", "Asia/Kolkata"),
        new("Munich", "Germany", "Europe/Berlin"),
        new("Nairobi", "Kenya", "Africa/Nairobi"),
        new("New York", "United States", "America/New_York"),
        new("Osaka", "Japan", "Asia/Tokyo"),
        new("Oslo", "Norway", "Europe/Oslo"),
        new("Ottawa", "Canada", "America/Toronto"),
        new("Paris", "France", "Europe/Paris"),
        new("Perth", "Australia", "Australia/Perth"),
        new("Phoenix", "United States", "America/Phoenix"),
        new("Prague", "Czechia", "Europe/Prague"),
        new("Reykjavik", "Iceland", "Atlantic/Reykjavik"),
        new("Riga", "Latvia", "Europe/Riga"),
        new("Rio de Janeiro", "Brazil", "America/Sao_Paulo"),
        new("Riyadh", "Saudi Arabia", "Asia/Riyadh"),
        new("Rome", "Italy", "Europe/Rome"),
        new("San Francisco", "United States", "America/Los_Angeles"),
        new("San Juan", "Puerto Rico", "America/Puerto_Rico"),
        new("Santiago", "Chile", "America/Santiago"),
        new("São Paulo", "Brazil", "America/Sao_Paulo"),
        new("Seattle", "United States", "America/Los_Angeles"),
        new("Seoul", "South Korea", "Asia/Seoul"),
        new("Shanghai", "China", "Asia/Shanghai"),
        new("Shenzhen", "China", "Asia/Shanghai"),
        new("Singapore", "Singapore", "Asia/Singapore"),
        new("Sofia", "Bulgaria", "Europe/Sofia"),
        new("Stockholm", "Sweden", "Europe/Stockholm"),
        new("Sydney", "Australia", "Australia/Sydney"),
        new("Taipei", "Taiwan", "Asia/Taipei"),
        new("Tallinn", "Estonia", "Europe/Tallinn"),
        new("Tashkent", "Uzbekistan", "Asia/Tashkent"),
        new("Tehran", "Iran", "Asia/Tehran"),
        new("Tel Aviv", "Israel", "Asia/Jerusalem"),
        new("Tokyo", "Japan", "Asia/Tokyo"),
        new("Toronto", "Canada", "America/Toronto"),
        new("Vancouver", "Canada", "America/Vancouver"),
        new("Vienna", "Austria", "Europe/Vienna"),
        new("Vilnius", "Lithuania", "Europe/Vilnius"),
        new("Warsaw", "Poland", "Europe/Warsaw"),
        new("Washington, D.C.", "United States", "America/New_York"),
        new("Wellington", "New Zealand", "Pacific/Auckland"),
        new("Zurich", "Switzerland", "Europe/Zurich"),
        new("UTC", "Coordinated Universal Time", "Etc/UTC"),
    ];

    // every time zone windows knows about, for places that aren't in the list above
    public static readonly City[] Zones = [.. TimeZoneInfo.GetSystemTimeZones().Select(z => new City(z.DisplayName, "", z.Id))];

    private static readonly Dictionary<string, string> CountryCodes = new()
    {
        ["Afghanistan"] = "af", ["Algeria"] = "dz", ["Argentina"] = "ar", ["Australia"] = "au", ["Austria"] = "at",
        ["Bangladesh"] = "bd", ["Belarus"] = "by", ["Belgium"] = "be", ["Brazil"] = "br", ["Bulgaria"] = "bg",
        ["Canada"] = "ca", ["Chile"] = "cl", ["China"] = "cn", ["Colombia"] = "co", ["Cuba"] = "cu",
        ["Czechia"] = "cz", ["Denmark"] = "dk", ["Egypt"] = "eg", ["Estonia"] = "ee", ["Ethiopia"] = "et",
        ["Finland"] = "fi", ["France"] = "fr", ["Germany"] = "de", ["Ghana"] = "gh", ["Greece"] = "gr",
        ["Hungary"] = "hu", ["Iceland"] = "is", ["India"] = "in", ["Indonesia"] = "id", ["Iran"] = "ir",
        ["Iraq"] = "iq", ["Ireland"] = "ie", ["Israel"] = "il", ["Italy"] = "it", ["Japan"] = "jp",
        ["Kazakhstan"] = "kz", ["Kenya"] = "ke", ["Kuwait"] = "kw", ["Latvia"] = "lv", ["Lebanon"] = "lb",
        ["Lithuania"] = "lt", ["Malaysia"] = "my", ["Mexico"] = "mx", ["Morocco"] = "ma", ["Nepal"] = "np",
        ["Netherlands"] = "nl", ["New Zealand"] = "nz", ["Nigeria"] = "ng", ["Norway"] = "no", ["Pakistan"] = "pk",
        ["Peru"] = "pe", ["Philippines"] = "ph", ["Poland"] = "pl", ["Portugal"] = "pt", ["Puerto Rico"] = "pr",
        ["Qatar"] = "qa", ["Romania"] = "ro", ["Russia"] = "ru", ["Saudi Arabia"] = "sa", ["Serbia"] = "rs",
        ["Singapore"] = "sg", ["South Africa"] = "za", ["South Korea"] = "kr", ["Spain"] = "es", ["Sweden"] = "se",
        ["Switzerland"] = "ch", ["Taiwan"] = "tw", ["Thailand"] = "th", ["Turkey"] = "tr", ["Ukraine"] = "ua",
        ["United Arab Emirates"] = "ae", ["United Kingdom"] = "gb", ["United States"] = "us", ["Uruguay"] = "uy",
        ["Uzbekistan"] = "uz", ["Venezuela"] = "ve", ["Vietnam"] = "vn",
    };

    private static readonly Dictionary<string, ImageSource> FlagCache = [];

    public static ImageSource? FlagOf(string country)
    {
        if (!CountryCodes.TryGetValue(country, out var code))
            return null;

        if (!FlagCache.TryGetValue(code, out var flag))
            FlagCache[code] = flag = new BitmapImage(new Uri($"pack://application:,,,/TaskbarClocks;component/Flags/{code}.png"));
        return flag;
    }

    // saved clocks only keep a time zone and a label, so work the country out from those
    public static ImageSource? FlagFor(ClockEntry entry)
    {
        var city = All.FirstOrDefault(c => c.TimeZoneId == entry.TimeZoneId && c.Name == entry.Label)
            ?? All.FirstOrDefault(c => c.TimeZoneId == entry.TimeZoneId);
        return city == null ? null : FlagOf(city.Country);
    }

    private static readonly Dictionary<string, TimeZoneInfo?> Cache = [];

    public static TimeZoneInfo? FindZone(string id)
    {
        if (Cache.TryGetValue(id, out var tz))
            return tz;

        try { tz = TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { tz = null; }

        Cache[id] = tz;
        return tz;
    }
}
