using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Sea
{
    /// <summary>Pale foam, aqua, teal and violet.</summary>
    public static readonly Lights Lights = new(
        Color.FromRgb(0xDC, 0xFF, 0xFA), Color.FromRgb(0x2C, 0xF0, 0xD8), Color.FromRgb(0x0C, 0x8C, 0x92), Color.FromRgb(0x7A, 0x8C, 0xFF));

    /// <summary>A thin shell with a spot of light on it.</summary>
    public static void Bubble(DrawingContext dc, Point at, double size, double strength)
    {
        if (size < 0.5 || strength < 0.05) return;
        // The shell is always one pixel thick, so there is a picture for every half pixel of size.
        var step = Math.Max(1, (int)Math.Round(size * 2));
        var half = 1.0 / step; // Half the shell, as a share of the size.
        var full = size * (1 + half);
        Lights.Discs(dc, step, at, full, full, strength, (1, 1, 0.75, default), (1, -(1 - half) / (1 + half), 0, default), (0, 0.2 / (1 + half), 1, new(-0.35 / (1 + half), -0.4 / (1 + half))));
    }
}

/// <summary>Glowing plankton swirling around a box, with bubbles rising between it.</summary>
public sealed class AbyssSwirl(double radius, double reach, int plankton, int bubbles) : TimedEffect(30)
{
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x06, 0x4A, 0x56), Color.FromRgb(0x2C, 0xF0, 0xD8), Color.FromRgb(0x18, 0x9A, 0xB0), Color.FromRgb(0x06, 0x3A, 0x4A));
    private static readonly GradientStopCollection EdgeGlow = Lights.Ring(0.26, Color.FromRgb(0x06, 0x4A, 0x56), Color.FromRgb(0x2C, 0xF0, 0xD8), Color.FromRgb(0x06, 0x4A, 0x56));

    protected override void Draw(DrawingContext dc, double time)
    {
        DrawTurningEdge(dc, RenderSize, radius, time / 8, EdgeGlow, 12);
        DrawTurningEdge(dc, RenderSize, radius, time / 8, EdgeColors, 2);
        for (var i = 0; i < plankton; i++)
        {
            var (at, away) = Edge(RenderSize, (Random(i, 0, 1) + time * (0.04 + 0.06 * Random(i, 0, 2))) % 1);
            var spot = at + away * (reach * (0.38 + 0.3 * Math.Sin(time * (0.7 + Random(i, 0, 3)) + i * 2)));
            var shine = 0.55 + 0.45 * Math.Sin(time * (1.5 + 2 * Random(i, 0, 4)) + i);
            Sea.Lights.Dot(dc, i % 6 == 0 ? 3 : 1, spot, reach * (0.07 + 0.11 * Random(i, 0, 5)), 0.35 + 0.65 * shine);
        }
        for (var i = 0; i < bubbles; i++)
        {
            var (life, age) = Cycle(i, time, 1.8 + 1.6 * Random(i, 1, 0));
            var (at, away) = Edge(RenderSize, Random(i, life, 6));
            var spot = at + away * (reach * (0.12 + 0.3 * age)) + new Vector(Math.Sin(age * 9 + i) * 4, -reach * 1.1 * age);
            Sea.Bubble(dc, spot, reach * (0.035 + 0.07 * Random(i, life, 7)) * (0.6 + 0.6 * age), Math.Min(1, age * 6) * Math.Min(1, (1 - age) * 5) * 0.8);
        }
    }
}

/// <summary>A current of light running along the line in two slow waves.</summary>
public sealed class AbyssCurrent() : TimedEffect(30)
{
    private const int Dots = 54;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        for (var i = 0; i < Dots; i++)
        {
            var part = (i / (double)Dots + time * 0.035) % 1;
            var ends = Math.Min(1, Math.Min(part, 1 - part) * 10);
            var pulse = Math.Pow(0.5 + 0.5 * Math.Sin(part * 9 - time * 1.6), 2); // Lights up in passing.
            var y = middle + Math.Sin(part * 15 + time * 1.1 + i % 2 * Math.PI) * 6;
            Sea.Lights.Dot(dc, i % 9 == 0 ? 0 : i % 2 == 0 ? 1 : 2, new Point(part * w, y), 3.2 + 4 * pulse, ends * (0.25 + 0.75 * pulse));
        }
        for (var i = 0; i < 7; i++)
        {
            var (life, age) = Cycle(i, time, 1.6 + Random(i, 0, 0));
            Sea.Bubble(dc, new Point(w * (0.05 + 0.9 * Random(i, life, 1)), middle + 4 - 16 * age), 1.4 + 2 * Random(i, life, 2), Math.Sin(Math.PI * age) * 0.8);
        }
    }
}

/// <summary>Plankton in dark water. Now and then a jellyfish drifts by.</summary>
public sealed class AbyssDeep() : TimedEffect(15)
{
    private const double SecondsPerVisit = 40;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        for (var i = 0; i < 40; i++)
        {
            var x = (Random(i, 0, 1) * w + time * (2 + 5 * Random(i, 0, 2))) % w;
            var y = Random(i, 0, 3) * h + 18 * Math.Sin(time * 0.3 + i);
            Sea.Lights.Dot(dc, i % 5 == 0 ? 1 : 2, new Point(x, y), 1.6 + 2 * Random(i, 0, 4), 0.25 + 0.25 * Math.Sin(time * 0.9 + i));
        }

        var visit = (int)(time / SecondsPerVisit);
        var part = (time / SecondsPerVisit - visit) / 0.7; // Away for the rest of the time.
        if (part > 1) return;
        var size = 34 + 22 * Random(visit, 0, 5);
        var across = Random(visit, 0, 6) < 0.5 ? part : 1 - part;
        DrawJellyfish(dc, new Point((w + 6 * size) * across - 3 * size, h * (0.25 + 0.5 * Random(visit, 0, 7)) - 60 * part + 14 * Math.Sin(time * 1.5)), size, time);
    }

    private static void DrawJellyfish(DrawingContext dc, Point at, double size, double time)
    {
        var pulse = Math.Sin(time * 1.5);
        var (wide, tall) = (size * (1 - 0.13 * pulse), size * (0.85 + 0.12 * pulse));
        Sea.Lights.Spot(dc, 1, 0.22, at, size * 2.4, size * 2.2);

        const int arms = 7;
        for (var a = 0; a < arms; a++)
        {
            var from = (a / (arms - 1.0) - 0.5) * 1.5 * wide;
            var arm = new Point[10];
            for (var i = 0; i < arm.Length; i++)
            {
                var down = i / (arm.Length - 1.0);
                arm[i] = at + new Vector(from * (1 - 0.25 * down) + Math.Sin(time * 1.5 - down * 5 + a) * 9 * down, down * size * (1.7 + 0.7 * Random(a, 0, 8)));
            }
            dc.DrawGeometry(null, new Pen(Sea.Lights.Flat(a % 2 == 0 ? 1 : 3, 0.28), a % 2 == 0 ? 1.2 : 2), Lights.Path(arm));
        }

        var bell = new StreamGeometry();
        using (var pen = bell.Open())
        {
            pen.BeginFigure(at + new Vector(-wide, 0), true, true);
            pen.BezierTo(at + new Vector(-wide, -tall * 1.35), at + new Vector(wide, -tall * 1.35), at + new Vector(wide, 0), true, false);
            pen.QuadraticBezierTo(at + new Vector(0, tall * 0.35), at + new Vector(-wide, 0), true, false);
        }
        bell.Freeze();
        dc.DrawGeometry(Sea.Lights.Flat(2, 0.32), new Pen(Sea.Lights.Flat(1, 0.42), 1.3), bell);
        Sea.Lights.Spot(dc, 3, 0.35, at + new Vector(0, -tall * 0.4), wide * 0.6, tall * 0.4);
    }
}