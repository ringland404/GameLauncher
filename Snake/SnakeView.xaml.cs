using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace GameLauncher.Snake;

/// <summary>The hidden snake game. Found by clicking the logo three times.</summary>
public partial class SnakeView : UserControl
{
    private readonly SnakeGame _game = new();
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Input);
    private int _best;
    private bool _newBest, _withPad;
    private string _goButton = "Space";

    public event Action<int>? NewBest;
    /// <summary>Raised with the number of levels completed so far in this game.</summary>
    public event Action<int>? LevelCompleted;
    public event Action? LeaveRequested;

    public SnakeView()
    {
        InitializeComponent();
        Board.Game = _game;
        _clock.Tick += (_, _) =>
        {
            var before = _game.LevelsCompleted;
            _game.Step();
            Refresh();
            if (_game.LevelsCompleted > before) LevelCompleted?.Invoke(_game.LevelsCompleted);
        };
    }

    /// <summary>Names the buttons of whatever is being used to play.</summary>
    /// <param name="accept">The controller's main button, or null for a keyboard.</param>
    /// <param name="back">Its button for leaving.</param>
    public void UseController(string? accept, string? back)
    {
        _withPad = accept is not null;
        _goButton = accept ?? "Space";
        Help.Text = _withPad
            ? $"D-pad or left stick to steer. {accept} to pause. {back} to leave."
            : "Arrow keys or WASD to steer. Space to pause. Esc to leave.";
        Refresh();
    }

    public void Open(int best)
    {
        _best = best;
        _newBest = false;
        _game.Reset();
        Refresh();
    }

    /// <summary>Freezes the game, for when the window loses focus or this page is left.</summary>
    public void Pause()
    {
        if (_game.State != SnakeState.Playing) return;
        _game.Pause();
        Refresh();
    }

    public void Press(Key key, bool isRepeat)
    {
        switch (key)
        {
            case Key.Escape:
                Pause();
                LeaveRequested?.Invoke();
                return;
            case Key.Up or Key.W: Steer(0, -1); break;
            case Key.Down or Key.S: Steer(0, 1); break;
            case Key.Left or Key.A: Steer(-1, 0); break;
            case Key.Right or Key.D: Steer(1, 0); break;
            case Key.Space or Key.Enter when !isRepeat:
                if (_game.State == SnakeState.Playing) _game.Pause();
                else if (_game.State == SnakeState.Over) Open(_best);
                else _game.Start();
                break;
            default: return;
        }
        Refresh();
    }

    private void Steer(int x, int y)
    {
        // Not after a crash: the key that was held at that moment would restart the game straight away.
        if (_game.State == SnakeState.Over) return;
        _game.Turn(x, y);
        _game.Start();
    }

    private void Refresh()
    {
        if (_game.State == SnakeState.Over && _game.Score > _best)
        {
            _best = _game.Score;
            _newBest = true;
            NewBest?.Invoke(_best);
        }

        _clock.Interval = _game.StepTime;
        _clock.IsEnabled = _game.State == SnakeState.Playing;
        Level.Text = $"Level {_game.Level}";
        Score.Text = $"Score {_game.Score}";
        Best.Text = $"Best {Math.Max(_best, _game.Score)}";

        Message.Visibility = _game.State == SnakeState.Playing ? Visibility.Collapsed : Visibility.Visible;
        (MessageTitle.Text, MessageText.Text) = _game.State switch
        {
            SnakeState.Ready => ("Ready?", _withPad ? "Press a direction to start" : "Press an arrow key to start"),
            SnakeState.Paused => ("Paused", $"Press {_goButton} to carry on"),
            _ when _newBest => ($"New best: {_game.Score}", $"Press {_goButton} to play again"),
            _ => ("Game over", $"You scored {_game.Score}. Press {_goButton} to play again"),
        };
        Board.InvalidateVisual();
    }
}
