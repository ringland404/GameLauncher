namespace GameLauncher.Library;

/// <summary>The ready-made categories, and what makes a game belong to one.</summary>
public static class Categories
{
    public const string Action = "Action", Adventure = "Adventure", RolePlaying = "Role-playing", Shooters = "Shooters", Strategy = "Strategy",
        Simulation = "Simulation", Racing = "Racing", Sports = "Sports", Fighting = "Fighting", Platformers = "Platformers", Puzzle = "Puzzle",
        Horror = "Horror", Survival = "Survival", Emulation = "Emulation";

    public const int MaxNameLength = 24;

    public static readonly string[] ReadyMade =
        [Shooters, RolePlaying, Action, Adventure, Strategy, Simulation, Emulation, Racing, Sports, Fighting, Platformers, Puzzle, Horror, Survival];

    /// <summary>A tag counts when it gets at least this much of the votes that the game's top tag has.</summary>
    private const double Share = 0.48;

    /// <summary>The numbers of the tags that players give games in Steam's store.</summary>
    private static readonly Dictionary<int, string> Tags = new()
    {
        [19] = Action, [21] = Adventure,
        [122] = RolePlaying, [4231] = RolePlaying, [4434] = RolePlaying, [4474] = RolePlaying, [21725] = RolePlaying, [1754] = RolePlaying,
        [1774] = Shooters, [1663] = Shooters, [3814] = Shooters, [620519] = Shooters,
        [9] = Strategy, [1741] = Strategy, [1676] = Strategy, [4364] = Strategy, [1670] = Strategy, [1645] = Strategy, [1666] = Strategy,
        [599] = Simulation, [15045] = Simulation, [16598] = Simulation, [87918] = Simulation, [10235] = Simulation, [220585] = Simulation, [4328] = Simulation,
        [699] = Racing, [701] = Sports,
        [1743] = Fighting, [4736] = Fighting, [6506] = Fighting,
        [1625] = Platformers, [5379] = Platformers, [5395] = Platformers,
        [1664] = Puzzle, [5537] = Puzzle,
        [1667] = Horror, [3978] = Horror,
        [1662] = Survival, [1100689] = Survival,
    };

    private static readonly string[] Emulators =
    [
        "retroarch", "dolphin", "dolphinemulator", "pcsx2", "rpcs3", "ppsspp", "duckstation", "cemu", "ryujinx", "yuzu", "suyu", "citron",
        "xemu", "xenia", "xeniacanary", "mgba", "visualboyadvance", "snes9x", "bsnes", "mesen", "nestopia", "fceux", "project64", "mupen64plus",
        "simple64", "citra", "azahar", "lime3ds", "desmume", "melonds", "mame", "epsxe", "redream", "flycast", "vita3k", "shadps4",
        "scummvm", "dosbox", "dosboxx", "dosboxstaging", "bizhawk", "emuhawk", "kegafusion", "winuae", "bluestacks",
    ];

    /// <summary>What can be told without asking anyone: emulators, and Battle.net's own games.</summary>
    public static List<string>? KnownFor(Game game)
    {
        if (IsEmulator(game.Name) || IsEmulator(Path.GetFileNameWithoutExtension(game.ExePath))) return [Emulation];
        return BattleNet.CategoryOf(game) is { } category ? [category] : null;
    }

    private static bool IsEmulator(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        // "pcsx2-qt", "PPSSPPWindows64" and "snes9x-x64" are all named after the emulator, with the kind of build added.
        var key = Names.SearchKey(name);
        foreach (var ending in new[] { "avx2", "sse4", "qt", "x64", "x86", "win64", "windows64", "windows", "64", "releaseltcg" })
            if (key.EndsWith(ending, StringComparison.Ordinal) && !Emulators.Contains(key)) key = key[..^ending.Length];
        return Emulators.Contains(key);
    }

    /// <summary>The categories that fit a game's tags in Steam's store, given with how many votes each tag has.</summary>
    public static List<string> FromTags(IReadOnlyList<(int Tag, int Votes)> tags)
    {
        if (tags.Count == 0) return [];
        var enough = tags.Max(t => t.Votes) * Share;
        return [.. tags.Where(t => t.Votes >= enough && Tags.ContainsKey(t.Tag)).Select(t => Tags[t.Tag]).Distinct()];
    }

    public static bool Same(string a, string b) => string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);
}
