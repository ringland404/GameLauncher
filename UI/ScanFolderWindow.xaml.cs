using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using GameLauncher.Library;
using GameLauncher.Platform;

namespace GameLauncher.UI;

/// <summary>What to look through, and how to word it.</summary>
/// <param name="Look">Runs in the background. Null means the store isn't on this PC.</param>
/// <param name="Root">Paths are shown relative to this folder.</param>
public sealed record GameSearch(string Heading, string Place, string NotFound, string Missing, string? Root, Func<CancellationToken, List<FoundGame>?> Look)
{
    public static GameSearch InFolder(string folder, IReadOnlyList<Game> library) => new(
        "Add games from a folder", folder,
        NotFound: $"No games found in {folder}. Pick the folder that holds your games, with one folder per game, or your ROMs.",
        Missing: $"{folder} isn't there any more.", Root: folder,
        cancel => FolderImport.Scan(folder, library, cancel));

    public static GameSearch InStore(GameSource store, IReadOnlyList<Game> library, IReadOnlyList<Game> removed)
    {
        var name = Stores.NameOf(store);
        return new($"Add games from {name}", name,
            NotFound: $"{name} has no games installed on this PC right now.",
            Missing: store == GameSource.Xbox ? "No Xbox app games folder was found on this PC." : $"{name} wasn't found on this PC.", Root: null,
            _ => FolderImport.Scan(store, library, removed));
    }
}

/// <summary>Lists the games found in a folder or store and lets the user tick the ones to add.</summary>
public partial class ScanFolderWindow : Window
{
    private readonly GameSearch _search;
    private readonly CancellationTokenSource _cancel = new();
    private List<Row> _rows = [];

    public IEnumerable<FoundGame> Chosen => _rows.Where(r => r.Selected).Select(r => r.Found);

    public ScanFolderWindow(GameSearch search)
    {
        InitializeComponent();
        _search = search;
        Title = Heading.Text = search.Heading;
        Status.Text = $"Looking for games in {search.Place}…";
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) => Scan();
        Closed += (_, _) => _cancel.Cancel();
    }

    private async void Scan()
    {
        List<FoundGame>? found;
        try
        {
            found = await Task.Run(() => _search.Look(_cancel.Token));
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e) when (Stores.IsReadError(e))
        {
            Status.Text = $"Couldn't read {_search.Place}. {e.Message}";
            return;
        }
        if (found is null)
        {
            Status.Text = _search.Missing;
            return;
        }

        _rows = [.. found.Select(f => new Row(f, _search.Root))];
        foreach (var row in _rows) row.PropertyChanged += (_, _) => UpdateButtons();
        Rows.ItemsSource = _rows;

        var fresh = found.Count(f => f.Note is null);
        Status.Text =
            found.Count == 0 ? _search.NotFound :
            found.All(f => !f.CanAdd) ? $"Everything in {_search.Place} is already in your library." :
            fresh > 0 && !found.Any(f => f.Preselected) ? $"{_search.Place} could be one game or several. Tick what you want to add." :
            $"{_search.Place}: {Count(found.Count, "game")} found, {fresh} new.";
        ToggleAll.Visibility = found.Any(f => f.CanAdd) ? Visibility.Visible : Visibility.Hidden;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var chosen = Chosen.Count();
        AddButton.IsEnabled = chosen > 0;
        AddButton.Content = chosen > 0 ? "Add " + Count(chosen, "game") : "Add games";
        ToggleAll.Content = AllTicked ? "Select none" : "Select all";
    }

    /// <summary>"All" leaves out games that share a name with one you have; those stay a deliberate choice.</summary>
    private bool AllTicked => _rows.Where(r => r.Found.Note is null).All(r => r.Selected) && Chosen.Any();

    private void OnToggleAll(object sender, RoutedEventArgs e)
    {
        var tick = !AllTicked;
        foreach (var row in _rows) row.Selected = tick && row.Found.Note is null;
    }

    private static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    private void OnAdd(object sender, RoutedEventArgs e) => DialogResult = true;
    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();

    public sealed class Row(FoundGame found, string? root) : INotifyPropertyChanged
    {
        public FoundGame Found { get; } = found;
        public string ShortPath { get; } = root is null ? found.Folder : Path.GetRelativePath(root, found.Rom ?? found.ExePath);
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool Selected
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(Selected)));
            }
        } = found.Preselected;
    }
}
