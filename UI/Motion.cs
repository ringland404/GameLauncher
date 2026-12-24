namespace GameLauncher.UI;

/// <summary>
/// The master switch for looping animations. It is off when the launcher is hidden, minimized, in the
/// background or idle, and while a game runs. With nothing animating, WPF stops drawing completely.
/// </summary>
public static class Motion
{
    public static bool Enabled { get; private set; }
    public static event Action<bool>? Changed;

    /// <summary>Quality instead of performance. Animations pick this up when they start.</summary>
    public static bool Smooth { get; set; }

    /// <summary>How many frames a second an animation gets, given what it needs at the least. Backgrounds are slow but fill the window, so they get fewer.</summary>
    public static int Frames(int least) => !Smooth ? least : least < 20 ? Math.Max(20, least * 2) : 60;

    public static void Set(bool enabled)
    {
        if (Enabled == enabled) return;
        Enabled = enabled;
        Changed?.Invoke(enabled);
    }
}
