using System.Text.Json.Serialization;

namespace GameLauncher.Library;

public enum GameSource { Steam, Folder, Manual, Epic, Gog, Xbox, Ubisoft }
public enum SortOrder { Name, PlayTime }

/// <summary>One game, as shown in the grid and as saved in library.json.</summary>
public sealed class Game
{
    public required string Id { get; init; }
    public required GameSource Source { get; init; }
    public string Name { get; set { field = value; _searchKey = null; } } = "";

    /// <summary>The game's own folder. Used for "Open folder" and to tell whether it is running.</summary>
    public string? Folder { get; set; }
    public string? ExePath { get; set; }

    /// <summary>True once the user has picked the .exe. Scans never overwrite it after that.</summary>
    public bool ExeChosenByUser { get; set; }

    /// <summary>For games that have to be started by their store: the address that tells it to.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? LaunchUri { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Arguments { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? WorkingFolder { get; set; }

    public string? SteamAppId { get; set; }
    public string? CoverPath { get; set; }

    /// <summary>True when the user picked the picture. Scans and downloads leave it alone.</summary>
    public bool CoverChosenByUser { get; set; }

    /// <summary>When the store last answered that it has no cover, in Unix seconds.</summary>
    public long CoverCheckedAt { get; set; }

    public bool Favorite { get; set; }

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
