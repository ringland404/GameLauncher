using System.Globalization;
using Microsoft.Win32;

namespace GameLauncher.Library;

/// <summary>Reads installed games and covers from Steam's own files. Never signs in or goes online.</summary>
public static class SteamLibrary
{
    private const int FullyInstalled = 4;
    private const string RegistryKey = @"HKEY_CURRENT_USER\Software\Valve\Steam";

    /// <summary>Entries Steam lists as apps that aren't games.</summary>
    private static readonly HashSet<string> NotGames = ["228980"];
    private static readonly string[] NotGamePrefixes = ["Proton ", "Steam Linux Runtime", "Steamworks "];

    public static string? FindSteam()
    {
        string?[] places =
        [
            Registry.GetValue(RegistryKey, "SteamPath", null) as string,
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string,
            @"C:\Program Files (x86)\Steam",
        ];
        return places.Where(p => !string.IsNullOrWhiteSpace(p))
                     .Select(p => Path.GetFullPath(p!))
                     .FirstOrDefault(p => Directory.Exists(Path.Combine(p, "steamapps")));
    }

    /// <summary>The app Steam says is running right now, or "0".</summary>
    public static string RunningAppId() =>
        Registry.GetValue(RegistryKey, "RunningAppID", 0)?.ToString() ?? "0";

    public static List<Game> Scan(string steamPath)
    {
        var games = new Dictionary<string, Game>();
        var minutes = PlayTime.FromSteam(steamPath);
        foreach (var library in LibraryFolders(steamPath))
        {
            var steamApps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(steamApps)) continue;

            foreach (var manifest in Directory.EnumerateFiles(steamApps, "appmanifest_*.acf"))
            {
                try
                {
                    if (ReadManifest(manifest, steamPath, steamApps) is not { } game) continue;
                    game.PlayedSeconds = minutes.GetValueOrDefault(game.SteamAppId!) * 60;
                    games.TryAdd(game.Id, game);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Steam is replacing this file; the next scan will pick it up.
                }
            }
        }
        return [.. games.Values];
    }

    private static Game? ReadManifest(string manifest, string steamPath, string steamApps)
    {
        var app = Vdf.Load(manifest).Section("AppState");
        if (app?["appid"] is not { Length: > 0 } id || app["name"] is not { Length: > 0 } name) return null;
        if (NotGames.Contains(id) || NotGamePrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal))) return null;

        // The flags are a bit mask: 4 is installed, 6 is installed with an update waiting.
        if (!int.TryParse(app["StateFlags"], out var flags) || (flags & FullyInstalled) == 0) return null;

        long.TryParse(app["LastPlayed"], CultureInfo.InvariantCulture, out var lastPlayed);
        return new Game
        {
            Id = "steam:" + id,
            Source = GameSource.Steam,
            SteamAppId = id,
            Name = name,
            Folder = app["installdir"] is { Length: > 0 } dir ? Path.Combine(steamApps, "common", dir) : null,
            LastPlayed = lastPlayed,
            CoverPath = FindCover(steamPath, id),
        };
    }

    private static IEnumerable<string> LibraryFolders(string steamPath)
    {
        var folders = new List<string> { steamPath };
        var file = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        try
        {
            if (File.Exists(file) && Vdf.Load(file).Section("libraryfolders") is { } root)
                folders.AddRange(root.Sections.Select(s => s["path"]).OfType<string>().Select(Path.GetFullPath));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Fall back to the main library alone.
        }
        return folders.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Steam keeps tall covers in one of three layouts, depending on its age and the game:
    /// {id}\library_600x900.jpg, {id}\{hash}\library_600x900.jpg or library_capsule.jpg, and {id}_library_600x900.jpg.
    /// </summary>
    public static string? FindCover(string steamPath, string appId)
    {
        var cache = Path.Combine(steamPath, "appcache", "librarycache");
        var folder = new DirectoryInfo(Path.Combine(cache, appId));
        try
        {
            if (folder.Exists)
            {
                var newest = folder.EnumerateFiles("library_*.jpg", SearchOption.AllDirectories)
                    .Where(f => f.Name.StartsWith("library_600x900", StringComparison.OrdinalIgnoreCase)
                             || f.Name.StartsWith("library_capsule", StringComparison.OrdinalIgnoreCase))
                    .MaxBy(f => f.LastWriteTimeUtc);
                if (newest is not null) return newest.FullName;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var old = Path.Combine(cache, appId + "_library_600x900.jpg");
        return File.Exists(old) ? old : null;
    }
}
