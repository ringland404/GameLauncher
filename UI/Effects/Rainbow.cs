using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using GameLauncher.Snake;

namespace GameLauncher.UI.Effects;

/// <summary>Colors around the wheel, with one shared set of brushes.</summary>
internal static class Rainbow
{
    private const int Steps = 72;
    private static readonly Brush?[] Wheel = new Brush?[Steps * 2];

    /// <param name="hue">0 to 1 is once around the wheel. Any number works.</param>
    public static Color Color(double hue, double saturation = 0.85, double value = 1)
    {
        var h = (hue - Math.Floor(hue)) * 6;
        var f = h - Math.Floor(h);
        var (p, q, t) = (value * (1 - saturation), value * (1 - saturation * f), value * (1 - saturation * (1 - f)));
        var (r, g, b) = (int)h switch
        {
            0 => (value, t, p), 1 => (q, value, p), 2 => (p, value, t), 3 => (p, q, value), 4 => (t, p, value), _ => (value, p, q),
        };
        return System.Windows.Media.Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
    }

    public static Brush Brush(double hue) => Cached(hue, 0, c => new SolidColorBrush(c));

    public static Brush Glow(double hue) => Cached(hue, 1, c => new RadialGradientBrush(
        System.Windows.Media.Color.FromArgb(150, c.R, c.G, c.B), System.Windows.Media.Color.FromArgb(0, c.R, c.G, c.B)));

    private static Brush Cached(double hue, int kind, Func<Color, Brush> make)
    {
        var step = (int)((hue - Math.Floor(hue)) * Steps) % Steps;
        ref var brush = ref Wheel[kind * Steps + step];
        if (brush is null)
        {
            brush = make(Color(step / (double)Steps));
            brush.Freeze();
        }
        return brush;
    }

    /// <summary>The whole wheel in one gradient, to make once and share.</summary>
    public static GradientStopCollection Stops(double alpha)
    {
        var stops = new GradientStopCollection(Enumerable.Range(0, 7).Select(i =>
        {
            var c = Color(i / 6.0);
            return new GradientStop(System.Windows.Media.Color.FromArgb((byte)(255 * alpha), c.R, c.G, c.B), i / 6.0);
        }));
        stops.Freeze();
        return stops;
    }
}

/// <summary>
/// The theme's colors, which travel slowly around the wheel. While they move, each brush is animated once and shared
/// by everything that uses it. At rest they are swapped for plain ones, because WPF keeps working for paused clocks too.
/// </summary>
public sealed class RainbowBrushes
{
    public readonly record struct Tone(double Phase, double Saturation, double Value);

    private const double SecondsPerTurn = 24;
    private readonly Dictionary<string, (Point? End, Tone[] Tones)> _recipes = [];
    private readonly List<ClockController> _clocks = [];
    private double _turned; // How far around the wheel the colors have come.
    private long _startedAt;

    public void Solid(string name, double phase, double saturation, double value) => _recipes[name] = (null, [new(phase, saturation, value)]);
    public void Fade(string name, Point end, params Tone[] tones) => _recipes[name] = (end, tones);

    /// <summary>The colors where they are now, either on the move or standing still.</summary>
    public Dictionary<string, Brush> Take(bool moving)
    {
        if (_clocks.Count > 0) _turned += (Environment.TickCount64 - _startedAt) / 1000.0 / SecondsPerTurn;
        foreach (var clock in _clocks) clock.Remove();
        _clocks.Clear();
        _startedAt = Environment.TickCount64;

        return _recipes.ToDictionary(r => r.Key, r =>
        {
            Brush brush = r.Value.End is { } end
                ? new LinearGradientBrush(new GradientStopCollection(r.Value.Tones.Select((tone, i) =>
                    Paint(new GradientStop { Offset = i / (r.Value.Tones.Length - 1.0) }, GradientStop.ColorProperty, tone, moving))), new Point(0, 0), end)
                : Paint(new SolidColorBrush(), SolidColorBrush.ColorProperty, r.Value.Tones[0], moving);
            if (!moving) brush.Freeze();
            return brush;
        });
    }

    private T Paint<T>(T target, DependencyProperty property, Tone tone, bool moving) where T : Animatable
    {
        var phase = tone.Phase + _turned;
        target.SetValue(property, Rainbow.Color(phase, tone.Saturation, tone.Value));
        if (!moving) return target;

        const int stops = 12;
        var turn = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(SecondsPerTurn), RepeatBehavior = RepeatBehavior.Forever };
        for (var i = 0; i <= stops; i++)
            turn.KeyFrames.Add(new LinearColorKeyFrame(Rainbow.Color(phase + i / (double)stops, tone.Saturation, tone.Value), KeyTime.FromPercent(i / (double)stops)));
        Timeline.SetDesiredFrameRate(turn, 10);
        var clock = turn.CreateClock();
        target.ApplyAnimationClock(property, clock);
        _clocks.Add(clock.Controller!);
        return target;
    }
}

/// <summary>A ring of every color turning around a tile or button.</summary>
public sealed class RainbowGlow(double radius, double reach) : TimedEffect(30)
{
    private static readonly GradientStopCollection EdgeColors = Rainbow.Stops(1), EdgeGlow = Rainbow.Stops(0.13);

    protected override void Draw(DrawingContext dc, double time)
    {
        var turns = time / 4;
        const int layers = 5;
        for (var i = layers; i > 0; i--)
        {
            var width = reach * i / layers;
            DrawTurningEdge(dc, RenderSize, radius, turns, EdgeGlow, width);
        }
        DrawTurningEdge(dc, RenderSize, radius, turns, EdgeColors, 2.5);
    }
}

/// <summary>A small snake eating its way along the line under the search bar.</summary>
public sealed class RainbowLine() : TimedEffect(30)
{
    private const int Parts = 16, Snacks = 6;
    private const double Spacing = 9, Speed = 85;

    protected override void Draw(DrawingContext dc, double time)
    {
        var (w, middle) = (ActualWidth, ActualHeight / 2);
        var trip = w + Parts * Spacing + 40;
        var pass = (int)(time * Speed / trip);
        var head = time * Speed % trip;

        dc.PushClip(new RectangleGeometry(new Rect(0, -4, w, ActualHeight + 8)));
        for (var i = 0; i < Snacks; i++)
        {
            var x = w * (i + 0.25 + 0.5 * Random(i, pass, 1)) / Snacks;
            if (x > head) dc.DrawEllipse(Rainbow.Brush(Random(i, pass, 2)), null, new Point(x, middle), 2.6, 2.6);
        }
        for (var i = Parts - 1; i >= 0; i--)
        {
            var x = head - i * Spacing;
            var size = i == 0 ? 9.5 : 8 - 4.0 * i / Parts;
            var y = middle + Math.Sin(x / 17) * 2.5;
            dc.DrawRoundedRectangle(Rainbow.Brush(time / 6 - i * 0.045), null, new Rect(x - size / 2, y - size / 2, size, size), size * 0.3, size * 0.3);
        }
        dc.Pop();
    }
}

/// <summary>Turns the logo through the colors by fading between ready-made pictures.</summary>
public sealed class RainbowLogo() : TimedEffect(10)
{
    private const int Pictures = 6;
    private const double SecondsPerTurn = 12;
    private readonly BitmapImage[] _pictures =
        [.. Enumerable.Range(0, Pictures).Select(i => new BitmapImage(new Uri($"pack://application:,,,/Assets/rainbow-{i}.png")))];

    protected override void Draw(DrawingContext dc, double time)
    {
        var at = time / SecondsPerTurn * Pictures;
        var i = (int)at;
        var area = new Rect(RenderSize);
        dc.DrawImage(_pictures[i % Pictures], area);
        dc.PushOpacity(at - i);
        dc.DrawImage(_pictures[(i + 1) % Pictures], area);
        dc.Pop();
    }
}

/// <summary>
/// The snake from the game, loose in the library. It starts small, crawls through the gaps between all of the
/// tiles on its way to the next snack, grows as it eats, and never crosses itself. <see cref="GutterSnake"/> does the thinking; this only draws it.
/// </summary>
public sealed class RainbowCrawler(TilePanel tiles, ScrollViewerView view) : TimedEffect(30)
{
    private const double Part = 14;
    private readonly GutterSnake _snake = new();
    private double _last = -1;

    protected override void Draw(DrawingContext dc, double time)
    {
        var passed = _last < 0 || time < _last ? 0 : Math.Min(time - _last, 0.1);
        _last = time;

        var (top, bottom) = view();
        _snake.Fit(tiles.Columns, tiles.Rows, tiles.TileSize.Width + TilePanel.Gap, tiles.TileSize.Height + TilePanel.Gap, TilePanel.Gap);
        _snake.Look(top, bottom);
        _snake.Move(passed);
        if (!_snake.Alive) return;

        var pulse = 1 + 0.16 * Math.Sin(time * 5);
        var snack = new Point(_snake.Snack.X, _snake.Snack.Y);
        dc.DrawEllipse(Rainbow.Glow(time / 3), null, snack, 19 * pulse, 19 * pulse);
        dc.DrawEllipse(Rainbow.Brush(time / 3), null, snack, 5 * pulse, 5 * pulse);

        var parts = (int)(_snake.Length / Part);
        var spots = _snake.Along(Part).Take(parts).ToList();
        for (var i = spots.Count - 1; i > 0; i--)
        {
            var (x, y) = spots[i];
            if (y < top - 20 || y > bottom + 20) continue;
            var size = 12 * Math.Min(1, (spots.Count - i + 2) / Math.Min(11.0, spots.Count + 1)); // Thins out toward the tail.
            // A bulge travels down the body after each snack.
            var swallowed = i * Part - _snake.SinceSnack * 420;
            size *= 1 + 0.35 * Math.Exp(-swallowed * swallowed / 900);
            dc.DrawRoundedRectangle(Rainbow.Brush(time / 7 - i * 0.012), null, new Rect(x - size / 2, y - size / 2, size, size), size * 0.3, size * 0.3);
        }
        DrawHead(dc, time);
    }

    private void DrawHead(DrawingContext dc, double time)
    {
        var at = new Point(_snake.Head.X, _snake.Head.Y);
        var forward = new Vector(_snake.Heading.X, _snake.Heading.Y);
        var side = new Vector(-forward.Y, forward.X);

        // A flick of the tongue every couple of seconds.
        var flick = Math.Max(0, Math.Sin(time * 2.6)) > 0.72 ? 1 + 0.4 * Math.Sin(time * 40) : 0;
        if (flick > 0)
        {
            var pen = new Pen(Brushes.HotPink, 1.4);
            var fork = at + forward * (7 + 5 * flick);
            dc.DrawLine(pen, at + forward * 7, fork);
            dc.DrawLine(pen, fork, fork + forward * 3 + side * 2.4);
            dc.DrawLine(pen, fork, fork + forward * 3 - side * 2.4);
        }

        dc.DrawEllipse(Rainbow.Glow(time / 7), null, at, 20, 20);
        dc.DrawRoundedRectangle(Rainbow.Brush(time / 7), null, new Rect(at.X - 8, at.Y - 8, 16, 16), 5, 5);

        // The eyes follow the snack, or sweep about while it has a look around.
        var look = new Vector(_snake.Snack.X, _snake.Snack.Y) - (Vector)at;
        if (look.Length > 0.1) look.Normalize();
        if (_snake.Searching) look = forward * Math.Cos(time * 9) + side * Math.Sin(time * 9);
        foreach (var eye in new[] { at + forward * 2 + side * 3.8, at + forward * 2 - side * 3.8 })
        {
            dc.DrawEllipse(Brushes.White, null, eye, 2.9, 2.9);
            dc.DrawEllipse(Brushes.Black, null, eye + look * 1.2, 1.5, 1.5);
        }
    }
}

/// <summary>Returns the part of the grid on screen, as a top and bottom in the grid's own measure.</summary>
public delegate (double Top, double Bottom) ScrollViewerView();
