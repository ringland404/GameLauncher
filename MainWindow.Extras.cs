using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using GameLauncher.Library;
using GameLauncher.Platform;
using GameLauncher.UI;

namespace GameLauncher;

/// <summary>What can be set for one game: launch options, mod profiles, status, notes and save backups. Also the user's own theme.</summary>
public partial class MainWindow
{
    private static readonly GameStatus[] Statuses = [GameStatus.Playing, GameStatus.Finished, GameStatus.Backlog, GameStatus.Dropped];

    /// <summary>Only games with this status are shown. None shows them all. Not saved, so no game ever seems lost.</summary>
    private GameStatus _onlyStatus;

    private void StartExtras()
    {
        SettingsPage.LaunchAnimationChanged += on =>
        {
            _store.Settings.LaunchAnimation = on;
            TrySave();
        };
        SettingsPage.ShowNotesChanged += on =>
        {
            _store.Settings.ShowNotes = on;
            TrySave();
        };
        SettingsPage.OpenFolderRequested += game =>
        {
            if (_padInUse) ShowNotice("That opens a Windows folder, which needs a mouse."); // A controller couldn't get back from it.
            else if (Directory.Exists(game.Folder)) GameRunner.Open(game.Folder);
        };
        SettingsPage.CustomThemeRequested += MakeTheme;
        SortButton.SizeChanged += (_, _) => Search.Padding = new Thickness(30, 0, SortButton.ActualWidth + 8, 0);
    }

    private void MakeTheme()
    {
        var dialog = new ThemeWindow(_store.Settings.CustomColors, Root.LayoutTransform) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _store.Settings.CustomColors = dialog.Chosen;
        _store.Settings.Theme = CustomTheme.Id;
        TrySave();
        UseTheme(Theming.Find(_store.Settings));
        ShowPage();
        if (_padInUse) Dispatcher.BeginInvoke(SettingsPage.FocusFirst, DispatcherPriority.Loaded);
    }

    // ---- Launch options and mod profiles --------------------------------------------------------

    /// <summary>The profile Play uses for this game, or the game's own options. Both are null unless the user set them.</summary>
    private static LaunchOptions? UsualWay(Game game) => game.Ways?.Find(w => w.Name == game.PlayWith) ?? game.Launch;

    private static IEnumerable<(string Text, LaunchOptions? Way)> WaysToPlay(Game game) =>
        [("Play vanilla", game.Launch), .. (game.Ways ?? []).Select(w => ("Play with " + w.Name, (LaunchOptions?)w))];

    /// <summary>For a game with mod profiles and no usual one.</summary>
    private void AskHowToPlay(Game game)
    {
        if (!IsVisible) Restore(); // Chosen in the tray menu.
        var byMouse = InputManager.Current.MostRecentInputDevice is MouseDevice && IsActive && !_padInUse;
        var menu = new ContextMenu
        {
            PlacementTarget = Root, Placement = byMouse ? PlacementMode.MousePoint : PlacementMode.Center, LayoutTransform = Root.LayoutTransform,
        };
        foreach (var (text, way) in WaysToPlay(game))
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => Play(game, way);
            menu.Items.Add(item);
        }
        menu.Opened += (_, _) => { if (!byMouse) ((MenuItem)menu.Items[0]!).Focus(); };
        Dispatcher.BeginInvoke(() => menu.IsOpen = true, DispatcherPriority.Input);
    }

    private void SetLaunchOptions(Game game)
    {
        var dialog = new LaunchWindow(game, Root.LayoutTransform) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (dialog.Once is { } once)
        {
            Play(game, once);
            return;
        }
        TrySave();
        ShowNotice(game.Launch is null && game.Ways is null ? $"{game.Name} starts the normal way." : $"Launch options for {game.Name} are saved.");
    }

    /// <summary>The rocket truck, if it is wanted and there is a window to show it in.</summary>
    private Task ShowLaunch()
    {
        if (!_store.Settings.LaunchAnimation || !IsVisible || WindowState == WindowState.Minimized || !SystemParameters.ClientAreaAnimation) return Task.CompletedTask;
        UnlightTiles();
        return RocketLaunch.PlayAsync(Root);
    }

    // ---- Status, notes and saves ----------------------------------------------------------------

    private void FillStatusMenu(MenuItem menu, Game game)
    {
        Add("None", GameStatus.None);
        foreach (var status in Statuses) Add(status.ToString(), status);

        void Add(string text, GameStatus status)
        {
            var item = new MenuItem { Header = text, IsChecked = game.Status == status };
            item.Click += (_, _) =>
            {
                game.Status = status;
                SaveAndShow();
            };
            menu.Items.Add(item);
        }
    }

    private void ShowOnly(GameStatus status)
    {
        _onlyStatus = status;
        ShowGames();
        Scroller.ScrollToTop();
    }

    private void WriteNote(Game game)
    {
        var dialog = new NotesWindow(game, Root.LayoutTransform) { Owner = this };
        dialog.ShowDialog();
        if (dialog.Note == game.Note) return;
        game.Note = dialog.Note;
        TrySave();
    }

    private void BackUpSaves(Game game)
    {
        new BackupWindow(game, _store.Settings, Root.LayoutTransform) { Owner = this }.ShowDialog();
        TrySave(); // It remembers both folders after a backup.
    }

    // ---- Missing games --------------------------------------------------------------------------

    /// <summary>Marks the games whose files are gone. Looks in the background, because a sleeping drive takes a while to answer.</summary>
    private async Task CheckMissing()
    {
        var games = _store.Games.Where(g => g.StartsDirectly).Select(g => (Game: g, g.ExePath, g.Rom)).ToList();
        var missing = await Task.Run(() => games.Where(g => !g.Game.HasFiles).Select(g => g.Game).ToHashSet());
        foreach (var (game, exe, rom) in games)
            if (game.ExePath == exe && game.Rom == rom) game.Missing = missing.Contains(game); // Unless it was found again in the meantime.
    }
}
