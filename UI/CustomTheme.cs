using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameLauncher.UI.Effects;

namespace GameLauncher.UI;

/// <summary>Builds a whole theme from three colors the user picked.</summary>
public static class CustomTheme
{
    public const string Id = "custom";
    public static readonly string[] StartColors = ["#19E3FF", "#FF3DDB", "#FFC83D"];

    /// <summary>The colors, or null if there aren't three good ones.</summary>
    public static Color[]? Read(IReadOnlyList<string>? colors) =>
        colors is { Count: 3 } && colors.Select(Parse).ToArray() is var parsed && parsed.All(c => c is not null) ? [.. parsed.Select(c => c!.Value)] : null;

    /// <summary>Takes "#19E3FF" or "19e3ff".</summary>
    public static Color? Parse(string text)
    {
        var digits = text.Trim().TrimStart('#');
        return digits.Length == 6 && int.TryParse(digits, System.Globalization.NumberStyles.AllowHexSpecifier, null, out var rgb)
            ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) : null;
    }

    public static string Write(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Theme Make(Color[] colors)
    {
        var (main, second, third) = (colors[0], colors[1], colors[2]);
        return Build(Id, "Custom", "Your own neon colors", main, second, third, glowAt: new Point(0.66, 1.12),
            tile: () => new SunsetGlow(radius: 12, reach: 56, secondsPerLap: 7, colors: (main, second)),
            button: () => new SunsetGlow(radius: 19, reach: 26, secondsPerLap: 5, strength: 0.8, colors: (main, second)),
            line: () => new SunsetStreak(main, second, third));
    }

    /// <summary>Works out every color of a theme from three, and keeps the text readable whatever they are.</summary>
    /// <param name="glowAt">Where the light in the background comes from with OLED mode off, as shares of the window.</param>
    internal static Theme Build(string id, string name, string description, Color main, Color second, Color third, Point glowAt,
        Func<Effect> tile, Func<Effect> button, Func<Effect> line, Func<Effect>? backdrop = null, Func<Func<Brush?>, Effect>? overlay = null)
    {
        string Dark(Color c, double share) => Write(Mix(Colors.Black, AtFullStrength(c), share));
        string Pale(Color c, double white, double light = 1) => Write(Mix(Colors.Black, Mix(AtFullStrength(c), Colors.White, white), light));
        string Quiet(double light) => Write(AtMost(light, Mix(AtFullStrength(main), Colors.White, 0.62)));
        string Button(Color c) => Write(AtMost(0.29, AtFullStrength(c))); // White text has to stay readable on it.

        return new Theme
        {
            Id = id, Name = name, Description = description, Pictures = "sunset", Tint = picture => Recolor(picture, main, second, third),
            Brushes = Theming.Colors(
                accent: Write(main), text: Pale(main, 0.93), softText: Pale(main, 0.7, 0.82), mutedText: Quiet(0.25), dimText: Quiet(0.155),
                dimActive: Dark(main, 0.7), dimLine: Dark(second, 0.17), panel: Dark(second, 0.05), panelHover: Dark(second, 0.12), dialog: Dark(second, 0.045),
                field: Dark(second, 0.09), edge: Dark(second, 0.23), chosen: Dark(second, 0.3), mark: Button(main), note: Pale(third, 0.2, 0.9), heart: Dark(main, 0.75),
                scrollHover: Dark(second, 0.42), cardText: Pale(main, 0.75, 0.92),
                play: [Button(main), Button(second), Button(third)], card: [Dark(second, 0.1), Dark(second, 0.24), Dark(main, 0.33), Dark(third, 0.4)]),
            OpenBrushes = Theming.Open(new Point(0, 1), [Dark(second, 0.07), Dark(second, 0.13), Dark(second, 0.2), Dark(main, 0.25)],
                Theming.Glow(glowAt.X, glowAt.Y, 0.8, 0.62, WithAlpha(third, "50"), WithAlpha(main, "2A"), WithAlpha(main, "00")),
                mutedText: Quiet(0.4), dimText: Quiet(0.31), dimLine: Dark(second, 0.34), edge: Dark(second, 0.38)),
            TileEffect = tile, ButtonEffect = button, LineEffect = line, Backdrop = backdrop, TileOverlay = overlay,
        };

        static string WithAlpha(Color c, string alpha) => $"#{alpha}{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    /// <summary>The same hue as bright as it gets, so dark shades of a dark color don't all end up black.</summary>
    private static Color AtFullStrength(Color c)
    {
        var most = Math.Max(c.R, Math.Max(c.G, c.B));
        return most == 0 ? Colors.Gray : Color.FromRgb((byte)(c.R * 255 / most), (byte)(c.G * 255 / most), (byte)(c.B * 255 / most));
    }

    /// <summary>The color, darkened if needed so it is no lighter to the eye than this, from 0 to 1. Green looks far lighter than blue.</summary>
    private static Color AtMost(double light, Color c)
    {
        var (low, high) = (0.0, 1.0);
        if (Light(c) <= light) return c;
        for (var i = 0; i < 12; i++)
        {
            var share = (low + high) / 2;
            if (Light(Mix(Colors.Black, c, share)) > light) high = share;
            else low = share;
        }
        return Mix(Colors.Black, c, low);
    }

    private static double Light(Color c) => 0.2126 * c.ScR + 0.7152 * c.ScG + 0.0722 * c.ScB;

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    /// <summary>Repaints the logo from dark to light in the chosen colors, keeping its shape.</summary>
    private static BitmapSource Recolor(BitmapSource picture, Color main, Color second, Color third)
    {
        var shades = new Color[256];
        for (var i = 0; i < 256; i++)
        {
            var l = i / 255.0;
            shades[i] = l < 0.3 ? Mix(Colors.Black, second, l / 0.3 * 0.75)
                : l < 0.6 ? Mix(Mix(Colors.Black, second, 0.75), main, (l - 0.3) / 0.3)
                : Mix(main, Mix(third, Colors.White, 0.55), (l - 0.6) / 0.4);
        }
        var source = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
        var stride = source.PixelWidth * 4;
        var pixels = new byte[stride * source.PixelHeight];
        source.CopyPixels(pixels, stride, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var shade = shades[(int)(0.11 * pixels[i] + 0.59 * pixels[i + 1] + 0.3 * pixels[i + 2])];
            (pixels[i], pixels[i + 1], pixels[i + 2]) = (shade.B, shade.G, shade.R);
        }
        var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }
}
