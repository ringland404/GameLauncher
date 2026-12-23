namespace GameLauncher.Snake;

/// <summary>
/// A snake that lives in the gaps of a grid of tiles. It picks a snack, works out the shortest way there along the
/// gaps, avoiding its own body where it can, eats, grows, and looks for the next one. Knows nothing about drawing.
/// </summary>
public sealed class GutterSnake(int? seed = null)
{
    private const double StartLength = 900, MaxLength = 2400, GrowPerSnack = 90;
    private const double Speed = 165, HurrySpeed = 700, LookAroundSeconds = 0.7;

    private readonly Random _random = seed is { } s ? new Random(s) : new Random();
    private readonly List<(double X, double Y)> _trail = []; // Corners behind the head, newest first.
    private readonly List<Cell> _route = []; // Crossings still ahead.
    private int _columns, _rows;
    private double _stepX, _stepY, _gap, _top, _bottom = 600, _wait;
    private Cell _from, _to, _snackFrom, _snackTo;
    private double _along; // How far from _from toward _to, in pixels.
    private double _snackAlong;

    public bool Alive => _columns > 0 && _rows > 0;
    public double Length { get; private set; } = StartLength;
    public int Eaten { get; private set; }
    public double SinceSnack { get; private set; } = 99;
    public bool Searching => _wait > 0;
    public (double X, double Y) Head => On(_from, _to, _along);
    public (double X, double Y) Heading => (_to.X - _from.X, _to.Y - _from.Y);
    public (double X, double Y) Snack => On(_snackFrom, _snackTo, _snackAlong);

    /// <summary>Tells it the shape of the grid. A changed shape starts it over at the edge of the view.</summary>
    public void Fit(int columns, int rows, double stepX, double stepY, double gap)
    {
        if (columns == _columns && rows == _rows && stepX == _stepX && stepY == _stepY) return;
        (_columns, _rows, _stepX, _stepY, _gap) = (columns, rows, stepX, stepY, gap);
        _trail.Clear();
        _route.Clear();
        if (!Alive) return;

        var row = Math.Clamp((int)Math.Round((_top + _bottom) / 2 / stepY), 0, rows);
        _from = new Cell(0, row);
        _to = new Cell(1, row);
        _along = 0;
        _trail.Add(At(_from));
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
        if (!visible && !IsVisible(Snack.Y)) PlaceSnack();
        var left = (visible ? Speed : HurrySpeed) * seconds;

        while (left > 0)
        {
            var hasSnack = _from == _snackFrom && _to == _snackTo && _along <= _snackAlong;
            var goal = hasSnack ? _snackAlong : Span(_from, _to);
            var step = Math.Min(left, goal - _along);
            _along += step;
            left -= step;
            if (_along < goal) break;

            if (hasSnack)
            {
                Eaten++;
                SinceSnack = 0;
                Length = Math.Min(MaxLength, Length + GrowPerSnack);
                _wait = LookAroundSeconds;
                PlaceSnack();
                break;
            }

            // At a crossing: take the next turn.
            _trail.Insert(0, At(_to));
            var next = _route.Count > 0 ? _route[0] : Neighbors(_to).First(n => n != _from);
            if (_route.Count > 0) _route.RemoveAt(0);
            (_from, _to, _along) = (_to, next, 0);
        }
        Trim();
    }

    /// <summary>Points along the body, a fixed distance apart, starting at the head.</summary>
    public IEnumerable<(double X, double Y)> Along(double spacing)
    {
        var at = Head;
        yield return at;
        var need = spacing;
        foreach (var corner in _trail)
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

    private void Trim()
    {
        var total = 0.0;
        var at = Head;
        for (var i = 0; i < _trail.Count; i++)
        {
            total += Math.Abs(_trail[i].X - at.X) + Math.Abs(_trail[i].Y - at.Y);
            at = _trail[i];
            if (total <= Length) continue;
            _trail.RemoveRange(i + 1, _trail.Count - i - 1);
            return;
        }
    }

    private bool IsVisible(double y) => y >= _top - _gap && y <= _bottom + _gap;

    private void PlaceSnack()
    {
        var gaps = new List<(Cell From, Cell To)>();
        for (var y = 0; y <= _rows; y++)
        {
            for (var x = 0; x <= _columns; x++)
            {
                if (x < _columns) gaps.Add((new(x, y), new(x + 1, y)));
                if (y < _rows) gaps.Add((new(x, y), new(x, y + 1)));
            }
        }
        // Not in the gap it is in now, and somewhere the user can see it. Falls back to anywhere if nothing fits.
        bool Current((Cell From, Cell To) g) => g == (_from, _to) || g == (_to, _from);
        double Middle((Cell From, Cell To) g) => (At(g.From).Y + At(g.To).Y) / 2;
        var choices = gaps.Where(g => !Current(g) && Middle(g) > _top + 20 && Middle(g) < _bottom - 20).ToList();
        if (choices.Count == 0) choices = gaps.Where(g => !Current(g)).ToList();

        var (a, b) = choices[_random.Next(choices.Count)];
        var share = 0.25 + 0.5 * _random.NextDouble();
        Plan(a, b, share);
    }

    /// <summary>Dijkstra from the crossing ahead to either end of the snack's gap.</summary>
    private void Plan(Cell a, Cell b, double share)
    {
        var body = BodyGaps();
        var cost = new Dictionary<Cell, double> { [_to] = 0 };
        var before = new Dictionary<Cell, Cell> { [_to] = _from };
        var open = new PriorityQueue<Cell, double>();
        open.Enqueue(_to, 0);
        var settled = new HashSet<Cell>();

        while (open.TryDequeue(out var at, out _))
        {
            if (!settled.Add(at)) continue;
            foreach (var next in Neighbors(at))
            {
                if (next == before[at]) continue; // It can't turn around on the spot.
                var price = cost[at] + Span(at, next) + (body.Contains(Key(at, next)) ? 1500 : 0);
                if (cost.TryGetValue(next, out var known) && known <= price) continue;
                cost[next] = price;
                before[next] = at;
                open.Enqueue(next, price);
            }
        }

        // Arrive from whichever end is cheaper, as long as that isn't a U-turn into the gap.
        double Total(Cell near, Cell far, double rest) =>
            cost.TryGetValue(near, out var c) && before[near] != far ? c + rest * Span(near, far) : double.MaxValue;
        var fromA = Total(a, b, share);
        var fromB = Total(b, a, 1 - share);
        if (fromA == double.MaxValue && fromB == double.MaxValue) (a, b) = (_to, Neighbors(_to).First(n => n != _from));
        else if (fromB < fromA) (a, b, share) = (b, a, 1 - share);

        (_snackFrom, _snackTo, _snackAlong) = (a, b, share * Span(a, b));
        _route.Clear();
        _route.Add(b);
        for (var at = a; at != _to; at = before[at]) _route.Insert(0, at);
    }

    /// <summary>The gaps its body lies in.</summary>
    private HashSet<(Cell, Cell)> BodyGaps()
    {
        var gaps = new HashSet<(Cell, Cell)> { Key(_from, _to) };
        for (var i = 0; i + 1 < _trail.Count; i++) gaps.Add(Key(Nearest(_trail[i]), Nearest(_trail[i + 1])));
        return gaps;
    }

    private Cell Nearest((double X, double Y) p) =>
        new((int)Math.Round((p.X + _gap / 2) / _stepX), (int)Math.Round((p.Y + _gap / 2) / _stepY));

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
