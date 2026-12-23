using System.Text.Json;

namespace GameLauncher.Library;

/// <summary>The saved library: loads it, merges in each scan, and writes it back.</summary>
public sealed class GameStore
{
    private readonly string _file;
    private readonly Lock _saving = new();
    private LibraryFile _data = new();

    public GameStore(string dataFolder)
    {
        Directory.CreateDirectory(dataFolder);
        _file = Path.Combine(dataFolder, "library.json");
        Load();
    }

    public Settings Settings => _data.Settings;
    public IEnumerable<Game> Games => _data.Games.Where(g => g.Installed && !g.Removed);
    /// <summary>Everything that is remembered, including what was removed or uninstalled.</summary>
    public IEnumerable<Game> AllGames => _data.Games;
    public IEnumerable<Game> RemovedGames => _data.Games.Where(g => g.Installed && g.Removed);

    private void Load()
    {
        if (!File.Exists(_file)) return;
        try
        {
            using var stream = File.OpenRead(_file);
            _data = JsonSerializer.Deserialize(stream, LibraryJson.Default.LibraryFile) ?? new();
        }
        catch (JsonException)
        {
            // Keep the damaged file for rescue instead of overwriting it.
            File.Copy(_file, _file + ".damaged", overwrite: true);
        }
    }

    public void Save()
    {
        lock (_saving)
        {
            // Write next to the real file, then swap, so a crash can't leave half a library behind.
            var temp = _file + ".tmp";
            using (var stream = File.Create(temp))
                JsonSerializer.Serialize(stream, _data, LibraryJson.Default.LibraryFile);
            File.Move(temp, _file, overwrite: true);
        }
    }

    /// <summary>
    /// Forgets every game and setting, including the folder that is checked for games, or they would be back at once.
    /// </summary>
    public void Reset()
    {
        _data = new LibraryFile();
        Save();
        File.Delete(_file + ".damaged");
    }

    /// <summary>
    /// The slow part. Safe on a background thread: it only reads what it is given. Sources that couldn't be read are
    /// left out, so their saved games stay as they are.
    /// </summary>
    /// <param name="stores">Only these are looked at.</param>
    public static Dictionary<GameSource, List<Game>> Scan(
        string gamesFolder, IReadOnlyDictionary<string, string?> knownExes, IEnumerable<GameSource> stores)
    {
        var found = new Dictionary<GameSource, List<Game>>();
        foreach (var store in stores)
        {
            try { found[store] = Stores.Find(store) ?? []; }
            catch (Exception e) when (Stores.IsReadError(e)) { }
        }
        try { if (Directory.Exists(gamesFolder)) found[GameSource.Folder] = ScanFolder(gamesFolder, knownExes); }
        catch (Exception e) when (Stores.IsReadError(e)) { }
        return found;
    }

    /// <summary>The stores the user has added games from.</summary>
    public List<GameSource> UsedStores() => [.. _data.Games.Select(g => g.Source).Where(Stores.All.Contains).Distinct()];

    public Dictionary<string, string?> KnownExes() =>
        _data.Games.Where(g => g.Source == GameSource.Folder).ToDictionary(g => g.Id, g => g.ExePath);

    public static List<Game> ScanFolder(string gamesFolder, IReadOnlyDictionary<string, string?> knownExes)
    {
        var games = new List<Game>();
        foreach (var dir in new DirectoryInfo(gamesFolder).EnumerateDirectories())
        {
            if ((dir.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || ExePicker.IsSkippedFolder(dir.Name)) continue;

            var id = "folder:" + dir.FullName.ToLowerInvariant();
            var name = Names.FromFolder(dir.Name);
            var exe = knownExes.GetValueOrDefault(id);
            if (exe is null || !File.Exists(exe)) exe = ExePicker.Pick(dir.FullName, name);
            if (exe is null) continue; // Nothing to start in there, so it isn't a game.

            games.Add(new Game { Id = id, Source = GameSource.Folder, Name = name, Folder = dir.FullName, ExePath = exe });
        }
        return games;
    }

    /// <summary>
    /// Takes in a scan while keeping favorites, play dates and hand-picked files. New games come only from the games
    /// folder; from a store, the user picks them under "Add a game".
    /// </summary>
    /// <returns>True if anything changed.</returns>
    public bool Merge(Dictionary<GameSource, List<Game>> scan)
    {
        var changed = false;
        foreach (var (source, found) in scan) changed |= Merge(source, found);
        return changed;
    }

    private bool Merge(GameSource source, List<Game> found)
    {
        var changed = false;
        var saved = _data.Games.Where(g => g.Source == source).ToDictionary(g => g.Id);

        foreach (var fresh in found)
        {
            if (saved.Remove(fresh.Id, out var game)) changed |= Update(game, fresh);
            else if (source == GameSource.Folder && FindMoved(saved.Values, fresh) is { } moved)
            {
                saved.Remove(moved.Id);
                moved.Id = fresh.Id;
                Update(moved, fresh);
                changed = true;
            }
            else if (source == GameSource.Folder && !IsCovered(fresh))
            {
                _data.Games.Add(fresh);
                changed = true;
            }
        }

        // A store knows when a game was uninstalled. A game that is gone from the games folder may only have been moved,
        // so it stays in the grid, marked as missing.
        foreach (var missing in saved.Values.Where(g => g.Installed && (source != GameSource.Folder || g.Removed)))
        {
            missing.Installed = false;
            changed = true;
        }
        return changed;
    }

    /// <summary>The saved game this one used to be, if its folder was renamed.</summary>
    private static Game? FindMoved(IEnumerable<Game> saved, Game fresh) =>
        saved.FirstOrDefault(g => g.Installed && g.SearchKey == fresh.SearchKey && !File.Exists(g.ExePath));

    /// <summary>True if the folder belongs to a game that was added by hand, from a store, or found again by the user.</summary>
    private bool IsCovered(Game fresh) => _data.Games.Any(g => g.Rom is null && (g.Source != GameSource.Folder || g.ExeChosenByUser)
        && (FolderImport.IsInside(g.ExePath, fresh.Folder)
            || (g.Source is not (GameSource.Manual or GameSource.Folder) && (FolderImport.Same(g.Folder, fresh.Folder) || FolderImport.IsInside(g.Folder, fresh.Folder)))));

    private static bool Update(Game game, Game fresh)
    {
        var keepExe = game.ExeChosenByUser && File.Exists(game.ExePath);
        var keepCover = game.CoverChosenByUser && File.Exists(game.CoverPath);
        var before = State(game);

        game.Installed = true;
        game.Name = fresh.Name;
        game.Folder = fresh.Folder;
        game.LaunchUri = fresh.LaunchUri;
        game.LastPlayed = Math.Max(game.LastPlayed, fresh.LastPlayed);
        game.PlayedSeconds = Math.Max(game.PlayedSeconds, fresh.PlayedSeconds);
        if (!keepCover) game.CoverPath = fresh.CoverPath ?? game.CoverPath;
        if (!keepExe) (game.ExePath, game.Arguments, game.WorkingFolder) = (fresh.ExePath, fresh.Arguments, fresh.WorkingFolder);
        return !before.Equals(State(game));

        static object State(Game g) => (g.Installed, g.Name, g.Folder, g.LaunchUri, g.LastPlayed, g.PlayedSeconds, g.CoverPath,
                                        (g.ExePath, g.Arguments, g.WorkingFolder));
    }

    /// <summary>Adds a game found in a store, or brings back the saved one if it was there before.</summary>
    public Game AddFromStore(Game fresh)
    {
        if (_data.Games.Find(g => g.Id == fresh.Id) is not { } saved)
        {
            _data.Games.Add(fresh);
            return fresh;
        }
        Update(saved, fresh);
        saved.Removed = false;
        return saved;
    }

    /// <summary>Adds a game, or brings it back if it is one the user removed earlier. Never swaps in another .exe than the one asked for.</summary>
    /// <param name="rom">The game's own file, when the .exe is an emulator.</param>
    public Game AddManual(string name, string exePath, string? folder = null, string? rom = null)
    {
        if (rom is not null) (_data.Settings.Emulators ??= [])[Path.GetExtension(rom).ToLowerInvariant()] = exePath;
        if ((rom is null ? FolderImport.FindSameFiles(RemovedGames, exePath, folder) : FolderImport.FindSameRom(RemovedGames, rom)) is { } removed)
        {
            if (rom is not null) removed.ExePath = exePath;
            removed.Removed = false;
            return removed;
        }
        var game = new Game
        {
            Id = "manual:" + Guid.NewGuid().ToString("N"),
            Source = GameSource.Manual,
            Name = name,
            ExePath = exePath,
            Rom = rom,
            Folder = folder ?? Path.GetDirectoryName(rom ?? exePath),
            ExeChosenByUser = true,
        };
        _data.Games.Add(game);
        return game;
    }
}
