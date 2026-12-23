using System.IO.Compression;

namespace GameLauncher.Library;

/// <summary>Copies a game's saves into a dated .zip. Only reads the saves, and never replaces or deletes an earlier backup.</summary>
public static class SaveBackup
{
    private static readonly string[] SaveFolders = ["save", "saves", "savegame", "savegames", "savedgames", "savedata", "userdata"];

    /// <summary>Where the game's saves probably are, best guess first. Games don't say, so the user has the last word.</summary>
    public static List<string> Guess(Game game, string? steam)
    {
        string Known(Environment.SpecialFolder place) => Environment.GetFolderPath(place);
        var user = Known(Environment.SpecialFolder.UserProfile);
        var documents = Known(Environment.SpecialFolder.MyDocuments);
        string[] places =
        [
            Path.Combine(user, "Saved Games"), Path.Combine(documents, "My Games"), documents,
            Known(Environment.SpecialFolder.LocalApplicationData), Path.Combine(user, @"AppData\LocalLow"), Known(Environment.SpecialFolder.ApplicationData),
        ];
        return Guess(game, steam, places);
    }

    public static List<string> Guess(Game game, string? steam, IEnumerable<string> places)
    {
        string?[] names = [game.Name, Path.GetFileName(game.Folder), Path.GetFileNameWithoutExtension(game.ExePath)];
        var keys = names.Select(n => Names.SearchKey(n ?? "")).Where(k => k.Length >= 3).Distinct().ToList();

        var exact = new List<string>();
        var close = new List<string>();
        foreach (var place in places)
        {
            foreach (var dir in Below(place))
            {
                Judge(dir);
                foreach (var inner in Below(dir.FullName)) Judge(inner); // Many are filed under the maker's name.
            }
        }

        var found = exact.Concat(close).Select(Narrow).ToList();
        if (game.SteamAppId is { } app && steam is not null)
            found.AddRange(Below(Path.Combine(steam, "userdata")).Select(d => Path.Combine(d.FullName, app, "remote")));
        if (game.Folder is { } folder && Directory.Exists(folder))
            found.AddRange(Below(folder).Concat(Below(folder).SelectMany(d => Below(d.FullName))).Where(IsSaveFolder).Select(d => d.FullName));
        return [.. found.Where(HasFiles).Distinct(StringComparer.OrdinalIgnoreCase).Take(4)];

        void Judge(DirectoryInfo dir)
        {
            var key = Names.SearchKey(dir.Name);
            if (keys.Contains(key)) exact.Add(dir.FullName);
            else if (key.Length >= 6 && keys.Any(k => k.Length >= 6 && (k.StartsWith(key, StringComparison.Ordinal) || key.StartsWith(k, StringComparison.Ordinal)))) close.Add(dir.FullName);
        }
    }

    /// <summary>Unreal games keep logs and caches beside their saves, so go straight to the saves.</summary>
    private static string Narrow(string folder)
    {
        var unreal = Path.Combine(folder, "Saved", "SaveGames");
        return Directory.Exists(unreal) ? unreal : folder;
    }

    private static bool IsSaveFolder(DirectoryInfo dir) => SaveFolders.Contains(Names.SearchKey(dir.Name));

    private static bool HasFiles(string folder) => Directory.Exists(folder) && DiskSpace.Files(folder, CancellationToken.None).Any();

    private static List<DirectoryInfo> Below(string folder)
    {
        try { return Directory.Exists(folder) ? [.. new DirectoryInfo(folder).EnumerateDirectories()] : []; }
        catch (Exception e) when (Stores.IsReadError(e)) { return []; }
    }

    /// <summary>The folder inside the user's backup folder that holds this game's backups.</summary>
    public static string FolderFor(string backups, string game)
    {
        var name = string.Concat(game.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)).Trim(' ', '.');
        return Path.Combine(backups, name.Length > 0 ? name : "Game");
    }

    /// <returns>The finished file and how many files are in it.</returns>
    /// <exception cref="IOException">Something couldn't be read or written. No half backup is left behind.</exception>
    public static (string File, int Count) Create(string saves, string backups, string game, DateTime now, CancellationToken cancel)
    {
        var folder = FolderFor(backups, game);
        Directory.CreateDirectory(folder);
        var name = $"{Path.GetFileName(folder)} {now:yyyy-MM-dd HH.mm.ss}";
        var target = Path.Combine(folder, name + ".zip");
        for (var n = 2; File.Exists(target); n++) target = Path.Combine(folder, $"{name} ({n}).zip");

        var temp = target + ".tmp";
        try
        {
            var count = 0;
            using (var zip = new ZipArchive(File.Create(temp), ZipArchiveMode.Create))
            {
                foreach (var file in DiskSpace.Files(saves, cancel))
                {
                    cancel.ThrowIfCancellationRequested();
                    var entry = zip.CreateEntry(Path.GetRelativePath(saves, file.FullName).Replace('\\', '/'), CompressionLevel.Fastest);
                    entry.LastWriteTime = file.LastWriteTime.Year is >= 1980 and <= 2107 ? file.LastWriteTime : now; // All a .zip can hold.
                    using var from = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var to = entry.Open();
                    from.CopyTo(to);
                    count++;
                }
            }
            if (count == 0) throw new IOException("There are no files in that folder.");
            File.Move(temp, target);
            return (target, count);
        }
        finally
        {
            File.Delete(temp); // Already gone when it all went well.
        }
    }
}
