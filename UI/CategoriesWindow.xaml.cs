using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GameLauncher.Library;
using GameLauncher.Platform;

namespace GameLauncher.UI;

/// <summary>Lets the user tick which categories a game belongs to.</summary>
public partial class CategoriesWindow : Window
{
    private readonly Settings _settings;

    /// <summary>What is ticked.</summary>
    public List<string> Chosen => [.. Rows.Children.OfType<CheckBox>().Where(r => r.IsChecked == true).Select(r => (string)r.Tag)];

    /// <summary>Categories typed in here that need a tab.</summary>
    public List<string> Added { get; } = [];

    /// <summary>True when the user gave the sorting back to the launcher.</summary>
    public bool Automatic { get; private set; }

    /// <param name="scale">How much the owner is enlarged, so this matches it in Theater.</param>
    public CategoriesWindow(Game game, Settings settings, Transform scale)
    {
        InitializeComponent();
        _settings = settings;
        Page.LayoutTransform = scale;
        Subject.Text = game.Name;
        NewName.MaxLength = Categories.MaxNameLength;
        AutomaticButton.Visibility = game.CategoriesChosenByUser && settings.SortIntoCategories ? Visibility.Visible : Visibility.Collapsed;
        // One without a tab is still listed when the game is in it, or saving would quietly take the game out.
        foreach (var name in settings.AllCategories.Where(c => settings.CategoryTabs.Contains(c) || settings.IsIn(game, c)))
            AddRow(name, settings.IsIn(game, name));
        SourceInitialized += (_, _) => DarkFrame.Apply(this);
        Loaded += (_, _) => (Rows.Children.Count > 0 ? Rows.Children[0] : NewName).Focus();
    }

    private CheckBox AddRow(string name, bool ticked)
    {
        var row = new CheckBox
        {
            Style = (Style)FindResource("PickRow"), Tag = name, IsChecked = ticked,
            Content = new TextBlock { Text = name, FontSize = 15 },
        };
        AutomationProperties.SetName(row, name);
        Rows.Children.Add(row);
        return row;
    }

    private void OnAddNew(object sender, RoutedEventArgs e) => AddNew();

    private void OnNewNameKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        AddNew();
        e.Handled = true;
    }

    private void AddNew()
    {
        var name = NewName.Text.Trim();
        if (name.Length == 0) return;
        var row = Rows.Children.OfType<CheckBox>().FirstOrDefault(r => Categories.Same((string)r.Tag, name));
        if (row is null)
        {
            name = _settings.AllCategories.FirstOrDefault(c => Categories.Same(c, name)) ?? name; // It may exist without a tab.
            row = AddRow(name, true);
            Added.Add(name);
        }
        row.IsChecked = true;
        row.BringIntoView();
        NewName.Clear();
    }

    private void OnNewNameChanged(object sender, TextChangedEventArgs e) =>
        NewHint.Visibility = NewName.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnAutomatic(object sender, RoutedEventArgs e)
    {
        Automatic = true;
        DialogResult = true;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        AddNew(); // In case a name was typed and "Add" forgotten.
        DialogResult = true;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e) => DragMove();
}
