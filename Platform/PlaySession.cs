using System.Diagnostics;
using System.Runtime.InteropServices;
using GameLauncher.Library;
using Microsoft.Win32.SafeHandles;

namespace GameLauncher.Platform;

/// <summary>
/// Times one run of a non-Steam game. Many games start through a small launcher that closes again, so this follows
/// any program from the game's folder. While one is open it waits on Windows to report the exit, which costs no CPU.
/// </summary>
public sealed class PlaySession
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(4);
    private const int StartTries = 45; // About three minutes, for slow first starts.
    private const int HandoverTries = 5; // A gap between a launcher closing and its game opening.

    private static readonly long LongRun = TimeSpan.FromMinutes(1).Ticks;

    private readonly string? _program;
    private readonly HashSet<int> _alreadyOpen;
    private long _firstSeen = -1, _lastSeen;
    private bool _open;

    public Game Game { get; }

    /// <summary>
    /// Something ran for over a minute and closed, so it was the game and not a small launcher that opens it.
    /// Raised at once, on a background thread, while <see cref="RunAsync"/> still waits in case more follows.
    /// </summary>
    public event Action? LongRunEnded;

    /// <summary>Call before starting the game, so programs that were open already aren't mistaken for it.</summary>
    /// <param name="program">What is started instead of the game, such as a mod manager. The game counts as open while it is.</param>
    public PlaySession(Game game, string? program = null)
    {
        Game = game;
        _program = program;
        _alreadyOpen = [.. Find().Select(p => p.Id)];
    }

    /// <summary>Seconds played so far. Time the PC spent asleep doesn't count.</summary>
    public long Seconds => _firstSeen < 0 ? 0 : ((_open ? AwakeTime() : _lastSeen) - _firstSeen) / TimeSpan.TicksPerSecond;

    /// <summary>Finishes once the game has closed, or never showed up.</summary>
    public Task RunAsync() => Task.Run(async () =>
    {
        for (var tries = StartTries; tries > 0;)
        {
            var program = Find().FirstOrDefault(p => !_alreadyOpen.Contains(p.Id));
            if (program.Id == 0)
            {
                tries--;
                await Task.Delay(CheckEvery);
                continue;
            }

            if (_firstSeen < 0) _firstSeen = AwakeTime();
            _open = true;
            var opened = AwakeTime();
            await ExitOf(program.Id);
            _lastSeen = AwakeTime();
            _open = false;
            tries = HandoverTries;
            if (_lastSeen - opened > LongRun) LongRunEnded?.Invoke();
        }
    });

    private IEnumerable<(int Id, string Path)> Find()
    {
        var folder = Game.Folder is null || Game.Rom is not null ? null : Path.TrimEndingDirectorySeparator(Game.Folder) + Path.DirectorySeparatorChar;
        // Windows can run Xbox games from its own locked folder, under their package name.
        var package = Game.Source == GameSource.Xbox ? $@"\WindowsApps\{Game.Id["xbox:".Length..]}_" : null;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (PathOf(process.Id) is not { } path) continue;
                var isGame = string.Equals(path, Game.ExePath, StringComparison.OrdinalIgnoreCase)
                             || string.Equals(path, _program, StringComparison.OrdinalIgnoreCase)
                             || (((folder is not null && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                                  || (package is not null && path.Contains(package, StringComparison.OrdinalIgnoreCase)))
                                 && !ExePicker.IsNotAGame(Path.GetFileName(path)));
                if (isGame) yield return (process.Id, path);
            }
        }
    }

    private static async Task ExitOf(int processId)
    {
        const uint synchronize = 0x00100000;
        var handle = OpenProcess(synchronize, false, processId);
        if (handle == 0)
        {
            // Windows won't let us wait on a game running as administrator, so look in on it now and then.
            while (PathOf(processId) is not null) await Task.Delay(TimeSpan.FromSeconds(15));
            return;
        }

        using var exited = new ManualResetEvent(false);
        exited.SafeWaitHandle = new SafeWaitHandle(handle, ownsHandle: true);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wait = ThreadPool.RegisterWaitForSingleObject(exited, (_, _) => done.SetResult(), null, Timeout.Infinite, executeOnlyOnce: true);
        await done.Task;
        wait.Unregister(null);
    }

    public static string? PathOf(int processId)
    {
        const uint queryLimitedInformation = 0x1000;
        var handle = OpenProcess(queryLimitedInformation, false, processId);
        if (handle == 0) return null;
        try
        {
            var buffer = new char[1024];
            var length = buffer.Length;
            return QueryFullProcessImageName(handle, 0, buffer, ref length) ? new string(buffer, 0, length) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static long AwakeTime()
    {
        QueryUnbiasedInterruptTime(out var ticks);
        return (long)ticks;
    }

    [DllImport("kernel32.dll")] private static extern nint OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] path, ref int length);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll")] private static extern bool QueryUnbiasedInterruptTime(out ulong ticks);
}
