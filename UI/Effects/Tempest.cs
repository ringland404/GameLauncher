using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Storm
{
    /// <summary>White, cyan, blue, and the grey of clouds.</summary>
    public static readonly Lights Lights = new(
        Color.FromRgb(0xF2, 0xFD, 0xFF), Color.FromRgb(0x35, 0xE0, 0xFF), Color.FromRgb(0x2A, 0x78, 0xE8), Color.FromRgb(0x5C, 0x74, 0x94));
}

/// <summary>Arcs of lightning that jump from place to place around a box.</summary>
public sealed class TempestArcs(double radius, double reach, int arcs) : TimedEffect(30)
{
    private const int Bends = 9;
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x1A, 0x58, 0xB8), Color.FromRgb(0x35, 0xE0, 0xFF), Color.FromRgb(0xE8, 0xFB, 0xFF), Color.FromRgb(0x14, 0x3C, 0x90));
    private static readonly GradientStopCollection EdgeGlow = Lights.Ring(0.25, Color.FromRgb(0x1A, 0x58, 0xB8), Color.FromRgb(0x35, 0xE0, 0xFF), Color.FromRgb(0x1A, 0x58, 0xB8));

    protected override void Draw(DrawingContext dc, double time)
    {
        DrawTurningEdge(dc, RenderSize, radius, time / 5, EdgeGlow, 9);
        DrawTurningEdge(dc, RenderSize, radius, time / 5, EdgeColors, 2);

        for (var i = 0; i < arcs; i++)
        {
            var (life, age) = Cycle(i, time, 0.55 + 0.7 * Random(i, 0, 0));
            if (age > 0.72) continue; // A short rest before it strikes elsewhere.
            var shape = life * 16 + (int)(age * 7); // It takes another shape a few times while it lasts.
            var strength = Math.Pow(1 - age / 0.72, 0.6);
            var start = Random(i, life, 1);
            var leaps = Random(i, life, 2) < 0.4;
            var points = new Point[Bends];
            for (var b = 0; b < Bends; b++)
            {
                var part = b / (Bends - 1.0);
                var (at, away) = Edge(RenderSize, (start + (leaps ? 0.015 : 0.05 + 0.1 * Random(i, life, 3)) * part) % 1);
                var jag = (Random(i * 31 + b, shape, 4) - 0.5) * reach * 0.34;
                points[b] = leaps
                    ? at + away * (reach * 0.95 * part) + new Vector(-away.Y, away.X) * jag // Straight out into the air.
                    : at + away * (reach * 0.42 * Math.Sin(Math.PI * part) + Math.Abs(jag) * 0.6); // Along the edge and back to it.
            }
            Storm.Lights.Bolt(dc, 1, 0, points, 1.5, strength);
            Storm.Lights.Dot(dc, 1, points[0], reach * 0.4, strength * 0.7);
        }
    }
}

/// <summary>A bolt that cracks along the line every few seconds, with a small charge running along it in between.</summary>
public sealed class TempestBolt() : TimedEffect(30)
{
    private const double SecondsPerStrike = 3.4;
    private const int Bends = 46;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var strike = (int)(time / SecondsPerStrike);
        var passed = time - strike * SecondsPerStrike;
        var fromRight = strike % 2 == 1;
        double X(double part) => fromRight ? w * (1 - part) : w * part;

        dc.PushClip(new RectangleGeometry(new Rect(0, -16, w, ActualHeight + 32)));
        if (passed < 0.75)
        {
            var reached = Math.Min(1, passed / 0.16);
            var count = Math.Max(2, (int)(Bends * reached));
            var shape = strike * 32 + (int)(passed * 12);
            var points = new Point[count];
            for (var b = 0; b < count; b++) points[b] = new Point(X(b / (Bends - 1.0)), middle + (Random(b, shape, 1) - 0.5) * 15);
            Storm.Lights.Bolt(dc, 1, 0, points, 1.6, Math.Pow(1 - passed / 0.75, 0.8));
            if (reached < 1) Storm.Lights.Dot(dc, 1, points[^1], 22, 0.9);
        }
        else
        {
            var part = (passed - 0.75) / (SecondsPerStrike - 0.75);
            var points = new Point[8];
            for (var b = 0; b < points.Length; b++) points[b] = new Point(X(part) + (b - 3.5) * 6, middle + (Random(b, (int)(time * 12), 2) - 0.5) * 8);
            Storm.Lights.Dot(dc, 1, new Point(X(part), middle), 20, 0.5);
            Storm.Lights.Bolt(dc, 1, 1, points, 1.1, 0.4 + 0.5 * part);
        }
        dc.Pop();
    }
}

/// <summary>Dim rain. Once in a while a soft light swells up behind the clouds, slowly enough to be easy on the eyes.</summary>
public sealed class TempestRain() : TimedEffect(15)
{
    private const int Drops = 80;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        var (storm, wait) = Cycle(900, time, 14);
        var flash = wait < 0.12 ? Math.Pow(Math.Sin(Math.PI * wait / 0.12), 2) : 0;
        if (flash > 0) Storm.Lights.Spot(dc, 2, 0.3 * flash, new Point(w * (0.15 + 0.7 * Random(1, storm, 1)), 0), w * 0.42, h * 0.5);
        for (var i = 0; i < 9; i++)
        {
            var x = (Random(i, 0, 2) * 1.4 * w + time * (5 + 6 * Random(i, 0, 3))) % (w * 1.4) - w * 0.2;
            Storm.Lights.Spot(dc, 3, 0.07, new Point(x, -10 + 50 * Random(i, 0, 4)), w * 0.2, 90);
        }

        var rain = new StreamGeometry(); // All drops in one shape, which costs far less than drawing each.
        using (var pen = rain.Open())
        {
            for (var i = 0; i < Drops; i++)
            {
                var (life, age) = Cycle(i, time, 0.9 + 0.5 * Random(i, 0, 5));
                var y = (h + 60) * age - 30;
                var x = (w + 120) * Random(i, life, 6) - y * 0.12;
                pen.BeginFigure(new Point(x, y), false, false);
                pen.LineTo(new Point(x - 2.9, y + 24), true, false);
            }
        }
        rain.Freeze();
        dc.DrawGeometry(null, new Pen(Storm.Lights.Flat(2, 0.3), 1), rain);
    }
}