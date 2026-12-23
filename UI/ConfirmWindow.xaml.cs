using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Platform;

namespace GameLauncher.UI;

/// <summary>Asks before something that can't be undone. Starts on Cancel, so a stray Enter or button press does no harm.</summary>
public partial class ConfirmWindow : Window
{
    private ConfirmWindow(string question, string action)
    {
        InitializeComponent();
        Question.Text = question;
        Yes.Content = action;
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) => No.Focus();
    }

    /// <param name="scale">How much the owner is enlarged, so this matches it in Theater.</param>
    public static bool Ask(Window owner, Transform scale, string question, string action)
    {
        var window = new ConfirmWindow(question, action) { Owner = owner };
        window.Page.LayoutTransform = scale;
        return window.ShowDialog() == true;
    }

    private void OnYes(object sender, RoutedEventArgs e) => DialogResult = true;
    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
