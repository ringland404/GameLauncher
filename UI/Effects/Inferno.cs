using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Fire
{
    /// <summary>From the hottest to the coolest.</summary>
    public static readonly Lights Lights = new(
        Color.FromRgb(0xFF, 0xF0, 0xB8), Color.FromRgb(0xFF, 0xB0, 0x30), Color.FromRgb(0xFF, 0x6A, 0x14), Color.FromRgb(0xD8, 0x22, 0x08), Color.FromRgb(0x80, 0x0C, 0x06));
}

/// <summary>Flames licking up from behind a box, with sparks drifting off the top.</summary>
public sealed class InfernoFlames(double radius, double reach, int flames, int sparks) : TimedEffect(30)
{
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0xB0, 0x14, 0x06), Color.FromRgb(0xFF, 0x7A, 0x1A), Color.FromRgb(0xFF, 0xC8, 0x50), Color.FromRgb(0xC0, 0x1C, 0x08));

    private static readonly GradientStopCollection EdgeGlow = Lights.Ring(0.4, Color.FromRgb(0xB0, 0x14, 0x06), Color.FromRgb(0xFF, 0x6A, 0x14), Color.FromRgb(0xB0, 0x14, 0x06));

    protected override void Draw(DrawingContext dc, double time)
    {
        DrawTurningEdge(dc, RenderSize, radius, time / 3, EdgeGlow, 12);
        for (var i = 0; i < flames; i++)
        {
            var (life, age) = Cycle(i, time, 0.65 + 0.6 * Random(i, 0, 0));
            // Half of them burn along the top. The rest climb the other sides.
            var (at, away) = i % 2 == 0 ? (new Point(RenderSize.Width * Random(i, life, 1), 0), new Vector(0, -1)) : Edge(RenderSize, Random(i, life, 1));
            var rise = reach * (away.Y > 0 ? 0.08 : 0.85) * age * (0.6 + 0.7 * Random(i, life, 2));
            var sway = Math.Sin(time * 5 + i * 1.7) * reach * 0.1 * age;
            var size = reach * (away.Y > 0 ? 0.4 : 0.66) * (0.7 + 0.5 * Random(i, life, 3)) * (1 - 0.7 * age);
            var heat = Math.Min(Fire.Lights.Count - 1, (int)(age * 3 + 0.4 + Random(i, life, 4) * 1.2));
            var spot = at + away * (reach * 0.02) + new Vector(sway, -rise);
            Fire.Lights.Spot(dc, heat, Math.Min(1, age * 7) * (1 - age * 0.75), spot, size * 0.55, size * 1.3);
        }
        DrawTurningEdge(dc, RenderSize, radius, time / 3, EdgeColors, 2);

        for (var i = 0; i < sparks; i++)
        {
            var (life, age) = Cycle(i + 300, time, 1.5 + 1.3 * Random(i, 1, 0));
            var x = RenderSize.Width * Random(i, life, 11) + Math.Sin(age * 6 + i) * reach * 0.22;
            var y = -reach * (0.1 + 1.5 * age);
            Fire.Lights.Dot(dc, age < 0.4 ? 0 : 1, new Point(x, y), 2.6 * (1 - 0.5 * age), (1 - age) * (0.7 + 0.3 * Math.Sin(time * 22 + i * 3)));
        }
    }
}

/// <summary>A burning fuse: a spitting point that eats its way along the line, with embers cooling behind it.</summary>
public sealed class InfernoFuse() : TimedEffect(30)
{
    private const double SecondsPerPass = 8;
    private const int Embers = 34, Sparks = 20;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var pass = (int)(time / SecondsPerPass);
        var head = w * ((time / SecondsPerPass - pass) * 1.3 - 0.02);

        dc.PushClip(new RectangleGeometry(new Rect(-10, -14, w + 20, ActualHeight + 28)));
        for (var i = 0; i < Embers; i++)
        {
            var x = w * (i + Random(i, pass, 1)) / Embers;
            var age = (head - x) / (w * 0.26);
            if (age is < 0 or > 1) continue;
            var glow = (1 - age) * (0.7 + 0.3 * Math.Sin(time * 7 + i * 2.1));
            Fire.Lights.Spot(dc, age < 0.2 ? 1 : age < 0.55 ? 2 : 3, glow, new Point(x, middle), w / Embers * 0.9, 3);
            Fire.Lights.Dot(dc, 4, new Point(x + Math.Sin(time + i) * 4, middle - 14 * age), 5 + 7 * age, 0.3 * (1 - age)); // A thread of smoke, lit from below.
        }
        if (head < w)
        {
            for (var i = 0; i < Sparks; i++)
            {
                var (life, age) = Cycle(i, time, 0.32 + 0.3 * Random(i, 0, 0));
                var angle = -Math.PI * (0.05 + 0.9 * Random(i, life, 2));
                var far = 26 * age * (0.5 + 0.8 * Random(i, life, 3));
                Fire.Lights.Dot(dc, age < 0.35 ? 0 : 1, new Point(head + Math.Cos(angle) * far, middle + Math.Sin(angle) * far + 20 * age * age), 2.2, 1 - age);
            }
            Fire.Lights.Dot(dc, 2, new Point(head, middle), 15 + 3 * Math.Sin(time * 19), 0.75);
            Fire.Lights.Dot(dc, 0, new Point(head, middle), 5, 1);
        }
        dc.Pop();
    }
}

/// <summary>A faint bed of coals along the bottom of the window. Each one swells, fades and comes back somewhere else.</summary>
public sealed class InfernoCoals() : TimedEffect(10)
{
    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        for (var i = 0; i < 16; i++)
        {
            var (life, age) = Cycle(i, time, 7 + 6 * Random(i, 0, 0));
            var size = 90 + 130 * Random(i, life, 2);
            Fire.Lights.Spot(dc, i % 3 == 0 ? 2 : 3, 0.3 * Math.Sin(Math.PI * age), new Point(w * Random(i, life, 1), h + 12), size, size * 0.5);
        }
        for (var i = 0; i < 12; i++)
        {
            var (life, age) = Cycle(i + 50, time, 9 + 6 * Random(i, 1, 0));
            Fire.Lights.Dot(dc, 2, new Point(w * Random(i, life, 3) + 30 * Math.Sin(age * 5 + i), h * (1 - 0.45 * age)), 2.2, 0.5 * Math.Sin(Math.PI * age));
        }
    }
}