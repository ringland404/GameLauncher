using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using GameLauncher.Library;
using GameLauncher.UI;

namespace GameLauncher;

/// <summary>The optional tabs for kinds of games. Nothing here shows or runs until the user turns them on.</summary>
public partial class MainWindow
{
    private bool _sorting;

    /// <summary>The category whose tab is open, if one is.</summary>
    private string? OpenCategory => CategoryTabs.Children.OfType<RadioButton>().FirstOrDefault(t => t.IsChecked == true)?.Tag as string;

    private void StartCategories()
    {
        ShowCategoryTabs();
        SettingsPage.UseCategoriesChanged += on =>
        {
            _store.Settings.UseCategories = on;
            CategoriesChanged();
        };
        SettingsPage.SortIntoCategoriesChanged += on =>
        {
            _store.Settings.SortIntoCategories = on;
            CategoriesChanged();
        };
        SettingsPage.CategoryTabChanged += (name, on) =>
        {
            _store.Settings.CategoryTabs.Remove(name);
            if (on) _store.Settings.CategoryTabs.Add(name);
            CategoriesChanged();
        };
        SettingsPage.CategoryAdded += name =>
        {
            AddCategory(name);
            CategoriesChanged();
            SettingsPage.ShowCategories(_store.Settings);
        };
        SettingsPage.CategoryDeleteRequested += DeleteCategory;
    }

    private void CategoriesChanged()
    {
        TrySave();
        ShowCategoryTabs();
        SortGames();
    }

    /// <summary>Gives a category a tab, making it first if it is new.</summary>
    private void AddCategory(string name)
    {
        var settings = _store.Settings;
        if (settings.AllCategories.FirstOrDefault(c => Categories.Same(c, name)) is { } existing) name = existing;
        else settings.OwnCategories.Add(name);
        if (!settings.CategoryTabs.Contains(name)) settings.CategoryTabs.Add(name);
    }

    private void DeleteCategory(string name)
    {
        var inside = _store.AllGames.Count(g => g.Categories?.Contains(name) == true);
        var what = inside == 0 ? "" : inside == 1 ? " One game is sorted into it." : $" {inside} games are sorted into it.";
        if (!ConfirmWindow.Ask(this, Root.LayoutTransform, $"The category “{name}” will be deleted.{what} Your games stay in the launcher.", "Delete category")) return;

        foreach (var game in _store.AllGames) game.Categories?.Remove(name);
        _store.Settings.OwnCategories.Remove(name);
        _store.Settings.CategoryTabs.Remove(name);
        CategoriesChanged();
        SettingsPage.ShowCategories(_store.Settings);
    }

    /// <summary>Makes the tabs in the sidebar, and their twins in Theater, match the settings.</summary>
    private void ShowCategoryTabs()
    {
        var open = OpenCategory;
        CategoryTabs.Children.Clear();
        BigCategoryTabs.Children.Clear();
        if (_store.Settings.UseCategories)
        {
            foreach (var name in _store.Settings.AllCategories.Where(_store.Settings.CategoryTabs.Contains))
            {
                var tab = Tab(name, "Nav");
                tab.IsChecked = name == open;
                tab.Checked += OnViewChanged;
                CategoryTabs.Children.Add(tab);

                var big = Tab(name, "Big");
                big.FontSize = 18;
                big.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(tab.IsChecked)) { Source = tab });
                BigCategoryTabs.Children.Add(big);
            }
        }
        if (open is not null && OpenCategory is null) NavAll.IsChecked = true; // Its tab is gone.

        RadioButton Tab(string name, string group)
        {
            var tab = new RadioButton
            {
                Style = (Style)FindResource("NavItem"), GroupName = group, Tag = name,
                Content = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis },
            };
            AutomationProperties.SetName(tab, name);
            return tab;
        }
    }

    /// <summary>Finds out what kind of game each unsorted one is. Runs only while the user has this turned on.</summary>
    private async void SortGames()
    {
        if (_sorting || !IsWanted()) return;
        var waiting = _store.Games.Where(CategoryFinder.IsNeeded).ToList();
        if (waiting.Count == 0) return;

        _sorting = true;
        try
        {
            using var finder = new CategoryFinder();
            var resets = _resets;
            await foreach (var (game, categories) in finder.FindAsync(waiting))
            {
                if (resets != _resets || !IsWanted()) break;
                if (game.CategoriesChosenByUser) continue; // Sorted by hand while this was looking.
                game.Categories = categories;
                game.CategoriesCheckedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }
            TrySave();
        }
        finally
        {
            _sorting = false;
        }
        if (OpenCategory is not null) ShowGames();

        bool IsWanted() => _store.Settings is { UseCategories: true, SortIntoCategories: true };
    }

    private void ChooseCategories(Game game)
    {
        var settings = _store.Settings;
        var dialog = new CategoriesWindow(game, settings, Root.LayoutTransform) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        if (dialog.Automatic)
        {
            game.Categories = null;
            game.CategoriesChosenByUser = false;
            game.CategoriesCheckedAt = 0;
        }
        else
        {
            foreach (var name in dialog.Added) AddCategory(name);
            // Saving without a change is no reason to stop sorting this game automatically.
            if (!settings.AllCategories.All(c => settings.IsIn(game, c) == dialog.Chosen.Contains(c)))
            {
                game.Categories = dialog.Chosen;
                game.CategoriesChosenByUser = true;
            }
        }
        CategoriesChanged();
        ShowGames();
    }

    private void OnBigTabsWheel(object sender, MouseWheelEventArgs e) =>
        BigTabScroller.ScrollToHorizontalOffset(BigTabScroller.HorizontalOffset - e.Delta / 2.0);

    /// <summary>With many categories, the tabs in Theater can be wider than the screen.</summary>
    private void ShowOpenBigTab() =>
        BigTabs.Children.OfType<RadioButton>().Concat(BigCategoryTabs.Children.OfType<RadioButton>()).FirstOrDefault(t => t.IsChecked == true)?.BringIntoView();
}
