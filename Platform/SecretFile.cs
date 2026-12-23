using System.Runtime.InteropServices;
using System.Text;

namespace GameLauncher.Platform;

/// <summary>Stores a short secret in a file that only this Windows account can read, using Windows' own encryption.</summary>
public static class SecretFile
{
    private const int NoPrompts = 1;

    public static void Save(string path, string secret)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Convert(Encoding.UTF8.GetBytes(secret), protect: true)
                                 ?? throw new IOException("Windows couldn't encrypt the key."));
    }

    /// <summary>Returns null if nothing is saved, or it came from another account or PC.</summary>
    public static string? Load(string path)
    {
        try
        {
            return File.Exists(path) && Convert(File.ReadAllBytes(path), protect: false) is { } bytes
                ? Encoding.UTF8.GetString(bytes) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static byte[]? Convert(byte[] data, bool protect)
    {
        var pinned = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var input = new Blob { Size = data.Length, Data = pinned.AddrOfPinnedObject() };
            var worked = protect
                ? CryptProtectData(ref input, null, 0, 0, 0, NoPrompts, out var output)
                : CryptUnprotectData(ref input, 0, 0, 0, 0, NoPrompts, out output);
            if (!worked) return null;

            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            LocalFree(output.Data);
            return result;
        }
        finally
        {
            pinned.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Size; public nint Data; }

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref Blob input, string? description, nint entropy, nint reserved, nint prompt, int flags, out Blob output);
    [DllImport("crypt32.dll")]
    private static extern bool CryptUnprotectData(ref Blob input, nint description, nint entropy, nint reserved, nint prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")] private static extern nint LocalFree(nint memory);
}
