using System.Text.Json;

namespace GameLauncher.Library;

/// <summary>Reads which games the itch app has installed from its database. Never signs in or goes online.</summary>
public static class Itch
{
    /// <summary>The installed games, or null if the itch app isn't on this PC.</summary>
    public static List<Game>? Find()
    {
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "itch");
        var list = Path.Combine(home, "db", "butler.db");
        return File.Exists(list) ? Read(list) : Directory.Exists(home) ? [] : null;
    }

    /// <exception cref="IOException">The database couldn't be read just now.</exception>
    public static List<Game> Read(string database)
    {
        // Itch keeps one row for each install, which it calls a cave.
        var rows = Sqlite.ReadCopy(database, """
            select c.id, c.game_id, g.title, g.classification, c.custom_install_folder, l.path, c.install_folder_name, c.verdict,
                   c.seconds_run, strftime('%s', c.last_touched_at)
            from caves c left join games g on g.id = c.game_id left join install_locations l on l.id = c.install_location_id
            order by c.installed_at, c.id
            """);
        var games = new List<Game>();
        foreach (var row in rows)
        {
            var (cave, id, title, kind) = (row[0], row[1], row[2], row[3]);
            var (own, place, name, verdict) = (row[4], row[5], row[6], row[7]);
            if (kind.Length > 0 && kind != "game") continue; // It has tools, music, comics and books as well.
            var folder = own.Length > 0 ? own : place.Length > 0 && name.Length > 0 ? Path.Combine(place, name) : "";
            if (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder)) continue;

            folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            title = title.Length > 0 ? Stores.Clean(title) : Names.FromFolder(Path.GetFileName(folder));
            var exe = ExeOf(folder, verdict) ?? ExePicker.Pick(folder, title);
            var again = games.Any(g => g.Id == "itch:" + id); // The same game can be installed twice, such as a demo and the full one.
            var played = long.TryParse(row[8], out var seconds) ? seconds : 0;
            games.Add(new Game
            {
                Id = again ? $"itch:{id}:{cave}" : "itch:" + id,
                Source = GameSource.Itch,
                Name = again ? $"{title} ({Path.GetFileName(folder)})" : title,
                Folder = folder,
                ExePath = exe,
                LaunchUri = exe is null ? $"itch://install?game_id={id}&launch" : null, // Games made for a browser only run inside itch.
                PlayedSeconds = played,
                LastPlayed = played > 0 && long.TryParse(row[9], out var last) ? last : 0,
            });
        }
        return games;
    }

    /// <summary>What itch itself found to start in there, best first.</summary>
    private static string? ExeOf(string folder, string verdict)
    {
        if (verdict.Length == 0) return null;
        try
        {
            using var json = JsonDocument.Parse(verdict);
            if (json.RootElement.ValueKind != JsonValueKind.Object
                || !json.RootElement.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array) return null;
            foreach (var candidate in candidates.EnumerateArray())
            {
                if (Text(candidate, "flavor") != "windows" || Text(candidate, "path") is not { Length: > 0 } path) continue;
                var exe = Path.GetFullPath(Path.Combine(folder, path.Replace('/', '\\')));
                if (FolderImport.IsInside(exe, folder) && File.Exists(exe)) return exe;
            }
        }
        catch (JsonException) { }
        return null;

        static string Text(JsonElement item, string name) =>
            item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    }
}
