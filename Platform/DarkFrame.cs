using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GameLauncher.Platform;

/// <summary>Turns the thin border Windows draws around a window black. Older Windows versions ignore it.</summary>
public static class DarkFrame
{
    public static void Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        int dark = 1, black = 0;
        _ = DwmSetWindowAttribute(handle, 20 /* dark mode */, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(handle, 34 /* border color */, ref black, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
