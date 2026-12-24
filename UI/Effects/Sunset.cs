using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GameLauncher.UI.Effects;

/// <summary>
/// Two spots of neon light, one pink and one purple, that chase each other around a rounded rectangle.
/// Sits behind its parent's content, so only the light spilling past the edge shows. Uses moving gradients
/// instead of blur effects, which keeps it cheap.
/// </summary>
public sealed class SunsetGlow : Effect
{
    private readonly double _radius, _reach, _strength;
    private readonly TimeSpan _lap;
    private readonly List<AnimationClock> _clocks = [];
    private readonly (RadialGradientBrush Halo, RadialGradientBrush Edge)[] _lights;

    /// <param name="radius">Corner radius of the thing being lit.</param>
    /// <param name="reach">How far the light spills out.</param>
    /// <param name="colors">For the user's own theme. The sunset's pink and purple if left out.</param>
    public SunsetGlow(double radius, double reach, double secondsPerLap, double strength = 1, (Color First, Color Second)? colors = null)
    {
        (_radius, _reach, _strength, _lap) = (radius, reach, strength, TimeSpan.FromSeconds(secondsPerLap));
        _lights = colors is { } own
            ? [(Halo(own.First), Edge(own.First)), (Halo(own.Second), Edge(own.Second))]
            : [(Halo(Palette.HotPink), Edge(Palette.HotPink)), (Halo(Palette.Purple), Edge(Palette.Magenta))];
    }

    protected override void Start()
    {
        var path = PathGeometry.CreateFromGeometry(new RectangleGeometry(new Rect(RenderSize), _radius, _radius));
        path.Freeze();
        for (var i = 0; i < _lights.Length; i++)
        {
            var travel = new PointAnimationUsingPath
            {
                PathGeometry = path,
                Duration = _lap,
                BeginTime = -_lap * i / _lights.Length, // Start on opposite sides.
                RepeatBehavior = RepeatBehavior.Forever,
            };
            Timeline.SetDesiredFrameRate(travel, Motion.Frames(30));

            var clock = travel.CreateClock();
            foreach (var brush in new[] { _lights[i].Halo, _lights[i].Edge })
            {
                brush.ApplyAnimationClock(RadialGradientBrush.CenterProperty, clock);
                brush.ApplyAnimationClock(RadialGradientBrush.GradientOriginProperty, clock);
            }
            _clocks.Add(clock);
        }
        InvalidateVisual();
    }

    protected override void Stop()
    {
        foreach (var clock in _clocks) clock.Controller?.Remove();
        _clocks.Clear();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(RenderSize);
        var spill = Rect.Inflate(bounds, _reach, _reach);
        var edge = Rect.Inflate(bounds, 0.75, 0.75);
        foreach (var light in _lights) dc.DrawRectangle(light.Halo, null, spill);
        foreach (var light in _lights) dc.DrawRoundedRectangle(null, new Pen(light.Edge, 2.5), edge, _radius + 0.75, _radius + 0.75);
    }

    private RadialGradientBrush Halo(Color color) => Spot(_reach,
    [
        new(WithAlpha(color, 0.85 * _strength), 0),
        new(WithAlpha(color, 0.48 * _strength), 0.25),
        new(WithAlpha(color, 0.17 * _strength), 0.55),
        new(WithAlpha(color, 0.04 * _strength), 0.8),
        new(WithAlpha(color, 0), 1),
    ]);

    private RadialGradientBrush Edge(Color color) => Spot(_reach * 2.6,
    [
        new(Mix(color, Colors.White, 0.55), 0),
        new(color, 0.25),
        new(WithAlpha(color, 0.5), 0.6),
        new(WithAlpha(color, 0), 1),
    ]);

    private static RadialGradientBrush Spot(double radius, GradientStopCollection stops) => new(stops)
    {
        MappingMode = BrushMappingMode.Absolute,
        RadiusX = radius,
        RadiusY = radius,
    };

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}

/// <summary>A slow streak of sunset light drifting along the line under the search bar.</summary>
public sealed class SunsetStreak : Effect
{
    private const double StreakWidth = 220;
    private readonly TranslateTransform _slide = new();
    private readonly DrawingVisual _streak = new();
    private AnimationClock? _clock;

    private readonly Color _middle, _start, _end;

    public SunsetStreak() : this(Palette.HotPink, Palette.Purple, Palette.Orange) { }

    public SunsetStreak(Color middle, Color start, Color end)
    {
        (_middle, _start, _end) = (middle, start, end);
        ClipToBounds = true;
        _streak.Transform = _slide;
        AddVisualChild(_streak);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _streak;

    protected override void Start()
    {
        DrawStreak();
        var travel = new DoubleAnimation(0, Math.Max(0, ActualWidth - StreakWidth), TimeSpan.FromSeconds(9))
        {
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        Timeline.SetDesiredFrameRate(travel, Motion.Frames(30));
        _clock = travel.CreateClock();
        _slide.ApplyAnimationClock(TranslateTransform.XProperty, _clock);
    }

    protected override void Stop()
    {
        _clock?.Controller?.Remove();
        _clock = null;
    }

    private void DrawStreak()
    {
        var middle = ActualHeight / 2;
        var halo = new RadialGradientBrush(WithAlpha(_middle, 0.47), WithAlpha(_start, 0));
        var line = new LinearGradientBrush(
        [
            new(WithAlpha(_start, 0), 0),
            new(_start, 0.25),
            new(_middle, 0.5),
            new(_end, 0.72),
            new(WithAlpha(_end, 0), 1),
        ], 0);
        halo.Freeze();
        line.Freeze();

        using var dc = _streak.RenderOpen();
        dc.DrawEllipse(halo, null, new Point(StreakWidth / 2, middle), StreakWidth / 2, middle);
        dc.DrawRoundedRectangle(line, null, new Rect(0, middle - 1, StreakWidth, 2), 1, 1);
    }
}
