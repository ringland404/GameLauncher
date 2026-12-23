namespace GameLauncher.Input;

public enum PadAttention
{
    /// <summary>Not listening at all, and every controller let go. For when a game or another program has the screen.</summary>
    Off,
    /// <summary>A few looks per second, just enough to notice a button that wakes a dimmed launcher.</summary>
    Low,
    Full,
}

/// <summary>
/// Watches all connected controllers from one thread and reports what they press. The thread sleeps for good while
/// nobody is listening, and looks for new controllers only when Windows says that a device changed, or every few seconds
/// while the launcher is in use without one.
/// </summary>
public sealed class Gamepads
{
    private const int FullMs = 15, LowMs = 120, SearchMs = 5000;
    private const long RepeatAfterMs = 380, RepeatEveryMs = 110, ReleaseMs = 800;

    private readonly Action<Action> _post;
    private readonly AutoResetEvent _wake = new(false);
    private readonly List<IPad> _pads = [];
    private Thread? _thread;
    private volatile PadAttention _attention;
    private long _searchUntil; // Devices can take a moment to be ready after Windows announces them.
    private IPad? _active;
    private long _activeUntil, _nextRepeat;
    private PadButton _held;
    private bool? _saidPlayStation;

    /// <summary>A button went down, or a direction is being held (the second value is true then).</summary>
    public event Action<PadButton, bool>? Pressed;
    /// <summary>The right stick, from -1 to 1 with up positive. Raised continuously while it is tilted.</summary>
    public event Action<float>? Scrolled;
    /// <summary>The kind of controller in use: true for PlayStation, false for Xbox, null when none is connected.</summary>
    public event Action<bool?>? KindChanged;

    /// <param name="post">Runs an action on the window's thread. Every event is raised through it.</param>
    public Gamepads(Action<Action> post) => _post = post;

    public PadAttention Attention
    {
        get => _attention;
        set
        {
            if (_attention == value) return;
            _attention = value;
            if (value != PadAttention.Off && _thread is null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "Controllers" };
                _thread.Start();
            }
            _wake.Set();
        }
    }

    /// <summary>Call when Windows reports that a device was added or removed.</summary>
    public void DevicesChanged()
    {
        Volatile.Write(ref _searchUntil, Environment.TickCount64 + 3000);
        _wake.Set();
    }

    private void Run()
    {
        long lastSearch = long.MinValue / 2;
        while (true)
        {
            var attention = _attention;
            if (attention == PadAttention.Off)
            {
                Release();
                _wake.WaitOne();
                lastSearch = long.MinValue / 2;
                continue;
            }

            var now = Environment.TickCount64;
            var changing = now < Volatile.Read(ref _searchUntil);
            if (now - lastSearch >= (changing ? 500 : SearchMs) && (changing || _pads.Count == 0))
            {
                lastSearch = now;
                Search();
            }
            Look(now);
            _wake.WaitOne(
                _pads.Count > 0 ? (attention == PadAttention.Full ? FullMs : LowMs) :
                changing ? 500 :
                attention == PadAttention.Full ? SearchMs : Timeout.Infinite);
        }
    }

    private void Search()
    {
        for (var slot = 0; slot < XboxPad.Slots; slot++)
        {
            if (_pads.Any(p => p is XboxPad x && x.Slot == slot)) continue;
            var pad = new XboxPad(slot);
            if (pad.Read(out _)) Add(pad);
        }
        foreach (var pad in PlayStationPad.FindNew(_pads)) Add(pad);
    }

    private void Add(IPad pad)
    {
        _pads.Add(pad);
        if (_saidPlayStation is null) SayKind(pad.IsPlayStation);
    }

    private void Release()
    {
        foreach (var pad in _pads) pad.Dispose();
        _pads.Clear();
        _active = null;
        // Whatever is down when listening starts again was meant for something else.
        _held = (PadButton)~0;
        _nextRepeat = long.MaxValue;
    }

    private void Look(long now)
    {
        for (var i = _pads.Count - 1; i >= 0; i--)
        {
            var pad = _pads[i];
            if (!pad.Read(out var state))
            {
                pad.Dispose();
                _pads.RemoveAt(i);
                if (_active == pad) (_active, _held) = (null, PadButton.None);
                if (_pads.Count == 0) SayKind(null);
                continue;
            }

            // Tools like DS4Windows show one controller twice. Only one is followed at a time, until it is put down.
            var pressed = state.Pressed(_active == pad || _active is null ? _held : PadButton.None);
            var busy = pressed != PadButton.None || state.Scroll != 0;
            if (_active != pad)
            {
                if (!busy || (_active is not null && now < _activeUntil)) continue;
                _active = pad;
                SayKind(pad.IsPlayStation);
            }
            if (busy) _activeUntil = now + ReleaseMs;
            Report(pressed, state.Scroll, now);
        }
        if (_active is null) _held = PadButton.None; // Nothing is down anywhere.
    }

    private void Report(PadButton pressed, float scroll, long now)
    {
        var fresh = pressed & ~_held;
        var directions = pressed & PadState.Directions;
        if ((fresh & PadState.Directions) != 0) _nextRepeat = now + RepeatAfterMs;
        else if (directions != 0 && (_held & directions) == directions && now >= _nextRepeat)
        {
            _nextRepeat = now + RepeatEveryMs;
            _post(() => Pressed?.Invoke(One(directions), true));
        }
        _held = pressed;

        for (var left = fresh; left != 0;)
        {
            var button = One(left);
            left &= ~button;
            _post(() => Pressed?.Invoke(button, false));
        }
        if (scroll != 0) _post(() => Scrolled?.Invoke(scroll));
    }

    private static PadButton One(PadButton buttons) => (PadButton)((int)buttons & -(int)buttons);

    private void SayKind(bool? isPlayStation)
    {
        if (_saidPlayStation == isPlayStation) return;
        _saidPlayStation = isPlayStation;
        _post(() => KindChanged?.Invoke(isPlayStation));
    }
}
