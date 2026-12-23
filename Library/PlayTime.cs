using System.Globalization;

namespace GameLauncher.Library;

public static class PlayTime
{
    private const long FirstSteamId = 76561197960265728;

    /// <summary>"45 min", "3.5 h" or "120 h". Empty for less than a minute.</summary>
    public static string Format(long seconds) => seconds switch
    {
        < 60 => "",
        < 3600 => $"{seconds / 60} min",
        < 36000 => $"{Math.Floor(seconds / 360.0) / 10:0.#} h",
        _ => $"{seconds / 3600:N0} h",
    };

    /// <summary>Total minutes played per app, from the file Steam keeps for the account that used it last.</summary>
    public static Dictionary<string, long> FromSteam(string steamPath)
    {
        var minutes = new Dictionary<string, long>();
        try
        {
            if (AccountFile(steamPath) is { } file) Collect(Vdf.Load(file), minutes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Steam is writing it right now; the next scan will read it.
        }
        return minutes;
    }

    /// <summary>Finds the "apps" lists wherever they are, because their place in the file has changed over the years.</summary>
    private static void Collect(Vdf node, Dictionary<string, long> minutes)
    {
        foreach (var (name, section) in node.NamedSections)
        {
            if (name.All(char.IsAsciiDigit) && section["Playtime"] is not null)
            {
                // Time played offline is counted apart until Steam has reported it.
                var total = Number(section["Playtime"]) + Number(section["PlaytimeDisconnected"]);
                minutes[name] = Math.Max(total, minutes.GetValueOrDefault(name));
            }
            else Collect(section, minutes);
        }
    }

    private static long Number(string? text) =>
        long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? Math.Max(0, n) : 0;

    private static string? AccountFile(string steamPath)
    {
        static string FileFor(string steam, string account) => Path.Combine(steam, "userdata", account, "config", "localconfig.vdf");

        var users = Path.Combine(steamPath, "config", "loginusers.vdf");
        if (File.Exists(users))
        {
            var latest = Vdf.Load(users).Section("users")?.NamedSections
                .OrderByDescending(u => u.Section["MostRecent"] == "1").ThenByDescending(u => Number(u.Section["Timestamp"]))
                .Select(u => u.Name).FirstOrDefault();
            if (long.TryParse(latest, out var id) && id > FirstSteamId)
            {
                var file = FileFor(steamPath, (id - FirstSteamId).ToString(CultureInfo.InvariantCulture));
                if (File.Exists(file)) return file;
            }
        }

        var accounts = new DirectoryInfo(Path.Combine(steamPath, "userdata"));
        if (!accounts.Exists) return null;
        return accounts.EnumerateDirectories().Select(d => new FileInfo(FileFor(steamPath, d.Name)))
            .Where(f => f.Exists).MaxBy(f => f.LastWriteTimeUtc)?.FullName;
    }
}
