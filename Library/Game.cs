using System.Text.Json.Serialization;

namespace GameLauncher.Library;

public enum GameSource { Steam, Folder, Manual, Epic, Gog, Xbox, Ubisoft, BattleNet, Ea, Itch }
public enum SortOrder { Name, PlayTime }

/// <summary>One game, as shown in the grid and as saved in library.json.</summary>
public sealed class Game
{
    public required string Id { get; set; }
    public required GameSource Source { get; init; }
    public string Name { get; set { field = value; _searchKey = null; } } = "";

    /// <summary>The game's own folder. Used for "Open folder" and to tell whether it is running.</summary>
    public string? Folder { get; set; }
    public string? ExePath { get; set; }
    /// <summary>For a game that runs in an emulator: its own file. <see cref="ExePath"/> is the emulator then.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Rom { get; set; }

    /// <summary>True once the user has picked the .exe. Scans never overwrite it after that.</summary>
    public bool ExeChosenByUser { get; set; }

    /// <summary>For games that have to be started by their store: the address that tells it to.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? LaunchUri { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Arguments { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? WorkingFolder { get; set; }

    /// <summary>How the user wants it started, if they set anything. Null for just starting it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public LaunchOptions? Launch { get; set; }
    /// <summary>Other ways to play it, such as through a mod manager.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<LaunchOptions>? Ways { get; set; }
    /// <summary>Which of those Play uses: its name, empty for the game itself, or null to ask every time.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PlayWith { get; set; }

    /// <summary>True when the launcher runs its .exe itself, instead of asking a store to.</summary>
    [JsonIgnore] public bool StartsDirectly => Source is not (GameSource.Steam or GameSource.BattleNet) && LaunchUri is null;
    /// <summary>False when its .exe is gone, or either file of a game that runs in an emulator.</summary>
    [JsonIgnore] public bool HasFiles => File.Exists(ExePath) && (Rom is null || File.Exists(Rom));
    /// <summary>Its files weren't there when last checked.</summary>
    [JsonIgnore] public bool Missing { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public GameStatus Status { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Note { get; set; }
    /// <summary>Where its saves are, once the user has backed them up.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? SavesFolder { get; set; }

    public string? SteamAppId { get; set; }
    public string? CoverPath { get; set; }

    /// <summary>True when the user picked the picture. Scans and downloads leave it alone.</summary>
    public bool CoverChosenByUser { get; set; }

    /// <summary>When the store last answered that it has no cover, in Unix seconds.</summary>
    public long CoverCheckedAt { get; set; }

    public bool Favorite { get; set; }

    /// <summary>What kind of game it is: worked out automatically, or picked by the user.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Categories { get; set; }
    /// <summary>True once the user has sorted it. Automatic sorting leaves it alone after that.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool CategoriesChosenByUser { get; set; }
    /// <summary>When it was last sorted automatically, in Unix seconds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public long CategoriesCheckedAt { get; set; }

    /// <summary>Unix seconds. 0 means never.</summary>
    public long LastPlayed { get; set; }

    /// <summary>Total time played, in seconds. Steam's own count for Steam games, and ours for the rest.</summary>
    public long PlayedSeconds { get; set; }

    /// <summary>True once the user has removed it. Scans still find it, so it has to be remembered.</summary>
    public bool Removed { get; set; }

    /// <summary>False when the last scan didn't find it. Kept so favorites survive a reinstall.</summary>
    public bool Installed { get; set; } = true;

    private string? _searchKey;
    [JsonIgnore] public string SearchKey => _searchKey ??= Names.SearchKey(Name);
}

public enum OpenAs { Window, Maximized, Theater }

public sealed class Settings
{
    /// <summary>Checked for new games at every start. Empty for none, which is how a new library begins.</summary>
    public string GamesFolder { get; set; } = "";
    /// <summary>0 means never.</summary>
    public int DimAfterSeconds { get; set; } = 120;
    public bool CloseToTray { get; set; }
    public int SnakeBest { get; set; }
    /// <summary>Earned by completing enough levels in one game of snake.</summary>
    public bool SnakeThemeUnlocked { get; set; }
    public string Theme { get; set; } = "sunset";
    /// <summary>The themes on the first settings page, at most <see cref="MostFavoriteThemes"/>. Null until the user changes them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? FavoriteThemes { get; set; }
    public const int MostFavoriteThemes = 4;
    /// <summary>Pure black behind everything. When off, each theme has a background of its own.</summary>
    public bool OledMode { get; set; } = true;
    /// <summary>The three colors of the user's own theme, like "#FF2D95". Null until they make one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? CustomColors { get; set; }
    /// <summary>How the window looks each time the launcher opens.</summary>
    public OpenAs OpenAs { get; set; }
    /// <summary>Quality instead of performance: animations get more frames, which takes more of the processor.</summary>
    public bool SmoothAnimations { get; set; }
    /// <summary>Only the colors, with nothing moving. Goes before the choice above.</summary>
    public bool NoAnimations { get; set; }
    /// <summary>The rocket truck, when a game starts. Stays away while animations are off.</summary>
    public bool LaunchAnimation { get; set; } = true;
    /// <summary>Offers notes in the right-click menu. Notes are kept when this is off.</summary>
    public bool ShowNotes { get; set; } = true;
    /// <summary>The emulator the user chose for each type of file, such as ".nds".</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, string>? Emulators { get; set; }
    /// <summary>Where save backups go.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? BackupFolder { get; set; }
    /// <summary>Shows a tab for each category in <see cref="CategoryTabs"/>.</summary>
    public bool UseCategories { get; set; }
    /// <summary>Sorts games into the ready-made categories by itself.</summary>
    public bool SortIntoCategories { get; set; } = true;
    public List<string> CategoryTabs { get; set; } = [Categories.Shooters, Categories.Simulation, Categories.Emulation];
    /// <summary>The ones the user made up, whether or not they have a tab.</summary>
    public List<string> OwnCategories { get; set; } = [];

    [JsonIgnore] public IEnumerable<string> AllCategories => Categories.ReadyMade.Concat(OwnCategories);

    /// <summary>What a game counts as right now. Automatic answers are kept, but don't count while sorting is off.</summary>
    public bool IsIn(Game game, string category) =>
        (game.CategoriesChosenByUser || SortIntoCategories)
        && (game.Categories?.Contains(category) == true || (category == Library.Categories.Emulation && game.Rom is not null && !game.CategoriesChosenByUser));
    public SortOrder Sort { get; set; } = SortOrder.Name;
}

public sealed class LibraryFile
{
    public Settings Settings { get; set; } = new();
    public List<Game> Games { get; set; } = [];
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(LibraryFile))]
internal sealed partial class LibraryJson : JsonSerializerContext;
