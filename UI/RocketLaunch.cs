using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GameLauncher.UI;

/// <summary>
/// The rocket truck rolls in and fires across the screen when a game starts, in the colors of the theme. Plays once and
/// removes itself, so nothing is left running. Everything on screen is a pure function of time.
/// </summary>
public sealed class RocketLaunch : FrameworkElement
{
    private const double Seconds = 1.6, Fire = 0.5, Gone = 1.3, Cell = 6;

    private static readonly string[] Truck =
    [
        "..............RRR...........",
        "...........RRRRRR...........",
        "........RRRRRRRRR...........",
        ".....RRRRRRRRR....MMMMMMM...",
        "...RRRRRRRRR......MWWMWWMM..",
        "...RRRRRR.........MWWMWWMM..",
        "....RRR.DD........MMMMMMMMM.",
        "...MMMMMMMMMMMMMMMMMMMMMMMM.",
        "...MMMMMMMMMMMMMMMMMMMMMMMLL",
        "...DKKKDDKKKDDDDDDDDKKKDDDD.",
        "....KDK..KDK........KDK.....",
        "....KKK..KKK........KKK.....",
    ];
    private static readonly string[] Rocket =
    [
        "FF............",
        ".FFBBBBBBNN...",
        ".BBBBBBBBNNNN.",
        ".FFBBBBBBNN...",
        "FF............",
    ];

    private static readonly DependencyProperty TimeProperty = DependencyProperty.Register(
        "Time", typeof(double), typeof(RocketLaunch), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly Color[] _colors;
    private readonly Drawing _truck, _rocket;

    private RocketLaunch(Color[] colors)
    {
        _colors = colors;
        var body = colors[1];
        _truck = Draw(Truck, new()
        {
            ['R'] = Shade(colors[0], 0.75), ['M'] = Shade(body, 0.62), ['D'] = Shade(body, 0.34), ['K'] = Color.FromRgb(0x3A, 0x36, 0x42),
            ['W'] = Shade(colors[^1], 0.95), ['L'] = Colors.White,
        });
        _rocket = Draw(Rocket, new() { ['B'] = colors[^1], ['N'] = colors[0], ['F'] = body });
    }

    /// <summary>Plays over everything in the panel. Done when the rocket has left.</summary>
    public static async Task PlayAsync(Grid host)
    {
        // The rainbow theme's colors are on the move, so take them as they are now.
        var colors = Application.Current.Resources["PlayFill"] is GradientBrush fill ? fill.GradientStops.Select(s => s.Color).ToArray() : [Palette.HotPink, Palette.Purple];
        var show = new RocketLaunch(colors);
        Grid.SetColumnSpan(show, 2);
        Panel.SetZIndex(show, 10);
        host.Children.Add(show);
        var done = new TaskCompletionSource();
        var play = new DoubleAnimation(0, Seconds, TimeSpan.FromSeconds(Seconds));
        play.Completed += (_, _) => done.TrySetResult();
        show.BeginAnimation(TimeProperty, play);
        await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(Seconds + 1))); // In case the window stops drawing halfway.
        show.BeginAnimation(TimeProperty, null);
        host.Children.Remove(show);
    }

    protected override void OnRender(DrawingContext dc) => Draw(dc, (double)GetValue(TimeProperty));

    private void Draw(DrawingContext dc, double time)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (w < 1 || h < 1) return;
        var fade = Math.Clamp((Seconds - time) / 0.25, 0, 1);
        dc.PushOpacity(fade);
        // Also catches clicks, so the game isn't started twice.
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(150 * Math.Clamp(time / 0.25, 0, 1)), 0, 0, 0)), null, new Rect(0, 0, w, h));

        var size = Math.Clamp(w / 900, 1, 2.4); // Larger on a larger window.
        var cell = Cell * size;
        var roll = 1 - Math.Pow(1 - Math.Clamp(time / 0.42, 0, 1), 3);
        var kick = time < Fire ? 0 : Math.Exp(-(time - Fire) * 7) * 16 * size;
        var at = new Point(-Truck[0].Length * cell + (Truck[0].Length * cell + w * 0.06) * roll - kick, h - Truck.Length * cell - 34);

        var from = at + new Vector(15 * cell + kick, cell);
        var flight = time < Fire ? 0 : Math.Pow((time - Fire) / (Gone - Fire), 1.7);
        if (time >= Fire) DrawTrail(dc, from, w, h, flight, time, size);

        dc.PushTransform(new MatrixTransform(size, 0, 0, size, at.X, at.Y));
        dc.DrawDrawing(_truck);
        dc.Pop();

        if (time >= Fire && flight < 1.15)
        {
            var spot = Path(from, w, h, flight);
            var ahead = Path(from, w, h, flight + 0.01) - spot;
            dc.PushTransform(new MatrixTransform(size, 0, 0, size, spot.X, spot.Y));
            dc.PushTransform(new RotateTransform(Math.Atan2(ahead.Y, ahead.X) * 180 / Math.PI));
            dc.PushTransform(new TranslateTransform(-Rocket[0].Length * Cell / 2, -Rocket.Length * Cell / 2));
            dc.DrawDrawing(_rocket);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
        dc.Pop();
    }

    /// <summary>Fire near the rocket, thinning out into colored sparks behind it.</summary>
    private void DrawTrail(DrawingContext dc, Point from, double w, double h, double flight, double time, double scale)
    {
        const int puffs = 70;
        for (var i = 0; i < puffs; i++)
        {
            var place = i / (double)puffs * 1.15;
            if (place > flight) break;
            var passed = Fire + (Gone - Fire) * Math.Pow(place, 1 / 1.7);
            var age = (time - passed) / 0.65;
            if (age > 1) continue;
            var side = Noise(i) - 0.5;
            var spot = Path(from, w, h, place) + new Vector((Noise(i + 99) - 0.5) * 30 * age, side * 70 * age + 26 * age) * scale;
            var size = (9 + 34 * age) * (0.6 + 0.7 * Noise(i + 200)) * scale;
            var color = age < 0.12 ? Colors.White : _colors[Math.Min(_colors.Length - 1, (int)(age * _colors.Length))];
            var strength = (byte)(200 * Math.Pow(1 - age, 1.4));
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(strength, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B)), null, spot, size, size);
        }
        var flash = 1 - (time - Fire) / 0.3;
        if (flash <= 0) return;
        var glow = _colors[0];
        dc.DrawEllipse(new RadialGradientBrush([new(Color.FromArgb((byte)(255 * flash), 255, 255, 255), 0), new(Color.FromArgb((byte)(190 * flash), glow.R, glow.G, glow.B), 0.35),
            new(Color.FromArgb(0, glow.R, glow.G, glow.B), 1)]), null, from, 170 - 60 * flash, 170 - 60 * flash);
    }

    /// <summary>Starts at the angle of the rack and climbs out through the top right.</summary>
    private static Point Path(Point from, double w, double h, double t)
    {
        var bend = from + new Vector(w * 0.42, -h * 0.24);
        var to = new Point(w * 1.04, -h * 0.05);
        return new Point((1 - t) * (1 - t) * from.X + 2 * (1 - t) * t * bend.X + t * t * to.X, (1 - t) * (1 - t) * from.Y + 2 * (1 - t) * t * bend.Y + t * t * to.Y);
    }

    private static double Noise(int i) => Math.Abs(Math.Sin(i * 127.1 + 3.7) * 43758.5453) % 1;

    private static Color Shade(Color c, double share) => Color.FromRgb((byte)(c.R * share), (byte)(c.G * share), (byte)(c.B * share));

    private static Drawing Draw(string[] rows, Dictionary<char, Color> colors)
    {
        var picture = new DrawingGroup();
        foreach (var (letter, color) in colors)
        {
            var shape = new GeometryGroup { FillRule = FillRule.Nonzero }; // The squares overlap a little, so no gaps show.
            for (var y = 0; y < rows.Length; y++)
                for (var x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] == letter) shape.Children.Add(new RectangleGeometry(new Rect(x * Cell, y * Cell, Cell + 0.3, Cell + 0.3)));
            picture.Children.Add(new GeometryDrawing(new SolidColorBrush(color), null, shape));
        }
        picture.Freeze();
        return picture;
    }
}
