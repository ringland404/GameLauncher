using Microsoft.Win32;

namespace GameLauncher.Platform;

/// <summary>Starting with Windows, through the same per-user list that Task Manager's Startup apps page shows.</summary>
public static class Startup
{
    /// <summary>Tells the launcher to open in the tray instead of showing its window.</summary>
    public const string TrayArgument = "--tray";

    private const string Name = "GameLauncher";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private static string Command => $"\"{Environment.ProcessPath}\" {TrayArgument}";

    /// <summary>Read from Windows each time, since it can also be switched off in Task Manager.</summary>
    public static bool Enabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            // An odd first byte is how Windows marks an entry as switched off.
            var switchedOff = approved?.GetValue(Name) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
            return run?.GetValue(Name) is string && !switchedOff;
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (!value)
            {
                run.DeleteValue(Name, throwOnMissingValue: false);
                return;
            }
            run.SetValue(Name, Command);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(Name, throwOnMissingValue: false);
        }
    }

    /// <summary>Points Windows at this copy if the one it was set up with has been moved or deleted.</summary>
    public static void Repair()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (run?.GetValue(Name) is string saved && !File.Exists(saved.Split('"').ElementAtOrDefault(1))) run.SetValue(Name, Command);
    }
}
