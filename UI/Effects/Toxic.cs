using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameLauncher.UI.Effects;

/// <summary>Soft, ragged puffs of smoke. The pictures are made once from noise, then stamped many times per frame.</summary>
internal sealed class Smoke(params Color[] colors)
{
    private const int Pixels = 96, Shapes = 3, Levels = 12;
    public static readonly Smoke Green = new(
        Color.FromRgb(0x4C, 0xFF, 0x2E), Color.FromRgb(0xA8, 0xE8, 0x12), Color.FromRgb(0x12, 0xA8, 0x3C), Color.FromRgb(0x2F, 0x6B, 0x12));

    private readonly BitmapSource?[] _puffs = new BitmapSource?[Shapes * colors.Length];
    private readonly Brush?[] _brushes = new Brush?[Shapes * colors.Length * (Levels + 1)];

    public void Draw(DrawingContext dc, Point at, double radius, double angle, double shape, double shade, double opacity)
    {
        var level = (int)Math.Round(Math.Clamp(opacity, 0, 1) * Levels);
        if (level == 0 || radius < 1) return;
        var puff = (int)(shape * Shapes) % Shapes * colors.Length + (int)(shade * colors.Length) % colors.Length;

        ref var brush = ref _brushes[puff * (Levels + 1) + level];
        if (brush is null)
        {
            brush = new ImageBrush(_puffs[puff] ??= Make(puff / colors.Length, colors[puff % colors.Length])) { Opacity = level / (double)Levels };
            brush.Freeze();
        }
        dc.PushTransform(new RotateTransform(angle, at.X, at.Y));
        dc.DrawRectangle(brush, null, new Rect(at.X - radius, at.Y - radius, radius * 2, radius * 2));
        dc.Pop();
    }

    private static BitmapSource Make(int shape, Color color)
    {
        var pixels = new byte[Pixels * Pixels * 4];
        for (var y = 0; y < Pixels; y++)
        {
            for (var x = 0; x < Pixels; x++)
            {
                var (dx, dy) = ((x + 0.5) / Pixels * 2 - 1, (y + 0.5) / Pixels * 2 - 1);
                var cloud = Noise(x / 26.0, y / 26.0, shape) * 0.55 + Noise(x / 12.0, y / 12.0, shape + 9) * 0.3 + Noise(x / 6.0, y / 6.0, shape + 18) * 0.15;
                var density = Math.Clamp((1 - Math.Sqrt(dx * dx + dy * dy)) * 1.5 + (cloud - 0.62) * 1.7, 0, 1);
                var alpha = density * density * (3 - 2 * density) * Math.Clamp((1 - Math.Sqrt(dx * dx + dy * dy)) * 4, 0, 1);
                var light = 0.55 + 0.6 * cloud; // Uneven brightness gives the smoke its folds.
                var i = (y * Pixels + x) * 4;
                pixels[i] = (byte)Math.Min(255, color.B * light * alpha);
                pixels[i + 1] = (byte)Math.Min(255, color.G * light * alpha);
                pixels[i + 2] = (byte)Math.Min(255, color.R * light * alpha);
                pixels[i + 3] = (byte)(255 * alpha);
            }
        }
        var image = BitmapSource.Create(Pixels, Pixels, 96, 96, PixelFormats.Pbgra32, null, pixels, Pixels * 4);
        image.Freeze();
        return image;
    }

    private static double Noise(double x, double y, int seed)
    {
        var (ix, iy) = ((int)x, (int)y);
        var (fx, fy) = (x - ix, y - iy);
        (fx, fy) = (fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy));
        double At(int cx, int cy)
        {
            unchecked
            {
                var h = (uint)(cx * 374761393 + cy * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1103515245;
                return (h ^ (h >> 16)) / (double)uint.MaxValue;
            }
        }
        var top = At(ix, iy) * (1 - fx) + At(ix + 1, iy) * fx;
        var bottom = At(ix, iy + 1) * (1 - fx) + At(ix + 1, iy + 1) * fx;
        return top * (1 - fy) + bottom * fy;
    }
}

/// <summary>Green smoke around a box.</summary>
public sealed class ToxicSmoke(double radius, double reach, int puffs) : SmokeRing(Smoke.Green, EdgeColors, EdgeGlow, radius, reach, puffs)
{
    private static readonly GradientStopCollection EdgeColors = MakeEdge(1), EdgeGlow = MakeEdge(0.25);

    private static GradientStopCollection MakeEdge(double alpha)
    {
        GradientStopCollection stops =
        [
            new(WithAlpha(Color.FromRgb(0x0D, 0x5A, 0x1E), alpha), 0),
            new(WithAlpha(Color.FromRgb(0x5C, 0xFF, 0x3A), alpha), 0.35),
            new(WithAlpha(Color.FromRgb(0xC6, 0xF5, 0x1E), alpha), 0.6),
            new(WithAlpha(Color.FromRgb(0x14, 0x7A, 0x2C), alpha), 1),
        ];
        stops.Freeze();
        return stops;
    }
}

/// <summary>Smoke seeping out from behind a box and curling upward.</summary>
public abstract class SmokeRing : TimedEffect
{
    private readonly Smoke _smoke;
    private readonly GradientStopCollection _colors, _glow;
    private readonly double _radius, _reach;
    private readonly int _puffs;

    private protected SmokeRing(Smoke smoke, GradientStopCollection colors, GradientStopCollection glow, double radius, double reach, int puffs) : base(30) =>
        (_smoke, _colors, _glow, _radius, _reach, _puffs) = (smoke, colors, glow, radius, reach, puffs);

    protected double Reach => _reach;

    protected override void Draw(DrawingContext dc, double time)
    {
        var reach = _reach;
        for (var i = 0; i < _puffs; i++)
        {
            var (life, age) = Cycle(i, time, 2.6 + 2.2 * Random(i, 0, 0));
            var (at, away) = Edge(RenderSize, Random(i, life, 1));
            var under = away.Y > 0; // Smoke from the bottom edge spreads out instead of rising behind the box.
            var push = reach * (under ? 0.1 + 0.42 * age : 0.02 + 0.3 * age);
            var rise = under ? 0 : reach * 0.95 * age;
            var sway = Math.Sin(age * 4 + i) * reach * 0.16;
            var spot = new Point(at.X + away.X * push + sway, at.Y + away.Y * push - rise);
            var size = reach * (0.34 + 0.5 * age) * (0.75 + 0.6 * Random(i, life, 2));
            var turn = 360 * Random(i, life, 3) + (Random(i, life, 4) - 0.5) * 110 * age;
            var thickness = Math.Pow(Math.Sin(Math.PI * Math.Pow(age, 0.7)), 1.1) * 0.62;
            _smoke.Draw(dc, spot, size, turn, Random(i, life, 5), Random(i, life, 6), thickness);
        }
        DrawTurningEdge(dc, RenderSize, _radius, time / 9, _glow, 8);
        DrawTurningEdge(dc, RenderSize, _radius, time / 9, _colors, 2);
    }
}

/// <summary>Smoke rolling along the line under the search bar from a source that wanders to and fro.</summary>
public sealed class ToxicTrail() : TimedEffect(30)
{
    private const int Puffs = 26;
    private static readonly Brush Line = MakeLine();

    private static Brush MakeLine()
    {
        var line = new RadialGradientBrush([new(Color.FromRgb(0xC8, 0xFF, 0x7A), 0), new(Color.FromRgb(0x4C, 0xFF, 0x2E), 0.25), new(Color.FromArgb(0, 0x12, 0xA8, 0x3C), 1)]);
        line.Freeze();
        return line;
    }

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        double Source(double t) => w * (0.5 - 0.42 * Math.Cos(t * 0.42));

        for (var i = 0; i < Puffs; i++)
        {
            const double seconds = 3.4;
            var (life, age) = Cycle(i, time, seconds);
            var born = time - age * seconds;
            var spot = new Point(Source(born) + (Random(i, life, 1) - 0.5) * 60 * age, middle - 9 * age + (Random(i, life, 2) - 0.5) * 6);
            var size = 7 + 15 * age * (0.6 + Random(i, life, 3));
            Smoke.Green.Draw(dc, spot, size, 360 * Random(i, life, 4) + 60 * age, Random(i, life, 5), Random(i, life, 6), Math.Sin(Math.PI * Math.Pow(age, 0.6)) * 0.6);
        }

        var head = Source(time);
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, ActualHeight)));
        dc.DrawRectangle(Line, null, new Rect(head - 110, middle - 1, 220, 2));
        dc.Pop();
    }
}

/// <summary>A faint green haze creeping along the bottom of the window.</summary>
public sealed class ToxicHaze() : TimedEffect(10)
{
    private const int Puffs = 11;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        for (var i = 0; i < Puffs; i++)
        {
            var (life, age) = Cycle(i, time, 22 + 14 * Random(i, 0, 0));
            var x = w * (Random(i, life, 1) * 1.1 - 0.05) + (Random(i, life, 2) - 0.5) * 260 * age;
            var size = 150 + 130 * Random(i, life, 3) + 70 * age;
            Smoke.Green.Draw(dc, new Point(x, h + 50 - 190 * age), size, 360 * Random(i, life, 4) + 40 * age,
                Random(i, life, 5), Random(i, life, 6), Math.Sin(Math.PI * age) * 0.17);
        }
    }
}
