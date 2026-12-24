using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Night
{
    /// <summary>Bone, crimson and dark blood.</summary>
    public static readonly Lights Lights = new(Color.FromRgb(0xF0, 0xE2, 0xCC), Color.FromRgb(0xE8, 0x1C, 0x34), Color.FromRgb(0x7A, 0x0A, 0x1C));
    public static readonly Smoke Mist = new(Color.FromRgb(0xE0, 0x18, 0x30), Color.FromRgb(0xA0, 0x0C, 0x20), Color.FromRgb(0x68, 0x08, 0x16), Color.FromRgb(0xC0, 0x30, 0x28));

    /// <summary>A bat seen from the front. The wings beat with the time.</summary>
    public static void Bat(DrawingContext dc, Point at, double size, double beat, double strength)
    {
        if (strength < 0.05) return;
        var lift = Math.Sin(beat) * 0.75;
        var bat = new StreamGeometry();
        using (var pen = bat.Open())
        {
            Point P(double x, double y) => new(at.X + x * size, at.Y + y * size);
            pen.BeginFigure(P(0, 0.35), true, true);
            pen.PolyLineTo(
            [
                P(-0.3, 0.12), P(-0.6, 0.3 - lift * 0.4), P(-0.85, 0.08 - lift * 0.7), P(-1.25, 0.22 - lift), P(-0.95, -0.3 - lift * 0.8), P(-0.35, -0.16), P(-0.16, -0.12),
                P(-0.14, -0.4), P(-0.04, -0.24), P(0.04, -0.24), P(0.14, -0.4),
                P(0.16, -0.12), P(0.35, -0.16), P(0.95, -0.3 - lift * 0.8), P(1.25, 0.22 - lift), P(0.85, 0.08 - lift * 0.7), P(0.6, 0.3 - lift * 0.4), P(0.3, 0.12),
            ], true, false);
        }
        bat.Freeze();
        dc.DrawGeometry(Lights.Flat(0, strength), null, bat);
    }
}

/// <summary>Red mist seeping out from behind a box, and bats that burst out of it.</summary>
public sealed class BloodMist(double radius, double reach, int puffs, int bats) : SmokeRing(Night.Mist, EdgeColors, EdgeGlow, radius, reach, puffs)
{
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x5A, 0x06, 0x12), Color.FromRgb(0xE8, 0x1C, 0x34), Color.FromRgb(0xF0, 0xC8, 0xB0), Color.FromRgb(0x7A, 0x0A, 0x1C));
    private static readonly GradientStopCollection EdgeGlow = Lights.Ring(0.25, Color.FromRgb(0x5A, 0x06, 0x12), Color.FromRgb(0xE8, 0x1C, 0x34), Color.FromRgb(0x5A, 0x06, 0x12));

    protected override void Draw(DrawingContext dc, double time)
    {
        base.Draw(dc, time);
        var far = Reach;
        for (var i = 0; i < bats; i++)
        {
            var (life, age) = Cycle(i + 700, time, 1.7 + 1.3 * Random(i, 0, 20));
            var (at, away) = Edge(RenderSize, Random(i, life, 21));
            var along = new Vector(-away.Y, away.X) * ((Random(i, life, 22) - 0.5) * far * 1.6 * age);
            var spot = at + away * (far * (0.1 + 1.15 * age)) + along + new Vector(0, -far * 0.5 * age * age + Math.Sin(time * 5 + i) * 3);
            Night.Bat(dc, spot, far * (0.1 + 0.1 * age), time * 17 + i, Math.Min(1, age * 5) * Math.Min(1, (1 - age) * 3) * 0.85);
        }
    }
}

/// <summary>A few bats chasing each other along the line, trailing red mist.</summary>
public sealed class BloodFlight() : TimedEffect(30)
{
    private const double SecondsPerPass = 7;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var pass = (int)(time / SecondsPerPass);
        var part = time / SecondsPerPass - pass;
        var back = pass % 2 == 1; // There and back.
        double X(double lead) => back ? w * (1.15 - 1.4 * part) + lead : w * (1.4 * part - 0.15) - lead;

        dc.PushClip(new RectangleGeometry(new Rect(0, -18, w, ActualHeight + 36)));
        for (var i = 0; i < 20; i++)
        {
            var (life, age) = Cycle(i, time, 1.6);
            var spot = new Point(X(20 + 190 * (i + Random(i, life, 1)) / 20), middle + (Random(i, life, 2) - 0.5) * 10 - 4 * age);
            Night.Mist.Draw(dc, spot, 9 + 9 * age, 360 * Random(i, life, 3) + 50 * age, Random(i, life, 4), Random(i, life, 5), Math.Sin(Math.PI * age) * 0.6 * (1 - i / 26.0));
        }
        Night.Lights.Spot(dc, 1, 0.8, new Point(X(60), middle), 110, 1.8);
        for (var i = 0; i < 4; i++)
            Night.Bat(dc, new Point(X(i * 30 + 8 * Math.Sin(time * 1.7 + i)), middle + 6 * Math.Sin(time * 3.1 + i * 1.9)), 8.5 - i * 0.9, time * 15 + i * 2, 0.9 - i * 0.1);
        dc.Pop();
    }
}

/// <summary>A dim red moon that slowly crosses the window, above a bank of mist.</summary>
public sealed class BloodMoonRise() : TimedEffect(10)
{
    private const double SecondsPerCrossing = 260;
    private static readonly (double X, double Y, double Size)[] Craters = [(-0.35, -0.25, 0.24), (0.3, 0.1, 0.32), (-0.1, 0.45, 0.18), (0.25, -0.5, 0.15), (-0.55, 0.25, 0.13)];

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        var part = (time / SecondsPerCrossing + 0.4) % 1; // It is well up when the launcher opens.
        var size = Math.Min(w, h) * 0.13;
        var at = new Point((w + 4 * size) * part - 2 * size, h * (0.42 - 0.3 * Math.Sin(Math.PI * part)));
        Night.Lights.Spot(dc, 1, 0.15, at, size * 3, size * 3.2);
        dc.DrawEllipse(Night.Lights.Flat(2, 0.5), null, at, size, size);
        Night.Lights.Spot(dc, 1, 0.2, at + new Vector(-size * 0.2, -size * 0.2), size * 0.8, size * 0.8);
        foreach (var (x, y, crater) in Craters) dc.DrawEllipse(Night.Lights.Flat(2, 0.35), null, at + new Vector(x, y) * size, crater * size, crater * size);

        for (var i = 0; i < 9; i++)
        {
            var (life, age) = Cycle(i, time, 24 + 12 * Random(i, 0, 0));
            Night.Mist.Draw(dc, new Point(w * Random(i, life, 1) + 160 * (age - 0.5), h + 40 - 90 * age), 150 + 130 * Random(i, life, 2), 360 * Random(i, life, 3) + 30 * age,
                Random(i, life, 4), Random(i, life, 5), Math.Sin(Math.PI * age) * 0.2);
        }
    }
}