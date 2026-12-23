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
    public event Action<bool>? OledModeChanged;
    public event Action<bool>? LaunchAnimationChanged;
    public event Action<bool>? ShowNotesChanged;
    public event Action? CustomThemeRequested;
    public event Action<Game>? OpenFolderRequested;
    public event Action<bool>? UseCategoriesChanged;
    public event Action<bool>? SortIntoCategoriesChanged;
    public event Action<string, bool>? CategoryTabChanged;
    public event Action<string>? CategoryAdded;
    public event Action<string>? CategoryDeleteRequested;
    public event Action<string>? StartupFailed;
    public event Action? DeleteKeyRequested;
    public event Action? ResetRequested;

    private static readonly (string Text, int Seconds)[] DimChoices =
        [("1 minute", 60), ("2 minutes", 120), ("5 minutes", 300), ("10 minutes", 600), ("Never", 0)];

    private List<Game> _games = [];
    private readonly Dictionary<Game, long?> _sizes = [];
    private CancellationTokenSource? _measuring;
    private bool _sizesByName;

    public SettingsView()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (!IsVisible) CloseSizes(); };
        foreach (var (text, byName) in new[] { ("Largest first", false), ("A–Z", true) })
        {
            var choice = new RadioButton { Style = (Style)FindResource("Chip"), Content = text, IsChecked = !byName };
            AutomationProperties.SetName(choice, "Sort sizes: " + text);
            choice.Checked += (_, _) => { _sizesByName = byName; ShowSizes(); };
            SizeOrders.Children.Add(choice);
        }
    }

    public ScrollViewer Scroller => Scroll;

    /// <summary>For the controller: starts at the theme in use.</summary>
    public void FocusFirst() =>
        (Themes.Children.OfType<RadioButton>().FirstOrDefault(c => c.IsChecked == true) ?? Themes.Children[0]).Focus();

    public void Show(Settings settings, IEnumerable<Game> games, IEnumerable<Game> removed)
    {
        CloseSizes();
        _games = [.. games];
        LaunchAnimation.IsChecked = settings.LaunchAnimation;
        ShowNotes.IsChecked = settings.ShowNotes;
        CustomTheme.Content = settings.CustomColors is null ? "Make your own theme…" : "Change your own theme…";
        CloseToTray.IsChecked = settings.CloseToTray;
        StartWithWindows.IsChecked = Startup.Enabled;
        OledMode.IsChecked = settings.OledMode;
        ShowCategories(settings);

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
        foreach (var theme in Theming.Available(settings)) Themes.Children.Add(ThemeCard(theme));

        Removed.Children.Clear();
        foreach (var game in removed.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)) Removed.Children.Add(RemovedRow(game));
        RemovedNote.Text = Removed.Children.Count == 0
            ? "Games you remove from the launcher are listed here, so you can bring them back."
            : "These are only hidden from the launcher. Their files are still on your PC.";
    }

    // ---- Disk space -----------------------------------------------------------------------------

    private void OnSizesClick(object sender, RoutedEventArgs e)
    {
        if (SizesPanel.Visibility == Visibility.Visible) CloseSizes();
        else MeasureSizes();
    }

    /// <summary>Folds the list up and stops measuring.</summary>
    private void CloseSizes()
    {
        _measuring?.Cancel();
        _measuring = null;
        SizesPanel.Visibility = Visibility.Collapsed;
        SizesArrow.RenderTransform = Transform.Identity;
        SizesText.Text = "Show game sizes";
        Sizes.Children.Clear();
    }

    /// <summary>Goes through the games one by one in the background. Only when asked, as big games have a great many files.</summary>
    private async void MeasureSizes()
    {
        SizesPanel.Visibility = Visibility.Visible;
        SizesArrow.RenderTransform = new ScaleTransform(1, -1, 4, 2);
        SizesText.Text = "Hide game sizes";
        _sizes.Clear();
        ShowSizes();

        var measuring = _measuring = new CancellationTokenSource();
        try
        {
            foreach (var game in _games.ToList())
            {
                SizesNote.Text = $"Measuring {_sizes.Count + 1} of {_games.Count}…";
                var size = await Task.Run(() => DiskSpace.Of(game, measuring.Token), measuring.Token);
                if (measuring.IsCancellationRequested) return;
                _sizes[game] = size;
                if (Sizes.Children.OfType<DockPanel>().FirstOrDefault(r => r.Tag == game) is { } row) ((TextBlock)row.Children[1]).Text = SizeOf(game);
            }
        }
        catch (OperationCanceledException) { return; }

        // Two games can share a folder, which only takes up its room once.
        var total = _sizes.Where(s => s.Value is not null).DistinctBy(s => s.Key.Rom ?? Path.TrimEndingDirectorySeparator(s.Key.Folder!), StringComparer.OrdinalIgnoreCase).Sum(s => s.Value!.Value);
        SizesNote.Text = $"{DiskSpace.Format(total)} in total."
            + (_sizes.Values.Any(s => s is null) ? " “Unknown” means the folder is missing, can't be read, or holds more than the game." : "");
        ShowSizes();
    }

    private string SizeOf(Game game) => !_sizes.TryGetValue(game, out var size) ? "…" : size is { } bytes ? DiskSpace.Format(bytes) : "Unknown";

    private void ShowSizes()
    {
        Sizes.Children.Clear();
        var byName = _games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase);
        // Until everything is measured they stay put, instead of jumping around.
        var order = _sizesByName || _sizes.Count < _games.Count ? byName : byName.OrderByDescending(g => _sizes[g] ?? -1);
        foreach (var game in order)
        {
            var open = new Button { Style = (Style)FindResource("QuietButton"), Content = "Open folder", FontSize = 13.5, Height = 34, IsEnabled = Directory.Exists(game.Folder) };
            AutomationProperties.SetName(open, "Open folder of " + game.Name);
            open.Click += (_, _) => OpenFolderRequested?.Invoke(game);
            var size = new TextBlock { Text = SizeOf(game), Width = 90, TextAlignment = TextAlignment.Right, Margin = new Thickness(0, 0, 10, 0) };
            var name = new TextBlock { Text = game.Name, TextTrimming = TextTrimming.CharacterEllipsis };
            foreach (var text in new[] { size, name })
            {
                (text.FontSize, text.FontFamily, text.VerticalAlignment) = (14.5, (FontFamily)FindResource("Body"), VerticalAlignment.Center);
                text.SetResourceReference(TextBlock.ForegroundProperty, "SoftText");
            }
            DockPanel.SetDock(open, Dock.Right);
            DockPanel.SetDock(size, Dock.Right);
            Sizes.Children.Add(new DockPanel { Tag = game, Children = { open, size, name } });
        }
    }

    private void OnCustomThemeClick(object sender, RoutedEventArgs e) => CustomThemeRequested?.Invoke();
    private void OnLaunchAnimationClick(object sender, RoutedEventArgs e) => LaunchAnimationChanged?.Invoke(LaunchAnimation.IsChecked == true);
    private void OnShowNotesClick(object sender, RoutedEventArgs e) => ShowNotesChanged?.Invoke(ShowNotes.IsChecked == true);

    // ---- Categories -----------------------------------------------------------------------------

    public void ShowCategories(Settings settings)
    {
        UseCategories.IsChecked = settings.UseCategories;
        SortIntoCategories.IsChecked = settings.SortIntoCategories;
        CategoryOptions.Visibility = settings.UseCategories ? Visibility.Visible : Visibility.Collapsed;
        NewCategory.MaxLength = Categories.MaxNameLength;

        CategoryChoices.Children.Clear();
        foreach (var name in settings.AllCategories)
        {
            var choice = new CheckBox { Style = (Style)FindResource("Chip"), Content = name, IsChecked = settings.CategoryTabs.Contains(name) };
            AutomationProperties.SetName(choice, "Tab: " + name);
            choice.Click += (_, _) => CategoryTabChanged?.Invoke(name, choice.IsChecked == true);
            if (!settings.OwnCategories.Contains(name))
            {
                CategoryChoices.Children.Add(choice);
                continue;
            }

            var delete = new Button { Style = (Style)FindResource("QuietButton"), Content = "✕", FontSize = 12, Height = 28, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(-6, 0, 8, 8) };
            AutomationProperties.SetName(delete, "Delete category " + name);
            delete.Click += (_, _) => CategoryDeleteRequested?.Invoke(name);
            CategoryChoices.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { choice, delete } });
        }
    }

    private void OnUseCategoriesClick(object sender, RoutedEventArgs e)
    {
        CategoryOptions.Visibility = UseCategories.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        UseCategoriesChanged?.Invoke(UseCategories.IsChecked == true);
    }

    private void OnSortIntoCategoriesClick(object sender, RoutedEventArgs e) => SortIntoCategoriesChanged?.Invoke(SortIntoCategories.IsChecked == true);
    private void OnOledModeClick(object sender, RoutedEventArgs e) => OledModeChanged?.Invoke(OledMode.IsChecked == true);
    private void OnAddCategory(object sender, RoutedEventArgs e) => AddCategory();

    private void OnNewCategoryKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddCategory();
    }

    private void OnNewCategoryChanged(object sender, TextChangedEventArgs e) =>
        NewCategoryHint.Visibility = NewCategory.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void AddCategory()
    {
        var name = NewCategory.Text.Trim();
        NewCategory.Clear();
        if (name.Length > 0) CategoryAdded?.Invoke(name);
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
            Style = (Style)FindResource("ThemeCard"), Width = 250, Height = 150, Content = content, IsChecked = theme.Id == Theming.Current.Id,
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
