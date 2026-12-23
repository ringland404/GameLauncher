using System.Diagnostics;
using System.Runtime.InteropServices;
using GameLauncher.Library;

namespace GameLauncher.Platform;

public static class GameRunner
{
    private static readonly TimeSpan HeadStart = TimeSpan.FromSeconds(2);

    /// <summary>True if extra arguments reach the game. Most stores start their games without passing any along.</summary>
    public static bool TakesArguments(Game game) => game.StartsDirectly || game.Source == GameSource.Steam;

    /// <summary>Starts a game the way the user set it up. Without options it is simply started.</summary>
    public static async Task StartAsync(Game game, LaunchOptions? options)
    {
        if (options?.OpenFirst is { } first)
        {
            if (!File.Exists(first)) throw new FileNotFoundException("The program to open first is missing. Right-click the tile and check its launch options.");
            if (!IsOpen(first))
            {
                Run(first, null, Path.GetDirectoryName(first), asAdmin: false);
                await Task.Delay(HeadStart);
            }
        }

        if (options?.Program is { } program)
        {
            if (!File.Exists(program)) throw new FileNotFoundException($"The program for “{options.Name}” is missing. Right-click the tile and check its launch options.");
            Run(program, options.Arguments, Path.GetDirectoryName(program), options.AsAdmin);
        }
        else if (options is null || (options.Arguments is null && !options.AsAdmin)) Start(game);
        else if (game.StartsDirectly)
        {
            CheckExe(game);
            Run(game.ExePath!, ArgumentsFor(game, options.Arguments),
                game.WorkingFolder ?? Path.GetDirectoryName(game.ExePath), options.AsAdmin);
        }
        else if (game.Source == GameSource.Steam && options.Arguments is { } arguments && SteamLibrary.FindSteam() is { } steam)
            Run(Path.Combine(steam, "steam.exe"), $"-applaunch {game.SteamAppId} {arguments}", steam, asAdmin: false);
        else Start(game);
    }

    private static bool IsOpen(string program)
    {
        var open = false;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(program)))
        {
            using (process) open |= FolderImport.Same(PlaySession.PathOf(process.Id), program);
        }
        return open;
    }

    private static void Run(string program, string? arguments, string? folder, bool asAdmin) =>
        Process.Start(new ProcessStartInfo(program)
        {
            UseShellExecute = true, // Lets Windows ask for administrator rights when a game needs them.
            Arguments = arguments ?? "", WorkingDirectory = folder, Verb = asAdmin ? "runas" : "",
        })?.Dispose();

    private static void CheckExe(Game game)
    {
        if (game.Rom is { } rom)
        {
            if (!File.Exists(rom)) throw new FileNotFoundException("The game's file is missing. Right-click the tile to find it again.");
            if (!File.Exists(game.ExePath)) throw new FileNotFoundException("Its emulator is missing. Right-click the tile to find it again.");
            if (Roms.ProblemWith(game.ExePath, rom) is { } problem) throw new FileNotFoundException(problem);
        }
        if (!File.Exists(game.ExePath)) throw new FileNotFoundException("Its .exe is missing. Right-click the tile to find it again.");
    }

    private static string ArgumentsFor(Game game, string? extra)
    {
        var own = string.Join(' ', new[] { game.Arguments, extra }.Where(a => !string.IsNullOrEmpty(a)));
        return game.Rom is { } rom ? Roms.Arguments(game.ExePath!, rom, own) : own;
    }

    public static void Start(Game game)
    {
        if (game.Source == GameSource.Steam)
        {
            Open("steam://rungameid/" + game.SteamAppId);
            return;
        }

        if (game.Source == GameSource.BattleNet)
        {
            BattleNetClient.Start(game.Arguments ?? "");
            return;
        }

        if (game.LaunchUri is { } address)
        {
            Open(address);
            return;
        }

        CheckExe(game);
        Run(game.ExePath!, ArgumentsFor(game, null), game.WorkingFolder ?? Path.GetDirectoryName(game.ExePath), asAdmin: false);
    }

    public static void Open(string target) =>
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();

    /// <summary>Hands memory back to Windows, so the game can have it while the launcher sits in the tray.</summary>
    public static void ReleaseMemory()
    {
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
    }

    [DllImport("kernel32.dll")] private static extern nint GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(nint process, nint min, nint max);
}
