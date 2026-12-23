using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace GameLauncher.Platform;

/// <summary>
/// A notification area icon, straight on the Windows API. The usual route is Windows Forms, which would
/// load a second UI framework into memory for one icon.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8000 + 1;
    private const int LeftButtonUp = 0x0202, RightButtonUp = 0x0205;
    private const uint Add = 0, Modify = 1, Delete = 2;
    private const uint HasMessage = 1, HasIcon = 2, HasTip = 4;
    private const uint OpenCommand = 1, ExitCommand = 2, FirstGameCommand = 10;

    private readonly HwndSource _window;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private nint _icon;
    private bool _visible, _wanted;

    public event Action? OpenRequested;
    public event Action? ExitRequested;

    /// <summary>Asked each time the menu opens: the games to list at the top, and what choosing one does.</summary>
    public Func<IReadOnlyList<(string Name, Action Play)>> Games { get; set; } = () => [];

    public TrayIcon(HwndSource window)
    {
        _window = window;
        _window.AddHook(OnMessage);
    }

    /// <summary>Changes the picture, from the bytes of a small PNG.</summary>
    public void SetPicture(byte[] png)
    {
        const int smallIconWidth = 49;
        var size = GetSystemMetrics(smallIconWidth);
        var icon = CreateIconFromResourceEx(png, png.Length, true, 0x00030000, size, size, 0);
        if (icon == 0) return;
        var old = _icon;
        _icon = icon;
        if (_visible) Notify(Modify);
        if (old != 0) DestroyIcon(old);
    }

    public void Show()
    {
        _wanted = true;
        if (!_visible) _visible = Notify(Add);
    }

    public void Hide()
    {
        _wanted = false;
        if (_visible) Notify(Delete);
        _visible = false;
    }

    public bool Visible => _visible;

    private bool Notify(uint action)
    {
        var data = new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            Window = _window.Handle,
            Id = 1,
            Flags = HasMessage | HasIcon | HasTip,
            Callback = CallbackMessage,
            Icon = _icon,
            Tip = "Game Launcher",
        };
        return ShellNotifyIcon(action, ref data);
    }

    private nint OnMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == _taskbarCreated && _wanted)
        {
            // Explorer restarted and forgot every icon, or has only just started.
            _visible = Notify(Add);
        }
        else if (message == CallbackMessage)
        {
            handled = true;
            if ((int)lParam == LeftButtonUp) OpenRequested?.Invoke();
            else if ((int)lParam == RightButtonUp) ShowMenu();
        }
        return 0;
    }

    private void ShowMenu()
    {
        const uint separator = 0x0800;
        var menu = CreatePopupMenu();
        var games = Games();
        for (var i = 0; i < games.Count; i++) AppendMenu(menu, 0, FirstGameCommand + (uint)i, games[i].Name.Replace("&", "&&"));
        if (games.Count > 0) AppendMenu(menu, separator, 0, null);
        AppendMenu(menu, 0, OpenCommand, "Open Game Launcher");
        AppendMenu(menu, 0, ExitCommand, "Exit");
        GetCursorPos(out var at);
        SetForegroundWindow(_window.Handle); // Without this the menu won't close when you click elsewhere.
        var chosen = TrackPopupMenuEx(menu, 0x0100 /* return the choice */ | 0x0002 /* right button too */, at.X, at.Y, _window.Handle, 0);
        DestroyMenu(menu);

        if (chosen == OpenCommand) OpenRequested?.Invoke();
        else if (chosen == ExitCommand) ExitRequested?.Invoke();
        else if (chosen >= FirstGameCommand) games[(int)(chosen - FirstGameCommand)].Play();
    }

    public void Dispose()
    {
        Hide();
        _window.RemoveHook(OnMessage);
        if (_icon != 0) DestroyIcon(_icon);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint Callback;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    private static extern bool ShellNotifyIcon(uint action, ref NotifyIconData data);
    [DllImport("user32.dll")]
    private static extern nint CreateIconFromResourceEx(byte[] data, int length, bool icon, int version, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] private static extern nint CreatePopupMenu();
    [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(nint menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint area);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
}
