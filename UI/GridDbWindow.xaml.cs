using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Library;
using GameLauncher.Platform;

namespace GameLauncher.UI;

/// <summary>Shows SteamGridDB's covers for a game. Clicking one downloads it and closes the window.</summary>
public partial class GridDbWindow : Window
{
    private const int MaxMatches = 6;
    private const double ThumbnailWidth = 146;

    private readonly string _gameName;
    private readonly SemaphoreSlim _downloads = new(6);
    private GridDb? _api;
    private CancellationTokenSource _current = new();
    private GridGame? _shownGame;
    private int _nextPage, _received;
    private bool _choosing;

    /// <summary>The chosen picture and its file type, once the window closes with a result.</summary>
    public byte[]? Picture { get; private set; }
    public string PictureExtension { get; private set; } = ".png";

    public GridDbWindow(string gameName)
    {
        InitializeComponent();
        _gameName = gameName;
        Heading.Text = $"Covers for {gameName}";
        Query.Text = gameName;
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) =>
        {
            if (SecretFile.Load(AppPaths.GridDbKey) is { Length: > 0 } key) UseKey(key);
            else AskForKey(null);
        };
        Closed += (_, _) => { _current.Cancel(); _api?.Dispose(); };
    }

    // ---- Key ------------------------------------------------------------------------------------

    private void AskForKey(string? problem)
    {
        _current.Cancel();
        SearchPanel.Visibility = ChangeKey.Visibility = More.Visibility = Visibility.Collapsed;
        KeyPanel.Visibility = Visibility.Visible;
        KeyProblem.Text = problem ?? "";
        KeyBox.Focus();
    }

    private void UseKey(string key)
    {
        _api?.Dispose();
        _api = new GridDb(key);
        KeyPanel.Visibility = Visibility.Collapsed;
        SearchPanel.Visibility = ChangeKey.Visibility = Visibility.Visible;
        Query.Focus();
        Query.CaretIndex = Query.Text.Length;
        Search();
    }

    private void OnSaveKey(object sender, RoutedEventArgs e)
    {
        var key = KeyBox.Text.Trim();
        // Anything else can't be sent as a key, and usually means the wrong text was copied.
        if (key.Length == 0 || !key.All(char.IsAsciiLetterOrDigit))
        {
            KeyProblem.Text = "That doesn't look like a key. It should be only letters and numbers.";
            return;
        }
        try { SecretFile.Save(AppPaths.GridDbKey, key); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException)
        {
            KeyProblem.Text = "Couldn't save the key. " + x.Message;
            return;
        }
        KeyBox.Clear();
        UseKey(key);
    }

    private void OnChangeKey(object sender, RoutedEventArgs e) => AskForKey(null);
    private void OnOpenKeyPage(object sender, RoutedEventArgs e)
    {
        try { GameRunner.Open(GridDb.KeyPage); }
        catch (Win32Exception) { KeyProblem.Text = "Couldn't open your browser. The page is " + GridDb.KeyPage; }
    }
    private void OnKeyChanged(object sender, TextChangedEventArgs e) => SaveKey.IsEnabled = KeyBox.Text.Trim().Length > 0;
    private void OnKeyBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SaveKey.IsEnabled) OnSaveKey(sender, e);
    }

    // ---- Searching ------------------------------------------------------------------------------

    private void OnSearch(object sender, RoutedEventArgs e) => Search();
    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Search();
    }

    /// <summary>Drops whatever is still loading, so old answers can't land in new results.</summary>
    private CancellationToken StartOver()
    {
        _current.Cancel();
        _current = new CancellationTokenSource();
        Results.Children.Clear();
        More.Visibility = Visibility.Collapsed;
        Scroller.ScrollToTop();
        return _current.Token;
    }

    private void Search()
    {
        var title = Query.Text.Trim();
        if (title.Length == 0 || _api is null) return;
        var cancel = StartOver();
        Matches.Children.Clear();
        Status.Text = "Searching…";

        Run(async () =>
        {
            var games = await _api.SearchAsync(title, cancel);
            cancel.ThrowIfCancellationRequested();
            if (games.Count == 0)
            {
                Status.Text = $"No game called “{title}” on SteamGridDB. Try another spelling or the full name.";
                return;
            }

            var key = Names.SearchKey(title);
            var best = games.FirstOrDefault(g => Names.SearchKey(g.Name) == key) ?? games[0];
            var offered = games.Take(MaxMatches).ToList();
            if (!offered.Contains(best)) offered[^1] = best;
            foreach (var game in offered)
            {
                var chip = new RadioButton
                {
                    Style = (Style)FindResource("Chip"),
                    Content = game.Year is { } year ? $"{game.Name} ({year})" : game.Name,
                    IsChecked = game == best,
                };
                chip.Checked += (_, _) => ShowGame(game);
                Matches.Children.Add(chip);
            }
            ShowGame(best);
        });
    }

    private void ShowGame(GridGame game)
    {
        StartOver();
        _shownGame = game;
        _nextPage = _received = 0;
        Status.Text = $"Loading covers for {game.Name}…";
        LoadPage();
    }

    private void OnMore(object sender, RoutedEventArgs e) => LoadPage();

    private void LoadPage()
    {
        var (game, api, cancel) = (_shownGame!, _api!, _current.Token);
        More.IsEnabled = false;
        Run(async () =>
        {
            var (covers, total) = await api.CoversAsync(game.Id, _nextPage, cancel);
            cancel.ThrowIfCancellationRequested();
            _nextPage++;
            _received += covers.Count;
            foreach (var cover in covers) AddThumbnail(cover, api, cancel);

            Status.Text = _received == 0
                ? $"SteamGridDB has no tall covers for {game.Name}."
                : $"{total} {(total == 1 ? "cover" : "covers")} for {game.Name}. Click one to use it.";
            More.Visibility = covers.Count > 0 && _nextPage * GridDb.PageSize < total ? Visibility.Visible : Visibility.Collapsed;
            More.IsEnabled = true;
        });
    }

    private async void AddThumbnail(GridCover cover, GridDb api, CancellationToken cancel)
    {
        var picture = new Border { CornerRadius = new CornerRadius(8), Background = (Brush)FindResource("PanelHover") };
        var button = new Button
        {
            Style = (Style)FindResource("Thumbnail"),
            Width = ThumbnailWidth,
            Height = ThumbnailWidth * 1.5,
            Content = picture,
            ToolTip = $"{cover.Width} × {cover.Height}" + (cover.Author is null ? "" : $", by {cover.Author}"),
        };
        button.Click += (_, _) => Choose(cover, cancel);
        Results.Children.Add(button);

        try
        {
            await _downloads.WaitAsync(cancel);
            byte[] bytes;
            try { bytes = await api.PictureAsync(cover.Thumbnail, cancel); }
            finally { _downloads.Release(); }

            var width = (int)(ThumbnailWidth * VisualTreeHelper.GetDpi(this).DpiScaleX);
            if (await Covers.LoadAsync(bytes, width) is { } image && !cancel.IsCancellationRequested)
                picture.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            else
                Results.Children.Remove(button);
        }
        catch (GridDbException) { Results.Children.Remove(button); }
        catch (OperationCanceledException) { }
    }

    private void Choose(GridCover cover, CancellationToken cancel)
    {
        if (_choosing) return;
        _choosing = true;
        Status.Text = "Downloading…";
        Run(async () =>
        {
            try
            {
                var bytes = await _api!.PictureAsync(cover.Url, cancel);
                if (await Covers.LoadAsync(bytes, 32) is null) throw new GridDbException("That picture couldn't be opened. Try another one.");
                cancel.ThrowIfCancellationRequested();
                Picture = bytes;
                var extension = Path.GetExtension(new Uri(cover.Url).AbsolutePath).ToLowerInvariant();
                PictureExtension = extension is ".jpg" or ".jpeg" or ".png" ? extension : ".png";
                DialogResult = true;
            }
            finally
            {
                _choosing = false;
            }
        });
    }

    /// <summary>Runs one step and turns its problems into a message in the window.</summary>
    private async void Run(Func<Task> step)
    {
        try
        {
            await step();
        }
        catch (GridDbException e) when (e.BadKey) { AskForKey(e.Message); }
        catch (GridDbException e)
        {
            Status.Text = e.Message;
            More.IsEnabled = true;
        }
        catch (OperationCanceledException) { }
    }

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
