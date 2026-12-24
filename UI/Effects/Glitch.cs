using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

internal static class Signal
{
    /// <summary>Red, cyan and white.</summary>
    public static readonly Lights Lights = new(Color.FromRgb(0xFF, 0x20, 0x48), Color.FromRgb(0x18, 0xE8, 0xFF), Colors.White);

    /// <summary>How badly the picture is disturbed now, from 0 to 1: calm most of the time, with short bursts.</summary>
    public static double Trouble(double time)
    {
        var part = time / 1.7 % 1;
        return part < 0.3 ? Math.Sin(Math.PI * part / 0.3) : 0;
    }
}

/// <summary>A box's outline split into red and cyan, which jump apart in bursts and throw off blocks of noise.</summary>
public sealed class GlitchFrame(double radius, double reach, int blocks) : TimedEffect(24)
{
    protected override void Draw(DrawingContext dc, double time)
    {
        var trouble = Signal.Trouble(time);
        var step = (int)(time * 11);
        var box = new Rect(RenderSize);
        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? -1 : 1;
            var apart = side * (3 + 1.5 * Math.Sin(time * 2.3)) + side * trouble * reach * 0.28 * Random(i, step, 1);
            var tilt = trouble * (Random(i, step, 2) - 0.5) * reach * 0.2;
            var shape = Rect.Offset(box, apart, tilt);
            dc.DrawRoundedRectangle(null, new Pen(Signal.Lights.Flat(i, 0.2), 9), shape, radius, radius);
            dc.DrawRoundedRectangle(Signal.Lights.Flat(i, 0.55), new Pen(Signal.Lights.Flat(i, 0.8), 2), shape, radius, radius);
        }
        for (var i = 0; i < blocks; i++)
        {
            if (Random(i, step, 3) > 0.22 + 0.6 * trouble) continue;
            var (at, away) = Edge(RenderSize, Random(i, step / 2, 4));
            var spot = at + away * (reach * 0.75 * Random(i, step / 2, 5));
            dc.DrawRectangle(Signal.Lights.Flat(i % 5 == 0 ? 2 : i % 2, 0.35 + 0.5 * Random(i, step, 6)), null,
                new Rect(spot.X - 8, spot.Y, reach * (0.1 + 0.45 * Random(i, step / 2, 7)), 1.5 + 4 * Random(i, step / 2, 8)));
        }
    }
}

/// <summary>Tears a cover: slices of it jump sideways with a red and a cyan edge, under scan lines that roll down it.</summary>
public sealed class GlitchCover(double radius, Func<Brush?> cover) : TimedEffect(24)
{
    private const double LineGap = 4;
    private static readonly Brush ScanLines = MakeScanLines();

    private static Brush MakeScanLines()
    {
        var lines = new DrawingBrush(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)), null, new RectangleGeometry(new Rect(0, 0, 1, 1.4))))
        {
            TileMode = TileMode.Tile, Stretch = Stretch.None, AlignmentY = AlignmentY.Top,
            Viewport = new Rect(0, 0, 1, LineGap), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 1, LineGap), ViewboxUnits = BrushMappingMode.Absolute,
        };
        lines.Freeze();
        return lines;
    }

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        var area = new Rect(RenderSize);
        var trouble = Signal.Trouble(time);
        dc.PushClip(new RectangleGeometry(area, radius, radius));
        if (trouble > 0 && cover() is { } picture)
        {
            var step = (int)(time * 11);
            for (var i = 0; i < 6; i++)
            {
                var slice = new Rect(0, h * Random(i, step, 1), w, h * (0.02 + 0.1 * Random(i, step, 2)));
                var shift = (Random(i, step, 3) - 0.5) * 44 * trouble;
                dc.PushClip(new RectangleGeometry(slice));
                dc.PushTransform(new TranslateTransform(shift, 0));
                dc.DrawRectangle(picture, null, area);
                dc.Pop();
                dc.DrawRectangle(Signal.Lights.Flat(i % 2, 0.28), null, slice);
                dc.DrawRectangle(Signal.Lights.Flat(1 - i % 2, 0.7), null, new Rect(shift > 0 ? 0 : w + shift, slice.Y, Math.Abs(shift), slice.Height));
                dc.Pop();
            }
        }
        // The two colors never quite line up, not even when it is calm.
        var split = 1.5 + Math.Sin(time * 2.3);
        dc.DrawRectangle(Signal.Lights.Flat(0, 0.5), null, new Rect(0, 0, split, h));
        dc.DrawRectangle(Signal.Lights.Flat(1, 0.5), null, new Rect(w - split, 0, split, h));

        dc.PushTransform(new TranslateTransform(0, time * 9 % LineGap));
        dc.DrawRectangle(ScanLines, null, new Rect(0, -LineGap, w, h + LineGap));
        dc.Pop();
        var roll = (time * 0.4 % 1.4 - 0.2) * h;
        Signal.Lights.Spot(dc, 1, 0.16, new Point(w / 2, roll), w, h * 0.09);
        dc.Pop();
    }
}

/// <summary>Three lines in one, red, cyan and white. Every few seconds a piece tears loose and snaps back.</summary>
public sealed class GlitchLine() : TimedEffect(30)
{
    private const double SecondsPerTear = 2.3;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var tear = (int)(time / SecondsPerTear);
        var passed = time - tear * SecondsPerTear;
        // Pulled out, held for a moment, and let go like a string.
        var pull = passed < 0.12 ? passed / 0.12 : passed < 0.45 ? 1 : Math.Exp(-(passed - 0.45) * 9) * Math.Cos((passed - 0.45) * 42);
        var (from, width) = (w * 0.75 * Random(tear, 0, 1), w * (0.1 + 0.2 * Random(tear, 0, 2)));
        var bent = (Random(tear, 0, 3) < 0.5 ? -9 : 9) * pull;
        var light = w * (time * 0.16 % 1.3 - 0.15); // The rest of the line only lights up in passing.

        dc.PushClip(new RectangleGeometry(new Rect(0, -14, w, ActualHeight + 28)));
        for (var i = 0; i < 3; i++)
        {
            var color = (i + 1) % 3 == 0 ? 2 : i;
            var side = i == 0 ? -1.0 : i == 1 ? 1 : 0;
            Signal.Lights.Spot(dc, color, 0.85, new Point(light + side * 26, middle + side), w * 0.13, 1.8);
            if (Math.Abs(pull) < 0.03) continue;
            var piece = new Rect(from + side * 8 * pull, middle - 1 + bent + side * 2.5 * pull, width, 2);
            dc.DrawRectangle(Signal.Lights.Flat(color, 0.9 * Math.Min(1, Math.Abs(pull))), null, piece);
        }
        for (var i = 0; i < 8 && Math.Abs(pull) > 0.3; i++)
        {
            var step = (int)(time * 14);
            dc.DrawRectangle(Signal.Lights.Flat(i % 2, 0.7), null, new Rect(from + width * Random(i, step, 4), middle + (Random(i, step, 5) - 0.5) * 22, 4 + 16 * Random(i, step, 6), 1.6));
        }
        dc.Pop();
    }
}