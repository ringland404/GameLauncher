using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using GameLauncher.Library;
using GameLauncher.Platform;
using GameLauncher.Snake;
using GameLauncher.UI;
using Microsoft.Win32;

namespace GameLauncher;

public partial class MainWindow : Window
{
    private const int RecentCount = 24;
    private const int TrayGames = 5;
    private const int SecretLevels = 5;
    private const double IdleDarkness = 0.78;

    private readonly GameStore _store = new(AppPaths.Data);
    private readonly Dictionary<string, Tile> _tiles = [];
    private readonly DispatcherTimer _watch = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
    private TrayIcon? _tray;
    private Game? _running;
    private readonly List<PlaySession> _sessions = [];
    private bool _idle, _scanning, _fetching, _exiting, _closed, _launching, _snakeOpen;
    private int _logoClicks;
    private int _resets; // Lets work that was under way during a reset notice that it is out of date.
    private long _lastLogoClick;
    private long _lastInput = Environment.TickCount64;
    private Point _lastMouse;

    public MainWindow()
    {
        InitializeComponent();
        // A good enough game from before levels existed counts too.
        if (_store.Settings.SnakeBest >= SecretLevels * SnakeGame.SnacksPerLevel) _store.Settings.SnakeThemeUnlocked = true;
        UseTheme(Theming.Find(_store.Settings));
        ShowSortOrder();
        SettingsPage.ThemeChosen += theme =>
        {
            UseTheme(theme);
            _store.Settings.Theme = theme.Id;
            TrySave();
        };
        SettingsPage.CloseToTrayChanged += on =>
        {
            _store.Settings.CloseToTray = on;
            TrySave();
        };
        SettingsPage.DimTimeChanged += seconds =>
        {
            _store.Settings.DimAfterSeconds = seconds;
            TrySave();
        };
        SettingsPage.OledModeChanged += on =>
        {
            _store.Settings.OledMode = on;
            TrySave();
            UseTheme(Theming.Current);
        };
        SettingsPage.OpenAsChanged += how =>
        {
            _store.Settings.OpenAs = how;
            TrySave();
        };
        SettingsPage.AnimationsChanged += (off, smooth) =>
        {
            (_store.Settings.NoAnimations, _store.Settings.SmoothAnimations) = (off, smooth);
            TrySave();
            UseTheme(Theming.Current); // Starts its animations again at the new speed.
        };
        SettingsPage.NoticeRequested += ShowNotice;
        SettingsPage.PageChanged += ShowHints;
        SettingsPage.FavoriteThemesChanged += themes =>
        {
            _store.Settings.FavoriteThemes = themes;
            TrySave();
        };
        StartCategories();
        StartExtras();
        SettingsPage.DeleteKeyRequested += DeleteKey;
        SettingsPage.ResetRequested += ResetLauncher;
        Picker.PlayRequested += Play;
        Picker.Closed += LeaveSearch;
        SnakePage.LeaveRequested += CloseSnake;
        SnakePage.LevelCompleted += levels =>
        {
            if (levels < SecretLevels || _store.Settings.SnakeThemeUnlocked) return;
            _store.Settings.SnakeThemeUnlocked = true;
            TrySave();
            ShowNotice($"{SecretLevels} levels! You unlocked a secret theme. It's waiting in Settings, under All themes.");
        };
        SnakePage.NewBest += best =>
        {
            _store.Settings.SnakeBest = best;
            TrySave();
        };
        SettingsPage.RestoreRequested += game =>
        {
            game.Removed = false;
            SaveAndShow();
            FetchCovers();
            SortGames();
            ShowNotice($"{game.Name} is back in your library.");
        };

        Loaded += (_, _) =>
        {
            OnStateChanged(); // Windows doesn't report a change if it opens maximized.
            ShowGames();
            Rescan();
        };
        Activated += (_, _) => { NoteInput(); UpdateMotion(); };
        Deactivated += (_, _) => { UnlightTiles(); SnakePage.Pause(); UpdateMotion(); };
        StateChanged += (_, _) => OnStateChanged();
        SizeChanged += (_, _) => FitBig();
        IsVisibleChanged += (_, _) => UpdateMotion();

        PreviewMouseMove += (_, e) =>
        {
            // WPF also raises this when the layout or the window shifts under a resting mouse.
            var at = PointToScreen(e.GetPosition(this));
            if (at == _lastMouse) return;
            _lastMouse = at;
            UsePad(false);
            NoteInput();
        };
        PreviewMouseDown += (_, _) => NoteInput();
        PreviewMouseWheel += (_, _) => NoteInput();
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewTextInput += OnPreviewTextInput;
        _watch.Tick += OnWatchTick;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkFrame.Apply(this);
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)!;
        StartPads(source);
        _tray = new TrayIcon(source);
        UpdateTrayPicture();
        _tray.OpenRequested += Restore;
        _tray.Games = () => [.. _store.Games.Where(g => g.LastPlayed > 0).OrderByDescending(g => g.LastPlayed).Take(TrayGames)
                                       .Select(g => (g.Name, (Action)(() => Play(g))))];
        _tray.ExitRequested += () => { PrepareToExit(); Close(); };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        if (_store.Settings.CloseToTray && !_exiting)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        _closed = true;
        _tray?.Dispose();
        foreach (var session in _sessions) session.Game.PlayedSeconds += session.Seconds; // Still being played.
        TrySave();
    }

    // ---- Library --------------------------------------------------------------------------------

    /// <summary>Scans in the background. The saved library is already on screen, so nothing waits for it.</summary>
    private async void Rescan()
    {
        if (_scanning) return;
        _scanning = true;
        try
        {
            var folder = _store.Settings.GamesFolder;
            var known = _store.KnownExes();
            var stores = _store.UsedStores();
            var resets = _resets;
            var result = await Task.Run(() => GameStore.Scan(folder, known, stores));
            if (resets == _resets && _store.Merge(result)) TrySave();
            await CheckMissing();
        }
        finally
        {
            _scanning = false;
        }
        ShowGames();
        FetchCovers();
        SortGames();
    }

    /// <summary>Downloads covers for games that have none. Each one fades in as it arrives.</summary>
    private async void FetchCovers()
    {
        if (_fetching) return;
        var missing = _store.Games.Where(CoverFinder.IsNeeded).ToList();
        if (missing.Count == 0) return;

        _fetching = true;
        try
        {
            using var finder = new CoverFinder(AppPaths.Covers);
            var scale = CoverScale;
            var resets = _resets;
            await foreach (var (game, path) in finder.FindAsync(missing))
            {
                if (resets != _resets) break;
                if (game.CoverChosenByUser) continue; // Picked by hand while this was downloading.
                if (path is null) game.CoverCheckedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                else game.CoverPath = path;
                if (_tiles.TryGetValue(game.Id, out var tile)) tile.Refresh(scale);
            }
            TrySave();
        }
        finally
        {
            _fetching = false;
        }
    }

    private void TrySave()
    {
        try { _store.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowNotice("Couldn't save your library: " + e.Message);
        }
    }

    /// <summary>Fills the grid for the chosen sidebar view, reusing tiles that already exist.</summary>
    private void ShowGames()
    {
        var games = _store.Games;
        if (NavFavorites.IsChecked == true) games = games.Where(g => g.Favorite);
        if (OpenCategory is { } category) games = games.Where(g => _store.Settings.IsIn(g, category));
        if (_onlyStatus != GameStatus.None) games = games.Where(g => g.Status == _onlyStatus);
        var ordered = NavRecent.IsChecked == true
            ? games.Where(g => g.LastPlayed > 0).OrderByDescending(g => g.LastPlayed).Take(RecentCount)
            : _store.Settings.Sort == SortOrder.PlayTime
            ? games.OrderByDescending(g => g.PlayedSeconds).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            : games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase);

        foreach (var gone in _tiles.Keys.Except(_store.Games.Select(g => g.Id)).ToList()) _tiles.Remove(gone);

        var scale = CoverScale;
        var wanted = ordered.Select(TileFor).ToList();
        if (!Tiles.Children.Cast<Tile>().SequenceEqual(wanted))
        {
            Tiles.Children.Clear();
            foreach (var tile in wanted) Tiles.Children.Add(tile);
        }
        foreach (var tile in wanted) tile.Refresh(scale);
        ApplySearch();
        ShowPage();
    }

    /// <summary>Shows the grid, the settings or the snake game, and hides the other two.</summary>
    private void ShowPage()
    {
        var settings = !_snakeOpen && NavSettings.IsChecked == true;
        if (settings) SettingsPage.Show(_store.Settings, _store.Games, _store.RemovedGames);
        SettingsPage.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        SnakePage.Visibility = _snakeOpen ? Visibility.Visible : Visibility.Collapsed;
        LineArea.Visibility = Scroller.Visibility = settings || _snakeOpen ? Visibility.Collapsed : Visibility.Visible;
        SearchArea.Visibility = _big ? Visibility.Collapsed : Scroller.Visibility;
        TopFade.Visibility = _store.Settings.OledMode ? Scroller.Visibility : Visibility.Collapsed;
        BigTabs.Visibility = _snakeOpen ? Visibility.Collapsed : Visibility.Visible;
        if (_big) Dispatcher.BeginInvoke(ShowOpenBigTab, DispatcherPriority.Loaded); // Its tabs follow the sidebar a moment later.
        ShowHints();
        if (settings || _snakeOpen) ShowLitGame(null);
        if (settings || _snakeOpen) EmptyText.Visibility = Visibility.Collapsed;
        ShowSortOrder();
    }

    /// <summary>The easter egg: three quick clicks on the logo open snake.</summary>
    private void OnLogoClick(object sender, MouseButtonEventArgs e)
    {
        const int patience = 1200; // Milliseconds allowed between clicks.
        var now = Environment.TickCount64;
        _logoClicks = now - _lastLogoClick > patience ? 1 : _logoClicks + 1;
        _lastLogoClick = now;
        if (_logoClicks < 3 || _snakeOpen) return;

        _logoClicks = 0;
        _snakeOpen = true;
        UnlightTiles();
        LeaveSearch();
        SnakePage.Open(_store.Settings.SnakeBest);
        ShowPage();
    }

    /// <summary>Takes the keyboard from the search bar. The window has to forget it first, or it hands focus straight back.</summary>
    private void LeaveSearch()
    {
        FocusManager.SetFocusedElement(this, null);
        if (IsActive) Focus(); // In the background this would pull the window to life while another one is in use.
    }

    private void CloseSnake()
    {
        if (!_snakeOpen) return;
        _snakeOpen = false;
        SnakePage.Pause();
        ShowGames();
    }

    private void OnSidebarClick(object sender, RoutedEventArgs e) => CloseSnake();

    private void UseTheme(Theme theme)
    {
        var oled = _store.Settings.OledMode;
        Motion.Smooth = _store.Settings.SmoothAnimations;
        Motion.Off = _store.Settings.NoAnimations;
        Theming.Apply(theme, oled);
        GroundGlow.Visibility = oled ? Visibility.Collapsed : Visibility.Visible;
        // Tiles fade out under the search bar. On black a black strip does that for free, but on a picture they have to turn see-through.
        TopFade.Visibility = oled ? Scroller.Visibility : Visibility.Collapsed;
        Scroller.OpacityMask = oled ? null : FadeAtTop;
        LineHost.Children.Clear();
        LineHost.Children.Add(theme.LineEffect());
        BackdropHost.Children.Clear();
        if (theme.Backdrop is { } backdrop) BackdropHost.Children.Add(backdrop());

        CrawlerHost.Children.Clear();
        if (theme.Crawler is { } crawler) CrawlerHost.Children.Add(crawler(Tiles, VisiblePart));
        LogoHost.Children.Clear();
        if (theme.LogoEffect is { } logo) LogoHost.Children.Add(logo());

        Logo.Source = theme.Logo;
        Icon = theme.WindowIcon;
        UpdateTrayPicture();
    }

    private static readonly Brush FadeAtTop = MakeFade();

    private static Brush MakeFade()
    {
        var fade = new LinearGradientBrush(Colors.Transparent, Colors.Black, new Point(0, 0), new Point(0, 34)) { MappingMode = BrushMappingMode.Absolute };
        fade.Freeze();
        return fade;
    }

    private (double Top, double Bottom) VisiblePart()
    {
        var top = Scroller.VerticalOffset - Tiles.Margin.Top;
        return (top, top + Scroller.ViewportHeight);
    }

    private void UpdateTrayPicture() => _tray?.SetPicture(Theming.Current.TrayIcon);

    private void ShowSortOrder() =>
        SortText.Text = (NavRecent.IsChecked == true ? "Recent" : _store.Settings.Sort == SortOrder.PlayTime ? "Play time" : "A–Z")
            + (_onlyStatus == GameStatus.None ? "" : $" · {_onlyStatus}");

    private void OnSortClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = SortButton, Placement = PlacementMode.Bottom };
        if (NavRecent.IsChecked != true) // It has an order of its own.
        {
            Add("A–Z", SortOrder.Name);
            Add("Play time, most first", SortOrder.PlayTime);
            menu.Items.Add(new Separator());
        }
        AddFilter("Every status", GameStatus.None);
        foreach (var status in Statuses) AddFilter("Only " + status.ToString().ToLowerInvariant(), status);
        menu.IsOpen = true;

        void AddFilter(string text, GameStatus status) => menu.Items.Add(NewItem(text, () => ShowOnly(status), ticked: _onlyStatus == status));

        void Add(string text, SortOrder order) => menu.Items.Add(NewItem(text, () =>
        {
            _store.Settings.Sort = order;
            SaveAndShow();
            Scroller.ScrollToTop();
        }, ticked: _store.Settings.Sort == order));
    }

    private static MenuItem NewItem(string text, Action action, bool ticked = false)
    {
        var item = new MenuItem { Header = new TextBlock { Text = text }, IsChecked = ticked }; // Plain text would lose the underscores in a profile's name.
        AutomationProperties.SetName(item, text);
        item.Click += (_, _) => action();
        return item;
    }

    private Tile TileFor(Game game)
    {
        if (_tiles.TryGetValue(game.Id, out var tile) && tile.Game == game) return tile;
        tile = new Tile(game) { ContextMenu = new ContextMenu() };
        tile.PlayRequested += t =>
        {
            if (t.Game.Missing) ChooseExe(t.Game); // Its button says "Find it" then.
            else Play(t.Game);
        };
        tile.ContextMenuOpening += (_, _) => FillMenu(tile);
        return _tiles[game.Id] = tile;
    }

    private void ApplySearch()
    {
        var words = Search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                          .Select(Names.SearchKey).Where(w => w.Length > 0).ToArray();
        var shown = 0;
        foreach (Tile tile in Tiles.Children)
        {
            var match = words.All(tile.Game.SearchKey.Contains);
            tile.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match) shown++;
        }

        var total = Tiles.Children.Count;
        SearchHint.Text = total == 1 ? "Search 1 game" : $"Search {total} games";
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (shown > 0) return;

        EmptyText.Text =
            total > 0 ? $"No games match “{Search.Text.Trim()}”." :
            _onlyStatus != GameStatus.None && _store.Games.Any() ? $"Nothing here is marked as {_onlyStatus.ToString().ToLowerInvariant()}. Right-click a game to set its status." :
            _scanning ? "Looking for your games…" :
            NavFavorites.IsChecked == true ? "No favorites yet. Right-click a game to add it here." :
            NavRecent.IsChecked == true ? "Games you play will show up here." :
            OpenCategory is { } category && _store.Games.Any()
                ? (_sorting ? "Sorting your games…" : $"Nothing in {category} yet. Right-click a game and choose “Categories…” to put it here.") :
            $"No games here yet. Use “Add a game” to find the ones you have in Steam, Epic Games, GOG, Xbox, Ubisoft, Battle.net, the EA app, itch.io or a folder.";
    }

    // ---- Playing --------------------------------------------------------------------------------

    /// <summary>Starts a game the usual way, or asks which when it has mod profiles and no usual one.</summary>
    private void Play(Game game)
    {
        if (game.Ways is { Count: > 0 } && game.PlayWith is null) AskHowToPlay(game);
        else Play(game, UsualWay(game));
    }

    private async void Play(Game game, LaunchOptions? way)
    {
        if (_launching) return; // Pressed again while the first one is still on its way.
        _launching = true;
        try { await Launch(game, way); }
        finally { _launching = false; }
    }

    private async Task Launch(Game game, LaunchOptions? way)
    {
        // Steam keeps its own count, so only the others need timing.
        var session = game.Source == GameSource.Steam ? null : new PlaySession(game, way?.Program);
        try
        {
            await GameRunner.StartAsync(game, way);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            return; // The user said no to the administrator prompt.
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
        {
            if (!IsVisible) Restore(); // Started from the tray menu, where a message has nowhere to show.
            game.Missing = game.StartsDirectly && !game.HasFiles;
            if (_tiles.TryGetValue(game.Id, out var tile)) tile.Refresh(CoverScale);
            ShowNotice(!game.StartsDirectly && e is not FileNotFoundException
                ? $"Couldn't start {game.Name}. It opens through {Stores.NameOf(game.Source)}, so check that it is still installed."
                : $"Couldn't start {game.Name}. {e.Message}");
            return;
        }

        game.LastPlayed = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _running = game;
        TrySave();
        await ShowLaunch();
        if (_closed) return;
        HideToTray();
        if (session is not null) Follow(session);
        else if (_big) ReturnAfterSteam(game);
    }

    /// <summary>Waits for the game to close, then adds the time to its total.</summary>
    private async void Follow(PlaySession session)
    {
        _sessions.Add(session);
        session.LongRunEnded += () => Dispatcher.BeginInvoke(() => ReturnFrom(session.Game));
        await session.RunAsync();
        _sessions.Remove(session);
        session.Game.PlayedSeconds += session.Seconds;
        if (_running == session.Game && _sessions.All(s => s.Game != session.Game)) _running = null;
        TrySave();
        if (session.Seconds > 0) ReturnFrom(session.Game);
        if (!IsVisible) return; // Restore brings the grid up to date.
        ShowGames();
        UpdateMotion();
    }

    /// <summary>Makes the next close a real one, even when closing normally goes to the tray.</summary>
    public void PrepareToExit() => _exiting = true;

    /// <summary>Starts without showing the window. The library loads when it is first opened.</summary>
    public void StartInTray()
    {
        ApplyTemplate(); // Without content its frame would stay half finished, and Theater couldn't take it off later.
        new WindowInteropHelper(this).EnsureHandle(); // The icon needs a window to report clicks to, even a hidden one.
        _tray!.Show();
        if (!_tray.Visible)
        {
            WindowState = WindowState.Minimized;
            Show();
        }
        Dispatcher.BeginInvoke(GameRunner.ReleaseMemory, DispatcherPriority.ApplicationIdle);
    }

    private void HideToTray()
    {
        Picker.Close();
        UnlightTiles();
        _tray!.Show();
        if (_tray.Visible) Hide();
        else WindowState = WindowState.Minimized; // No taskbar to put an icon in, so stay reachable.
        Dispatcher.BeginInvoke(GameRunner.ReleaseMemory, DispatcherPriority.ApplicationIdle);
    }

    /// <summary>Shows the window for the first time, the way the user likes it.</summary>
    public void Open()
    {
        TakeChosenSize();
        Show();
    }

    /// <summary>Done before the window shows, so it doesn't jump from one size to another.</summary>
    private void TakeChosenSize()
    {
        if (_store.Settings.OpenAs == OpenAs.Theater) SetBig(true);
        else if (_store.Settings.OpenAs == OpenAs.Maximized && !_big) WindowState = WindowState.Maximized;
    }

    /// <summary>Brings the window back from the tray, or to the front.</summary>
    public void Restore()
    {
        var wasHidden = !IsVisible;
        if (wasHidden) TakeChosenSize();
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = _big || _store.Settings.OpenAs == OpenAs.Maximized ? WindowState.Maximized : WindowState.Normal;
        Activate();
        _tray?.Hide();
        NoteInput();
        if (!wasHidden) return;
        CheckRunningGame();
        ShowGames();
        Rescan();
    }

    // ---- Tile menu ------------------------------------------------------------------------------

    /// <param name="forPad">Leaves out what opens a Windows file window, which a controller couldn't use or close.</param>
    private void FillMenu(Tile tile, bool forPad = false)
    {
        var game = tile.Game;
        var items = tile.ContextMenu.Items;
        tile.ContextMenu.LayoutTransform = Root.LayoutTransform; // Menus are windows of their own, so they don't grow along.
        items.Clear();
        if (game.Missing && !forPad) Add("Find it again…", () => ChooseExe(game));
        if (game.Ways is { Count: > 0 })
        {
            foreach (var (text, way) in WaysToPlay(game)) Add(text, () => Play(game, way));
        }
        else Add("Play", () => Play(game));

        items.Add(new Separator());
        Add(game.Favorite ? "Remove from favorites" : "Add to favorites", () =>
        {
            game.Favorite = !game.Favorite;
            SaveAndShow();
        });
        FillStatusMenu(AddGroup("Status"), game);
        if (_store.Settings.UseCategories) Add("Categories…", () => ChooseCategories(game));
        if (_store.Settings.ShowNotes && !forPad) Add("Notes…", () => WriteNote(game)).IsChecked = game.Note is not null;

        items.Add(new Separator());
        if (!forPad) Add("Launch options…", () => SetLaunchOptions(game));
        // The first time means picking folders. After that it is one button.
        if (!forPad || (Directory.Exists(game.SavesFolder) && _store.Settings.BackupFolder is not null)) Add("Back up saves…", () => BackUpSaves(game));
        var cover = AddGroup("Cover");
        Add("Find on SteamGridDB…", () => FindCover(game), cover);
        if (!forPad) Add("Choose a picture…", () => ChooseCover(game), cover);
        if (game.CoverChosenByUser) Add("Use the automatic one", () => ResetCover(game), cover);
        if (!forPad && Directory.Exists(game.Folder)) Add("Open folder", () => GameRunner.Open(game.Folder));
        if (!forPad && !game.Missing && game.StartsDirectly) Add(game.Rom is null ? "Choose a different .exe…" : "Choose a different emulator…", () => ChooseExe(game));
        Add("Remove from launcher", () =>
        {
            game.Removed = true;
            SaveAndShow();
            ShowNotice($"Removed {game.Name}. Its files are untouched, and you can bring it back in Settings.");
        });

        MenuItem Add(string text, Action action, MenuItem? group = null)
        {
            var item = NewItem(text, action);
            (group?.Items ?? items).Add(item);
            return item;
        }

        MenuItem AddGroup(string text)
        {
            var group = new MenuItem { Header = text };
            items.Add(group);
            return group;
        }
    }

    private void ChooseExe(Game game)
    {
        if (game.Rom is { } rom && !File.Exists(rom))
        {
            FindRom(game, rom);
            return;
        }
        var picker = new OpenFileDialog
        {
            Title = game.Rom is null ? $"Choose the .exe for {game.Name}" : $"Choose the emulator for {game.Name}",
            Filter = "Programs (*.exe)|*.exe",
            // The closest folder that is still there.
            InitialDirectory = Above(Path.GetDirectoryName(game.ExePath) ?? game.Folder).FirstOrDefault(Directory.Exists) ?? "",
        };
        if (picker.ShowDialog(this) != true) return;
        if (!picker.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            ShowNotice("That isn't an .exe file, so nothing was changed.");
            return;
        }
        UseExe(game, picker.FileName);

        static IEnumerable<string> Above(string? folder)
        {
            for (; folder is not null; folder = Path.GetDirectoryName(folder)) yield return folder;
        }
    }

    private void FindRom(Game game, string old)
    {
        var picker = new OpenFileDialog { Title = $"Find {Path.GetFileName(old)}", Filter = "Games for emulators|" + Roms.Pattern };
        if (picker.ShowDialog(this) == true) UseRom(game, picker.FileName);
    }

    private void UseRom(Game game, string rom)
    {
        if (!Roms.IsRom(rom) || FolderImport.FindSameRom(_store.Games.Where(g => g != game), rom) is not null)
        {
            ShowNotice("That isn't a game file, or you already have it. Nothing was changed.");
            return;
        }
        game.Rom = rom;
        game.Folder = Path.GetDirectoryName(rom);
        game.Missing = !game.HasFiles;
        SaveAndShow();
        ShowNotice($"{game.Name} will now open {Path.GetFileName(rom)}.");
    }

    /// <summary>Changes the emulator of one game. If the old one is gone, every game that used it gets the new one.</summary>
    private void UseEmulator(Game game, string exe)
    {
        if (Roms.ProblemWith(exe, game.Rom!) is { } problem)
        {
            ShowNotice(problem);
            return;
        }
        var old = game.ExePath;
        var gone = !File.Exists(old);
        foreach (var other in _store.AllGames.Where(g => g == game || (gone && g.Rom is not null && FolderImport.Same(g.ExePath, old) && Roms.ProblemWith(exe, g.Rom) is null)))
        {
            other.ExePath = exe;
            other.Missing = !other.HasFiles;
            (_store.Settings.Emulators ??= [])[Path.GetExtension(other.Rom!).ToLowerInvariant()] = exe;
        }
        SaveAndShow();
        ShowNotice($"{game.Name} will now open in {Path.GetFileNameWithoutExtension(exe)}.");
    }

    private void UseExe(Game game, string exe)
    {
        if (game.Rom is not null)
        {
            UseEmulator(game, exe);
            return;
        }
        if (_store.Games.FirstOrDefault(g => g != game && g.Rom is null && FolderImport.Same(g.ExePath, exe)) is { } other)
        {
            ShowNotice($"That file belongs to {other.Name}, which you already have. Nothing was changed.");
            return;
        }
        game.ExePath = exe;
        game.ExeChosenByUser = true;
        game.Missing = false;
        game.Arguments = game.WorkingFolder = null; // Those were meant for the old one.
        if (!FolderImport.IsInside(exe, game.Folder)) game.Folder = Path.GetDirectoryName(exe);
        SaveAndShow();
        ShowNotice($"{game.Name} will now start {Path.GetFileName(exe)}.");
    }

    private async void ChooseCover(Game game)
    {
        var picker = new OpenFileDialog
        {
            Title = $"Choose a cover for {game.Name}",
            Filter = "Pictures|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.tif;*.tiff|All files|*.*",
        };
        if (picker.ShowDialog(this) != true) return;

        if (await Covers.LoadAsync(picker.FileName, 32) is null)
        {
            ShowNotice("That file couldn't be opened as a picture.");
            return;
        }
        SaveChosenCover(game, Path.GetExtension(picker.FileName), copy => File.Copy(picker.FileName, copy));
    }

    private void FindCover(Game game)
    {
        var dialog = new GridDbWindow(game.Name) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Picture is { } picture)
            SaveChosenCover(game, dialog.PictureExtension, copy => File.WriteAllBytes(copy, picture));
    }

    /// <summary>Stores a picture the user picked as the game's cover, replacing any earlier pick.</summary>
    private void SaveChosenCover(Game game, string extension, Action<string> write)
    {
        try
        {
            // Keep a copy, so the cover survives if the original is moved or deleted.
            Directory.CreateDirectory(AppPaths.Covers);
            var copy = Path.Combine(AppPaths.Covers, "own-" + Guid.NewGuid().ToString("N") + extension);
            write(copy);
            DeleteChosenCover(game);
            game.CoverPath = copy;
            game.CoverChosenByUser = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowNotice("Couldn't save that cover. " + e.Message);
            return;
        }
        SaveAndShow();
    }

    /// <summary>Goes back to Steam's cover, looking for it again if needed.</summary>
    private void ResetCover(Game game)
    {
        DeleteChosenCover(game);
        game.CoverPath = null;
        game.CoverChosenByUser = false;
        game.CoverCheckedAt = 0;
        SaveAndShow();
        Rescan();
    }

    private static void DeleteChosenCover(Game game)
    {
        if (!game.CoverChosenByUser || game.CoverPath is null) return;
        try { File.Delete(game.CoverPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // Only leaves a stray file behind.
    }

    private void OnAddGame(object sender, RoutedEventArgs e)
    {
        var dialog = new AddGameWindow([.. _store.Games], _store.Settings) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (dialog.FolderToScan is { } folder)
        {
            AddFound(GameSearch.InFolder(folder, [.. _store.Games]));
            return;
        }
        if (dialog.StoreToScan is { } store)
        {
            AddFound(GameSearch.InStore(store, [.. _store.Games], [.. _store.RemovedGames]));
            return;
        }
        ShowAdded([dialog.Rom is { } rom ? _store.AddManual(dialog.GameName, dialog.Emulator, rom: rom) : _store.AddManual(dialog.GameName, dialog.ExePath)]);
    }

    private void AddFound(GameSearch search)
    {
        var dialog = new ScanFolderWindow(search) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        AddChosen([.. dialog.Chosen], AskForEmulator);
    }

    /// <param name="ask">Gets a type of file, such as ".nds", and gives the emulator for it. Only asked once for each, and only if none is known.</param>
    private void AddChosen(List<FoundGame> chosen, Func<string, string?> ask)
    {
        var added = new List<Game>();
        var answers = new Dictionary<string, string?>();
        foreach (var found in chosen)
        {
            if (found.FromStore is { } game) added.Add(_store.AddFromStore(game));
            else if (found.Rom is not { } rom) added.Add(_store.AddManual(found.Name, found.ExePath, found.Folder));
            else
            {
                var type = Path.GetExtension(rom).ToLowerInvariant();
                if (!answers.TryGetValue(type, out var emulator))
                    // What is found near one of them does for all.
                    answers[type] = emulator = chosen.Select(c => c.Rom).OfType<string>().Where(r => Path.GetExtension(r).Equals(type, StringComparison.OrdinalIgnoreCase))
                        .Select(r => Roms.SuggestEmulator(r, _store.Settings, _store.Games)).FirstOrDefault(e => e is not null) ?? ask(type);
                if (emulator is not null && Roms.ProblemWith(emulator, rom) is null) added.Add(_store.AddManual(found.Name, emulator, rom: rom));
            }
        }
        if (added.Count > 0) ShowAdded(added);
        if (added.Count < chosen.Count) ShowNotice($"{chosen.Count - added.Count} of {chosen.Count} weren't added, because there is no emulator for them yet.");
    }

    private string? AskForEmulator(string type)
    {
        var picker = new OpenFileDialog { Title = $"Choose the emulator that plays your {type} games", Filter = "Emulators (*.exe)|*.exe" };
        return picker.ShowDialog(this) == true && picker.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? picker.FileName : null;
    }

    private void ShowAdded(List<Game> added)
    {
        TrySave();
        Search.Clear();
        _onlyStatus = GameStatus.None;
        NavAll.IsChecked = true;
        ShowGames();
        FetchCovers();
        SortGames();
        ShowNotice(added.Count == 1 ? $"Added {added[0].Name}." : $"Added {added.Count} games.");
        Dispatcher.BeginInvoke(() => _tiles[added[0].Id].BringIntoView(), DispatcherPriority.Loaded);
    }

    /// <summary>Picks from what the grid is showing, so it follows Favorites and the search.</summary>
    private void OnRandomGame(object sender, RoutedEventArgs e)
    {
        CloseSnake();
        var pool = NavSettings.IsChecked == true
            ? _store.Games.ToList()
            : [.. Tiles.Children.Cast<Tile>().Where(t => t.Visibility == Visibility.Visible).Select(t => t.Game)];
        if (pool.Count == 0)
        {
            ShowNotice("There are no games here to pick from.");
            return;
        }
        UnlightTiles();
        Picker.Open(pool);
    }

    private void OnSearchFocused(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!Picker.IsOpen) return;
        Picker.Close();
        Search.Focus();
    }

    // ---- Starting over --------------------------------------------------------------------------

    private void DeleteKey()
    {
        if (!ConfirmWindow.Ask(this, Root.LayoutTransform,
                "Your SteamGridDB key will be deleted from this PC. To search there for covers again, you have to paste it in once more.", "Delete key")) return;
        try
        {
            File.Delete(AppPaths.GridDbKey);
            ShowNotice("SteamGridDB key deleted.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowNotice("Couldn't delete the key. " + e.Message);
        }
    }

    /// <summary>Puts the launcher back to how it was before its first start. Never touches the games' own files.</summary>
    private void ResetLauncher()
    {
        if (!ConfirmWindow.Ask(this, Root.LayoutTransform,
                "Every game will be cleared from the launcher, along with your covers, favorites, categories, notes, launch options, play time, settings, unlocks and API keys. "
                + "The games themselves stay installed, and your save backups stay where they are.", "Reset everything")) return;

        _resets++;
        string? problem = null;
        Try(() => File.Delete(AppPaths.GridDbKey)); // The key first, as the one thing that is secret.
        Try(_store.Reset);
        Try(() => { if (Directory.Exists(AppPaths.Covers)) Directory.Delete(AppPaths.Covers, recursive: true); });
        Try(() => File.Delete(AppPaths.ErrorLog));
        Try(() => Startup.Enabled = false);

        _lastTile = null;
        _onlyStatus = GameStatus.None;
        UseTheme(Theming.All[0]);
        ShowCategoryTabs();
        Search.Clear();
        NavAll.IsChecked = true;
        ShowGames();
        LeaveSearch();
        ShowNotice(problem is null ? "All cleared. The launcher is as good as new." : "Most of it is cleared, but not everything. " + problem);

        void Try(Action action)
        {
            try { action(); }
            catch (Exception e) when (Stores.IsReadError(e)) { problem = e.Message; }
        }
    }

    private void SaveAndShow()
    {
        TrySave();
        ShowGames();
    }

    // ---- Idle, dimming and animations -----------------------------------------------------------

    private void NoteInput()
    {
        _lastInput = Environment.TickCount64;
        SetIdle(false);
        UpdateMotion();
    }

    /// <summary>The only place that dims or brightens, so the shade always matches what the launcher believes.</summary>
    private void SetIdle(bool idle)
    {
        if (_idle == idle) return;
        _idle = idle;
        IdleShade.BeginAnimation(OpacityProperty, idle
            ? new DoubleAnimation(IdleDarkness, TimeSpan.FromSeconds(1.5))
            : new DoubleAnimation(0, TimeSpan.FromMilliseconds(250)));
    }

    /// <summary>Runs only while the window is on screen and either in use or waiting for a game to close.</summary>
    private void OnWatchTick(object? sender, EventArgs e)
    {
        if (_big) ShowClock();
        if (!_idle && _store.Settings.DimAfterSeconds > 0 && Environment.TickCount64 - _lastInput > _store.Settings.DimAfterSeconds * 1000L)
        {
            UnlightTiles();
            SnakePage.Pause();
            LeaveSearch(); // Its blinking cursor would keep the screen updating.
            SetIdle(true); // Last, because moving the focus can count as input.
            UpdateMotion();
        }
        CheckRunningGame();
    }

    /// <summary>For Steam games, which Steam itself reports on. The others are followed by their session.</summary>
    private void CheckRunningGame()
    {
        if (_running is not { Source: GameSource.Steam } game || SteamLibrary.RunningAppId() == game.SteamAppId) return;
        _running = null;
        UpdateMotion();
    }

    private void UpdateMotion()
    {
        var onScreen = IsVisible && WindowState != WindowState.Minimized;
        Motion.Set(onScreen && IsActive && !_idle && _running is null);
        _watch.IsEnabled = onScreen && (!_idle || _running is not null || _big);
        UpdatePads(onScreen);
    }

    private void UnlightTiles()
    {
        foreach (var tile in _tiles.Values) tile.Unlight();
    }

    // ---- Window ---------------------------------------------------------------------------------

    private void OnStateChanged()
    {
        // Windows places a maximized borderless window slightly past the screen edges.
        var frame = SystemParameters.WindowResizeBorderThickness;
        Root.Margin = WindowState == WindowState.Maximized && !_big
            ? new Thickness(frame.Left + 4, frame.Top + 4, frame.Right + 4, frame.Bottom + 4)
            : default;
        UpdateMotion();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        NoteInput();
        if (e.Key == Key.F11)
        {
            SetBig(!_big);
            e.Handled = true;
            return;
        }
        if (_snakeOpen)
        {
            if (Keyboard.Modifiers == ModifierKeys.None && e.Key != Key.System)
            {
                SnakePage.Press(e.Key, e.IsRepeat);
                e.Handled = true;
            }
            return;
        }
        if (Picker.IsOpen)
        {
            if (e.Key != Key.Escape) return;
            Picker.Close();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && Search.Text.Length > 0)
        {
            Search.Clear();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && NavSettings.IsChecked == true && SettingsPage.CloseThemes()) e.Handled = true;
        else if (e.Key == Key.Escape && _big)
        {
            SetBig(false);
            e.Handled = true;
        }
        else if (e.Key == Key.F && !_big && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (NavSettings.IsChecked == true) NavAll.IsChecked = true;
            Search.Focus();
            Search.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && Search.IsKeyboardFocused)
        {
            Tiles.Children.Cast<Tile>().FirstOrDefault(t => t.IsVisible)?.Focus();
            e.Handled = true;
        }
        else if (Keyboard.FocusedElement is Tile tile && Direction(e.Key) is { } direction)
        {
            // Handled here because the scroll area would otherwise use the arrow keys to scroll.
            tile.MoveFocus(new TraversalRequest(direction));
            e.Handled = true;
        }
    }

    private static FocusNavigationDirection? Direction(Key key) => key switch
    {
        Key.Left => FocusNavigationDirection.Left,
        Key.Right => FocusNavigationDirection.Right,
        Key.Up => FocusNavigationDirection.Up,
        Key.Down => FocusNavigationDirection.Down,
        _ => null,
    };

    /// <summary>Typing anywhere goes to the search bar.</summary>
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (_snakeOpen || Picker.IsOpen || _big || NavSettings.IsChecked == true || Search.IsKeyboardFocused || string.IsNullOrWhiteSpace(e.Text) || char.IsControl(e.Text[0])) return;
        Search.Focus();
        Search.AppendText(e.Text);
        Search.CaretIndex = Search.Text.Length;
        e.Handled = true;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplySearch();

    private void OnViewChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        ShowGames();
        Scroller.ScrollToTop();
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void ShowNotice(string text)
    {
        NoticeText.Text = text;
        var show = new DoubleAnimationUsingKeyFrames
        {
            KeyFrames =
            {
                new LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(0.2)),
                new LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(5)),
                new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(5.6)),
            },
        };
        Notice.BeginAnimation(OpacityProperty, show);
    }
}
