using System.Text.RegularExpressions;

namespace GameLauncher.Library;

/// <summary>Finds the .exe that most likely starts the game in a folder.</summary>
public static partial class ExePicker
{
    private const int DefaultDepth = 5;
    private const int MaxFoldersPerGame = 600;

    private sealed record Candidate(string Path, long Size, int Depth, int Score);

    /// <summary>
    /// Searches level by level. An .exe named like the folder wins, the one closest to the top first
    /// (that is the real entry point for Unreal games). With no match, it is the biggest .exe on the
    /// first level that has any, because the biggest overall is often a tool deep inside the game.
    /// </summary>
    public static string? Pick(string gameFolder, string title, int maxDepth = DefaultDepth)
    {
        var wanted = Names.SearchKey(title);
        var initials = Initials(title);
        List<Candidate>? firstLevel = null;
        var level = new List<string> { gameFolder };
        var visited = 0;

        for (var depth = 0; depth <= maxDepth && level.Count > 0; depth++)
        {
            var found = new List<Candidate>();
            var next = new List<string>();

            foreach (var folder in level)
            {
                if (++visited > MaxFoldersPerGame) break;
                try
                {
                    foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                    {
                        if (entry is DirectoryInfo dir)
                        {
                            if (!IsSkippedFolder(dir.Name) && dir.LinkTarget is null) next.Add(dir.FullName);
                        }
                        else if (entry is FileInfo file
                                 && file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)
                                 && !IsNotAGame(file.Name))
                        {
                            var score = Score(Path.GetFileNameWithoutExtension(file.Name), wanted, initials);
                            found.Add(new Candidate(file.FullName, file.Length, depth, score));
                        }
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Unreadable folder: carry on with the rest.
                }
            }

            var match = found.Where(c => c.Score > 0)
                             .OrderByDescending(c => c.Score).ThenByDescending(c => c.Size)
                             .FirstOrDefault();
            if (match is not null) return match.Path;

            if (firstLevel is null && found.Count > 0) firstLevel = found;
            level = next;
        }

        return firstLevel?.OrderByDescending(c => c.Size).First().Path;
    }

    /// <summary>Uninstallers, crash reporters, setup files and helper processes.</summary>
    public static bool IsNotAGame(string fileName) => SkippedFile().IsMatch(fileName);

    /// <summary>True when the .exe is named after the game.</summary>
    public static bool Matches(string exePath, string title) =>
        Score(Path.GetFileNameWithoutExtension(exePath), Names.SearchKey(title), Initials(title)) > 0;

    /// <summary>Folders that hold installers, mods or engine data instead of a game.</summary>
    public static bool IsSkippedFolder(string name) => SkippedFolder().IsMatch(name);

    private static int Score(string exeName, string wanted, string initials)
    {
        var exe = Names.SearchKey(BuildSuffix().Replace(exeName, ""));
        if (exe.Length == 0 || wanted.Length == 0) return 0;

        int score;
        if (exe == wanted) score = 100;
        else if (exe.Length >= 3 && wanted.Contains(exe)) score = 80;
        else if (wanted.Length >= 3 && exe.Contains(wanted)) score = 75;
        else if (CommonPrefix(exe, wanted) >= 5) score = 60;
        else if (initials.Length >= 3 && exe == initials) score = 50;
        else return 0;

        // "GameServer.exe" next to "Game.exe" should lose, but still beat an unrelated file.
        return SideProgram().IsMatch(exeName) ? score - 45 : score;
    }

    private static int CommonPrefix(string a, string b)
    {
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        return i;
    }

    private static string Initials(string title) => string.Concat(
        title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToLowerInvariant(w[0])));

    [GeneratedRegex(@"unins|setup|install|redist|dotnet|directx|oalinst|prereq|crash|report|dumper|createdump|
                      helper|handler|subprocess|webengine|cefprocess|cefsharp|browser|proxy|
                      easyanticheat|anticheat|beservice|battleye|touchup|cleanup|updater|patcher|
                      ^7z|^ffmpeg|^python|^node\.exe|physx",
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SkippedFile();

    [GeneratedRegex(@"^(_*(common)?redist.*|_*installer.*|directx|dotnet.*|vcredist.*|support|crashreport.*|
                      easyanticheat.*|battleye|\.git|__macosx|mods|.*_data|\$recycle\.bin)$",
        RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SkippedFolder();

    [GeneratedRegex(@"[-_. ]?(win(64|32)|x64|x86|shipping|gdk|wingdk|dx1[12]|vulkan)\b", RegexOptions.IgnoreCase)]
    private static partial Regex BuildSuffix();

    [GeneratedRegex(@"server|editor|config|settings|launcher|benchmark|tool", RegexOptions.IgnoreCase)]
    private static partial Regex SideProgram();
}
