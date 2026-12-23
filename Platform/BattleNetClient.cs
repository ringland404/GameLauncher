using System.Diagnostics;
using GameLauncher.Library;

namespace GameLauncher.Platform;

/// <summary>Asks the Battle.net app to start a game. It ignores that while it is still opening, so it is opened first if needed.</summary>
public static class BattleNetClient
{
    private const int ProcessesWhenReady = 5; // It runs as a handful of processes, and the last ones only appear with its window.
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1), Settle = TimeSpan.FromSeconds(5);

    public static void Start(string arguments)
    {
        var client = BattleNet.FindClient() ?? throw new FileNotFoundException("Battle.net wasn't found on this PC.");
        if (Running(client) > 0)
        {
            Run(client, arguments);
            return;
        }
        Run(client, "");
        _ = Task.Run(async () =>
        {
            var until = DateTime.UtcNow + Patience;
            while (Running(client) < ProcessesWhenReady && DateTime.UtcNow < until) await Task.Delay(1000);
            await Task.Delay(Settle);
            try { Run(client, arguments); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { } // Its window is open, so the user can go on from there.
        });
    }

    private static int Running(string client)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(client));
        foreach (var process in processes) process.Dispose();
        return processes.Length;
    }

    private static void Run(string client, string arguments) =>
        Process.Start(new ProcessStartInfo(client) { UseShellExecute = true, Arguments = arguments, WorkingDirectory = Path.GetDirectoryName(client) })?.Dispose();
}
