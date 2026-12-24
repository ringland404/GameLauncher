using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GameLauncher.Library;
using GameLauncher.UI.Effects;

namespace GameLauncher.UI;

/// <summary>One poster in the grid.</summary>
public partial class Tile : UserControl
{
    private static readonly Duration Quick = TimeSpan.FromMilliseconds(200);
    private static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

    private static Tile? _litTile; // Only one at a time, whether by mouse or keyboard.

    /// <summary>Raised with the tile that lights up, or null when the last one goes out.</summary>
    public static event Action<Tile?>? LitChanged;

    /// <summary>True while a controller is used, so a resting mouse doesn't light up what scrolls under it.</summary>
    public static bool IgnoreMouse { get; set; }

    private string? _loadedCover;
    private int _loadedWidth;
    private Effect? _glow, _playGlow, _overlay;
    private bool _lit;
    private double _restShade = 0.18; // As in the XAML. Darker while the game is missing.

    public Game Game { get; }
    public event Action<Tile>? PlayRequested;

    public Tile(Game game)
    {
        InitializeComponent();
        Game = game;

        MouseEnter += (_, _) => UpdateLight();
        MouseLeave += (_, _) => UpdateLight();
        MouseMove += (_, _) => UpdateLight(); // Relights after Unlight if the mouse never left.
        GotKeyboardFocus += (_, _) => UpdateLight();
        LostKeyboardFocus += (_, _) => UpdateLight();
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) PlayRequested?.Invoke(this);
        };
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            PlayRequested?.Invoke(this);
            e.Handled = true;
        };
    }

    /// <summary>Shows the game's current name, heart and cover.</summary>
    public async void Refresh(double dpiScale)
    {
        CardTitle.Text = Title.Text = Game.Name;
        AutomationProperties.SetName(this, Game.Name);
        Title.Visibility = Game.CoverPath is null ? Visibility.Collapsed : Visibility.Visible; // The card already shows it.
        Heart.Visibility = Game.Favorite ? Visibility.Visible : Visibility.Collapsed;

        var played = PlayTime.Format(Game.PlayedSeconds);
        var about = new[] { played.Length > 0 ? played + " played" : "", Game.Status == GameStatus.None ? "" : Game.Status.ToString() }.Where(t => t.Length > 0);
        Played.Text = Game.Missing ? (Game.Rom is null ? "Its .exe was moved or deleted" : "The game or its emulator was moved or deleted") : string.Join(" · ", about);
        Played.Visibility = Played.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        MissingBadge.Visibility = Game.Missing ? Visibility.Visible : Visibility.Collapsed;
        PlaySign.Visibility = Game.Missing ? Visibility.Collapsed : Visibility.Visible;
        PlayText.Text = Game.Missing ? "Find it…" : "Play";
        var rest = Game.Missing ? 0.6 : 0.18;
        if (rest != _restShade)
        {
            _restShade = rest;
            if (!_lit) RestShade.BeginAnimation(OpacityProperty, new DoubleAnimation(rest, Quick));
        }

        var width = (int)(TilePanel.MinTileWidth * 1.25 * dpiScale);
        if (Game.CoverPath == _loadedCover && width == _loadedWidth) return;
        _loadedWidth = width;
        var path = _loadedCover = Game.CoverPath;
        var image = path is null ? null : await Covers.LoadAsync(path, width);
        if (path != _loadedCover || width != _loadedWidth) return; // The cover changed again while this one was loading.
        if (image is null)
        {
            Card.Visibility = Visibility.Visible;
            Cover.BeginAnimation(OpacityProperty, null); // Back to its starting value, hidden.
            Cover.Background = null;
            return;
        }

        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        Cover.Background = brush;
        var fade = new DoubleAnimation(1, TimeSpan.FromMilliseconds(300));
        fade.Completed += (_, _) => Card.Visibility = Visibility.Collapsed;
        Cover.BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Forces the hover look off, for when the launcher hides or dims under a resting mouse.</summary>
    public void Unlight() => SetLit(false);

    public void Relight() => UpdateLight();

    private void UpdateLight()
    {
        // A mouse click also gives focus; only keyboard focus should light a tile the mouse isn't on.
        var byKeyboard = IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        SetLit((IsMouseOver && !IgnoreMouse) || byKeyboard || (IsKeyboardFocused && IgnoreMouse));
    }

    private void SetLit(bool lit)
    {
        if (_lit == lit) return;
        _lit = lit;
        if (lit)
        {
            _litTile?.Unlight();
            _litTile = this;
        }
        else if (_litTile == this) _litTile = null;
        LitChanged?.Invoke(_litTile);

        Panel.SetZIndex(this, lit ? 2 : 1);
        Animate(Zoom, ScaleTransform.ScaleXProperty, lit ? 1.05 : 1);
        Animate(Zoom, ScaleTransform.ScaleYProperty, lit ? 1.05 : 1);
        Details.BeginAnimation(OpacityProperty, new DoubleAnimation(lit ? 1 : 0, Quick));
        RestShade.BeginAnimation(OpacityProperty, new DoubleAnimation(lit ? 0 : _restShade, Quick));

        if (lit)
        {
            GlowHost.Children.Add(_glow = Theming.Current.LightTile());
            PlayGlowHost.Children.Add(_playGlow = Theming.Current.LightButton());
            if (!Motion.Off && Theming.Current.TileOverlay is { } overlay) OverlayHost.Children.Add(_overlay = overlay(() => Cover.Opacity > 0.5 ? Cover.Background : null));
        }
        else
        {
            RemoveGlow(GlowHost, ref _glow);
            RemoveGlow(PlayGlowHost, ref _playGlow);
            RemoveGlow(OverlayHost, ref _overlay);
        }
    }

    private static void RemoveGlow(Panel host, ref Effect? glow)
    {
        if (glow is not { } leaving) return;
        glow = null;
        leaving.Leave(() => host.Children.Remove(leaving));
    }

    private static void Animate(Animatable target, DependencyProperty property, double to) =>
        target.BeginAnimation(property, new DoubleAnimation(to, Quick) { EasingFunction = Ease });

    private void OnPlayClick(object sender, RoutedEventArgs e) => PlayRequested?.Invoke(this);
}
