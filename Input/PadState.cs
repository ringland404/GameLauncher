namespace GameLauncher.Input;

[Flags]
public enum PadButton
{
    None = 0, Up = 1, Down = 2, Left = 4, Right = 8,
    /// <summary>The bottom button: A on Xbox, cross on PlayStation.</summary>
    Accept = 16,
    /// <summary>The right button: B or circle.</summary>
    Back = 32,
    /// <summary>The left button: X or square.</summary>
    Random = 64,
    /// <summary>The top button: Y or triangle.</summary>
    Favorite = 128,
    PreviousTab = 256, NextTab = 512,
    /// <summary>The right small button: Menu or Options.</summary>
    Menu = 1024,
    /// <summary>The left small button: View, Share or Create. Also the PlayStation touchpad.</summary>
    View = 2048,
}

/// <summary>What a controller is doing at one moment. Sticks go from -1 to 1, with up and right positive.</summary>
public readonly record struct PadState(PadButton Buttons, float LeftX, float LeftY, float RightY)
{
    public const PadButton Directions = PadButton.Up | PadButton.Down | PadButton.Left | PadButton.Right;

    /// <summary>
    /// The buttons, with the left stick counted as the D-pad. The stick has to go further to start a direction than
    /// to hold it, so it doesn't flicker at the edge.
    /// </summary>
    public PadButton Pressed(PadButton before)
    {
        if ((Buttons & Directions) != 0) return Buttons;
        var (x, y) = (Math.Abs(LeftX), Math.Abs(LeftY));
        var direction = x > y ? (LeftX > 0 ? PadButton.Right : PadButton.Left) : (LeftY > 0 ? PadButton.Up : PadButton.Down);
        var needed = (before & direction) != 0 ? 0.4f : 0.6f;
        return Math.Max(x, y) >= needed ? Buttons | direction : Buttons;
    }

    /// <summary>The right stick, with its resting wobble removed.</summary>
    public float Scroll => Math.Abs(RightY) < 0.25f ? 0 : Math.Sign(RightY) * (Math.Abs(RightY) - 0.25f) / 0.75f;
}

/// <summary>One connected controller.</summary>
public interface IPad : IDisposable
{
    bool IsPlayStation { get; }
    /// <summary>Its state right now. Returns false once it is gone.</summary>
    bool Read(out PadState state);
}
