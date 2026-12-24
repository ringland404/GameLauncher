using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Wasteland
{
    /// <summary>Amber, rust, teal and ash.</summary>
    public static readonly Lights Lights = new(
        Color.FromRgb(0xF2, 0xB8, 0x4A), Color.FromRgb(0xC2, 0x58, 0x20), Color.FromRgb(0x6F, 0xD0, 0xB8), Color.FromRgb(0x9A, 0x90, 0x80));
}

/// <summary>Trembling rings of force around a box, with scraps of dust caught in them.</summary>
public sealed class ZoneAnomaly(double radius, double reach, int scraps) : TimedEffect(30)
{
    private const int Bends = 60;
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x8A, 0x3A, 0x14), Color.FromRgb(0xF2, 0xB8, 0x4A), Color.FromRgb(0x5A, 0xB8, 0xA0), Color.FromRgb(0x8A, 0x3A, 0x14));

    protected override void Draw(DrawingContext dc, double time)
    {
        for (var i = 0; i < 3; i++)
        {
            var (life, age) = Cycle(i, time + i * 0.9, 2.8);
            var points = new Point[Bends + 1];
            for (var b = 0; b <= Bends; b++)
            {
                var turn = b % Bends / (double)Bends;
                var (at, away) = Edge(RenderSize, turn);
                var wave = Math.Sin(turn * 2 * Math.PI * 11 + time * 6 + i * 2) * 3 + Math.Sin(turn * 2 * Math.PI * 5 - time * 4) * 4;
                points[b] = at + away * (reach * 0.8 * age + wave * (0.4 + age));
            }
            var strength = Math.Sin(Math.PI * Math.Min(1, age * 1.1 + 0.08));
            Wasteland.Lights.Bolt(dc, i % 2 == 0 ? 1 : 2, i % 2 == 0 ? 0 : 2, points, 1.4, 0.55 * strength);
        }
        DrawTurningEdge(dc, RenderSize, radius, time / 6, EdgeColors, 2);

        for (var i = 0; i < scraps; i++)
        {
            var orbit = Random(i, 0, 1) + time * (0.05 + 0.07 * Random(i, 0, 2));
            var (at, away) = Edge(RenderSize, orbit % 1);
            var spot = at + away * (reach * (0.15 + 0.55 * Random(i, 0, 3) + 0.12 * Math.Sin(time * 2 + i)));
            Wasteland.Lights.Dot(dc, i % 3, spot, 2 + 2 * Random(i, 0, 4), 0.55 + 0.35 * Math.Sin(time * 5 + i * 2));
        }
    }
}

/// <summary>Bends the cover like hot air: strips of it slide to and fro over the picture itself.</summary>
public sealed class ZoneWarp(double radius, Func<Brush?> cover) : TimedEffect(30)
{
    private const double Strip = 7;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        var area = new Rect(RenderSize);
        dc.PushClip(new RectangleGeometry(area, radius, radius));
        var center = h * (0.5 + 0.55 * Math.Sin(time * 0.9)); // The anomaly wanders up and down the tile.
        if (cover() is { } picture)
        {
            for (var y = 0.0; y < h; y += Strip)
            {
                var near = Math.Exp(-Math.Pow((y - center) / (h * 0.22), 2));
                var shift = Math.Sin(y * 0.075 + time * 5) * (1.2 + 7 * near);
                if (Math.Abs(shift) < 0.3) continue;
                dc.PushClip(new RectangleGeometry(new Rect(0, y, w, Math.Min(Strip, h - y))));
                dc.PushTransform(new TranslateTransform(shift, 0));
                dc.DrawRectangle(picture, null, area);
                dc.Pop();
                dc.Pop();
            }
        }
        Wasteland.Lights.Spot(dc, 2, 0.3, new Point(w * (0.5 + 0.2 * Math.Sin(time * 1.3)), center), w * 0.75, h * 0.2);
        dc.Pop();
    }
}

/// <summary>The clicks of a Geiger counter as ticks on the line, crowding together around a hot spot that wanders along it.</summary>
public sealed class ZoneGeiger() : TimedEffect(30)
{
    private const int Clicks = 44;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        double Hot(double t) => w * (0.5 + 0.4 * Math.Sin(t * 0.45) * Math.Cos(t * 0.17));
        Wasteland.Lights.Dot(dc, 1, new Point(Hot(time), middle), 46, 0.28 + 0.1 * Math.Sin(time * 3));
        for (var i = 0; i < Clicks; i++)
        {
            var seconds = 0.35 + 0.9 * Random(i, 0, 0);
            var (life, age) = Cycle(i, time, seconds);
            var spread = Random(i, life, 1) + Random(i, life, 2) + Random(i, life, 3) - 1.5; // Mostly close to the middle.
            var x = Hot(time - age * seconds) + spread * w * 0.26;
            if (x < 0 || x > w) continue;
            var height = (3 + 11 * Random(i, life, 4) * (1 - Math.Abs(spread) / 1.5)) * Math.Pow(1 - age, 0.7);
            dc.DrawLine(new Pen(Wasteland.Lights.Flat(Random(i, life, 5) < 0.25 ? 2 : 0, Math.Pow(1 - age, 2)), 1.6), new Point(x, middle - height), new Point(x, middle + height));
        }
    }
}

/// <summary>Ash drifting down through the background.</summary>
public sealed class ZoneAsh() : TimedEffect(10)
{
    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        for (var i = 0; i < 70; i++)
        {
            var near = Random(i, 0, 1);
            var y = (Random(i, 0, 2) * h + time * (9 + 20 * near)) % (h + 20) - 10;
            var x = (Random(i, 0, 3) * w + time * (4 + 7 * near) + 22 * Math.Sin(time * 0.5 + i)) % w;
            var turn = Math.Abs(Math.Sin(time * (0.5 + near) + i)); // Flakes turn over as they fall.
            Wasteland.Lights.Spot(dc, i % 9 == 0 ? 1 : 3, 0.24 + 0.26 * near, new Point(x, y), 1.5 + 2.4 * near, 0.8 + 2 * near * turn);
        }
    }
}