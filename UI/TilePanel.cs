using System.Windows;
using System.Windows.Controls;

namespace GameLauncher.UI;

/// <summary>A grid of 2:3 posters. Fits as many columns as it can, then stretches them to fill the row.</summary>
public sealed class TilePanel : Panel
{
    public const double MinTileWidth = 172;
    public const double Gap = 22;

    /// <summary>The grid as last laid out, for whatever wants to move around in it.</summary>
    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public Size TileSize { get; private set; }

    private static (int Columns, Size Tile) Layout(double width)
    {
        if (double.IsInfinity(width)) width = 1000;
        var columns = Math.Max(1, (int)((width + Gap) / (MinTileWidth + Gap)));
        var tile = Math.Floor((width - Gap * (columns - 1)) / columns);
        return (columns, new Size(Math.Max(tile, 1), Math.Max(tile * 1.5, 1)));
    }

    private IEnumerable<UIElement> Shown => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed);

    protected override Size MeasureOverride(Size available)
    {
        var (columns, tile) = Layout(available.Width);
        var count = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(tile);
            if (child.Visibility != Visibility.Collapsed) count++;
        }
        var rows = (count + columns - 1) / columns;
        var height = rows == 0 ? 0 : rows * (tile.Height + Gap) - Gap;
        return new Size(double.IsInfinity(available.Width) ? 1000 : available.Width, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (columns, tile) = Layout(final.Width);
        var i = 0;
        foreach (var child in Shown)
        {
            child.Arrange(new Rect(new Point(i % columns * (tile.Width + Gap), i / columns * (tile.Height + Gap)), tile));
            i++;
        }
        (Columns, Rows, TileSize) = (columns, (i + columns - 1) / columns, tile);
        return final;
    }
}
