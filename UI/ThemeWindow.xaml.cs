using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Platform;
using GameLauncher.UI.Effects;

namespace GameLauncher.UI;

/// <summary>Lets the user pick three neon colors, with a live preview.</summary>
public partial class ThemeWindow : Window
{
    private static readonly string[] Labels = ["Main glow", "Second glow", "Highlight"];
    private readonly Color[] _colors;
    private bool _filling;

    public List<string> Chosen => [.. _colors.Select(CustomTheme.Write)];

    public ThemeWindow(IReadOnlyList<string>? colors, Transform scale)
    {
        InitializeComponent();
        Page.LayoutTransform = scale;
        _colors = CustomTheme.Read(colors) ?? CustomTheme.Read(CustomTheme.StartColors)!;
        for (var i = 0; i < _colors.Length; i++) AddPicker(i);
        ShowPreview();
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) => ((UIElement)((DockPanel)Pickers.Children[1]).Children[2]).Focus();
    }

    private void AddPicker(int i)
    {
        Pickers.Children.Add(new TextBlock { Text = Labels[i], Style = (Style)FindResource("FieldLabel") });
        var swatch = new Border { Width = 40, Height = 34, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 14, 0) };
        var code = new TextBox { Style = (Style)FindResource("FieldBox"), Width = 94, Height = 34, MaxLength = 7, Margin = new Thickness(14, 0, 0, 0) };
        var hue = new Slider { Style = (Style)FindResource("HueSlider"), Maximum = 1, SmallChange = 0.01, LargeChange = 0.05, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(code, Labels[i] + " code");
        AutomationProperties.SetName(hue, Labels[i]);
        DockPanel.SetDock(swatch, Dock.Left);
        DockPanel.SetDock(code, Dock.Right);
        Pickers.Children.Add(new DockPanel { Children = { swatch, code, hue } });
        Use(_colors[i], from: null);

        hue.ValueChanged += (_, e) => { if (!_filling) Use(Rainbow.Color(e.NewValue), hue); };
        code.TextChanged += (_, _) => { if (!_filling && CustomTheme.Parse(code.Text) is { } typed) Use(typed, code); };
        code.LostKeyboardFocus += (_, _) => Use(_colors[i], hue); // Puts back the last good code after a typing mistake.

        void Use(Color color, Control? from)
        {
            _filling = true;
            _colors[i] = color;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            swatch.Background = brush;
            if (from != code) code.Text = CustomTheme.Write(color);
            if (from != hue) hue.Value = HueOf(color);
            _filling = false;
            if (from is not null) ShowPreview();
        }
    }

    private static double HueOf(Color c)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B)), range = max - Math.Min(c.R, Math.Min(c.G, c.B));
        if (range == 0) return 0;
        var sixth = max == c.R ? (c.G - c.B) / range : max == c.G ? 2 + (c.B - c.R) / range : 4 + (c.R - c.G) / range;
        return (sixth / 6 + 1) % 1;
    }

    private void ShowPreview()
    {
        var theme = CustomTheme.Make([.. _colors]);
        PreviewCard.Background = theme.Brushes["CardFill"];
        PreviewTitle.Foreground = theme.Brushes["Text"];
        PreviewButton.Background = theme.Brushes["PlayFill"];
        PreviewGlow.Children.Clear();
        PreviewGlow.Children.Add(theme.TileEffect());
    }

    private void OnSave(object sender, RoutedEventArgs e) => DialogResult = true;
    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
