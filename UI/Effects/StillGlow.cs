using System.Windows;
using System.Windows.Media;

namespace GameLauncher.UI.Effects;

/// <summary>What lights up a tile or button while animations are off: an outline and a soft glow in the theme's colors, drawn once.</summary>
public sealed class StillGlow(double radius, double reach) : Effect
{
    private const int Layers = 12;

    protected override bool Runs => true;

    protected override void Start() => InvalidateVisual();
    protected override void Stop() { }

    protected override void OnRender(DrawingContext dc)
    {
        if (TryFindResource("PlayFill") is not Brush colors) return;
        for (var i = Layers; i > 0; i--)
        {
            // Many faint frames on top of each other, each a little smaller, add up to a soft edge.
            dc.PushOpacity(0.065);
            var spill = reach * i / Layers;
            dc.DrawRoundedRectangle(colors, null, Rect.Inflate(new Rect(RenderSize), spill, spill), radius + spill, radius + spill);
            dc.Pop();
        }
        dc.DrawRoundedRectangle(null, new Pen(colors, 2.5), Rect.Inflate(new Rect(RenderSize), 0.75, 0.75), radius + 0.75, radius + 0.75);
    }
}