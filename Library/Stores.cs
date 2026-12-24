using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace GameLauncher.Library;

/// <summary>
/// Reads which games each store has installed, from the files and registry entries the stores keep on this PC.
/// Never signs in or goes online, and only runs for stores the user asked for.
/// </summary>
public static class Stores
{
    public static readonly GameSource[] All = [GameSource.Steam, GameSource.Epic, GameSource.Gog, GameSource.Xbox, GameSource.Ubisoft, GameSource.BattleNet, GameSource.Ea, GameSource.Itch];

    public static string NameOf(GameSource store) => store switch
    {
        GameSource.Epic => "Epic Games",
        GameSource.Gog => "GOG",
        GameSource.BattleNet => "Battle.net",
        GameSource.Ea => "EA app",
        GameSource.Itch => "itch.io",
        _ => store.ToString(),
    };

    /// <summary>The store's installed games, or null if the store itself isn't on this PC.</summary>
    public static List<Game>? Find(GameSource store) => store switch
    {
        GameSource.Steam => SteamLibrary.FindSteam() is { } path ? SteamLibrary.Scan(path) : null,
        GameSource.Epic => Epic(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                                             @"Epic\EpicGamesLauncher\Data\Manifests")),
        GameSource.Gog => Gog(),
        GameSource.Xbox => Xbox(DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name)),
        GameSource.Ubisoft => Ubisoft(),
        GameSource.BattleNet => BattleNet.Find(),
        GameSource.Ea => EaApp.Find(),
        GameSource.Itch => Itch.Find(),
        _ => null,
    };

    /// <summary>Problems that mean "couldn't read it just now", not "there is nothing there".</summary>
    public static bool IsReadError(Exception e) => e is IOException or UnauthorizedAccessException or SecurityException;

    // ---- Epic Games: one JSON file per installed item ---------------------------------------------

    public static List<Game>? Epic(string manifests)
    {
        if (!Directory.Exists(manifests)) return null;
        var games = new List<Game>();
        foreach (var file in Directory.EnumerateFiles(manifests, "*.item"))
        {
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(file));
                if (EpicGame(json.RootElement) is { } game && games.All(g => g.Id != game.Id)) games.Add(game);
            }
            catch (Exception e) when (e is JsonException || IsReadError(e)) { } // Epic is rewriting it, or it is damaged.
        }
        return games;
    }

    private static Game? EpicGame(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        if (item.TryGetProperty("bIsIncompleteInstall", out var incomplete) && incomplete.ValueKind == JsonValueKind.True) return null;

        var app = Text("AppName");
        var folder = Text("InstallLocation");
        var exe = Text("LaunchExecutable"); // Add-ons have none.
        if (app.Length == 0 || exe.Length == 0 || !Directory.Exists(folder)) return null;
        if (Text("MainGameAppName") is { Length: > 0 } main && main != app) return null;

        // Unreal Engine and its plugins are installed the same way.
        if (item.TryGetProperty("AppCategories", out var categories) && categories.ValueKind == JsonValueKind.Array
            && categories.GetArrayLength() > 0 && !categories.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String && c.ValueEquals("games")))
            return null;

        var space = Text("CatalogNamespace");
        var catalog = Text("CatalogItemId");
        var target = space.Length > 0 && catalog.Length > 0 ? $"{space}:{catalog}:{app}" : app;
        folder = Path.GetFullPath(folder);
        return new Game
        {
            Id = "epic:" + app,
            Source = GameSource.Epic,
            Name = Text("DisplayName") is { Length: > 0 } name ? Clean(name) : Names.FromFolder(Path.GetFileName(folder)),
            Folder = folder,
            ExePath = Path.Combine(folder, exe.Replace('/', Path.DirectorySeparatorChar)),
            LaunchUri = $"com.epicgames.launcher://apps/{Uri.EscapeDataString(target)}?action=launch&silent=true",
        };

        string Text(string name) =>
            item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";
    }

    // ---- GOG: one registry key per game. They have no copy protection, so they start directly ------

    private static List<Game>? Gog()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var root = machine.OpenSubKey(@"SOFTWARE\GOG.com\Games");
        if (root is null) return null;

        var games = new List<Game>();
        foreach (var id in root.GetSubKeyNames())
        {
            using var key = root.OpenSubKey(id);
            var name = Text("gameName");
            var folder = PathOf("path");
            var exe = PathOf("exe");
            if (name.Length == 0 || exe.Length == 0 || Text("dependsOn").Length > 0) continue; // Add-ons depend on their game.
            if (!Path.IsPathRooted(exe)) exe = Path.Combine(folder, exe);
            if (!File.Exists(exe)) continue;

            games.Add(new Game
            {
                Id = "gog:" + id,
                Source = GameSource.Gog,
                Name = Clean(name),
                Folder = Directory.Exists(folder) ? Path.GetFullPath(folder) : Path.GetDirectoryName(exe),
                ExePath = Path.GetFullPath(exe),
                Arguments = Text("launchParam") is { Length: > 0 } arguments ? arguments : null,
                WorkingFolder = PathOf("workingDir") is { Length: > 0 } working && Directory.Exists(working) ? working : null,
            });

            string PathOf(string value) => Text(value).Trim('"');
            string Text(string value) => key?.GetValue(value)?.ToString()?.Trim() ?? "";
        }
        return games;
    }

    // ---- Xbox app and Game Pass: a folder per drive, with a config file in each game ---------------

    public static List<Game>? Xbox(IEnumerable<string> drives)
    {
        var folders = drives.SelectMany(XboxFolders).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();
        if (folders.Count == 0) return null;

        var games = new List<Game>();
        foreach (var dir in folders.SelectMany(f => new DirectoryInfo(f).EnumerateDirectories()))
        {
            try
            {
                if (XboxGame(dir) is { } game && games.All(g => g.Id != game.Id)) games.Add(game);
            }
            catch (Exception e) when (e is XmlException || IsReadError(e)) { }
        }
        return games;
    }

    /// <summary>The hidden .GamingRoot file on a drive names its game folders: "RGBX", a count, then the names in UTF-16.</summary>
    private static IEnumerable<string> XboxFolders(string drive)
    {
        var names = new List<string> { "XboxGames" };
        try
        {
            var bytes = File.ReadAllBytes(Path.Combine(drive, ".GamingRoot"));
            if (bytes.Length > 8 && bytes.AsSpan(0, 4).SequenceEqual("RGBX"u8))
                names.AddRange(Encoding.Unicode.GetString(bytes, 8, (bytes.Length - 8) & ~1).Split('\0', StringSplitOptions.RemoveEmptyEntries));
        }
        catch (Exception e) when (IsReadError(e)) { }
        return names.Where(n => n.IndexOfAny(Path.GetInvalidPathChars()) < 0).Select(n => Path.Combine(drive, n.TrimStart('\\', '/')));
    }

    private static Game? XboxGame(DirectoryInfo dir)
    {
        var content = Path.Combine(dir.FullName, "Content");
        var config = Path.Combine(content, "MicrosoftGame.config");
        if (!File.Exists(config)) return null;

        var root = XDocument.Load(config).Root;
        var identity = Child(root, "Identity");
        var program = Child(root, "ExecutableList")?.Elements().FirstOrDefault(e => e.Name.LocalName == "Executable"); // Add-ons have none.
        var package = (string?)identity?.Attribute("Name");
        var publisher = (string?)identity?.Attribute("Publisher");
        if (program is null || string.IsNullOrEmpty(package) || string.IsNullOrEmpty(publisher)) return null;

        var app = ManifestAppId(Path.Combine(content, "appxmanifest.xml")) ?? (string?)program.Attribute("Id") ?? "Game";
        var title = (string?)Child(root, "ShellVisuals")?.Attribute("DefaultDisplayName");
        if (string.IsNullOrWhiteSpace(title) || title.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase)) title = dir.Name;
        var exe = (string?)program.Attribute("Name");
        return new Game
        {
            Id = "xbox:" + package,
            Source = GameSource.Xbox,
            Name = Clean(title),
            Folder = dir.FullName,
            ExePath = string.IsNullOrEmpty(exe) ? null : Path.Combine(content, exe.Replace('/', Path.DirectorySeparatorChar)),
            LaunchUri = $@"shell:AppsFolder\{package}_{PublisherId(publisher)}!{app}",
        };

        static XElement? Child(XElement? parent, string name) => parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
    }

    private static string? ManifestAppId(string manifest)
    {
        try
        {
            return File.Exists(manifest)
                ? (string?)XDocument.Load(manifest).Descendants().FirstOrDefault(e => e.Name.LocalName == "Application")?.Attribute("Id")
                : null;
        }
        catch (Exception e) when (e is XmlException || IsReadError(e))
        {
            return null;
        }
    }

    /// <summary>The 13 letters Windows puts after a package name: the start of the publisher's SHA-256, in base 32.</summary>
    public static string PublisherId(string publisher)
    {
        const string alphabet = "0123456789abcdefghjkmnpqrstvwxyz";
        var hash = SHA256.HashData(Encoding.Unicode.GetBytes(publisher));
        var bits = string.Concat(hash.Take(8).Select(b => Convert.ToString(b, 2).PadLeft(8, '0'))) + "0";
        return string.Concat(bits.Chunk(5).Select(five => alphabet[Convert.ToInt32(new string(five), 2)]));
    }

    // ---- Ubisoft Connect: registry again, with the names among Windows' uninstall entries ----------

    private static List<Game>? Ubisoft()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var root = machine.OpenSubKey(@"SOFTWARE\Ubisoft\Launcher\Installs");
        if (root is null) return null;

        var games = new List<Game>();
        foreach (var id in root.GetSubKeyNames())
        {
            using var key = root.OpenSubKey(id);
            if (key?.GetValue("InstallDir") is not string { Length: > 0 } dir || !Directory.Exists(dir)) continue;

            var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
            using var uninstall = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install " + id);
            var name = uninstall?.GetValue("DisplayName") as string;
            games.Add(new Game
            {
                Id = "ubisoft:" + id,
                Source = GameSource.Ubisoft,
                Name = string.IsNullOrWhiteSpace(name) ? Names.FromFolder(Path.GetFileName(folder)) : Clean(name),
                Folder = folder,
                LaunchUri = $"uplay://launch/{id}/0",
            });
        }
        return games;
    }

    internal static string Clean(string name) => name.Replace("™", "").Replace("®", "").Replace("©", "").Trim();
}
