using System.Diagnostics;
using System.Runtime.InteropServices;
using GameLauncher.Library;

namespace GameLauncher.Platform;

public static class GameRunner
{
    public static void Start(Game game)
    {
        if (game.Source == GameSource.Steam)
        {
            Open("steam://rungameid/" + game.SteamAppId);
            return;
        }

        if (game.LaunchUri is { } address)
        {
            Open(address);
            return;
        }

        if (!File.Exists(game.ExePath)) throw new FileNotFoundException("Its .exe is missing. Right-click the tile to choose another.");
        Process.Start(new ProcessStartInfo(game.ExePath)
        {
            UseShellExecute = true, // Lets Windows ask for administrator rights when a game needs them.
            Arguments = game.Arguments ?? "",
            WorkingDirectory = game.WorkingFolder ?? Path.GetDirectoryName(game.ExePath),
        })?.Dispose();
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
