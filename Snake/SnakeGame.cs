namespace GameLauncher.Snake;

public readonly record struct Cell(int X, int Y);

public enum SnakeState { Ready, Playing, Paused, Over }

/// <summary>The rules of classic snake: eat, grow, and don't hit a wall or yourself. Knows nothing about drawing.</summary>
public sealed class SnakeGame
{
    public const int Columns = 26, Rows = 16;
    public const int SnacksPerLevel = 5;
    private const int StartLength = 4;

    private readonly Random _random;
    private readonly LinkedList<Cell> _body = new();
    private readonly HashSet<Cell> _taken = [];
    private readonly Queue<Cell> _turns = new();
    private Cell _heading;

    public SnakeState State { get; private set; }
    public int Score { get; private set; }
    public Cell Food { get; private set; }
    public Cell Heading => _heading;
    /// <summary>Head first.</summary>
    public IReadOnlyCollection<Cell> Body => _body;
    public int LevelsCompleted => Score / SnacksPerLevel;
    public int Level => LevelsCompleted + 1;
    /// <summary>Faster with each level, up to a limit.</summary>
    public TimeSpan StepTime => TimeSpan.FromMilliseconds(Math.Max(68, 135 - 7 * LevelsCompleted));

    public SnakeGame(int? seed = null)
    {
        _random = seed is { } s ? new Random(s) : new Random();
        Reset();
    }

    public void Reset()
    {
        _body.Clear();
        _taken.Clear();
        _turns.Clear();
        Score = 0;
        _heading = new(1, 0);
        for (var i = 0; i < StartLength; i++)
        {
            var cell = new Cell(Columns / 4 - i, Rows / 2);
            _body.AddLast(cell);
            _taken.Add(cell);
        }
        PlaceFood();
        State = SnakeState.Ready;
    }

    public void Start()
    {
        if (State is SnakeState.Ready or SnakeState.Paused) State = SnakeState.Playing;
    }

    public void Pause()
    {
        if (State == SnakeState.Playing) State = SnakeState.Paused;
    }

    /// <summary>Queues a turn. Two can wait, so a quick corner isn't lost between steps.</summary>
    public void Turn(int x, int y)
    {
        var last = _turns.Count > 0 ? _turns.Last() : _heading;
        var next = new Cell(x, y);
        var reversesOrRepeats = last.X == x && last.Y == y || last.X == -x && last.Y == -y;
        if (_turns.Count < 2 && !reversesOrRepeats) _turns.Enqueue(next);
    }

    public void Step()
    {
        if (State != SnakeState.Playing) return;
        if (_turns.TryDequeue(out var turn)) _heading = turn;

        var head = _body.First!.Value;
        var next = new Cell(head.X + _heading.X, head.Y + _heading.Y);
        var eats = next == Food;
        var tail = _body.Last!.Value;

        // The tail moves out of the way in the same step, unless the snake is growing.
        var hitsSelf = _taken.Contains(next) && (eats || next != tail);
        if (next.X < 0 || next.Y < 0 || next.X >= Columns || next.Y >= Rows || hitsSelf)
        {
            State = SnakeState.Over;
            return;
        }

        if (!eats)
        {
            _body.RemoveLast();
            _taken.Remove(tail);
        }
        _body.AddFirst(next);
        _taken.Add(next);
        if (!eats) return;

        Score++;
        if (_taken.Count == Columns * Rows) State = SnakeState.Over; // Nowhere left to grow: a perfect game.
        else PlaceFood();
    }

    private void PlaceFood()
    {
        var pick = _random.Next(Columns * Rows - _taken.Count);
        for (var i = 0; ; i++)
        {
            var cell = new Cell(i % Columns, i / Columns);
            if (!_taken.Contains(cell) && pick-- == 0)
            {
                Food = cell;
                return;
            }
        }
    }
}
