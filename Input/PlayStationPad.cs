using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GameLauncher.Input;

/// <summary>
/// A DualShock 4 or DualSense, over USB or Bluetooth. Windows has no ready-made support for these, so this reads the
/// raw reports they send. It only listens, which leaves the controller untouched for games and for Steam.
/// </summary>
public sealed unsafe class PlayStationPad : IPad
{
    private const int Sony = 0x054C;
    private const int IoPending = 997;

    private readonly SafeFileHandle _device;
    private readonly bool _isDualSense;
    private readonly int _length;
    private readonly byte* _buffer;
    private readonly NativeOverlapped* _request;
    private readonly ManualResetEvent _arrived = new(false);
    private bool _waiting, _disposed;
    private PadState _latest;

    public string Path { get; }
    public bool IsPlayStation => true;

    /// <param name="length">The size of one report, which every read has to match.</param>
    public PlayStationPad(string path, SafeFileHandle device, bool isDualSense, int length)
    {
        (Path, _device, _isDualSense, _length) = (path, device, isDualSense, length);
        _buffer = (byte*)NativeMemory.AllocZeroed((nuint)length);
        _request = (NativeOverlapped*)NativeMemory.AllocZeroed((nuint)sizeof(NativeOverlapped));
    }

    /// <summary>
    /// The controllers send far more reports than anyone could notice. Windows keeps only the last two, so reading until
    /// none are left always ends on the newest, without handling the hundreds in between.
    /// </summary>
    public bool Read(out PadState state)
    {
        for (var i = 0; i < 8; i++)
        {
            if (!_waiting)
            {
                *_request = default;
                _arrived.Reset();
                _request->EventHandle = _arrived.SafeWaitHandle.DangerousGetHandle();
                if (!ReadFile(_device, _buffer, _length, null, _request) && Marshal.GetLastPInvokeError() != IoPending)
                {
                    state = default;
                    return false;
                }
                _waiting = true;
            }
            if (!_arrived.WaitOne(0)) break; // Nothing new yet. The request stays open for next time.

            _waiting = false;
            if (!GetOverlappedResult(_device, _request, out var read, false))
            {
                state = default;
                return false;
            }
            if (Parse(new ReadOnlySpan<byte>(_buffer, read), _isDualSense) is { } parsed) _latest = parsed;
        }
        state = _latest;
        return true;
    }

    /// <summary>Reads one report. The two controllers and their connections each order the same bytes a little differently.</summary>
    public static PadState? Parse(ReadOnlySpan<byte> report, bool isDualSense)
    {
        const int dualSenseBluetoothLength = 78;
        if (report.Length < 10) return null;

        int sticks, buttons;
        switch (report[0])
        {
            case 0x01 when isDualSense && report.Length > 10 && report.Length != dualSenseBluetoothLength:
                (sticks, buttons) = (1, 8);
                break;
            case 0x01: // The simple report, sent over Bluetooth until a game asks for more. Also a DualShock 4 on USB.
                (sticks, buttons) = (1, 5);
                break;
            case 0x31 when isDualSense:
                (sticks, buttons) = (2, 9);
                break;
            case 0x11 when !isDualSense:
                (sticks, buttons) = (3, 7);
                break;
            default:
                return null;
        }
        if (report.Length < buttons + 3) return null;

        byte face = report[buttons], sides = report[buttons + 1], center = report[buttons + 2];
        var pressed = (face & 0x0F) switch // Clockwise from up; 8 is let go.
        {
            0 => PadButton.Up,
            1 => PadButton.Up | PadButton.Right,
            2 => PadButton.Right,
            3 => PadButton.Down | PadButton.Right,
            4 => PadButton.Down,
            5 => PadButton.Down | PadButton.Left,
            6 => PadButton.Left,
            7 => PadButton.Up | PadButton.Left,
            _ => PadButton.None,
        };
        if ((face & 0x10) != 0) pressed |= PadButton.Random;
        if ((face & 0x20) != 0) pressed |= PadButton.Accept;
        if ((face & 0x40) != 0) pressed |= PadButton.Back;
        if ((face & 0x80) != 0) pressed |= PadButton.Favorite;
        if ((sides & 0x01) != 0) pressed |= PadButton.PreviousTab;
        if ((sides & 0x02) != 0) pressed |= PadButton.NextTab;
        if ((sides & 0x20) != 0) pressed |= PadButton.Menu;
        if ((sides & 0x10) != 0 || (center & 0x02) != 0) pressed |= PadButton.View;
        return new PadState(pressed, Axis(report[sticks]), -Axis(report[sticks + 1]), -Axis(report[sticks + 3]));

        static float Axis(byte value) => Math.Clamp((value - 128) / 127f, -1, 1);
    }

    /// <summary>Opens the PlayStation controllers that aren't open yet.</summary>
    public static List<PlayStationPad> FindNew(IEnumerable<IPad> known)
    {
        var open = known.OfType<PlayStationPad>().Select(p => p.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new List<PlayStationPad>();
        foreach (var path in HidPaths())
        {
            // The maker's number is part of every path, so other devices never have to be opened.
            if (!path.Contains("054c", StringComparison.OrdinalIgnoreCase) || open.Contains(path)) continue;
            if (TryOpen(path) is { } pad) found.Add(pad);
        }
        return found;
    }

    private static PlayStationPad? TryOpen(string path)
    {
        const uint read = 0x80000000, shareAll = 3, openExisting = 3, overlapped = 0x40000000;
        var device = CreateFile(path, read, shareAll, 0, openExisting, overlapped, 0);
        if (device.IsInvalid) return null;

        var about = new Attributes { Size = sizeof(Attributes) };
        if (GetAttributes(device, ref about) && about.Vendor == Sony && IsDualSense(about.Product) is { } dualSense && ReportLength(device) is { } length)
        {
            SetNumInputBuffers(device, 2);
            return new PlayStationPad(path, device, dualSense, length);
        }
        device.Dispose();
        return null;
    }

    private static bool? IsDualSense(ushort product) => product switch
    {
        0x0CE6 or 0x0DF2 => true, // DualSense and DualSense Edge
        0x05C4 or 0x09CC or 0x0BA0 => false, // Both DualShock 4 versions, and Sony's wireless adapter
        _ => null,
    };

    /// <summary>The report size, or null for the parts of the device that aren't the gamepad.</summary>
    private static int? ReportLength(SafeFileHandle device)
    {
        const int success = 0x00110000;
        if (!GetPreparsedData(device, out var data)) return null;
        try
        {
            var caps = stackalloc ushort[64]; // Usage, usage page, input length, then others that don't matter here.
            return GetCaps(data, caps) == success && caps[1] == 1 && caps[0] is 4 or 5 && caps[2] >= 10 ? caps[2] : null;
        }
        finally
        {
            FreePreparsedData(data);
        }
    }

    private static string[] HidPaths()
    {
        var hid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
        if (GetInterfaceListSize(out var size, hid, null, 0) != 0 || size <= 1) return [];
        var list = new char[size];
        return GetInterfaceList(hid, null, list, size, 0) == 0
            ? new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : []; // Something was plugged in between the two calls, which brings us back here anyway.
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_waiting)
        {
            // Windows may still write into the buffer until it confirms the request is over.
            CancelIoEx(_device, _request);
            GetOverlappedResult(_device, _request, out _, true);
        }
        _device.Dispose();
        _arrived.Dispose();
        NativeMemory.Free(_buffer);
        NativeMemory.Free(_request);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Attributes
    {
        public int Size;
        public ushort Vendor, Product, Version;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(SafeFileHandle file, byte* buffer, int length, int* read, NativeOverlapped* request);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetOverlappedResult(SafeFileHandle file, NativeOverlapped* request, out int read, bool wait);
    [DllImport("kernel32.dll")] private static extern bool CancelIoEx(SafeFileHandle file, NativeOverlapped* request);
    [DllImport("hid.dll", EntryPoint = "HidD_GetAttributes")] private static extern bool GetAttributes(SafeFileHandle device, ref Attributes attributes);
    [DllImport("hid.dll", EntryPoint = "HidD_GetPreparsedData")] private static extern bool GetPreparsedData(SafeFileHandle device, out nint data);
    [DllImport("hid.dll", EntryPoint = "HidD_FreePreparsedData")] private static extern bool FreePreparsedData(nint data);
    [DllImport("hid.dll", EntryPoint = "HidD_SetNumInputBuffers")] private static extern bool SetNumInputBuffers(SafeFileHandle device, int count);
    [DllImport("hid.dll", EntryPoint = "HidP_GetCaps")] private static extern int GetCaps(nint data, ushort* caps);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW", CharSet = CharSet.Unicode)]
    private static extern int GetInterfaceListSize(out int size, in Guid kind, string? device, int flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW", CharSet = CharSet.Unicode)]
    private static extern int GetInterfaceList(in Guid kind, string? device, [Out] char[] list, int size, int flags);
}
