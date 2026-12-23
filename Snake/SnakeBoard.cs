using System.Windows;
using System.Windows.Media;

namespace GameLauncher.Snake;

/// <summary>Draws the game in the current theme's colors. Repaints only when the snake moves.</summary>
public sealed class SnakeBoard : FrameworkElement
{
    public SnakeGame? Game { get; set; }

    protected override Size MeasureOverride(Size available)
    {
        var cell = CellSize(available);
        return new Size(cell * SnakeGame.Columns, cell * SnakeGame.Rows);
    }

    private static double CellSize(Size space) =>
        Math.Max(4, Math.Floor(Math.Min(Math.Min(space.Width / SnakeGame.Columns, space.Height / SnakeGame.Rows), 44)));

    protected override void OnRender(DrawingContext dc)
    {
        if (Game is null) return;
        var cell = CellSize(RenderSize);
        var accent = Color("Accent");
        var mark = Color("Mark");

        dc.DrawRoundedRectangle(Brushes.Black, new Pen(Brush("Edge"), 1),
            new Rect(-4, -4, cell * SnakeGame.Columns + 8, cell * SnakeGame.Rows + 8), 10, 10);

        var food = Center(Game.Food, cell);
        var glow = Color("Note");
        dc.DrawEllipse(new RadialGradientBrush(WithAlpha(glow, 0.55), WithAlpha(glow, 0)), null, food, cell * 1.15, cell * 1.15);
        dc.DrawEllipse(new SolidColorBrush(glow), null, food, cell * 0.3, cell * 0.3);

        // From the tail up, so the head ends up on top. The color deepens toward the tail.
        var i = Game.Body.Count - 1;
        foreach (var part in Game.Body.Reverse())
        {
            var t = Game.Body.Count > 1 ? i / (Game.Body.Count - 1.0) : 0;
            var brush = new SolidColorBrush(Mix(accent, mark, t)) { Opacity = 1 - 0.45 * t };
            var gap = i == 0 ? 0.5 : 1.5;
            dc.DrawRoundedRectangle(brush, null, new Rect(part.X * cell + gap, part.Y * cell + gap, cell - 2 * gap, cell - 2 * gap), cell * 0.3, cell * 0.3);
            i--;
        }

        var head = Center(Game.Body.First(), cell);
        var forward = new Vector(Game.Heading.X, Game.Heading.Y) * (cell * 0.16);
        var side = new Vector(-Game.Heading.Y, Game.Heading.X) * (cell * 0.2);
        dc.DrawEllipse(Brushes.Black, null, head + forward + side, cell * 0.09, cell * 0.09);
        dc.DrawEllipse(Brushes.Black, null, head + forward - side, cell * 0.09, cell * 0.09);
    }

    private static Point Center(Cell at, double cell) => new((at.X + 0.5) * cell, (at.Y + 0.5) * cell);
    private Brush Brush(string name) => (Brush)FindResource(name);
    private Color Color(string name) => ((SolidColorBrush)FindResource(name)).Color;
    private static Color WithAlpha(Color c, double alpha) => System.Windows.Media.Color.FromArgb((byte)(255 * alpha), c.R, c.G, c.B);
    private static Color Mix(Color a, Color b, double t) => System.Windows.Media.Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
