using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Library;
using GameLauncher.Platform;
using Microsoft.Win32;

namespace GameLauncher.UI;

/// <summary>Makes a dated .zip of a game's saves. Suggests where they are, but the user picks the folder.</summary>
public partial class BackupWindow : Window
{
    private const long Suspicious = 5L * 1024 * 1024 * 1024;

    private readonly Game _game;
    private readonly Settings _settings;
    private readonly CancellationTokenSource _cancel = new();
    private CancellationTokenSource _measuring = new();

    /// <param name="scale">How much the owner is enlarged, so this matches it in Theater.</param>
    public BackupWindow(Game game, Settings settings, Transform scale)
    {
        InitializeComponent();
        (_game, _settings) = (game, settings);
        Page.LayoutTransform = scale;
        Subject.Text = game.Name;
        SavesBox.Text = game.SavesFolder ?? "";
        BackupsBox.Text = settings.BackupFolder ?? "";
        ShowState();
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) =>
        {
            (GoButton.IsEnabled ? GoButton : (UIElement)SavesBox).Focus();
            if (game.SavesFolder is null) Suggest();
        };
        Closed += (_, _) =>
        {
            _cancel.Cancel();
            _measuring.Cancel();
        };
    }

    private static string Clean(TextBox box) => box.Text.Trim().Trim('"');

    private async void Suggest()
    {
        SavesNote.Text = "Looking for them…";
        var found = await Task.Run(() => SaveBackup.Guess(_game, SteamLibrary.FindSteam()));
        if (!IsLoaded) return;
        if (SavesBox.Text.Length > 0) return; // The user was faster.
        if (found.Count == 0)
        {
            SavesNote.Text = "Couldn't find them by name. Many games keep them in Documents, Saved Games or AppData.";
            return;
        }
        SavesNote.Text = found.Count == 1 ? "This looks like the one. Check that it's right:" : "One of these could be it:";
        foreach (var folder in found)
        {
            var row = new Button
            {
                Style = (Style)FindResource("ChipButton"), HorizontalAlignment = HorizontalAlignment.Left, ToolTip = folder,
                Content = new TextBlock { Text = folder, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 },
            };
            row.Click += (_, _) => SavesBox.Text = folder;
            Guesses.Children.Add(row);
        }
    }

    private async void OnSavesChanged(object sender, TextChangedEventArgs e)
    {
        ShowState();
        _measuring.Cancel();
        _measuring = new CancellationTokenSource();
        var cancel = _measuring.Token;
        var folder = Clean(SavesBox);
        if (folder.Length == 0) return;
        if (!Directory.Exists(folder))
        {
            SavesNote.Text = "There is no folder at that place.";
            return;
        }
        Guesses.Children.Clear();
        SavesNote.Text = "";
        try
        {
            var (count, bytes) = await Task.Run(() =>
            {
                var (n, size) = (0, 0L);
                foreach (var file in DiskSpace.Files(folder, cancel)) (n, size) = (n + 1, size + file.Length);
                return (n, size);
            }, cancel);
            SavesNote.Text = count == 0 ? "That folder is empty."
                : $"{(count == 1 ? "1 file" : $"{count:N0} files")}, {DiskSpace.Format(bytes)}." + (bytes > Suspicious ? " That's a lot for saves. Is it the right folder?" : "");
        }
        catch (OperationCanceledException) { }
    }

    private void OnBackupsChanged(object sender, TextChangedEventArgs e) => ShowState();

    /// <summary>What can be done with the folders as they are.</summary>
    private void ShowState()
    {
        var (saves, backups) = (Clean(SavesBox), Clean(BackupsBox));
        var inside = saves.Length > 0 && (FolderImport.Same(saves, backups) || FolderImport.IsInside(backups, saves));
        GoButton.IsEnabled = Directory.Exists(saves) && Path.IsPathFullyQualified(backups) && !inside;

        FileInfo? last = null;
        if (Path.IsPathFullyQualified(backups))
        {
            var mine = new DirectoryInfo(SaveBackup.FolderFor(backups, _game.Name));
            try { last = mine.Exists ? mine.EnumerateFiles("*.zip").MaxBy(f => f.LastWriteTimeUtc) : null; }
            catch (Exception e) when (Stores.IsReadError(e)) { }
        }
        OpenButton.Visibility = last is null ? Visibility.Collapsed : Visibility.Visible;
        BackupsNote.Text = inside ? "Pick a place outside the saves folder, or every backup would hold the ones before it."
            : last is not null ? $"Last backup: {last.LastWriteTime:g}. Earlier ones are kept."
            : "Each game gets a folder of its own in there. This is remembered for all games.";
    }

    private async void OnGo(object sender, RoutedEventArgs e)
    {
        var (saves, backups) = (Clean(SavesBox), Clean(BackupsBox));
        GoButton.IsEnabled = false;
        Say("Backing up…");
        try
        {
            var (file, count) = await Task.Run(() => SaveBackup.Create(saves, backups, _game.Name, DateTime.Now, _cancel.Token));
            _game.SavesFolder = saves;
            _settings.BackupFolder = backups;
            if (!IsLoaded) return;
            Say($"Done. {(count == 1 ? "1 file" : $"{count:N0} files")} saved as {Path.GetFileName(file)}.");
            CloseButton.Content = "Close";
            CloseButton.Focus();
        }
        catch (OperationCanceledException) { return; }
        catch (Exception x) when (Stores.IsReadError(x))
        {
            Say("No backup was made. " + x.Message + (x is IOException ? " If the game is open, close it and try again." : ""));
        }
        ShowState();
    }

    private void Say(string text)
    {
        Outcome.Text = text;
        Outcome.Visibility = Visibility.Visible;
    }

    private void OnOpen(object sender, RoutedEventArgs e) => GameRunner.Open(SaveBackup.FolderFor(Clean(BackupsBox), _game.Name));
    private void OnBrowseSaves(object sender, RoutedEventArgs e) => Browse(SavesBox, "Choose the folder with this game's saves");
    private void OnBrowseBackups(object sender, RoutedEventArgs e) => Browse(BackupsBox, "Choose where to keep backups");

    private void Browse(TextBox box, string title)
    {
        var picker = new OpenFolderDialog { Title = title };
        if (Directory.Exists(Clean(box))) picker.InitialDirectory = Clean(box);
        if (picker.ShowDialog(this) == true) box.Text = picker.FolderName;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
