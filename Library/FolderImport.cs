namespace GameLauncher.Library;

/// <param name="Note">Why it isn't ticked for you, or null.</param>
/// <param name="CanAdd">False when these exact files are already in the library.</param>
/// <param name="FromStore">The finished entry, when a store told us about it.</param>
public sealed record FoundGame(string Name, string Folder, string ExePath, string? Note, bool CanAdd, bool Preselected, Game? FromStore = null);

/// <summary>Looks through a folder or store the user picked and works out which games in it are new.</summary>
public static class FolderImport
{
    public static List<FoundGame> Scan(string root, IReadOnlyList<Game> library, CancellationToken cancel)
    {
        var rootName = Names.FromFolder(new DirectoryInfo(root).Name);
        var rootExe = ExePicker.Pick(root, rootName, maxDepth: 0);

        // The folder is itself a game, such as "Hades" with Hades.exe in it.
        if (rootExe is not null && ExePicker.Matches(rootExe, rootName))
            return [Check(rootName, root, rootExe, library, [], unsure: false)];

        var found = new List<FoundGame>();
        // An .exe at the top could mean one oddly named game or a stray file, so let the user decide.
        var unsure = rootExe is not null;
        if (rootExe is not null) found.Add(Check(rootName, root, rootExe, library, found, unsure));

        foreach (var dir in new DirectoryInfo(root).EnumerateDirectories().OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            cancel.ThrowIfCancellationRequested();
            if ((dir.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || ExePicker.IsSkippedFolder(dir.Name)) continue;
            var name = Names.FromFolder(dir.Name);
            if (ExePicker.Pick(dir.FullName, name) is { } exe)
                found.Add(Check(name, dir.FullName, exe, library, found, unsure));
        }
        return found;
    }

    /// <summary>The store's installed games, or null if it isn't on this PC.</summary>
    public static List<FoundGame>? Scan(GameSource store, IReadOnlyList<Game> library, IReadOnlyList<Game> removed)
    {
        if (Stores.Find(store) is not { } games) return null;
        var found = new List<FoundGame>();
        foreach (var game in games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var row = Check(game.Name, game.Folder ?? "", game.ExePath ?? "", library, found, unsure: false);
            if (library.Any(g => g.Id == game.Id))
                row = row with { Note = "Already in your library", CanAdd = false, Preselected = false };
            else if (row.CanAdd && removed.Any(g => g.Id == game.Id))
                row = row with { Note = "You removed this from the launcher earlier", Preselected = false };
            found.Add(row with { FromStore = game });
        }
        return found;
    }

    private static FoundGame Check(string name, string folder, string exe, IReadOnlyList<Game> library, List<FoundGame> soFar, bool unsure)
    {
        if (FindSameFiles(library, exe, folder) is { } existing)
            return new(name, folder, exe, $"Already in your library as {existing.Name}", CanAdd: false, Preselected: false);

        var key = Names.SearchKey(name);
        if (library.Any(g => g.SearchKey == key))
            return new(name, folder, exe, "You already have a game with this name", CanAdd: true, Preselected: false);
        if (soFar.Any(g => Names.SearchKey(g.Name) == key))
            return new(name, folder, exe, "Same name as another game in this list", CanAdd: true, Preselected: false);
        return new(name, folder, exe, null, CanAdd: true, Preselected: !unsure);
    }

    /// <summary>The library game that already covers this .exe, if there is one.</summary>
    /// <param name="folder">The new game's own folder, when known.</param>
    public static Game? FindSameFiles(IEnumerable<Game> library, string exe, string? folder = null) =>
        library.FirstOrDefault(g =>
            Same(g.ExePath, exe)
            // A game added by its .exe alone may have a shared folder, so only trust folders found by a scan.
            || (g.Source != GameSource.Manual && IsInside(exe, g.Folder))
            || (folder is not null && (Same(g.Folder, folder) || IsInside(g.ExePath, folder))));

    public static bool Same(string? a, string? b) =>
        a is not null && b is not null
        && string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    public static bool IsInside(string? path, string? folder) =>
        path is not null && folder is not null
        && path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
