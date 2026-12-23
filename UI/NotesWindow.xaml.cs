using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Library;
using GameLauncher.Platform;

namespace GameLauncher.UI;

/// <summary>A small text box for one game. There is no Cancel: whatever is in it is kept, so nothing typed gets lost.</summary>
public partial class NotesWindow : Window
{
    /// <summary>What was written, or null if it is empty.</summary>
    public string? Note => NoteBox.Text.Trim() is { Length: > 0 } text ? text : null;

    public NotesWindow(Game game, Transform scale)
    {
        InitializeComponent();
        Page.LayoutTransform = scale;
        Subject.Text = game.Name;
        NoteBox.Text = game.Note ?? "";
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) =>
        {
            NoteBox.Focus();
            NoteBox.CaretIndex = NoteBox.Text.Length;
        };
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) =>
        Hint.Visibility = NoteBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
