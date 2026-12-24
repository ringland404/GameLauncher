using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameLauncher.UI.Effects;

internal static class Ice
{
    /// <summary>White, ice blue, and a deeper blue.</summary>
    public static readonly Lights Lights = new(Color.FromRgb(0xF4, 0xFA, 0xFF), Color.FromRgb(0x9B, 0xDC, 0xFF), Color.FromRgb(0x4C, 0x8F, 0xD0));
}

/// <summary>A cold rim around a box, with splinters of ice breaking away from it.</summary>
public sealed class FrostRim(double radius, double reach, int splinters) : TimedEffect(30)
{
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x4C, 0x8F, 0xD0), Color.FromRgb(0xE8, 0xF6, 0xFF), Color.FromRgb(0x9B, 0xDC, 0xFF), Color.FromRgb(0x3C, 0x6E, 0xA8));
    private static readonly GradientStopCollection EdgeGlow = Lights.Ring(0.2, Color.FromRgb(0x4C, 0x8F, 0xD0), Color.FromRgb(0xE8, 0xF6, 0xFF), Color.FromRgb(0x4C, 0x8F, 0xD0));

    protected override void Draw(DrawingContext dc, double time)
    {
        DrawTurningEdge(dc, RenderSize, radius, time / 9, EdgeGlow, 12);
        DrawTurningEdge(dc, RenderSize, radius, time / 9, EdgeColors, 2);
        for (var i = 0; i < splinters; i++)
        {
            var (life, age) = Cycle(i, time, 2.2 + 2 * Random(i, 0, 0));
            var (at, away) = Edge(RenderSize, Random(i, life, 1));
            var spot = at + away * (reach * (0.08 + 0.7 * age * Random(i, life, 2))) + new Vector(6 * Math.Sin(age * 4 + i), reach * 0.35 * age * age);
            Ice.Lights.Glint(dc, i % 3 == 0 ? 0 : 1, spot, 2 + 3.5 * Random(i, life, 3), Math.Sin(Math.PI * age) * (0.65 + 0.35 * Math.Sin(time * 8 + i)));
        }
    }
}

/// <summary>Crystals that grow in over a tile from its corners, and shrink back as they fade away.</summary>
public sealed class FrostCrystals(double radius) : TimedEffect(30)
{
    private const double GrowSeconds = 1.5;
    private const int Pixels = 320;
    private static readonly BitmapSource?[] Pictures = new BitmapSource?[4]; // One for each corner, drawn once and then only stretched.
    private double _born = -1;

    protected override Duration LeaveTime => TimeSpan.FromMilliseconds(650);

    protected override void Draw(DrawingContext dc, double time)
    {
        if (_born < 0 || time < _born) _born = time;
        var grown = 1 - Math.Pow(1 - Math.Min(1, (time - _born) / GrowSeconds), 3);
        grown *= Math.Min(1, 0.25 + Opacity); // On its way out it melts.
        var (w, h) = (ActualWidth, ActualHeight);

        dc.PushClip(new RectangleGeometry(new Rect(RenderSize), radius, radius));
        for (var corner = 0; corner < 4; corner++)
        {
            var at = new Point(corner % 2 * w, corner / 2 * h);
            var size = Math.Min(w, h) * (corner < 2 ? 0.62 : 0.42) * grown; // Smaller at the bottom, where the title is.
            Ice.Lights.Spot(dc, 1, 0.55, at, size * 0.95, size * 0.95);

            // The light on them comes and goes, so nothing shines in one place for long.
            var shine = 0.45 + 0.25 * Math.Sin(time * 0.9 + corner * 1.6);
            var wide = size * 1.08; // The picture has some room at its rim.
            if (wide > 1)
            {
                var area = new Rect(corner % 2 == 0 ? 0 : w - wide, corner < 2 ? 0 : h - wide, wide, wide);
                dc.DrawRectangle(new ImageBrush(Pictures[corner] ??= Paint(corner)) { Opacity = shine }, null, area);
            }

            for (var i = 0; i < 3; i++)
            {
                var (life, age) = Cycle(corner * 5 + i, time, 1.3 + Random(i, corner, 3));
                var angle = Math.PI / 2 * Random(corner * 5 + i, life, 4);
                var far = size * (0.2 + 0.75 * Random(corner * 5 + i, life, 5));
                var spot = at + new Vector(Math.Cos(angle) * (corner % 2 == 0 ? far : -far), Math.Sin(angle) * (corner < 2 ? far : -far));
                Ice.Lights.Glint(dc, 0, spot, 4, Math.Sin(Math.PI * age) * grown);
            }
        }
        dc.Pop();
    }

    private static BitmapSource Paint(int corner)
    {
        const double full = Pixels / 1.08;
        var at = new Point(corner % 2 * Pixels, corner / 2 * Pixels);
        var crystals = new StreamGeometry();
        using (var pen = crystals.Open())
        {
            for (var i = 0; i < 7; i++)
            {
                // Fans out from the corner into the tile.
                var angle = Math.PI / 2 * ((i + 0.2 + 0.6 * Random(corner, i, 1)) / 7);
                var way = new Vector(Math.Cos(angle) * (corner % 2 == 0 ? 1 : -1), Math.Sin(angle) * (corner < 2 ? 1 : -1));
                Branch(pen, at, way, full * (0.55 + 0.45 * Random(corner, i, 2)), corner * 10 + i);
            }
        }
        var drawing = new DrawingVisual();
        using (var dc = drawing.RenderOpen())
        {
            dc.DrawGeometry(null, new Pen(Ice.Lights.Flat(1, 0.3), 9), crystals);
            dc.DrawGeometry(null, new Pen(Ice.Lights.Flat(0, 1), 2.6), crystals);
        }
        var picture = new RenderTargetBitmap(Pixels, Pixels, 96, 96, PixelFormats.Pbgra32);
        picture.Render(drawing);
        picture.Freeze();
        return picture;
    }

    /// <summary>A needle with pairs of shorter ones along it, at the angle ice grows.</summary>
    private static void Branch(StreamGeometryContext pen, Point from, Vector way, double length, int seed)
    {
        pen.BeginFigure(from, false, false);
        pen.LineTo(from + way * length, true, false);
        const int pairs = 5;
        for (var p = 1; p <= pairs; p++)
        {
            var at = from + way * (length * (p + 0.5 * Random(seed, p, 6)) / (pairs + 1));
            var twig = length * 0.26 * (1 - p / (pairs + 1.5)) * (0.7 + 0.6 * Random(seed, p, 7));
            for (var side = -1; side <= 1; side += 2)
            {
                var (sin, cos) = Math.SinCos(side * Math.PI / 3);
                pen.BeginFigure(at, false, false);
                pen.LineTo(at + new Vector(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos) * twig, true, false);
            }
        }
    }
}

/// <summary>A cold gleam running along the line. Ice sprouts where it has been and melts again.</summary>
public sealed class FrostLine() : TimedEffect(30)
{
    private const double SecondsPerPass = 6.5;
    private const int Needles = 64;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var pass = (int)(time / SecondsPerPass);
        var head = w * ((time / SecondsPerPass - pass) * 1.5 - 0.05);
        dc.PushClip(new RectangleGeometry(new Rect(0, -14, w, ActualHeight + 28)));
        for (var i = 0; i < Needles; i++)
        {
            var x = w * (i + Random(i, pass, 1)) / Needles;
            var age = (head - x) / (w * 0.42);
            if (age is < 0 or > 1) continue;
            var size = 11 * Math.Pow(Math.Sin(Math.PI * Math.Pow(age, 0.5)), 0.8) * (0.4 + 0.6 * Random(i, pass, 2));
            var side = i % 2 == 0 ? -1 : 1;
            var way = new Vector((Random(i, pass, 3) - 0.5) * 0.9, side);
            var pen = new Pen(Ice.Lights.Flat(i % 3 == 0 ? 0 : 1, 0.85 * (1 - age)), 1.1);
            var (foot, tip) = (new Point(x, middle), new Point(x, middle) + way * size);
            var knee = foot + way * (size * 0.55);
            var needle = new StreamGeometry();
            using (var draw = needle.Open())
            {
                draw.BeginFigure(foot, false, false);
                draw.LineTo(tip, true, false);
                draw.BeginFigure(knee + new Vector(size * 0.3, side * size * 0.2), false, false);
                draw.LineTo(knee, true, false);
                draw.LineTo(knee + new Vector(-size * 0.3, side * size * 0.2), true, false);
            }
            needle.Freeze();
            dc.DrawGeometry(null, pen, needle);
        }
        if (head < w + 10)
        {
            Ice.Lights.Spot(dc, 1, 0.8, new Point(head, middle), 42, 5);
            Ice.Lights.Glint(dc, 0, new Point(head, middle), 8, 1);
        }
        dc.Pop();
    }
}

/// <summary>Light snow, falling slowly behind the grid.</summary>
public sealed class FrostSnow() : TimedEffect(15)
{
    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        for (var i = 0; i < 85; i++)
        {
            var near = Random(i, 0, 1); // Nearer flakes are bigger and faster.
            var y = (Random(i, 0, 2) * h + time * (14 + 30 * near)) % (h + 16) - 8;
            var x = (Random(i, 0, 3) * w + time * 5 * near + 16 * Math.Sin(time * 0.7 + i) + w) % w;
            Ice.Lights.Dot(dc, i % 4 == 0 ? 1 : 0, new Point(x, y), 1.3 + 2.4 * near, 0.2 + 0.32 * near);
        }
    }
}