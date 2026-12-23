using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Library;
using GameLauncher.Platform;
using Microsoft.Win32;

namespace GameLauncher.UI;

/// <summary>
/// How a game starts: its own options, and a profile for each mod tool. Works on copies, so nothing is kept unless the
/// user chooses Remember.
/// </summary>
public partial class LaunchWindow : Window
{
    private const string Programs = "Programs|*.exe;*.bat;*.cmd";
    private static readonly string[] ProgramTypes = [".exe", ".bat", ".cmd"];

    private readonly Game _game;
    private readonly List<LaunchOptions> _ways; // The first is the game itself, the rest are profiles.
    private LaunchOptions _shown;
    private LaunchOptions? _playWith; // Null means ask.

    /// <summary>Set when the user wants to play like this now, without saving it.</summary>
    public LaunchOptions? Once { get; private set; }

    /// <param name="scale">How much the owner is enlarged, so this matches it in Theater.</param>
    public LaunchWindow(Game game, Transform scale)
    {
        InitializeComponent();
        _game = game;
        Page.LayoutTransform = scale;
        Subject.Text = game.Name;
        _ways = [game.Launch?.Copy() ?? new(), .. (game.Ways ?? []).Select(w => w.Copy())];
        _playWith = game.PlayWith is { } name ? _ways.Skip(1).FirstOrDefault(w => w.Name == name) ?? _ways[0] : null;
        _shown = _ways[0];
        Show(_shown);
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) => (_shown == _ways[0] && ArgumentFields.IsVisible ? ArgumentsBox : FirstBox).Focus();
    }

    private bool IsProfile => _shown != _ways[0];

    private void Show(LaunchOptions way)
    {
        _shown = way;
        ShowChips(); // First, because filling in the name below also puts it on its chip.
        ProfileFields.Visibility = IsProfile ? Visibility.Visible : Visibility.Collapsed;
        NameBox.Text = way.Name ?? "";
        ProgramBox.Text = way.Program ?? "";
        ArgumentsBox.Text = way.Arguments ?? "";
        FirstBox.Text = way.OpenFirst ?? "";
        AdminBox.IsChecked = way.AsAdmin;

        // A store starts its games itself, so there is little to pass along.
        var (arguments, admin) = IsProfile ? (true, true) : (GameRunner.TakesArguments(_game), _game.StartsDirectly);
        ArgumentFields.Visibility = arguments ? Visibility.Visible : Visibility.Collapsed;
        AdminBox.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        StoreNote.Visibility = admin ? Visibility.Collapsed : Visibility.Visible;
        StoreNote.Text = $"{Stores.NameOf(_game.Source)} starts this game, so it can't be run as administrator from here"
            + (arguments ? "." : ", and it takes no extra arguments. You can often set those in the store's own app.");
        ClearButton.Content = IsProfile ? "Delete profile" : "Reset";
        Say(null);
    }

    private void ShowChips()
    {
        WayChips.Children.Clear();
        PlayChips.Children.Clear();
        AddPlayChip("Ask me", null);
        foreach (var way in _ways)
        {
            var chip = new RadioButton { Style = (Style)FindResource("Chip"), Content = NameOf(way), IsChecked = way == _shown };
            chip.Click += (_, _) =>
            {
                Keep();
                Show(way);
            };
            WayChips.Children.Add(chip);
            AddPlayChip(NameOf(way), way);
        }
        var add = new Button { Style = (Style)FindResource("ChipButton"), Content = "Add a mod profile" };
        add.Click += (_, _) => AddProfile();
        WayChips.Children.Add(add);
        WhenPlaying.Visibility = _ways.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        void AddPlayChip(string text, LaunchOptions? way)
        {
            var chip = new RadioButton { Style = (Style)FindResource("Chip"), Content = text, IsChecked = _playWith == way };
            AutomationProperties.SetName(chip, "When I press Play: " + text);
            chip.Checked += (_, _) => _playWith = way;
            PlayChips.Children.Add(chip);
        }
    }

    private string NameOf(LaunchOptions way) => way == _ways[0] ? "Vanilla" : way.Name is { Length: > 0 } name ? name : "New profile";

    private void AddProfile()
    {
        Keep();
        var way = new LaunchOptions();
        _ways.Add(way);
        Show(way);
        NameBox.Focus();
    }

    /// <summary>Puts what is in the boxes into the options being shown.</summary>
    private void Keep()
    {
        static string? Path(TextBox box) => box.Text.Trim().Trim('"') is { Length: > 0 } text ? text : null;
        _shown.Name = IsProfile ? NameBox.Text.Trim() : null;
        _shown.Program = IsProfile ? Path(ProgramBox) : null;
        _shown.Arguments = ArgumentsBox.Text.Trim() is { Length: > 0 } arguments ? arguments : null;
        _shown.OpenFirst = Path(FirstBox);
        _shown.AsAdmin = AdminBox.IsChecked == true;
    }

    /// <summary>What keeps these options from working, or null.</summary>
    private string? ProblemWith(LaunchOptions way)
    {
        if (way != _ways[0])
        {
            if (string.IsNullOrEmpty(way.Name)) return "Give the profile a name.";
            if (Categories.Same(way.Name, "Vanilla") || _ways.Any(w => w != way && w.Name is not null && Categories.Same(w.Name, way.Name))) return $"There already is a “{way.Name}”.";
            if (way.Program is null) return $"Choose the program that “{way.Name}” should start.";
            if (!IsProgram(way.Program)) return $"The program for “{way.Name}” wasn't found.";
        }
        return way.OpenFirst is { } first && !IsProgram(first) ? "The program to open first wasn't found." : null;
    }

    private static bool IsProgram(string path) => ProgramTypes.Contains(Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path);

    private void Say(string? problem)
    {
        Problem.Text = problem ?? "";
        Problem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnRemember(object sender, RoutedEventArgs e)
    {
        Keep();
        foreach (var way in _ways.OrderBy(w => w != _shown)) // The one on screen first, so it doesn't jump away without need.
        {
            if (ProblemWith(way) is not { } problem) continue;
            if (way != _shown) Show(way);
            Say(problem);
            return;
        }
        _game.Launch = _ways[0].IsEmpty ? null : _ways[0];
        _game.Ways = _ways.Count > 1 ? [.. _ways.Skip(1)] : null;
        _game.PlayWith = _ways.Count == 1 || _playWith is null ? null : _playWith.Name ?? "";
        DialogResult = true;
    }

    private void OnPlayOnce(object sender, RoutedEventArgs e)
    {
        Keep();
        if (ProblemWith(_shown) is { } problem)
        {
            Say(problem);
            return;
        }
        Once = _shown;
        DialogResult = true;
    }

    /// <summary>Empties the game's own options, or drops a profile. Like everything here, it only counts once remembered.</summary>
    private void OnClear(object sender, RoutedEventArgs e)
    {
        if (IsProfile)
        {
            _ways.Remove(_shown);
            if (_playWith == _shown) _playWith = null;
        }
        else _ways[0] = Swap(_ways[0], new LaunchOptions());
        Show(_ways[0]);
        Say("Choose Remember to make this stick.");

        LaunchOptions Swap(LaunchOptions old, LaunchOptions fresh)
        {
            if (_playWith == old) _playWith = fresh;
            return fresh;
        }
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsProfile || !IsLoaded) return;
        Say(null);
        var at = _ways.IndexOf(_shown);
        var name = NameBox.Text.Trim() is { Length: > 0 } typed ? typed : "New profile";
        ((RadioButton)WayChips.Children[at]).Content = name;
        ((RadioButton)PlayChips.Children[at + 1]).Content = name;
    }

    private void OnProgramChanged(object sender, TextChangedEventArgs e) =>
        ArgumentsHint.Visibility = ProgramBox.Text.Contains("ModOrganizer.exe", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;

    private void OnBrowseProgram(object sender, RoutedEventArgs e) => Browse(ProgramBox, "Choose the program to start");
    private void OnBrowseFirst(object sender, RoutedEventArgs e) => Browse(FirstBox, "Choose the program to open first");

    private void Browse(TextBox box, string title)
    {
        var picker = new OpenFileDialog { Title = title, Filter = Programs };
        if (picker.ShowDialog(this) == true) box.Text = picker.FileName;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
