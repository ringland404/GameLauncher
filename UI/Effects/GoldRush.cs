using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Treasure
{
    /// <summary>Warm white, gold, and the darker gold of an edge.</summary>
    public static readonly Lights Lights = new(Color.FromRgb(0xFF, 0xF6, 0xD8), Color.FromRgb(0xFF, 0xC4, 0x2E), Color.FromRgb(0xA8, 0x68, 0x0C));

    /// <summary>A coin turning in the air. Seen from the side it is only an edge.</summary>
    public static void Coin(DrawingContext dc, Point at, double size, double turn, double strength)
    {
        if (size < 0.6 || strength < 0.05) return;
        var wide = Math.Max(0.16, Math.Abs(Math.Cos(turn)));
        dc.DrawEllipse(Lights.Flat(2, strength), null, at, size * wide, size);
        dc.DrawEllipse(Lights.Flat(1, strength), null, at, size * wide * 0.8, size * 0.8);
        Lights.Spot(dc, 0, strength * (0.4 + 0.6 * Math.Abs(Math.Sin(turn * 2))), at + new Vector(-size * 0.2 * wide, -size * 0.25), size * wide * 0.6, size * 0.55);
    }
}

/// <summary>Coins bursting out from behind a box and falling away, with glints between them, like a jackpot.</summary>
public sealed class GoldBurst(double radius, double reach, int coins, int glints) : TimedEffect(30)
{
    private static readonly GradientStopCollection EdgeColors = Lights.Ring(1, Color.FromRgb(0x8A, 0x54, 0x08), Color.FromRgb(0xFF, 0xC4, 0x2E), Color.FromRgb(0xFF, 0xF6, 0xD8), Color.FromRgb(0xB8, 0x78, 0x10));
    private static readonly GradientStopCollection EdgeGlow = Lights.Ring(0.28, Color.FromRgb(0x8A, 0x54, 0x08), Color.FromRgb(0xFF, 0xC4, 0x2E), Color.FromRgb(0x8A, 0x54, 0x08));

    protected override void Draw(DrawingContext dc, double time)
    {
        DrawTurningEdge(dc, RenderSize, radius, time / 5, EdgeGlow, 11);
        DrawTurningEdge(dc, RenderSize, radius, time / 5, EdgeColors, 2.2);
        for (var i = 0; i < coins; i++)
        {
            var (life, age) = Cycle(i, time, 1.1 + 0.8 * Random(i, 0, 0));
            // Mostly out of the top and the sides, as from a machine that pays out.
            var (at, away) = Edge(RenderSize, (0.62 + 0.76 * Random(i, life, 1)) % 1);
            var push = reach * (0.5 + 0.8 * Random(i, life, 2));
            var spot = at + away * (push * age) + new Vector((Random(i, life, 3) - 0.5) * reach * age, reach * (-1.5 * age + 2.3 * age * age));
            Treasure.Coin(dc, spot, reach * (0.09 + 0.05 * Random(i, life, 4)), time * (7 + 5 * Random(i, life, 5)) + i, Math.Min(1, age * 8) * Math.Min(1, (1 - age) * 4));
        }
        for (var i = 0; i < glints; i++)
        {
            var (life, age) = Cycle(i + 400, time, 0.7 + 0.8 * Random(i, 1, 0));
            var (at, away) = Edge(RenderSize, Random(i, life, 6));
            Treasure.Lights.Glint(dc, i % 2, at + away * (reach * 0.7 * Random(i, life, 7)), reach * 0.11 * Math.Sin(Math.PI * age), Math.Sin(Math.PI * age));
        }
    }
}

/// <summary>A coin rolling along the line and back, leaving glints behind.</summary>
public sealed class GoldRoll() : TimedEffect(30)
{
    private const double SecondsPerTrip = 13, Size = 7.5;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        double At(double t) => Size + (w - 2 * Size) * (0.5 - 0.5 * Math.Cos(t / SecondsPerTrip * 2 * Math.PI));
        for (var i = 0; i < 16; i++)
        {
            var seconds = 1 + 0.7 * Random(i, 0, 0);
            var (life, age) = Cycle(i, time, seconds);
            var spot = new Point(At(time - age * seconds), middle + (Random(i, life, 1) - 0.5) * 12);
            Treasure.Lights.Glint(dc, i % 2, spot, 4.5 * (1 - age), 1 - age);
        }
        var x = At(time);
        Treasure.Lights.Spot(dc, 1, 0.7, new Point(x, middle), 80, 2);
        Treasure.Lights.Dot(dc, 1, new Point(x, middle), Size * 2.4, 0.45);
        Treasure.Coin(dc, new Point(x, middle), Size, 0.35, 1);
        dc.PushTransform(new RotateTransform(x / Size * 180 / Math.PI, x, middle)); // Rolls without slipping.
        dc.DrawRectangle(Treasure.Lights.Flat(2, 0.9), null, new Rect(x - 1, middle - Size * 0.5, 2, Size));
        dc.Pop();
    }
}