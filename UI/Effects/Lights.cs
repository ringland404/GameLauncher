using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameLauncher.UI.Effects;

/// <summary>
/// A few colors as soft spots and flat brushes in steps of brightness, each made once and then shared by every frame.
/// The spots are small pictures: stamping one costs a fraction of what drawing a circle with a gradient does.
/// </summary>
internal sealed class Lights(params Color[] colors)
{
    private const int Levels = 14, Pixels = 48;
    private readonly BitmapSource?[] _soft = new BitmapSource?[colors.Length * (Levels + 1)];
    private readonly Brush?[] _flat = new Brush?[colors.Length * (Levels + 1)];

    public int Count => colors.Length;

    public Brush Flat(int color, double strength)
    {
        var level = LevelOf(strength);
        ref var brush = ref _flat[color * (Levels + 1) + level];
        if (brush is null)
        {
            var c = colors[color];
            brush = new SolidColorBrush(Color.FromArgb((byte)(255 * level / Levels), c.R, c.G, c.B));
            brush.Freeze();
        }
        return brush;
    }

    /// <summary>A spot of light, bright in the middle and gone at the rim.</summary>
    public void Spot(DrawingContext dc, int color, double strength, Point at, double wide, double tall)
    {
        var level = LevelOf(strength);
        if (level == 0 || wide <= 0 || tall <= 0) return;
        var picture = _soft[color * (Levels + 1) + level] ??= Paint(colors[color], level / (double)Levels);
        dc.DrawImage(picture, new Rect(at.X - wide, at.Y - tall, wide * 2, tall * 2));
    }

    public void Dot(DrawingContext dc, int color, Point at, double size, double strength)
    {
        if (size > 0.2) Spot(dc, color, strength, at, size, size);
    }

    private static int LevelOf(double strength) => (int)Math.Round(Math.Clamp(strength, 0, 1) * Levels);

    private static BitmapSource Paint(Color c, double strength)
    {
        var pixels = new byte[Pixels * Pixels * 4];
        for (var y = 0; y < Pixels; y++)
        {
            for (var x = 0; x < Pixels; x++)
            {
                var (dx, dy) = ((x + 0.5) / Pixels * 2 - 1, (y + 0.5) / Pixels * 2 - 1);
                var far = Math.Sqrt(dx * dx + dy * dy);
                var light = far >= 1 ? 0 : far > 0.6 ? 0.16 * (1 - far) / 0.4 : far > 0.25 ? 0.55 - 0.39 * (far - 0.25) / 0.35 : 1 - 0.45 * far / 0.25;
                var alpha = light * strength;
                var i = (y * Pixels + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((byte)(c.B * alpha), (byte)(c.G * alpha), (byte)(c.R * alpha), (byte)(255 * alpha));
            }
        }
        var picture = BitmapSource.Create(Pixels, Pixels, 96, 96, PixelFormats.Pbgra32, null, pixels, Pixels * 4);
        picture.Freeze();
        return picture;
    }
    /// <summary>Two crossed slivers of light with a bright heart.</summary>
    public void Glint(DrawingContext dc, int color, Point at, double size, double strength)
    {
        if (size < 0.4 || strength < 0.05) return;
        Spot(dc, color, strength, at, size * 2.3, size * 0.3);
        Spot(dc, color, strength, at, size * 0.3, size * 2.3);
        Spot(dc, color, strength, at, size * 0.8, size * 0.8);
    }

    /// <summary>A bent line, drawn wide and faint and then thin and bright.</summary>
    public void Bolt(DrawingContext dc, int glow, int core, Point[] points, double width, double strength)
    {
        var line = Path(points);
        dc.DrawGeometry(null, new Pen(Flat(glow, strength * 0.22), width * 5) { LineJoin = PenLineJoin.Round }, line);
        dc.DrawGeometry(null, new Pen(Flat(core, strength), width), line);
    }

    public static StreamGeometry Path(Point[] points)
    {
        var line = new StreamGeometry();
        using (var pen = line.Open())
        {
            pen.BeginFigure(points[0], false, false);
            pen.PolyLineTo(points, true, true);
        }
        line.Freeze();
        return line;
    }

    /// <summary>The colors in a row, for an edge that turns.</summary>
    public static GradientStopCollection Ring(double alpha, params Color[] colors)
    {
        var stops = new GradientStopCollection(colors.Select((c, i) =>
            new GradientStop(Color.FromArgb((byte)(c.A * alpha), c.R, c.G, c.B), i / (colors.Length - 1.0))));
        stops.Freeze();
        return stops;
    }
}