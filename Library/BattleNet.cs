using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GameLauncher.Library;

/// <summary>
/// Reads which games Battle.net has installed from the list its updater keeps on this PC. Never signs in or goes online.
/// </summary>
public static partial class BattleNet
{
    /// <summary>Marks a game that Battle.net has to start. How to ask it to is in the game's arguments.</summary>
    public const string Address = "battlenet:";

    /// <param name="Code">Tells Battle.net to start the game. Null where it only offers to open the game's page.</param>
    /// <param name="Category">For the automatic categories, since many of these aren't in Steam's store.</param>
    private sealed record Title(string Name, string? Code, string Category);

    /// <summary>By the id or product code in Battle.net's list, which has no names in it.</summary>
    private static readonly Dictionary<string, Title> Titles = MakeTitles();

    /// <summary>Battle.net's own parts, listed among the games.</summary>
    private static readonly string[] NotGames = ["agent", "bna", "battle.net"];

    public static string? CategoryOf(Game game) =>
        game.Source == GameSource.BattleNet ? Look(game.Id[IdOf("").Length..])?.Category : null;

    private static Title? Look(string id) => Titles.GetValueOrDefault(id) ?? Titles.GetValueOrDefault(Language().Replace(id, ""));

    /// <summary>The installed games, or null if Battle.net isn't on this PC.</summary>
    public static List<Game>? Find()
    {
        var list = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Battle.net\Agent\product.db");
        return File.Exists(list) ? Read(ReadShared(list)) : FindClient() is null ? null : [];
    }

    public static string? FindClient()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var uninstall = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Battle.net");
        string?[] folders =
        [
            uninstall?.GetValue("InstallLocation") as string,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Battle.net"),
        ];
        return folders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => Path.Combine(f!.Trim('"'), "Battle.net.exe")).FirstOrDefault(File.Exists);
    }

    /// <summary>Battle.net may be writing to it at this moment, so don't ask to have the file alone.</summary>
    private static byte[] ReadShared(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    /// <summary>
    /// The list is in Google's protobuf format. The parts used here: field 1 is one install each, holding its id (1),
    /// product code (2), settings (3) with the folder (1), and state (4) with the basics (1): installed (1), playable (2).
    /// </summary>
    /// <exception cref="IOException">The list is damaged or half written.</exception>
    public static List<Game> Read(byte[] list)
    {
        if (list.Length == 0) throw new IOException("Battle.net's list of games is empty.");
        var games = new List<Game>();
        foreach (var install in Messages(list, 1))
        {
            var id = Text(install, 1);
            var product = Text(install, 2);
            var root = Messages(install, 3).Select(s => Text(s, 1)).FirstOrDefault(p => p.Length > 0);
            if (id.Length == 0 || root is null || NotGames.Contains(product) || NotGames.Contains(id)) continue;
            if (Messages(install, 4).SelectMany(s => Messages(s, 1)).FirstOrDefault() is { } state && !IsOn(state, 1) && !IsOn(state, 2)) continue; // Still downloading.
            if (!Path.IsPathFullyQualified(root) || !Directory.Exists(root)) continue;

            root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            if (games.All(g => g.Id != IdOf(id))) games.Add(Make(id, product, root, games));
        }
        return games;
    }

    private static string IdOf(string id) => "battlenet:" + id;

    private static Game Make(string id, string product, string root, List<Game> soFar)
    {
        var title = Look(id) ?? Look(product);
        var name = title?.Name ?? Names.FromFolder(Path.GetFileName(root));
        if (soFar.Any(g => g.Name == name)) name += $" ({id})";
        return new Game
        {
            Id = IdOf(id),
            Source = GameSource.BattleNet,
            Name = name,
            Folder = OwnFolder(root, product),
            LaunchUri = Address,
            Arguments = title?.Code is { } code
                ? $"--exec=\"launch {code}\""
                : $"--game={id} --gamepath=\"{root}\" --productcode={product}",
        };
    }

    /// <summary>
    /// World of Warcraft and its Classic versions share one folder, with a folder inside for each. A small file in there
    /// says which is which, on the line under its heading.
    /// </summary>
    private static string OwnFolder(string root, string product)
    {
        foreach (var dir in Directory.EnumerateDirectories(root, "_*_"))
        {
            var note = Path.Combine(dir, ".flavor.info");
            if (File.Exists(note) && File.ReadLines(note).Skip(1).FirstOrDefault()?.Trim() == product) return dir;
        }
        return root;
    }

    // ---- Protobuf: a run of numbered fields, each a number, a fixed-size value or a block of bytes ---

    private static string Text(byte[] message, int field) =>
        Fields(message).FirstOrDefault(f => f.Number == field && f.Bytes is not null).Bytes is { } bytes ? Encoding.UTF8.GetString(bytes) : "";

    private static bool IsOn(byte[] message, int field) => Fields(message).Any(f => f.Number == field && f.Bytes is null && f.Value != 0);

    private static IEnumerable<byte[]> Messages(byte[] message, int field) =>
        Fields(message).Where(f => f.Number == field && f.Bytes is not null).Select(f => f.Bytes!);

    private static IEnumerable<(int Number, ulong Value, byte[]? Bytes)> Fields(byte[] message)
    {
        for (var at = 0; at < message.Length;)
        {
            var key = Number(message, ref at);
            var number = (int)(key >> 3);
            switch (key & 7)
            {
                case 0: yield return (number, Number(message, ref at), null); break;
                case 1: Skip(message, ref at, 8); break;
                case 5: Skip(message, ref at, 4); break;
                case 2:
                    var length = Number(message, ref at);
                    var start = at;
                    Skip(message, ref at, length);
                    yield return (number, 0, message[start..at]);
                    break;
                default: throw Damaged();
            }
        }
    }

    private static ulong Number(byte[] message, ref int at)
    {
        ulong value = 0;
        for (var shift = 0; shift < 64; shift += 7)
        {
            if (at >= message.Length) throw Damaged();
            var next = message[at++];
            value |= (ulong)(next & 0x7F) << shift;
            if (next < 0x80) return value;
        }
        throw Damaged();
    }

    private static void Skip(byte[] message, ref int at, ulong length)
    {
        if (length > (ulong)(message.Length - at)) throw Damaged();
        at += (int)length;
    }

    private static IOException Damaged() => new("Battle.net's list of games couldn't be read. Try again in a moment.");

    /// <summary>Some ids end in the language that was installed, such as "diablo3_engb".</summary>
    [GeneratedRegex("_[a-z]{4}$")]
    private static partial Regex Language();

    private static Dictionary<string, Title> MakeTitles()
    {
        var titles = new Dictionary<string, Title>(StringComparer.OrdinalIgnoreCase);
        Add("World of Warcraft", "WoW", Categories.RolePlaying, "wow");
        Add("World of Warcraft Classic", null, Categories.RolePlaying, "wow_classic");
        Add("World of Warcraft Classic Era", null, Categories.RolePlaying, "wow_classic_era");
        Add("World of Warcraft Classic Anniversary", null, Categories.RolePlaying, "wow_anniversary", "wow_classic_anniversary");
        Add("World of Warcraft Public Test Realm", null, Categories.RolePlaying, "wowt");
        Add("Diablo", "D1", Categories.RolePlaying, "d1");
        Add("Diablo II: Resurrected", "OSI", Categories.RolePlaying, "osi");
        Add("Diablo III", "D3", Categories.RolePlaying, "diablo3", "d3");
        Add("Diablo IV", "Fen", Categories.RolePlaying, "fenris", "fen");
        Add("Diablo Immortal", "ANBS", Categories.RolePlaying, "anbs");
        Add("StarCraft", "S1", Categories.Strategy, "s1");
        Add("StarCraft II", "S2", Categories.Strategy, "s2");
        Add("Warcraft: Orcs & Humans", "W1", Categories.Strategy, "w1");
        Add("Warcraft: Remastered", "W1R", Categories.Strategy, "w1r");
        Add("Warcraft II: Battle.net Edition", "W2", Categories.Strategy, "w2");
        Add("Warcraft II: Remastered", "W2R", Categories.Strategy, "w2r");
        Add("Warcraft III: Reforged", "W3", Categories.Strategy, "w3");
        Add("Warcraft Rumble", "GRY", Categories.Strategy, "gryphon", "gry");
        Add("Hearthstone", "WTCG", Categories.Strategy, "hs_beta", "hsb");
        Add("Heroes of the Storm", "Hero", Categories.Strategy, "heroes", "hero");
        Add("Overwatch", "Pro", Categories.Shooters, "prometheus", "pro");
        Add("Blizzard Arcade Collection", "RTRO", Categories.Action, "rtro");
        Add("Call of Duty", "AUKS", Categories.Shooters, "auks");
        Add("Call of Duty: Black Ops 4", "VIPR", Categories.Shooters, "viper", "vipr");
        Add("Call of Duty: Black Ops Cold War", "ZEUS", Categories.Shooters, "zeus");
        Add("Call of Duty: Modern Warfare", "ODIN", Categories.Shooters, "odin");
        Add("Call of Duty: Modern Warfare 2 Campaign Remastered", "LAZR", Categories.Shooters, "lazarus", "lazr");
        Add("Call of Duty: Modern Warfare III", "PNTA", Categories.Shooters, "pinta", "pnta");
        Add("Call of Duty: Vanguard", "FORE", Categories.Shooters, "fore");
        Add("Crash Bandicoot 4: It's About Time", "WLBY", Categories.Platformers, "wlby");
        Add("Tony Hawk's Pro Skater 3 + 4", "LBRA", Categories.Sports, "libra", "lbra");
        Add("DOOM: The Dark Ages", "ARIS", Categories.Shooters, "aris");
        Add("Sea of Thieves", "SCOR", Categories.Adventure, "scorpio", "scor");
        Add("The Outer Worlds 2", "ARK", Categories.RolePlaying, "arkansas", "ark");
        Add("Avowed", "AQUA", Categories.RolePlaying, "aqua");
        return titles;

        void Add(string name, string? code, string category, params string[] ids)
        {
            foreach (var id in ids) titles[id] = new Title(name, code, category);
        }
    }
}
