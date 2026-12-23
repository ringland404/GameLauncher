namespace GameLauncher.UI;

/// <summary>
/// The master switch for looping animations. It is off when the launcher is hidden, minimized, in the
/// background or idle, and while a game runs. With nothing animating, WPF stops drawing completely.
/// </summary>
public static class Motion
{
    public static bool Enabled { get; private set; }
    public static event Action<bool>? Changed;

    public static void Set(bool enabled)
    {
        if (Enabled == enabled) return;
        Enabled = enabled;
        Changed?.Invoke(enabled);
    }
}
