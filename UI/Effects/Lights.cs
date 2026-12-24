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

    private static BitmapSource Paint(Color c, double strength) => Paint(Pixels, (new Vector(1, 1), c, strength));

    /// <summary>One picture of soft spots on top of each other, so they can be stamped in one go. Sizes are shares of the picture.</summary>
    private static BitmapSource Paint(int size, params (Vector Size, Color Color, double Strength)[] spots) => Picture(size, (x, y) =>
    {
        var (r, g, b, a) = (0.0, 0.0, 0.0, 0.0);
        foreach (var (reach, color, strength) in spots)
        {
            var (dx, dy) = (x / reach.X, y / reach.Y);
            var far = Math.Sqrt(dx * dx + dy * dy);
            var light = far >= 1 ? 0 : far > 0.6 ? 0.16 * (1 - far) / 0.4 : far > 0.25 ? 0.55 - 0.39 * (far - 0.25) / 0.35 : 1 - 0.45 * far / 0.25;
            var alpha = light * strength;
            (r, g, b, a) = (color.R * alpha + r * (1 - alpha), color.G * alpha + g * (1 - alpha), color.B * alpha + b * (1 - alpha), alpha + a * (1 - alpha));
        }
        return (r, g, b, a);
    });

    /// <summary>A square picture, asked for point by point from -1 to 1 each way. The colors are already multiplied by the alpha.</summary>
    public static BitmapSource Picture(int size, Func<double, double, (double R, double G, double B, double A)> at)
    {
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var (r, g, b, a) = at((x + 0.5) / size * 2 - 1, (y + 0.5) / size * 2 - 1);
                var i = (y * size + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((byte)b, (byte)g, (byte)r, (byte)(255 * a));
            }
        }
        var picture = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, size * 4);
        picture.Freeze();
        return picture;
    }

    private const double GlintReach = 2.3;
    private readonly BitmapSource?[] _glints = new BitmapSource?[colors.Length * (Levels + 1)], _stars = new BitmapSource?[colors.Length * (Levels + 1)];

    /// <summary>Two crossed slivers of light with a bright heart.</summary>
    public void Glint(DrawingContext dc, int color, Point at, double size, double strength)
    {
        if (size < 0.4 || strength < 0.05) return;
        var level = LevelOf(strength);
        var (c, light) = (colors[color], level / (double)Levels);
        Stamp(dc, _glints[color * (Levels + 1) + level] ??= Paint(64, (new(1, 0.3 / GlintReach), c, light), (new(0.3 / GlintReach, 1), c, light),
            (new(0.8 / GlintReach, 0.8 / GlintReach), c, light)), at, size * GlintReach);
    }

    /// <summary>A glint inside a soft glow, with a white heart.</summary>
    public void Star(DrawingContext dc, int color, Point at, double size, double strength)
    {
        if (size < 0.4 || strength < 0.05) return;
        var level = LevelOf(strength);
        var (c, light) = (colors[color], level / (double)Levels);
        Stamp(dc, _stars[color * (Levels + 1) + level] ??= Paint(64, (new(1.3 / GlintReach, 1.3 / GlintReach), c, light * 0.6), (new(1, 0.3 / GlintReach), c, light),
            (new(0.3 / GlintReach, 1), c, light), (new(0.5 / GlintReach, 0.5 / GlintReach), Colors.White, light)), at, size * GlintReach);
    }

    private static void Stamp(DrawingContext dc, BitmapSource picture, Point at, double reach) =>
        dc.DrawImage(picture, new Rect(at.X - reach, at.Y - reach, reach * 2, reach * 2));

    private readonly Dictionary<(int, int), BitmapSource> _discs = [];

    /// <summary>A round thing made of flat discs, from the outside in. It may be narrower than it is tall.</summary>
    /// <param name="kind">Tells the caller's shapes apart, so each is painted once per brightness.</param>
    public void Discs(DrawingContext dc, int kind, Point at, double wide, double tall, double strength, params ReadOnlySpan<(int Color, double Size, double Strength, Vector Off)> discs)
    {
        var level = LevelOf(strength);
        if (level == 0) return;
        if (!_discs.TryGetValue((kind, level), out var picture))
        {
            var parts = discs.ToArray();
            _discs[(kind, level)] = picture = Picture(DiscPixels, (x, y) =>
            {
                var (r, g, b, a) = (0.0, 0.0, 0.0, 0.0);
                foreach (var (color, size, share, off) in parts)
                {
                    // Sizes below zero cut a hole, for shells.
                    var (dx, dy) = (x * DiscRoom - off.X, y * DiscRoom - off.Y);
                    var inside = Math.Clamp((Math.Abs(size) - Math.Sqrt(dx * dx + dy * dy)) * DiscPixels / 2 / DiscRoom + 0.5, 0, 1);
                    if (size < 0) { (r, g, b, a) = (r * (1 - inside), g * (1 - inside), b * (1 - inside), a * (1 - inside)); continue; }
                    var alpha = inside * share * level / Levels;
                    var c = colors[color];
                    (r, g, b, a) = (c.R * alpha + r * (1 - alpha), c.G * alpha + g * (1 - alpha), c.B * alpha + b * (1 - alpha), alpha + a * (1 - alpha));
                }
                return (r, g, b, a);
            });
        }
        dc.DrawImage(picture, new Rect(at.X - wide * DiscRoom, at.Y - tall * DiscRoom, wide * 2 * DiscRoom, tall * 2 * DiscRoom));
    }

    private const int DiscPixels = 40;
    private const double DiscRoom = 1.12; // A little room at the rim, so it isn't cut off.
    /// <summary>A bent line, drawn wide and faint and then thin and bright. It may end where it started, as a ring.</summary>
    public void Bolt(DrawingContext dc, int glow, int core, Point[] points, double width, double strength)
    {
        dc.DrawGeometry(Flat(glow, strength * 0.22), null, Ribbon(points, width * 2.5));
        dc.DrawGeometry(Flat(core, strength), null, Ribbon(points, width * 0.5));
    }

    /// <summary>The outline of a line this thick. Filling it takes half the work of having WPF draw the line with a pen.</summary>
    private static StreamGeometry Ribbon(Point[] points, double half)
    {
        var last = points.Length - 1;
        var ring = last > 1 && (points[0] - points[last]).LengthSquared < 0.01;
        var (left, right) = (new Point[points.Length], new Point[points.Length]);
        for (var i = 0; i <= last; i++)
        {
            var before = Way(i > 0 ? i - 1 : ring ? last - 1 : 0);
            var after = Way(i < last ? i : ring ? 0 : last - 1);
            var middle = before + after;
            if (middle.LengthSquared < 1e-6) middle = after;
            if (middle.LengthSquared > 0) middle.Normalize();
            var side = new Vector(-middle.Y, middle.X) * (half / Math.Max(0.5, middle * after)); // Keeps its width in a bend, up to a point.
            (left[i], right[i]) = (points[i] + side, points[i] - side);
        }
        if (!ring) Array.Reverse(right);

        var ribbon = new StreamGeometry { FillRule = ring ? FillRule.EvenOdd : FillRule.Nonzero };
        using (var pen = ribbon.Open())
        {
            pen.BeginFigure(left[0], true, true);
            pen.PolyLineTo(left, false, false);
            if (ring) pen.BeginFigure(right[0], true, true); // The hole.
            pen.PolyLineTo(right, false, false);
        }
        ribbon.Freeze();
        return ribbon;

        Vector Way(int from)
        {
            var way = points[from + 1] - points[from];
            if (way.LengthSquared > 0) way.Normalize();
            return way;
        }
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