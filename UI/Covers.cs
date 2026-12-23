using System.Windows.Media.Imaging;

namespace GameLauncher.UI;

/// <summary>Loads covers off the main thread, shrunk to the size they are shown at to save memory.</summary>
public static class Covers
{
    private static readonly SemaphoreSlim Slots = new(3);

    public static Task<BitmapSource?> LoadAsync(string path, int pixelWidth) =>
        LoadAsync(() => ReadFile(path), pixelWidth);

    /// <summary>Copies the file first. Given the file itself, WPF holds on to it long after the picture is loaded.</summary>
    private static MemoryStream ReadFile(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var copy = new MemoryStream((int)file.Length);
        file.CopyTo(copy);
        copy.Position = 0;
        return copy;
    }

    public static Task<BitmapSource?> LoadAsync(byte[] picture, int pixelWidth) =>
        LoadAsync(() => new MemoryStream(picture), pixelWidth);

    private static async Task<BitmapSource?> LoadAsync(Func<Stream> open, int pixelWidth)
    {
        await Slots.WaitAsync();
        try
        {
            return await Task.Run(() => Decode(open, pixelWidth));
        }
        finally
        {
            Slots.Release();
        }
    }

    private static bool IsWiderThanPoster(Stream stream)
    {
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        var wider = frame.PixelWidth * 3 > frame.PixelHeight * 2;
        stream.Position = 0;
        return wider;
    }

    private static BitmapSource? Decode(Func<Stream> open, int pixelWidth)
    {
        try
        {
            using var stream = open();
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            // The tile crops wide pictures at the sides, so for those it is the height that has to be sharp.
            if (IsWiderThanPoster(stream)) image.DecodePixelHeight = pixelWidth * 3 / 2;
            else image.DecodePixelWidth = pixelWidth;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException
                                      or FormatException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null; // Damaged or missing picture: the tile keeps its title card.
        }
    }
}
