namespace GameLauncher.Snake;

/// <summary>
/// A snake that lives in the gaps of a grid of tiles and keeps to the rules of the game: it starts small, grows with
/// every snack and never touches itself. Knows nothing about drawing.
/// </summary>
/// <remarks>
/// It can't get stuck, because it always knows a ring: a closed way around, longer than its body, that it could follow
/// for good with its head behind its own tail. It only goes for a snack if there is a new ring to follow from there.
/// </remarks>
public sealed class GutterSnake(int? seed = null)
{
    private const double StartLength = 56, GrowPerSnack = 42, MaxLength = 2400;
    private const double MostGrowth = 200; // At once, when it has to regrow in a grid of another shape.
    private const double Clearance = 24; // Kept between the head and the tail.
    private const double Speed = 165, HurrySpeed = 700, LookAroundSeconds = 0.7;
    private const int Tries = 12;

    private readonly Random _random = seed is { } s ? new Random(s) : new Random();
    private readonly List<Cell> _trail = []; // Crossings behind the head, newest first.
    private readonly Queue<Cell> _ring = new(); // Crossings ahead. Each one passed goes to the back.
    private int _columns, _rows;
    private double _stepX, _stepY, _gap, _top, _bottom = 600, _wait;
    private (double Top, double Bottom) _placedFor;
    private Cell _from, _to, _snackFrom, _snackTo;
    private double _along; // How far from _from toward _to, in pixels.
    private double _snackAlong;
    private double _earned = StartLength; // What it has eaten its way to.
    private double _planned = StartLength; // What it is growing to now. Every way ahead has room for this.
    private bool _hunting; // The way ahead leads to the snack.
    private int _circling; // Crossings passed while waiting for a way to open.

    public bool Alive => _columns > 0 && _rows > 0;
    public double Length { get; private set; } = StartLength;
    public int Eaten { get; private set; }
    public double SinceSnack { get; private set; } = 99;
    public bool Searching => _wait > 0;
    public (double X, double Y) Head => On(_from, _to, _along);
    public (double X, double Y) Heading => (_to.X - _from.X, _to.Y - _from.Y);
    public (double X, double Y) Snack => On(_snackFrom, _snackTo, _snackAlong);

    /// <summary>A small grid has no room for a long snake.</summary>
    private double Longest => Math.Min(MaxLength, 0.45 * (_columns + 1) * (_rows + 1) * (_stepX + _stepY) / 2);

    /// <summary>Tells it the shape of the grid. In a changed one it starts over at the edge of the view, and soon has its size back.</summary>
    public void Fit(int columns, int rows, double stepX, double stepY, double gap)
    {
        if (columns == _columns && rows == _rows && stepX == _stepX && stepY == _stepY) return;
        (_columns, _rows, _stepX, _stepY, _gap) = (columns, rows, stepX, stepY, gap);
        _trail.Clear();
        _ring.Clear();
        if (!Alive) return;

        var row = Math.Clamp((int)Math.Round((_top + _bottom) / 2 / stepY), 0, rows);
        var beside = row < rows ? row + 1 : row - 1;
        (_from, _to) = (new(0, row), new(1, row));
        _along = Length = _planned = StartLength;
        _trail.Add(_from);
        foreach (var cell in new Cell[] { new(1, beside), new(0, beside), _from, _to }) _ring.Enqueue(cell); // Around the nearest tile.
        PlaceSnack();
    }

    /// <summary>Tells it which part of the grid can be seen, so that is where the snacks turn up.</summary>
    public void Look(double top, double bottom) => (_top, _bottom) = (top, bottom);

    public void Move(double seconds)
    {
        if (!Alive) return;
        SinceSnack += seconds;
        if (_wait > 0)
        {
            _wait -= seconds;
            return;
        }

        // Scrolled away? It hurries back into view.
        var visible = IsVisible(Head.Y);
        if (!visible && !IsVisible(Snack.Y) && _placedFor != (_top, _bottom)) PlaceSnack();
        var left = (visible ? Speed : HurrySpeed) * seconds;

        while (left > 0)
        {
            // It may come across the snack from either side.
            if ((_from, _to) == (_snackTo, _snackFrom))
                (_snackFrom, _snackTo, _snackAlong) = (_from, _to, Span(_from, _to) - _snackAlong);
            var hasSnack = (_from, _to) == (_snackFrom, _snackTo) && _along <= _snackAlong;
            var goal = hasSnack ? _snackAlong : Span(_from, _to);
            var step = Math.Min(left, goal - _along);
            _along += step;
            left -= step;
            Length = Math.Min(_planned, Length + step); // While it grows, the tail stays where it is.
            if (_along < goal) break;

            if (hasSnack)
            {
                Eaten++;
                SinceSnack = 0;
                _earned = Math.Min(MaxLength, _earned + GrowPerSnack);
                _wait = LookAroundSeconds;
                PlaceSnack();
                break;
            }

            // At a crossing: take the next turn.
            _trail.Insert(0, _to);
            var next = _ring.Dequeue();
            _ring.Enqueue(next);
            (_from, _to, _along) = (_to, next, 0);
            if (_hunting) continue;
            if (++_circling > _ring.Count) PlaceSnack();
            else _hunting = Hunt(_snackFrom, _snackTo, _snackAlong);
        }
        Trim();
    }

    /// <summary>Points along the body, a fixed distance apart, starting at the head.</summary>
    public IEnumerable<(double X, double Y)> Along(double spacing)
    {
        var at = Head;
        yield return at;
        var need = spacing;
        foreach (var corner in _trail.Select(At))
        {
            var (dx, dy) = (corner.X - at.X, corner.Y - at.Y);
            var distance = Math.Abs(dx) + Math.Abs(dy); // Every stretch is straight across or straight down.
            var done = 0.0;
            while (distance - done >= need)
            {
                done += need;
                need = spacing;
                yield return (at.X + dx * done / distance, at.Y + dy * done / distance);
            }
            need -= distance - done;
            at = corner;
        }
    }

    /// <summary>Forgets the crossings that the tail has left behind.</summary>
    private void Trim()
    {
        var total = _along;
        for (var i = 0; i < _trail.Count; i++)
        {
            if (i > 0) total += Span(_trail[i - 1], _trail[i]);
            if (total <= Length) continue;
            _trail.RemoveRange(i + 1, _trail.Count - i - 1);
            return;
        }
    }

    private bool IsVisible(double y) => y >= _top - _gap && y <= _bottom + _gap;

    /// <summary>Puts a snack where the user can see it, off the snake's body, and if possible where it can go right away.</summary>
    private void PlaceSnack()
    {
        _placedFor = (_top, _bottom);
        _circling = 0;
        var body = new HashSet<(Cell, Cell)> { Key(_from, _to) };
        for (var i = 0; i + 1 < _trail.Count; i++) body.Add(Key(_trail[i], _trail[i + 1]));

        var free = new List<(Cell From, Cell To)>();
        for (var y = 0; y <= _rows; y++)
        {
            for (var x = 0; x <= _columns; x++)
            {
                if (x < _columns) free.Add((new(x, y), new(x + 1, y)));
                if (y < _rows) free.Add((new(x, y), new(x, y + 1)));
            }
        }
        free.RemoveAll(g => body.Contains(g));
        double Middle((Cell From, Cell To) g) => (At(g.From).Y + At(g.To).Y) / 2;
        var choices = free.Where(g => Middle(g) > _top + 20 && Middle(g) < _bottom - 20).ToArray();
        if (choices.Length == 0) choices = [.. free];
        _random.Shuffle(choices);

        foreach (var (a, b) in choices.Take(Tries))
        {
            (_snackFrom, _snackTo, _snackAlong) = (a, b, (0.25 + 0.5 * _random.NextDouble()) * Span(a, b));
            if (_hunting = Hunt(a, b, _snackAlong)) return;
        }
        // Nothing within reach yet. It follows its ring, and tries again at every crossing.
    }

    /// <summary>Finds a way to a snack, with room to grow if it can.</summary>
    private bool Hunt(Cell a, Cell b, double along)
    {
        var grown = Math.Max(_planned, Math.Min(Math.Min(_earned, Longest), _planned + MostGrowth));
        return Hunt(a, b, along, grown) || (grown > _planned && Hunt(a, b, along, _planned));
    }

    private bool Hunt(Cell a, Cell b, double along, double length)
    {
        var start = Span(_from, _to) - _along;
        var body = Distances(_trail, _along);
        bool IsClear(Cell cell, double far) => !body.TryGetValue(cell, out var behind) || behind + far > length + Clearance;
        if (!IsClear(_to, start)) return false; // Right behind its own tail: no room to grow now.
        var (cost, before) = Explore(_to, _from, start, IsClear);

        var ends = new[] { (Near: a, Far: b, Into: along), (Near: b, Far: a, Into: Span(a, b) - along) }
            .Where(e => cost.ContainsKey(e.Near)).OrderBy(e => cost[e.Near] + e.Into);
        foreach (var (near, far, _) in ends)
        {
            // It has to run on past the snack to the next crossing, so that one must be clear by then too.
            var route = Route(before, _to, near);
            var arrives = cost[near] + Span(near, far);
            if (far == _from && near == _to || route.Contains(far) || !IsClear(far, arrives)) continue;

            route.Add(far);
            if (RingFrom(route, length) is not { } ring) continue;
            _ring.Clear();
            foreach (var cell in ring) _ring.Enqueue(cell);
            _planned = length;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Completes a route to a ring, by finding a way from its end back to the body as it will lie by then. From there on
    /// it can follow itself. Returns null if there is none.
    /// </summary>
    /// <param name="route">The crossings to pass, starting with the one ahead.</param>
    private List<Cell>? RingFrom(List<Cell> route, double length)
    {
        // What lies behind its first own crossing point is long gone when it gets there.
        var seen = new HashSet<Cell>();
        var body = Enumerable.Reverse(route).Concat(_trail).TakeWhile(seen.Add).ToList();
        var behind = Distances(body, 0);
        var ahead = behind[_to]; // Joining the body any closer than this would leave the crossing ahead out of the ring.

        var (cost, before) = Explore(body[0], body[1], 0, (cell, _) => !behind.ContainsKey(cell));
        Cell? leave = null, join = null;
        var best = double.MaxValue;
        foreach (var (cell, far) in cost)
        {
            foreach (var next in Neighbors(cell))
            {
                if (next == before[cell] || !behind.TryGetValue(next, out var back)) continue;
                var ring = far + Span(cell, next) + back;
                if (back < ahead || ring <= length + Clearance || ring >= best) continue;
                (leave, join, best) = (cell, next, ring);
            }
        }
        if (leave is not { } last || join is not { } meets) return null;

        var whole = body.Take(body.IndexOf(meets) + 1).Reverse().Concat(Route(before, body[0], last).Skip(1)).ToList(); // Once around.
        var here = whole.IndexOf(_to);
        return [.. whole.Skip(here + 1), .. whole.Take(here + 1)];
    }

    /// <summary>Dijkstra from a crossing, never straight back to where it came from.</summary>
    /// <param name="isFree">Whether a crossing can be entered after so many pixels.</param>
    private (Dictionary<Cell, double> Cost, Dictionary<Cell, Cell> Before) Explore(Cell start, Cell cameFrom, double far, Func<Cell, double, bool> isFree)
    {
        var cost = new Dictionary<Cell, double> { [start] = far };
        var before = new Dictionary<Cell, Cell> { [start] = cameFrom };
        var open = new PriorityQueue<Cell, double>();
        var settled = new HashSet<Cell>();
        open.Enqueue(start, far);
        while (open.TryDequeue(out var at, out _))
        {
            if (!settled.Add(at)) continue;
            foreach (var next in Neighbors(at))
            {
                var price = cost[at] + Span(at, next);
                if (next == before[at] || cost.TryGetValue(next, out var known) && known <= price || !isFree(next, price)) continue;
                cost[next] = price;
                before[next] = at;
                open.Enqueue(next, price);
            }
        }
        return (cost, before);
    }

    /// <summary>The crossings from where a search started up to one it found.</summary>
    private static List<Cell> Route(Dictionary<Cell, Cell> before, Cell start, Cell end)
    {
        var route = new List<Cell>();
        for (var at = end; at != start; at = before[at]) route.Add(at);
        route.Add(start);
        route.Reverse();
        return route;
    }

    /// <summary>How far behind the head each crossing lies.</summary>
    private Dictionary<Cell, double> Distances(List<Cell> trail, double first)
    {
        var distances = new Dictionary<Cell, double>();
        for (var i = 0; i < trail.Count; i++)
        {
            if (i > 0) first += Span(trail[i - 1], trail[i]);
            distances.TryAdd(trail[i], first);
        }
        return distances;
    }

    private static (Cell, Cell) Key(Cell a, Cell b) => a.X + a.Y < b.X + b.Y ? (a, b) : (b, a);

    private IEnumerable<Cell> Neighbors(Cell c)
    {
        if (c.X < _columns) yield return new(c.X + 1, c.Y);
        if (c.Y < _rows) yield return new(c.X, c.Y + 1);
        if (c.X > 0) yield return new(c.X - 1, c.Y);
        if (c.Y > 0) yield return new(c.X, c.Y - 1);
    }

    private double Span(Cell a, Cell b) => a.Y == b.Y ? _stepX : _stepY;
    private (double X, double Y) At(Cell c) => (c.X * _stepX - _gap / 2, c.Y * _stepY - _gap / 2);
    private (double X, double Y) On(Cell a, Cell b, double along)
    {
        var (x, y) = At(a);
        return (x + Math.Sign(b.X - a.X) * along, y + Math.Sign(b.Y - a.Y) * along);
    }
}