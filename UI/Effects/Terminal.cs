using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameLauncher.UI.Effects;

/// <summary>Loose characters. Each is painted once per brightness and then stamped, which is far cheaper than drawing text every frame.</summary>
internal static class Glyphs
{
    private const string Characters = "0123456789ABCDEF<>[]{}()/*+-=;:#$%&?!";
    private const int Levels = 6, Pixels = 30; // The last level is the pale one in front.
    private static readonly Lights Amber = new(Color.FromRgb(0xFF, 0xA8, 0x10), Color.FromRgb(0xFF, 0xE8, 0xB8));
    private static readonly Typeface Face = new(new FontFamily("Cascadia Mono, Consolas, Courier New"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly BitmapSource?[] Painted = new BitmapSource?[Characters.Length * Levels];

    /// <param name="which">0 to 1 picks a character.</param>
    /// <param name="cell">The place for it, half as wide as it is tall.</param>
    /// <param name="strength">0 to 1, and more than 1 for the pale one in front.</param>
    public static void Draw(DrawingContext dc, double which, Rect cell, double strength)
    {
        var level = strength > 1 ? Levels - 1 : (int)Math.Round(strength * (Levels - 1)) - 1;
        if (level < 0) return;
        var letter = (int)(which * Characters.Length) % Characters.Length;
        dc.DrawImage(Painted[letter * Levels + level] ??= Paint(Characters[letter], level), cell);
    }

    private static BitmapSource Paint(char letter, int level)
    {
        var brush = level == Levels - 1 ? Amber.Flat(1, 1) : Amber.Flat(0, (level + 1.0) / (Levels - 1));
        var text = new FormattedText(letter.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Pixels * 0.8, brush, 1);
        var drawing = new DrawingVisual();
        using (var dc = drawing.RenderOpen()) dc.DrawText(text, new Point((Pixels / 2 - text.Width) / 2, (Pixels - text.Height) / 2));
        var picture = new RenderTargetBitmap(Pixels / 2, Pixels, 96, 96, PixelFormats.Pbgra32);
        picture.Render(drawing);
        picture.Freeze();
        return picture;
    }

    public static void Glow(DrawingContext dc, Point at, double wide, double tall, double strength) => Amber.Spot(dc, 0, strength, at, wide, tall);
    public static void Block(DrawingContext dc, Rect area, double strength) => dc.DrawRectangle(Amber.Flat(0, strength), null, area);
}
/// <summary>Characters falling past a box on all sides. The box itself hides the ones behind it.</summary>
public sealed class TerminalRain(double radius, double reach, double size) : TimedEffect(14)
{
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x5A, 0x34, 0x00), Color.FromRgb(0xFF, 0xA8, 0x10), Color.FromRgb(0xFF, 0xDC, 0x90), Color.FromRgb(0x6A, 0x3C, 0x00));

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        var (wide, tall) = (size * 0.85, size * 1.1);
        var columns = (int)((w + 2 * reach) / wide);
        var rows = (int)((h + 2 * reach) / tall);
        for (var c = 0; c < columns; c++)
        {
            var x = -reach + c * wide;
            var speed = 9 + 12 * Random(c, 0, 1); // Rows per second.
            var length = rows * (0.35 + 0.4 * Random(c, 0, 2));
            var head = (time * speed + Random(c, 0, 3) * 100) % (rows + length);
            for (var r = Math.Max(0, (int)(head - length)); r <= Math.Min(rows - 1, (int)head); r++)
            {
                var y = -reach + (r + 1) * tall;
                if (x > 2 && x + wide < w - 2 && y - tall > 2 && y < h - 2) continue; // Out of sight behind the box.
                var behind = ((int)head - r) / length;
                var rim = Math.Min(1, Math.Min(Math.Min(x + reach, w + reach - x), Math.Min(y + reach, h + reach - y)) / (reach * 0.45)); // Fades out at the rim.
                Glyphs.Draw(dc, Random(c * 97 + r, (int)(time * 3 + Random(c, r, 4) * 3), 5), new Rect(x, y - size * 1.05, size * 0.65, size * 1.3), r == (int)head && rim > 0.6 ? 2 : (1 - behind) * rim);
            }
        }
        DrawTurningEdge(dc, RenderSize, radius, time / 6, EdgeColors, 2);
    }
}

/// <summary>A cursor typing its way along the line. It stops to blink now and then, and what it typed fades behind it.</summary>
public sealed class TerminalCursor() : TimedEffect(20)
{
    private const double Size = 12, Wide = 8, PerSecond = 15;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var count = (int)(w / Wide);
        // Types for two seconds, then thinks for one.
        var typed = (int)((Math.Floor(time / 3) * 2 + Math.Min(2, time % 3)) * PerSecond);
        var thinking = time % 3 > 2;
        var (pass, at) = (typed / count, typed % count);
        for (var back = 1; back <= 44; back++)
        {
            var n = typed - back;
            if (n < 0 || n / count != pass || Random(n, 0, 1) < 0.16) continue; // Some are spaces.
            Glyphs.Draw(dc, Random(n, 0, 2), new Rect(n % count * Wide, middle - Size * 0.65, Wide, Size * 1.3), 1 - back / 44.0);
        }
        var lit = !thinking || time * 2.5 % 1 < 0.55;
        var spot = new Point(at * Wide + Wide / 2, middle);
        Glyphs.Glow(dc, spot, 24, 14, lit ? 0.45 : 0.12);
        if (lit) Glyphs.Block(dc, new Rect(at * Wide + 0.5, middle - 7, Wide - 1, 14), 0.95);
    }
}