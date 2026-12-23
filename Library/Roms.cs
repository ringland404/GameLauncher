using System.Text.RegularExpressions;

namespace GameLauncher.Library;

/// <summary>Games that are a file for an emulator: which files those are, what plays them, and how to ask it to.</summary>
public static partial class Roms
{
    /// <summary>File types that can't be anything else, so a folder scan may pick them up.</summary>
    private static readonly HashSet<string> Certain = new(
    [
        ".nds", ".dsi", ".srl", ".gba", ".agb", ".gb", ".gbc", ".3ds", ".3dsx", ".cci", ".cxi", ".nes", ".fds", ".unf", ".sfc", ".smc", ".n64", ".z64", ".v64",
        ".gcm", ".gcz", ".rvz", ".wbfs", ".wia", ".smd", ".sms", ".gg", ".32x", ".gdi", ".cso", ".pbp",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>File types that are often something else. Fine when the user picks one, but a scan leaves them alone.</summary>
    private static readonly HashSet<string> Possible = new([".iso", ".bin", ".cue", ".chd", ".cdi", ".m3u", ".md", ".wud", ".wux", ".zip", ".7z"], StringComparer.OrdinalIgnoreCase);

    /// <param name="Program">What its .exe starts with. Many have a version number after that.</param>
    /// <param name="Options">Needed before the game's path, so it goes straight to the game and closes with it.</param>
    /// <param name="Plays">File types that surely belong to it. Any other emulator can still be chosen by hand.</param>
    private sealed record Emulator(string Program, string Options, string[] Plays);

    private static readonly Emulator[] Emulators =
    [
        new("desmume", "", [".nds", ".srl"]),
        new("melonds", "", [".nds", ".dsi", ".srl"]),
        new("mgba", "", [".gba", ".agb", ".gb", ".gbc"]),
        new("visualboyadvance", "", [".gba", ".agb", ".gb", ".gbc"]),
        new("citra-qt", "", [".3ds", ".3dsx", ".cci", ".cxi"]),
        new("azahar", "", [".3ds", ".3dsx", ".cci", ".cxi"]),
        new("lime3ds", "", [".3ds", ".3dsx", ".cci", ".cxi"]),
        new("mesen", "", [".nes", ".fds", ".unf", ".sfc", ".smc"]),
        new("snes9x", "", [".sfc", ".smc"]),
        new("bsnes", "", [".sfc", ".smc"]),
        new("project64", "", [".n64", ".z64", ".v64"]),
        new("simple64-gui", "--nogui", [".n64", ".z64", ".v64"]),
        new("rmg", "--nogui -q", [".n64", ".z64", ".v64"]),
        new("dolphin", "-b -e", [".gcm", ".gcz", ".rvz", ".wbfs", ".wia"]),
        new("flycast", "", [".gdi"]),
        new("redream", "", [".gdi"]),
        new("ppsspp", "", [".cso", ".pbp"]),
        new("pcsx2", "-batch", []),
        new("duckstation", "-batch", []),
        new("rpcs3", "--no-gui", []),
        new("xemu", "-dvd_path", []),
    ];

    /// <summary>RetroArch is a shell around many emulators, its cores, and has to be told which to use. Best first.</summary>
    private static readonly (string[] Plays, string[] Cores)[] RetroArch =
    [
        ([".nds", ".dsi", ".srl"], ["melondsds", "melonds", "desmume", "desmume2015"]),
        ([".gba", ".agb"], ["mgba", "vbam", "vba_next", "gpsp"]),
        ([".gb", ".gbc"], ["gambatte", "sameboy", "gearboy", "mgba"]),
        ([".3ds", ".3dsx", ".cci", ".cxi"], ["azahar", "citra", "citra2018"]),
        ([".nes", ".fds", ".unf"], ["mesen", "nestopia", "fceumm", "quicknes"]),
        ([".sfc", ".smc"], ["snes9x", "bsnes", "snes9x2010"]),
        ([".n64", ".z64", ".v64"], ["mupen64plus_next", "parallel_n64"]),
        ([".smd", ".md", ".sms", ".gg"], ["genesis_plus_gx", "picodrive"]),
        ([".32x"], ["picodrive"]),
        ([".gcm", ".gcz", ".rvz", ".wbfs", ".wia"], ["dolphin"]),
        ([".gdi", ".cdi"], ["flycast"]),
        ([".cso", ".pbp"], ["ppsspp"]),
    ];

    /// <summary>For a file window.</summary>
    public static string Pattern => string.Join(';', Certain.Concat(Possible).Select(e => "*" + e));

    public static bool IsRom(string path) => Path.GetExtension(path) is var type && (Certain.Contains(type) || Possible.Contains(type));

    /// <summary>The ones in a folder and a few levels below it.</summary>
    public static IEnumerable<string> In(string folder) =>
        Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
                 .Where(f => Certain.Contains(Path.GetExtension(f)));

    public static bool IsEmulator(string? exe) => exe is not null && (IsRetroArch(exe) || Find(exe) is not null);

    private static bool IsRetroArch(string exe) => Path.GetFileName(exe).Equals("retroarch.exe", StringComparison.OrdinalIgnoreCase);
    private static Emulator? Find(string exe) => Emulators.FirstOrDefault(e => Path.GetFileName(exe).StartsWith(e.Program, StringComparison.OrdinalIgnoreCase));

    /// <summary>The emulator the user chose for this type of file before, or one that is close by or in the library already.</summary>
    public static string? SuggestEmulator(string rom, Settings settings, IEnumerable<Game> library)
    {
        var type = Path.GetExtension(rom).ToLowerInvariant();
        if (settings.Emulators?.GetValueOrDefault(type) is { } chosen && File.Exists(chosen)) return chosen;

        var here = Path.GetDirectoryName(rom);
        var above = Path.GetDirectoryName(here);
        return Programs(here).Concat(Programs(above)).Concat(Below(here).SelectMany(Programs)).Concat(Below(above).SelectMany(Programs))
            .Concat(library.Select(g => g.ExePath).OfType<string>().Where(File.Exists))
            .FirstOrDefault(exe => Find(exe)?.Plays.Contains(type) == true || (IsRetroArch(exe) && FindCore(exe, type) is not null));

        static IEnumerable<string> Programs(string? folder) => List(folder, f => Directory.GetFiles(f, "*.exe"));
        // A whole drive or a huge folder isn't worth going through.
        static IEnumerable<string> Below(string? folder) => folder is null || Path.GetDirectoryName(folder) is null ? [] : List(folder, Directory.GetDirectories).Take(60);
        static string[] List(string? folder, Func<string, string[]> look)
        {
            try { return folder is null ? [] : look(folder); }
            catch (Exception e) when (Stores.IsReadError(e)) { return []; }
        }
    }

    private static string? FindCore(string retroArch, string type) =>
        RetroArch.FirstOrDefault(r => r.Plays.Contains(type)).Cores?
            .Select(c => Path.Combine(Path.GetDirectoryName(retroArch)!, "cores", c + "_libretro.dll")).FirstOrDefault(File.Exists);

    /// <summary>Why this emulator can't be told to open this file, or null.</summary>
    public static string? ProblemWith(string emulator, string rom) =>
        IsRetroArch(emulator) && FindCore(emulator, Path.GetExtension(rom).ToLowerInvariant()) is null
            ? $"RetroArch has no core the launcher knows for {Path.GetExtension(rom)} files. Install one in RetroArch, or choose the console's own emulator." : null;

    /// <summary>What to start the emulator with, so it opens the game right away.</summary>
    /// <param name="extra">The user's own arguments. The game's path has to come last.</param>
    public static string Arguments(string emulator, string rom, string? extra)
    {
        var options = IsRetroArch(emulator)
            ? FindCore(emulator, Path.GetExtension(rom).ToLowerInvariant()) is { } core ? $"-L \"{core}\"" : ""
            : Find(emulator)?.Options;
        // The option that takes the path has to stay right in front of it.
        return string.Join(' ', new[] { extra, options, $"\"{rom}\"" }.Where(a => !string.IsNullOrEmpty(a)));
    }

    /// <summary>"0168 - Legend of Zelda, The - Phantom Hourglass (USA) [!].nds" becomes "The Legend of Zelda - Phantom Hourglass".</summary>
    public static string NameOf(string rom)
    {
        var file = Path.GetFileNameWithoutExtension(rom);
        var name = Tags().Replace(Number().Replace(file, ""), "").Trim();
        name = Article().Replace(name, "$2 $1");
        if (!name.Contains(' ')) name = name.Replace('_', ' ');
        return name.Length > 0 ? name : file;
    }

    [GeneratedRegex(@"\s*(\([^)]*\)|\[[^\]]*\])")] private static partial Regex Tags();
    [GeneratedRegex(@"^\d{4} - ")] private static partial Regex Number();
    [GeneratedRegex(@"^(.+?), (The|A|An)(?= - |$)")] private static partial Regex Article();
}
