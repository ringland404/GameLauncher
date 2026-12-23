using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GameLauncher.UI;

/// <summary>
/// Scrolling with the mouse wheel and touchpad, for every scroll area. WPF by itself moves a full step for each message,
/// however small. That suits a mouse wheel, but touchpads send a stream of tiny ones, so everything would fly past.
/// </summary>
public static class Scrolling
{
    /// <summary>What one message from a mouse wheel does, the same as WPF's own step.</summary>
    private const double WheelStep = 48;
    /// <summary>How far a touchpad goes for the finger movement that equals one notch of a wheel.</summary>
    private const double TouchpadStep = 36;

    public static void Start() =>
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnWheel));

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var view = (ScrollViewer)sender;
        if (e.Handled || view.ComputedVerticalScrollBarVisibility != Visibility.Visible) return;
        // Windows doesn't say which of the two it was, but a wheel only sends whole notches.
        var isWheel = e.Delta % Mouse.MouseWheelDeltaForOneLine == 0;
        var distance = isWheel ? Math.Sign(e.Delta) * WheelStep : e.Delta * TouchpadStep / Mouse.MouseWheelDeltaForOneLine;
        view.ScrollToVerticalOffset(view.VerticalOffset - distance);
        view.UpdateLayout(); // Otherwise a second message in the same frame would start from the old place.
        e.Handled = true;
    }
}
