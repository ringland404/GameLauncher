using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GameLauncher.Library;

namespace GameLauncher.UI;

/// <summary>Suggests a random game over the grid. Goes through all of them before any comes up twice.</summary>
public partial class RandomPick : UserControl
{
    private readonly HashSet<string> _seen = [];
    private IReadOnlyList<Game> _pool = [];
    private Game? _game;

    public event Action<Game>? PlayRequested;
    public event Action? Closed;

    public RandomPick() => InitializeComponent();

    public bool IsOpen => _game is not null;

    public void Open(IReadOnlyList<Game> pool)
    {
        _pool = pool;
        AnotherButton.Visibility = pool.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Visibility = Visibility.Visible;
        GlowHost.Children.Clear();
        GlowHost.Children.Add(Theming.Current.TileEffect());
        Pick();
        UpdateLayout(); // The first time, the buttons don't exist until this has run.
        PlayButton.Focus();
    }

    public void Close()
    {
        if (!IsOpen) return;
        _game = null;
        Visibility = Visibility.Collapsed;
        GlowHost.Children.Clear();
        Cover.Background = null;
        Closed?.Invoke();
    }

    private async void Pick()
    {
        var left = _pool.Where(g => !_seen.Contains(g.Id)).ToList();
        if (left.Count == 0)
        {
            // Everything has had a turn. Start over, but not with the one on screen.
            foreach (var game in _pool) _seen.Remove(game.Id);
            left = [.. _pool.Where(g => g != _game || _pool.Count == 1)];
        }
        var pick = _game = left[Random.Shared.Next(left.Count)];
        _seen.Add(pick.Id);

        CardTitle.Text = Title.Text = pick.Name;
        var played = PlayTime.Format(pick.PlayedSeconds);
        Played.Text = played.Length > 0 ? played + " played" : pick.LastPlayed > 0 ? "" : "Not played yet";
        Cover.Background = null;
        foreach (var side in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            Zoom.BeginAnimation(side, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 } });

        if (pick.CoverPath is not { } path) return;
        var image = await Covers.LoadAsync(path, (int)(240 * VisualTreeHelper.GetDpi(this).DpiScaleX));
        if (_game != pick || image is null) return; // Moved on while it was loading, or there is no picture.
        var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        Cover.Background = brush;
    }

    public void Another()
    {
        if (_pool.Count > 1) Pick();
    }

    private void OnAnother(object sender, RoutedEventArgs e) => Pick();
    private void OnOutsideClick(object sender, MouseButtonEventArgs e) => Close();

    private void OnPlay(object sender, RoutedEventArgs e)
    {
        if (_game is not { } game) return;
        Close();
        PlayRequested?.Invoke(game);
    }
}
