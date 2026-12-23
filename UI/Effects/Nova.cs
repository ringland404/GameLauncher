using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

/// <summary>Draws glinting stars. Brushes are made once per color and brightness, then shared by every frame.</summary>
internal static class Star
{
    private const int Levels = 10;
    public static readonly Color[] Colors =
    [
        Color.FromRgb(0xFF, 0x5C, 0xB8), Color.FromRgb(0x9A, 0x6B, 0xFF), Color.FromRgb(0x4A, 0x9B, 0xFF),
        Color.FromRgb(0x3D, 0xEB, 0xE0), Color.FromRgb(0xFF, 0xD0, 0x5C), Color.FromRgb(0xFF, 0x7E, 0x57),
    ];
    private static readonly Brush[] Glows = new Brush[(Colors.Length + 1) * (Levels + 1)];

    public static Color Pick(double random) => Colors[(int)(random * Colors.Length) % Colors.Length];

    /// <summary>A round glow. A color of -1 is white.</summary>
    public static Brush Glow(int color, double brightness)
    {
        var level = (int)Math.Round(Math.Clamp(brightness, 0, 1) * Levels);
        ref var brush = ref Glows[(color + 1) * (Levels + 1) + level];
        if (brush is null)
        {
            var c = color < 0 ? System.Windows.Media.Colors.White : Colors[color];
            Color At(double a) => Color.FromArgb((byte)(255 * a * level / Levels), c.R, c.G, c.B);
            brush = new RadialGradientBrush([new(At(1), 0), new(At(0.55), 0.22), new(At(0.14), 0.6), new(At(0), 1)]);
            brush.Freeze();
        }
        return brush;
    }

    /// <summary>A four-pointed glint: a soft glow, two crossed slivers of light and a white heart.</summary>
    public static void Draw(DrawingContext dc, Point at, double size, double random, double brightness)
    {
        if (size < 0.4 || brightness < 0.05) return;
        var color = (int)(random * Colors.Length) % Colors.Length;
        dc.DrawEllipse(Glow(color, brightness * 0.6), null, at, size * 1.3, size * 1.3);
        dc.DrawEllipse(Glow(color, brightness), null, at, size * 2.3, size * 0.3);
        dc.DrawEllipse(Glow(color, brightness), null, at, size * 0.3, size * 2.3);
        dc.DrawEllipse(Glow(-1, brightness), null, at, size * 0.5, size * 0.5);
    }
}

/// <summary>Many-colored stars that flicker into life around the edge and drift outward, with small novas going off between them.</summary>
public sealed class NovaBurst(double radius, double reach, int stars, int novas) : TimedEffect(30)
{
    private static readonly GradientStopCollection EdgeColors = MakeEdge(1), EdgeGlow = MakeEdge(0.28);

    private static GradientStopCollection MakeEdge(double alpha)
    {
        var stops = new GradientStopCollection(
            Star.Colors.Select((c, i) => new GradientStop(WithAlpha(c, alpha), i / (Star.Colors.Length - 1.0))));
        stops.Freeze();
        return stops;
    }

    protected override void Draw(DrawingContext dc, double time)
    {
        for (var i = 0; i < novas; i++) DrawNova(dc, i, time);

        DrawTurningEdge(dc, RenderSize, radius, time / 7, EdgeGlow, 8);
        DrawTurningEdge(dc, RenderSize, radius, time / 7, EdgeColors, 2);

        for (var i = 0; i < stars; i++)
        {
            var (life, age) = Cycle(i, time, 1.5 + 1.9 * Random(i, 0, 0));
            var (at, away) = Edge(RenderSize, Random(i, life, 1));
            var along = new Vector(-away.Y, away.X) * ((Random(i, life, 2) - 0.5) * reach * 0.5 * age);
            var spot = at + away * (reach * (0.04 + (0.25 + 0.6 * Random(i, life, 3)) * age)) + along;
            var shine = Math.Sin(Math.PI * age);
            Star.Draw(dc, spot, reach * (0.05 + 0.13 * Random(i, life, 4)) * shine, Random(i, life, 5), shine);
        }
    }

    /// <summary>A flash, a ring racing outward and a spray of sparks.</summary>
    private void DrawNova(DrawingContext dc, int i, double time)
    {
        var (life, age) = Cycle(i + 500, time + i * 1.3, 2.7);
        var (at, away) = Edge(RenderSize, Random(i, life, 11));
        at += away * (reach * 0.12);
        var pick = Random(i, life, 12);
        var color = Star.Pick(pick);
        var fade = (1 - age) * (1 - age);
        var spread = reach * 0.8 * (1 - Math.Pow(1 - age, 3));

        var flash = reach * (0.3 + 0.75 * age);
        dc.DrawEllipse(Star.Glow((int)(pick * Star.Colors.Length) % Star.Colors.Length, fade), null, at, flash, flash);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(WithAlpha(color, fade * 0.8)), 0.6 + 1.8 * fade), at, spread, spread);

        const int sparks = 9;
        for (var s = 0; s < sparks; s++)
        {
            var angle = (s + Random(i, life, 13)) * 2 * Math.PI / sparks;
            var far = spread * (0.75 + 0.45 * Random(s, life, 14));
            Star.Draw(dc, at + new Vector(Math.Cos(angle), Math.Sin(angle)) * far, reach * 0.085 * fade, Random(s, life, 15), fade);
        }
    }
}

/// <summary>A shooting star crossing the line under the search bar, shedding colored stars.</summary>
public sealed class NovaComet() : TimedEffect(30)
{
    private const double SecondsPerPass = 5.5;
    private const int Trail = 26;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var pass = (int)(time / SecondsPerPass);
        var progress = time / SecondsPerPass - pass;
        var head = w * (progress * 1.5 - 0.1); // Runs on past the end so the tail has time to clear.

        dc.PushClip(new RectangleGeometry(new Rect(0, -10, w, ActualHeight + 20)));
        var tail = w * 0.45;
        var from = Math.Max(0, head - tail);
        var to = Math.Min(w, head);
        if (to > from)
        {
            var stops = new GradientStopCollection(Star.Colors.Select((c, i) =>
                new GradientStop(WithAlpha(c, i / (Star.Colors.Length - 1.0)), i / (Star.Colors.Length - 1.0))));
            var brush = new LinearGradientBrush(stops, new Point(head - tail, 0), new Point(head, 0)) { MappingMode = BrushMappingMode.Absolute };
            dc.DrawRectangle(brush, null, new Rect(from, middle - 1, to - from, 2));
        }

        for (var i = 0; i < Trail; i++)
        {
            // Each star lights up as the head passes its place, then sinks and fades.
            var x = w * (i + Random(i, pass, 1)) / Trail;
            var age = (head - x) / (w * 0.42);
            if (age is < 0 or > 1) continue;
            var y = middle + (Random(i, pass, 2) - 0.5) * 22 * Math.Sqrt(age);
            var shine = (1 - age) * (0.6 + 0.4 * Math.Sin(time * 9 + i * 2));
            Star.Draw(dc, new Point(x, y), (2.5 + 4 * Random(i, pass, 3)) * shine, Random(i, pass, 4), shine);
        }
        if (head < w + 10) Star.Draw(dc, new Point(head, middle), 9, Random(0, pass, 5), 1);
        dc.Pop();
    }
}

/// <summary>A dim star field that drifts behind the grid. It always moves, so no star stays on one pixel.</summary>
public sealed class NovaSky() : TimedEffect(8)
{
    private const int Stars = 110;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        for (var i = 0; i < Stars; i++)
        {
            var depth = Random(i, 0, 1); // Nearer stars are bigger and faster.
            var x = (Random(i, 0, 2) * w + time * (1.5 + 5 * depth)) % w;
            var y = (Random(i, 0, 3) * h + time * (0.6 + 2 * depth)) % h;
            var twinkle = 0.55 + 0.45 * Math.Sin(time * (0.6 + Random(i, 0, 4)) + i);
            var size = 0.9 + 1.7 * depth;
            if (i % 9 == 0) Star.Draw(dc, new Point(x, y), size * 1.5, Random(i, 0, 5), 0.5 * twinkle);
            else dc.DrawEllipse(Star.Glow(i % 3 == 0 ? i % Star.Colors.Length : -1, 0.55 * twinkle), null, new Point(x, y), size, size);
        }
    }
}
