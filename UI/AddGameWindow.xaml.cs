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

    private readonly IReadOnlyList<Game> _library;

    public AddGameWindow(IReadOnlyList<Game> library)
    {
        InitializeComponent();
        _library = library;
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
        var picker = new OpenFileDialog { Title = "Choose the game's .exe", Filter = "Programs (*.exe)|*.exe" };
        if (picker.ShowDialog(this) != true) return;
        ExeBox.Text = picker.FileName;
        if (GameName.Length == 0) NameBox.Text = SuggestName(picker.FileName);
        NameBox.Focus();
        NameBox.SelectAll();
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
        var isProgram = ExePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(ExePath);
        var existing = isProgram ? FolderImport.FindSameFiles(_library, ExePath) : null;
        Problem.Text = existing is null ? "" : $"This is already in your library as {existing.Name}.";
        Problem.Visibility = existing is null ? Visibility.Collapsed : Visibility.Visible;
        AddButton.IsEnabled = isProgram && existing is null && GameName.Length > 0;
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
