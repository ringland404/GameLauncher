using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GameLauncher.UI.Effects;

/// <summary>
/// Base for everything that moves. Runs only while <see cref="Motion"/> allows it. When paused it fades out
/// completely, so no light can sit still on the OLED, and then stops its clock so nothing gets redrawn.
/// </summary>
public abstract class Effect : FrameworkElement
{
    private static readonly Duration FadeTime = TimeSpan.FromMilliseconds(260);
    private bool _wanted, _started, _leaving;

    protected Effect()
    {
        IsHitTestVisible = false;
        Opacity = 0;
        SizeChanged += (_, _) => { if (_wanted) { End(); Begin(); } };
        Loaded += (_, _) => { Motion.Changed += OnMotionChanged; Update(); };
        Unloaded += (_, _) => { Motion.Changed -= OnMotionChanged; End(); };
        IsVisibleChanged += (_, _) => { if (IsLoaded) Update(); };
    }

    /// <summary>How long <see cref="Leave"/> takes.</summary>
    protected virtual Duration LeaveTime => FadeTime;

    /// <summary>Whether it may be on screen now.</summary>
    protected virtual bool Runs => Motion.Enabled;

    protected abstract void Start();
    protected abstract void Stop();

    /// <summary>Fades out, then calls back so the owner can drop this element.</summary>
    public void Leave(Action done)
    {
        _leaving = true;
        var fade = new DoubleAnimation(0, LeaveTime);
        fade.Completed += (_, _) => done();
        BeginAnimation(OpacityProperty, fade);
    }

    private void OnMotionChanged(bool enabled) => Update();

    private void Update()
    {
        if (_leaving) return;
        if (!IsVisible)
        {
            End(); // On a page that isn't showing: no need to fade, just stop.
            return;
        }
        var enabled = Runs;
        var fade = new DoubleAnimation(enabled ? 1 : 0, FadeTime);
        if (enabled) Begin();
        else fade.Completed += (_, _) => { if (!Runs) End(); };
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Starts once, however often it is asked. A second start would leave the first clock ticking for good.</summary>
    private void Begin()
    {
        _wanted = true;
        if (_started || ActualWidth < 1 || ActualHeight < 1) return; // With no size yet, SizeChanged calls this again.
        _started = true;
        Start();
    }

    private void End()
    {
        _wanted = false;
        if (!_started) return;
        _started = false;
        Stop();
    }

    protected static Color WithAlpha(Color c, double alpha) => Color.FromArgb((byte)(255 * Math.Clamp(alpha, 0, 1)), c.R, c.G, c.B);
}

/// <summary>
/// An effect drawn from scratch each frame as a pure function of time. Every particle's position comes from its
/// number and the clock, so there is no list of live particles to update or leak.
/// </summary>
/// <param name="framesPerSecond">In performance mode. See <see cref="Motion.Frames"/>.</param>
public abstract class TimedEffect(int framesPerSecond) : Effect
{
    private const double Day = 86400;
    private static readonly DependencyProperty TimeProperty = DependencyProperty.Register(
        "Time", typeof(double), typeof(TimedEffect), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private AnimationClock? _clock;

    protected override void Start()
    {
        // Starting a little way in means the effect is already in full swing when it appears.
        var time = new DoubleAnimation(20, 20 + Day, TimeSpan.FromSeconds(Day)) { RepeatBehavior = RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(time, Motion.Frames(framesPerSecond));
        _clock = time.CreateClock();
        ApplyAnimationClock(TimeProperty, _clock);
    }

    protected override void Stop()
    {
        _clock?.Controller?.Remove();
        _clock = null;
        ApplyAnimationClock(TimeProperty, null);
    }

    protected sealed override void OnRender(DrawingContext dc)
    {
        if (_clock is not null) Draw(dc, (double)GetValue(TimeProperty));
    }

    protected abstract void Draw(DrawingContext dc, double time);

    /// <summary>A repeatable random number from 0 to 1 for particle <paramref name="i"/> in its n-th life.</summary>
    protected static double Random(int i, int life, int property)
    {
        unchecked
        {
            var h = (uint)(i * 374761393) ^ (uint)(life * 668265263) ^ (uint)(property * 1274126177);
            h = (h ^ (h >> 13)) * 1103515245;
            h = (h ^ (h >> 16)) * 2246822519;
            return (h ^ (h >> 15)) / (double)uint.MaxValue;
        }
    }

    /// <summary>Which life a particle is in, and how far through it is from 0 to 1.</summary>
    protected static (int Life, double Age) Cycle(int i, double time, double seconds)
    {
        var c = time / seconds + Random(i, 0, 99);
        var life = (int)Math.Floor(c);
        return (life, c - life);
    }

    /// <summary>A point on the edge of a box, and the direction pointing away from it. u goes from 0 to 1 all the way round.</summary>
    protected static (Point At, Vector Out) Edge(Size box, double u)
    {
        var d = u * 2 * (box.Width + box.Height);
        if (d < box.Width) return (new(d, 0), new(0, -1));
        d -= box.Width;
        if (d < box.Height) return (new(box.Width, d), new(1, 0));
        d -= box.Height;
        if (d < box.Width) return (new(box.Width - d, box.Height), new(0, 1));
        return (new(0, box.Height - (d - box.Width)), new(-1, 0));
    }

    /// <summary>An outline whose colors slowly turn around the box.</summary>
    protected static void DrawTurningEdge(DrawingContext dc, Size box, double radius, double turns, GradientStopCollection colors, double width)
    {
        var angle = turns * 2 * Math.PI;
        var spin = new Vector(Math.Cos(angle), Math.Sin(angle)) * 0.7;
        var brush = new LinearGradientBrush(colors, new Point(0.5, 0.5) - spin, new Point(0.5, 0.5) + spin);
        dc.DrawRoundedRectangle(null, new Pen(brush, width), Rect.Inflate(new Rect(box), 0.75, 0.75), radius + 0.75, radius + 0.75);
    }
}
