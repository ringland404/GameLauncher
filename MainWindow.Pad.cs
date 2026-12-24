using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using GameLauncher.Input;
using GameLauncher.Library;
using GameLauncher.Platform;
using GameLauncher.UI;

namespace GameLauncher;

/// <summary>Theater mode, and everything a controller can do.</summary>
public partial class MainWindow
{
    /// <summary>Theater is laid out for a screen this many units high, then enlarged to fit the real one.</summary>
    private const double BigHeight = 720, BigMinWidth = 1000;

    private Gamepads? _pads;
    private bool _big, _padInUse, _appActive = true;
    private bool? _padIsPlayStation;
    private WindowState _stateBefore;
    private WindowChrome? _chrome;
    private Tile? _lastTile;

    private void StartPads(HwndSource source)
    {
        _pads = new Gamepads(action => Dispatcher.BeginInvoke(action, DispatcherPriority.Input));
        _pads.Pressed += OnPad;
        _pads.Scrolled += OnPadScroll;
        _pads.KindChanged += isPlayStation =>
        {
            _padIsPlayStation = isPlayStation;
            if (isPlayStation is null) UsePad(false);
            ShowHints();
        };
        source.AddHook((nint _, int message, nint _, nint _, ref bool _) =>
        {
            const int deviceChange = 0x0219;
            if (message == deviceChange) _pads.DevicesChanged();
            return 0;
        });
        Application.Current.Activated += (_, _) => { _appActive = true; UpdateMotion(); };
        Application.Current.Deactivated += (_, _) => { _appActive = false; UpdateMotion(); };
        Tile.LitChanged += tile =>
        {
            if (tile is not null) _lastTile = tile;
            if (_big) ShowLitGame(tile);
        };
    }

    private void UpdatePads(bool onScreen)
    {
        if (_pads is null) return;
        _pads.Attention = !onScreen || !_appActive || _running is not null ? PadAttention.Off : _idle ? PadAttention.Low : PadAttention.Full;
    }

    // ---- Theater --------------------------------------------------------------------------------

    private void OnTheater(object sender, RoutedEventArgs e) => SetBig(!_big);

    private void SetBig(bool big)
    {
        if (_big == big) return;
        UnlightTiles();
        if (big)
        {
            _stateBefore = WindowState;
            _chrome = WindowChrome.GetWindowChrome(this);
            Search.Clear();
            _onlyStatus = GameStatus.None; // Theater has nowhere to change it back.
            LeaveSearch();
        }
        _big = big;

        // Windows only covers the taskbar for a window that has no frame when it is maximized.
        WindowState = WindowState.Normal;
        WindowChrome.SetWindowChrome(this, big ? null : _chrome);
        WindowStyle = big ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        ResizeMode = big ? ResizeMode.NoResize : ResizeMode.CanResize;
        WindowState = big ? WindowState.Maximized : _stateBefore;

        var inWindow = big ? Visibility.Collapsed : Visibility.Visible;
        var inBig = big ? Visibility.Visible : Visibility.Collapsed;
        SideColumn.Width = new GridLength(big ? 0 : 148);
        Sidebar.Visibility = MinimizeButton.Visibility = MaximizeButton.Visibility = inWindow;
        BigBar.Visibility = BigFooter.Visibility = inBig;
        LineArea.MaxWidth = big ? double.PositiveInfinity : 560;
        LineArea.Margin = big ? new Thickness(0, 0, 36, 0) : new Thickness(0, 0, 216, 5);
        BigButton.ToolTip = big ? "Exit Theater (F11)" : "Theater (F11)";

        FitBig();
        UpdateMotion();
        ShowLitGame(null);
        ShowGames(); // Covers are loaded again at the size they now have.
        if (big) ShowClock();
        Dispatcher.BeginInvoke(() =>
        {
            FitBig();
            if (_padInUse && OnGrid) FocusGrid();
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Enlarges the whole launcher, so all of it can be read from a couch.</summary>
    private void FitBig()
    {
        var scale = _big && ActualHeight > 0 ? Math.Max(1, Math.Min(ActualHeight / BigHeight, ActualWidth / BigMinWidth)) : 1;
        if (scale == BigScale) return;
        BigScale = scale;
        Root.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);
    }

    private double BigScale { get; set; } = 1;

    /// <summary>Screen pixels per unit, for loading covers at the right size.</summary>
    private double CoverScale => VisualTreeHelper.GetDpi(this).DpiScaleX * BigScale;

    private void ShowClock()
    {
        var time = DateTime.Now.ToShortTimeString();
        if (Clock.Text != time) Clock.Text = time;
    }

    private void ShowLitGame(Tile? tile)
    {
        BigName.Text = tile?.Game.Name ?? "";
        if (tile is null)
        {
            BigInfo.Text = "";
            return;
        }
        var played = PlayTime.Format(tile.Game.PlayedSeconds);
        var source = Stores.All.Contains(tile.Game.Source) ? Stores.NameOf(tile.Game.Source) : "";
        BigInfo.Text = string.Join("  ·  ", new[] { played.Length > 0 ? played + " played" : "Not played yet", tile.Game.Status == GameStatus.None ? "" : tile.Game.Status.ToString(), source }.Where(t => t.Length > 0));
    }

    /// <summary>
    /// Says what the less obvious buttons do on this page, drawn the way they look on the controller in use. Without one
    /// it shows the Xbox buttons, so they can be learned before picking it up.
    /// </summary>
    private void ShowHints()
    {
        var pad = _padIsPlayStation is not null;
        var playStation = _padIsPlayStation == true;
        SnakePage.UseController(pad ? (playStation ? "Cross" : "A") : null, playStation ? "Circle" : "B");
        LeftTabHint.Child = Hints.Glyph(PadButton.PreviousTab, playStation);
        RightTabHint.Child = Hints.Glyph(PadButton.NextTab, playStation);

        Footer.Children.Clear();
        if (_snakeOpen)
        {
            Add(PadButton.Accept, "Pause");
            Add(PadButton.Back, "Leave");
            return; // The exit button does nothing during a game.
        }
        if (NavSettings.IsChecked == true)
        {
            if (SettingsPage.OnThemes) Add(PadButton.Favorite, "Favorite");
            Add(PadButton.Back, SettingsPage.OnThemes ? "Back to settings" : "Back to games");
        }
        else
        {
            Add(PadButton.Random, "Random game");
            Add(PadButton.Favorite, "Favorite");
            Add(PadButton.Menu, "Game options");
        }
        if (pad) Add(PadButton.View, "Exit Theater");
        else Footer.Children.Add(Hints.Key("Esc", "Exit Theater"));

        void Add(PadButton button, string text) => Footer.Children.Add(Hints.Button(button, playStation, text));
    }

    /// <summary>In Theater the launcher comes back by itself when the game closes, since a controller can't fetch it.</summary>
    private void ReturnFrom(Game game)
    {
        if (!_big || IsVisible || (_running is not null && _running != game)) return;
        _running = null;
        Restore();
        Topmost = true; // Asks Windows for the front, which it doesn't always give to a program in the background.
        Topmost = false;
        Dispatcher.BeginInvoke(() => { if (OnGrid) FocusGrid(); }, DispatcherPriority.Loaded);
    }

    /// <summary>Steam starts games itself, so ask it now and then whether this one is still open.</summary>
    private async void ReturnAfterSteam(Game game)
    {
        var seen = false;
        for (var tries = 0; seen || tries < 100; tries++) // About five minutes for it to appear.
        {
            await Task.Delay(3000);
            if (!_big || IsVisible || _running != game) return;
            if (SteamLibrary.RunningAppId() == game.SteamAppId) seen = true;
            else if (seen)
            {
                ReturnFrom(game);
                return;
            }
        }
    }

    // ---- Controller -----------------------------------------------------------------------------

    private bool OnGrid => !_snakeOpen && !Picker.IsOpen && NavSettings.IsChecked != true;

    /// <summary>Hides the mouse pointer while a controller is used, and stops tiles from lighting up under it.</summary>
    private void UsePad(bool use)
    {
        if (_padInUse == use) return;
        _padInUse = Tile.IgnoreMouse = use;
        Mouse.OverrideCursor = use ? Cursors.None : null;
    }

    private void OnPad(PadButton button, bool repeat)
    {
        var window = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        if (window is null || _pads!.Attention == PadAttention.Off) return; // Arrived just after the launcher was left.
        var asleep = _idle;
        NoteInput();
        UsePad(true);
        if (asleep) return; // The first press only wakes it.

        if (Keyboard.FocusedElement is MenuItem or System.Windows.Controls.ContextMenu) PadInMenu(button);
        else if (window != this) PadInDialog(button);
        else if (_snakeOpen) PadInSnake(button, repeat);
        else if (Picker.IsOpen) PadInPicker(button);
        else if (button == PadButton.View) SetBig(!_big);
        else if (button is PadButton.PreviousTab or PadButton.NextTab) SwitchTab(button == PadButton.NextTab ? 1 : -1);
        else if (NavSettings.IsChecked == true) PadInSettings(button);
        else PadOnGrid(button);
    }

    private static void PadInMenu(PadButton button)
    {
        switch (button)
        {
            case PadButton.Up: Press(Key.Up); break;
            case PadButton.Down: Press(Key.Down); break;
            case PadButton.Left: Press(Key.Left); break; // Out of a submenu
            case PadButton.Right: Press(Key.Right); break; // Into one
            case PadButton.Accept: Press(Key.Enter); break;
            case PadButton.Back or PadButton.Menu: Press(Key.Escape); break;
        }
    }

    private static void PadInDialog(PadButton button)
    {
        if (Keyboard.FocusedElement is Slider slider && button is PadButton.Left or PadButton.Right)
            slider.Value += button == PadButton.Right ? slider.SmallChange : -slider.SmallChange;
        else if (DirectionOf(button) is { } direction) MoveFocusTo(direction);
        else if (button == PadButton.Accept) Press(Key.Space);
        else if (button == PadButton.Back) Press(Key.Escape);
    }

    private void PadInSnake(PadButton button, bool repeat)
    {
        Key? key = button switch
        {
            PadButton.Up => Key.Up,
            PadButton.Down => Key.Down,
            PadButton.Left => Key.Left,
            PadButton.Right => Key.Right,
            PadButton.Accept or PadButton.Menu => Key.Space,
            PadButton.Back => Key.Escape,
            _ => null,
        };
        if (key is { } known && !repeat) SnakePage.Press(known, isRepeat: false);
    }

    private void PadInPicker(PadButton button)
    {
        if (button is PadButton.Left or PadButton.Right) MoveFocusTo(DirectionOf(button)!.Value);
        else if (button == PadButton.Accept) Press(Key.Space);
        else if (button == PadButton.Random) Picker.Another();
        else if (button == PadButton.Back)
        {
            Picker.Close();
            if (OnGrid) FocusGrid();
        }
    }

    private void PadInSettings(PadButton button)
    {
        if (button == PadButton.Back)
        {
            if (!SettingsPage.CloseThemes()) SwitchTo(NavAll);
            return;
        }
        if (button == PadButton.Favorite)
        {
            SettingsPage.ToggleFavorite();
            return;
        }
        if (Keyboard.FocusedElement is not DependencyObject focused || !SettingsPage.IsAncestorOf(focused)) SettingsPage.FocusFirst();
        else if (DirectionOf(button) is { } direction) MoveFocusTo(direction);
        else if (button == PadButton.Accept) Press(Key.Space);
    }

    private void PadOnGrid(PadButton button)
    {
        if (button == PadButton.Random)
        {
            OnRandomGame(this, new RoutedEventArgs());
            return;
        }
        if (Keyboard.FocusedElement is not Tile { IsVisible: true } tile)
        {
            FocusGrid(); // The first press shows where you are.
            return;
        }

        switch (button)
        {
            case PadButton.Accept:
                Play(tile.Game);
                break;
            case PadButton.Favorite:
                var index = ShownTiles().IndexOf(tile);
                tile.Game.Favorite = !tile.Game.Favorite;
                SaveAndShow();
                if (!tile.IsKeyboardFocused) FocusTile(index);
                break;
            case PadButton.Menu:
                OpenMenu(tile);
                break;
            case PadButton.Back:
                FocusTile(0);
                break;
            default:
                MoveInGrid(tile, button);
                break;
        }
    }

    private List<Tile> ShownTiles() => [.. Tiles.Children.Cast<Tile>().Where(t => t.Visibility == Visibility.Visible)];

    private void MoveInGrid(Tile from, PadButton direction)
    {
        var tiles = ShownTiles();
        var columns = Math.Max(1, Tiles.Columns);
        var at = tiles.IndexOf(from);
        var last = tiles.Count - 1;
        var to = direction switch
        {
            PadButton.Left when at % columns > 0 => at - 1,
            PadButton.Right when at % columns < columns - 1 => at + 1,
            PadButton.Up when at >= columns => at - columns,
            // From above a gap in the last row, go to its last game.
            PadButton.Down when at / columns < last / columns => Math.Min(at + columns, last),
            _ => at,
        };
        if (to != at && to <= last) FocusTile(to);
    }

    /// <summary>Goes to the tile that was lit last, or else the first one.</summary>
    private void FocusGrid()
    {
        var tiles = ShownTiles();
        FocusTile(_lastTile is null ? 0 : Math.Max(0, tiles.IndexOf(_lastTile)));
    }

    private void FocusTile(int index)
    {
        var tiles = ShownTiles();
        if (tiles.Count == 0) return;
        Tiles.UpdateLayout();
        var tile = tiles[Math.Clamp(index, 0, tiles.Count - 1)];
        tile.Focus();
        tile.Relight();
        const double room = 44; // Keeps the glow, and a peek at the next row, on screen.
        tile.BringIntoView(new Rect(0, -room, tile.ActualWidth, tile.ActualHeight + room * 2));
    }

    private void OpenMenu(Tile tile)
    {
        FillMenu(tile, forPad: true);
        var menu = tile.ContextMenu;
        menu.PlacementTarget = tile;
        menu.Placement = PlacementMode.Center;
        menu.Opened += FocusFirst;
        menu.Closed += ResetPlacement;
        menu.IsOpen = true;

        void FocusFirst(object sender, RoutedEventArgs e)
        {
            menu.Opened -= FocusFirst;
            (menu.Items[0] as MenuItem)?.Focus();
        }
        void ResetPlacement(object sender, RoutedEventArgs e)
        {
            menu.Closed -= ResetPlacement;
            menu.Placement = PlacementMode.MousePoint;
        }
    }

    private void SwitchTab(int step)
    {
        RadioButton[] tabs = [NavAll, NavFavorites, NavRecent, .. CategoryTabs.Children.OfType<RadioButton>(), NavSettings];
        var next = Array.FindIndex(tabs, t => t.IsChecked == true) + step;
        if (next >= 0 && next < tabs.Length) SwitchTo(tabs[next]);
    }

    private void SwitchTo(RadioButton tab)
    {
        _lastTile = null;
        tab.IsChecked = true;
        if (tab == NavSettings)
        {
            SettingsPage.UpdateLayout();
            SettingsPage.FocusFirst();
        }
        else if (ShownTiles().Count > 0) FocusTile(0);
        else LeaveSearch();
    }

    private void OnPadScroll(float amount)
    {
        if (!IsActive || _pads!.Attention != PadAttention.Full) return;
        NoteInput();
        UsePad(true);
        var target = NavSettings.IsChecked == true ? SettingsPage.Scroller : Scroller;
        if (OnGrid || target != Scroller) target.ScrollToVerticalOffset(target.VerticalOffset - amount * 26);
    }

    private static FocusNavigationDirection? DirectionOf(PadButton button) => button switch
    {
        PadButton.Up => FocusNavigationDirection.Up,
        PadButton.Down => FocusNavigationDirection.Down,
        PadButton.Left => FocusNavigationDirection.Left,
        PadButton.Right => FocusNavigationDirection.Right,
        _ => null,
    };

    private static void MoveFocusTo(FocusNavigationDirection direction)
    {
        if (Keyboard.FocusedElement is not UIElement from) return;
        from.MoveFocus(new TraversalRequest(direction));
        (Keyboard.FocusedElement as FrameworkElement)?.BringIntoView();
    }

    /// <summary>Acts as if a key was pressed and let go, but only inside the launcher.</summary>
    private static void Press(Key key)
    {
        foreach (var kind in new[] { Keyboard.PreviewKeyDownEvent, Keyboard.PreviewKeyUpEvent })
        {
            if (Keyboard.FocusedElement is not Visual focused || PresentationSource.FromVisual(focused) is not { } source) return;
            InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = kind });
        }
    }
}
