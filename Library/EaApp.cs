using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace GameLauncher.Library;

/// <summary>
/// Finds the games the EA app has installed. Each one brings a file along that holds its name and what to start.
/// The EA app's own list is encrypted, so the games are found through Windows' uninstall entries and EA's usual folders.
/// </summary>
public static class EaApp
{
    private const string About = @"__Installer\installerdata.xml";

    /// <summary>The installed games, or null if there is neither the EA app nor a game from it.</summary>
    public static List<Game>? Find()
    {
        var folders = Folders();
        return folders.Count == 0 && !IsInstalled() ? null : Read(folders);
    }

    private static bool IsInstalled()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var app = machine.OpenSubKey(@"SOFTWARE\Electronic Arts\EA Desktop");
        return app?.GetValue("ClientPath") is string client && File.Exists(client);
    }

    private static List<string> Folders()
    {
        var listed = new List<string>();
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var programs = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            foreach (var name in programs?.GetSubKeyNames() ?? [])
            {
                using var program = programs!.OpenSubKey(name);
                if (program?.GetValue("InstallLocation") is not string location) continue;
                var folder = location.Trim().Trim('"');
                if (Path.IsPathFullyQualified(folder) && IsGame(folder)) listed.Add(folder);
            }
        }
        string[] usual =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "EA Games"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "EA Games"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Origin Games"),
        ];
        return [.. listed, .. usual.Where(Directory.Exists).SelectMany(Inside).Where(IsGame)];
    }

    private static string[] Inside(string folder)
    {
        try { return Directory.GetDirectories(folder); }
        catch (Exception e) when (Stores.IsReadError(e)) { return []; }
    }

    private static bool IsGame(string folder) => File.Exists(Path.Combine(folder, About));

    /// <param name="folders">One for each game. The same one may be in there twice.</param>
    public static List<Game> Read(IEnumerable<string> folders)
    {
        var games = new List<Game>();
        foreach (var folder in folders.Select(f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f))).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (IsFromElsewhere(folder)) continue;
            try
            {
                if (Make(folder) is { } game && games.All(g => g.Id != game.Id)) games.Add(game);
            }
            catch (Exception e) when (e is XmlException || Stores.IsReadError(e)) { }
        }
        return games;
    }

    /// <summary>Steam and Epic sell EA's games too, and start those themselves.</summary>
    private static bool IsFromElsewhere(string folder) =>
        folder.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase) || Directory.Exists(Path.Combine(folder, ".egstore"));

    private static Game? Make(string folder)
    {
        var about = XDocument.Load(Path.Combine(folder, About));
        // Older games keep their titles in another place.
        var titles = All("gameTitle").Concat(All("localeInfo").SelectMany(l => l.Elements().Where(e => e.Name.LocalName == "title"))).ToList();
        var name = Stores.Clean((titles.Find(t => Locale(t) == "en_US") ?? titles.FirstOrDefault())?.Value ?? "");
        if (name.Length == 0) name = Names.FromFolder(Path.GetFileName(folder));

        // Some games name one program for old PCs and one for 64-bit ones, or a trial beside the game.
        var program = All("launcher").Where(l => Text(l, "trial") != "1" && Text(l, "hidden") != "1")
            .OrderByDescending(l => Text(l, "requires64BitOS") == "1")
            .Select(l => (Exe: ExeOf(folder, Text(l, "filePath")), Arguments: Text(l, "parameters")))
            .FirstOrDefault(p => p.Exe is not null);
        if ((program.Exe ?? ExePicker.Pick(folder, name)) is not { } exe) return null; // Still downloading.

        var id = All("contentID").Select(c => c.Value.Trim()).FirstOrDefault(c => c.Length > 0) ?? Path.GetFileName(folder).ToLowerInvariant();
        return new Game
        {
            Id = "ea:" + id,
            Source = GameSource.Ea,
            Name = name,
            Folder = folder,
            ExePath = exe,
            Arguments = string.IsNullOrEmpty(program.Arguments) ? null : program.Arguments,
        };

        IEnumerable<XElement> All(string tag) => about.Descendants().Where(e => e.Name.LocalName == tag);
        static string? Locale(XElement e) => (string?)e.Attribute("locale") ?? (string?)e.Parent?.Attribute("locale");
        static string Text(XElement e, string tag) => e.Elements().FirstOrDefault(c => c.Name.LocalName == tag)?.Value.Trim() ?? "";
    }

    /// <summary>Turns "[a registry value with the game's folder]Game.exe" into the file, if it is there.</summary>
    private static string? ExeOf(string folder, string path)
    {
        var inside = path[(path.LastIndexOf(']') + 1)..].Replace('/', '\\').TrimStart('\\');
        if (inside.Length == 0) return null;
        var exe = Path.GetFullPath(Path.Combine(folder, inside));
        return FolderImport.IsInside(exe, folder) && File.Exists(exe) ? exe : null;
    }
}
