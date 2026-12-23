using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GameLauncher.Library;
using GameLauncher.Platform;
using Microsoft.Win32;

namespace GameLauncher.UI;

public partial class AddGameWindow : Window
{
    /// <summary>Folder names that say nothing about the game inside them.</summary>
    private static readonly HashSet<string> PlainFolders =
        new(["bin", "binaries", "win64", "win32", "x64", "x86", "game", "release", "build"], StringComparer.OrdinalIgnoreCase);

    public string GameName => NameBox.Text.Trim();

    /// <summary>"Copy as path" in Explorer adds quotes, so take them off again.</summary>
    public string ExePath => ExeBox.Text.Trim().Trim('"');

    /// <summary>Set when the user chose to scan a whole folder instead of adding one game.</summary>
    public string? FolderToScan { get; private set; }

    /// <summary>Set when the user chose to look through a store's games instead.</summary>
    public GameSource? StoreToScan { get; private set; }

    /// <summary>The same file, when it is a game for an emulator.</summary>
    public string? Rom => Roms.IsRom(ExePath) ? ExePath : null;
    public string Emulator => EmulatorBox.Text.Trim().Trim('"');

    private readonly IReadOnlyList<Game> _library;
    private readonly Settings _settings;
    private string _suggestedEmulator = "";
    private string _suggested = ""; // Replaced when another program is chosen, unless the user has changed it.

    public AddGameWindow(IReadOnlyList<Game> library, Settings? settings = null)
    {
        InitializeComponent();
        _library = library;
        _settings = settings ?? new();
        foreach (var store in Stores.All) AddChoice(Stores.NameOf(store), () => { StoreToScan = store; DialogResult = true; });
        AddChoice("A folder…", ScanFolder);
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) => ExeBox.Focus();
    }

    private void AddChoice(string text, Action action)
    {
        var button = new Button { Style = (Style)FindResource("ChipButton"), Content = text };
        button.Click += (_, _) => action();
        StoreButtons.Children.Add(button);
    }

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose the game's .exe or ROM", Filter = $"Games|*.exe;{Roms.Pattern}|Programs (*.exe)|*.exe" };
        if (picker.ShowDialog(this) != true) return;
        ExeBox.Text = picker.FileName;
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void OnBrowseEmulator(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose the emulator", Filter = "Emulators (*.exe)|*.exe" };
        if (picker.ShowDialog(this) == true) EmulatorBox.Text = picker.FileName;
    }

    /// <summary>The closest folder with a meaningful name, or else the file name.</summary>
    private static string SuggestName(string exe)
    {
        for (var dir = Directory.GetParent(exe); dir?.Parent is not null; dir = dir.Parent)
            if (!PlainFolders.Contains(dir.Name)) return Names.FromFolder(dir.Name);
        return Path.GetFileNameWithoutExtension(exe);
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender == ExeBox)
        {
            EmulatorFields.Visibility = Rom is null ? Visibility.Collapsed : Visibility.Visible;
            if (Rom is { } rom && File.Exists(rom) && EmulatorBox.Text == _suggestedEmulator)
                EmulatorBox.Text = _suggestedEmulator = Roms.SuggestEmulator(rom, _settings, _library) ?? "";
        }
        var problem = FindProblem();
        if (sender == ExeBox && File.Exists(ExePath) && (problem is null || Rom is not null) && NameBox.Text == _suggested)
            NameBox.Text = _suggested = Rom is null ? SuggestName(ExePath) : Roms.NameOf(ExePath); // Comes back here for the new name.

        AddButton.IsEnabled = problem is null && ExePath.Length > 0 && GameName.Length > 0;
        Problem.Text = problem
            ?? (ExePath.Length == 0 ? "" :
                GameName.Length == 0 ? "Give it a name to add it." :
                Rom is not null ? "" :
                FolderImport.FindAround(_library, ExePath) is { } around ? $"This is in the folder of {around.Name}, which you already have. You can still add it." : "");
        Problem.Visibility = Problem.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Why this program can't be added, or null if it can or none is filled in yet.</summary>
    private string? FindProblem()
    {
        if (ExePath.Length == 0) return null;
        if (Directory.Exists(ExePath)) return "That's a folder. Use “A folder…” above to look through it, or choose the game's .exe.";
        if (Path.GetExtension(ExePath).ToLowerInvariant() is ".lnk" or ".url") return "That's a shortcut. Use Browse to choose the game's own .exe.";
        if (Rom is { } rom)
        {
            if (!File.Exists(rom)) return "There is no file at that place.";
            if (FolderImport.FindSameRom(_library, rom) is { } same) return $"This is already in your library as {same.Name}.";
            if (Emulator.Length == 0) return "Choose the emulator that plays it. The launcher remembers it for next time.";
            if (!Emulator.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(Emulator)) return "There is no emulator at that place.";
            return Roms.ProblemWith(Emulator, rom);
        }
        if (!ExePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "Choose the file that starts the game, which ends in .exe, or a ROM.";
        if (!File.Exists(ExePath)) return "There is no file at that place.";
        return FolderImport.FindSameFiles(_library, ExePath) is { } existing ? $"This is already in your library as {existing.Name}." : null;
    }

    private void ScanFolder()
    {
        var picker = new OpenFolderDialog { Title = "Choose the folder that holds your games" };
        if (picker.ShowDialog(this) != true) return;
        FolderToScan = picker.FolderName;
        DialogResult = true;
    }

    private void OnAdd(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
