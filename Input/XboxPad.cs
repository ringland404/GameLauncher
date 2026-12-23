using System.Runtime.InteropServices;

namespace GameLauncher.Input;

/// <summary>A controller that Windows treats as an Xbox one, in one of the four places it has for them.</summary>
public sealed class XboxPad(int slot) : IPad
{
    public const int Slots = 4;

    public int Slot => slot;
    public bool IsPlayStation => false;

    public bool Read(out PadState state)
    {
        state = default;
        if (GetState(slot, out var raw) != 0) return false;
        state = new PadState(ButtonsFrom(raw.Buttons), raw.LeftX / 32768f, raw.LeftY / 32768f, raw.RightY / 32768f);
        return true;
    }

    private static PadButton ButtonsFrom(ushort raw)
    {
        var buttons = PadButton.None;
        if ((raw & 0x0001) != 0) buttons |= PadButton.Up;
        if ((raw & 0x0002) != 0) buttons |= PadButton.Down;
        if ((raw & 0x0004) != 0) buttons |= PadButton.Left;
        if ((raw & 0x0008) != 0) buttons |= PadButton.Right;
        if ((raw & 0x0010) != 0) buttons |= PadButton.Menu;
        if ((raw & 0x0020) != 0) buttons |= PadButton.View;
        if ((raw & 0x0100) != 0) buttons |= PadButton.PreviousTab;
        if ((raw & 0x0200) != 0) buttons |= PadButton.NextTab;
        if ((raw & 0x1000) != 0) buttons |= PadButton.Accept;
        if ((raw & 0x2000) != 0) buttons |= PadButton.Back;
        if ((raw & 0x4000) != 0) buttons |= PadButton.Random;
        if ((raw & 0x8000) != 0) buttons |= PadButton.Favorite;
        return buttons;
    }

    public void Dispose() { }

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] private static extern int GetState(int slot, out State state);
}
