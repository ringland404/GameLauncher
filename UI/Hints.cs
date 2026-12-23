using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GameLauncher.Input;
using Path = System.Windows.Shapes.Path;

namespace GameLauncher.UI;

/// <summary>Small drawings of controller buttons with a word beside them. All dim, because they sit still.</summary>
public static class Hints
{
    public static UIElement Button(PadButton button, bool isPlayStation, string text) => Pair(Glyph(button, isPlayStation), text);
    public static UIElement Key(string key, string text) => Pair(Pill(key), text);

    public static UIElement Glyph(PadButton button, bool isPlayStation) => (button, isPlayStation) switch
    {
        (PadButton.Accept, true) => Shape("M0,0 L8,8 M8,0 L0,8"),
        (PadButton.Back, true) => Shape("M8.5,4 A4.5,4.5 0 1 1 -0.5,4 A4.5,4.5 0 1 1 8.5,4"),
        (PadButton.Random, true) => Shape("M0,0 H8 V8 H0 Z"),
        (PadButton.Favorite, true) => Shape("M4.5,0 L9,8 H0 Z"),
        (PadButton.Accept, _) => Round(Letter("A")),
        (PadButton.Back, _) => Round(Letter("B")),
        (PadButton.Random, _) => Round(Letter("X")),
        (PadButton.Favorite, _) => Round(Letter("Y")),
        (PadButton.PreviousTab, true) => Pill("L1"),
        (PadButton.NextTab, true) => Pill("R1"),
        (PadButton.PreviousTab, _) => Pill("LB"),
        (PadButton.NextTab, _) => Pill("RB"),
        (PadButton.Menu, true) => Pill("Options"),
        (PadButton.View, true) => Pill("Touchpad"),
        (PadButton.Menu, _) => Shape("M0,0 H9 M0,3.5 H9 M0,7 H9"),
        (PadButton.View, _) => Shape("M0,0 H6 V6 H0 Z M8,3 H9.5 V9 H3 V8"),
        _ => new Grid(),
    };

    private static StackPanel Pair(UIElement glyph, string text)
    {
        var label = Letter(text);
        label.FontSize = 14;
        label.Margin = new Thickness(8, 0, 0, 0);
        return new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 0, 0, 0), Children = { glyph, label } };
    }

    private static Border Shape(string data)
    {
        var path = new Path
        {
            Data = Geometry.Parse(data), StrokeThickness = 1.5,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "DimText");
        return Round(path);
    }

    private static Border Round(UIElement content)
    {
        var border = Outline(content);
        border.Width = border.Height = 24;
        return border;
    }

    private static Border Pill(string text)
    {
        var border = Outline(Letter(text));
        border.Height = 24;
        border.Padding = new Thickness(9, 0, 9, 0);
        return border;
    }

    private static Border Outline(UIElement content)
    {
        var border = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.2), Child = content, VerticalAlignment = VerticalAlignment.Center };
        border.SetResourceReference(Border.BorderBrushProperty, "Edge");
        return border;
    }

    private static TextBlock Letter(string text)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = 12.5, FontFamily = (FontFamily)Application.Current.FindResource("Display"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, "DimText");
        return block;
    }
}
