using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Library;
using GameLauncher.Platform;
using GameLauncher.UI.Effects;

namespace GameLauncher.UI;

public partial class SettingsView : UserControl
{
    public event Action<Theme>? ThemeChosen;
    public event Action<Game>? RestoreRequested;
    public event Action<bool>? CloseToTrayChanged;
    public event Action<int>? DimTimeChanged;
    public event Action<string>? StartupFailed;
    public event Action? DeleteKeyRequested;
    public event Action? ResetRequested;

    private static readonly (string Text, int Seconds)[] DimChoices =
        [("1 minute", 60), ("2 minutes", 120), ("5 minutes", 300), ("10 minutes", 600), ("Never", 0)];

    public SettingsView() => InitializeComponent();

    public ScrollViewer Scroller => Scroll;

    /// <summary>For the controller: starts at the theme in use.</summary>
    public void FocusFirst() =>
        (Themes.Children.OfType<RadioButton>().FirstOrDefault(c => c.IsChecked == true) ?? Themes.Children[0]).Focus();

    public void Show(Settings settings, IEnumerable<Game> removed)
    {
        CloseToTray.IsChecked = settings.CloseToTray;
        StartWithWindows.IsChecked = Startup.Enabled;

        ShowKeys();
        DimTimes.Children.Clear();
        foreach (var (text, seconds) in DimChoices)
        {
            var choice = new RadioButton { Style = (Style)FindResource("Chip"), Content = text, IsChecked = settings.DimAfterSeconds == seconds };
            AutomationProperties.SetName(choice, "Dim after: " + text);
            choice.Checked += (_, _) => DimTimeChanged?.Invoke(seconds);
            DimTimes.Children.Add(choice);
        }

        Themes.Children.Clear();
        foreach (var theme in Theming.Available(settings.SnakeThemeUnlocked)) Themes.Children.Add(ThemeCard(theme));

        Removed.Children.Clear();
        foreach (var game in removed.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)) Removed.Children.Add(RemovedRow(game));
        RemovedNote.Text = Removed.Children.Count == 0
            ? "Games you remove from the launcher are listed here, so you can bring them back."
            : "These are only hidden from the launcher. Their files are still on your PC.";
    }

    private void ShowKeys()
    {
        var saved = File.Exists(AppPaths.GridDbKey);
        KeyNote.Text = saved
            ? "Your SteamGridDB key is saved, encrypted, on this PC."
            : "No keys saved. You are asked for one when you search SteamGridDB for a cover.";
        DeleteKey.Visibility = saved ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDeleteKeyClick(object sender, RoutedEventArgs e)
    {
        DeleteKeyRequested?.Invoke();
        ShowKeys();
    }

    private void OnResetClick(object sender, RoutedEventArgs e) => ResetRequested?.Invoke();

    private void OnCloseToTrayClick(object sender, RoutedEventArgs e) => CloseToTrayChanged?.Invoke(CloseToTray.IsChecked == true);

    private void OnStartWithWindowsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Startup.Enabled = StartWithWindows.IsChecked == true;
        }
        catch (Exception x) when (x is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            StartupFailed?.Invoke("Windows didn't allow that change. " + x.Message);
        }
        StartWithWindows.IsChecked = Startup.Enabled;
    }

    /// <summary>A preview in the theme's own colors, which plays its animation while hovered.</summary>
    private RadioButton ThemeCard(Theme theme)
    {
        var glow = new Grid();
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18, 0, 18, 16) };
        label.Children.Add(Text(theme.Name, 20, theme.Brushes["Text"], (FontFamily)FindResource("Display")));
        label.Children.Add(Text(theme.Description, 13, theme.Brushes["SoftText"], (FontFamily)FindResource("Body")));
        var swatch = new Border
        {
            Width = 46, Height = 8, CornerRadius = new CornerRadius(4), Background = theme.Brushes["PlayFill"],
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 20, 0, 0),
        };

        var face = new Grid();
        face.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = theme.Brushes["CardFill"] });
        face.Children.Add(swatch);
        face.Children.Add(label);
        var content = new Grid();
        content.Children.Add(glow);
        content.Children.Add(face);

        var card = new RadioButton
        {
            Style = (Style)FindResource("ThemeCard"), Width = 250, Height = 150, Content = content, IsChecked = theme == Theming.Current,
        };
        AutomationProperties.SetName(card, theme.Name);
        card.Checked += (_, _) => ThemeChosen?.Invoke(theme);

        Effect? playing = null;
        void Preview(bool on)
        {
            if (on && playing is null) glow.Children.Add(playing = theme.TileEffect());
            else if (!on && playing is { } leaving)
            {
                playing = null;
                leaving.Leave(() => glow.Children.Remove(leaving));
            }
        }
        card.MouseEnter += (_, _) => { Panel.SetZIndex(card, 1); Preview(true); };
        card.MouseLeave += (_, _) => { Panel.SetZIndex(card, 0); Preview(false); };
        return card;
    }

    private DockPanel RemovedRow(Game game)
    {
        var restore = new Button { Style = (Style)FindResource("QuietButton"), Content = "Restore" };
        restore.SetResourceReference(ForegroundProperty, "SoftText");
        AutomationProperties.SetName(restore, "Restore " + game.Name);
        restore.Click += (_, _) => RestoreRequested?.Invoke(game);
        DockPanel.SetDock(restore, Dock.Right);

        var name = new TextBlock
        {
            Text = game.Name, FontSize = 15, FontFamily = (FontFamily)FindResource("Body"),
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        };
        name.SetResourceReference(TextBlock.ForegroundProperty, "SoftText");
        return new DockPanel { Children = { restore, name } };
    }

    private static TextBlock Text(string text, double size, Brush color, FontFamily font) =>
        new() { Text = text, FontSize = size, Foreground = color, FontFamily = font, Cursor = Cursors.Hand };
}
