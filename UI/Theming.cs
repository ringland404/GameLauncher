using System.Windows;
using System.Windows.Media;
using GameLauncher.UI.Effects;

namespace GameLauncher.UI;

/// <summary>The original neon colors, shared by the sunset effects.</summary>
public static class Palette
{
    public static readonly Color HotPink = Color.FromRgb(0xFF, 0x2D, 0x95);
    public static readonly Color Magenta = Color.FromRgb(0xE0, 0x1C, 0xFF);
    public static readonly Color Purple = Color.FromRgb(0x8B, 0x3D, 0xFF);
    public static readonly Color Orange = Color.FromRgb(0xFF, 0x8A, 0x4C);
}

/// <summary>A look: its colors by resource name, and its moving parts.</summary>
public sealed class Theme
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required Dictionary<string, Brush> Brushes { get; init; }

    public Uri Logo => Asset($"logo-{Id}.png");
    public Uri WindowIcon => Asset($"icon-{Id}.ico");
    public Uri TrayIcon => Asset($"tray-{Id}.png");
    private static Uri Asset(string file) => new("pack://application:,,,/Assets/" + file);

    /// <summary>The animation around a hovered tile.</summary>
    public required Func<Effect> TileEffect { get; init; }
    /// <summary>The smaller one around its Play button.</summary>
    public required Func<Effect> ButtonEffect { get; init; }
    /// <summary>The one along the line under the search bar.</summary>
    public required Func<Effect> LineEffect { get; init; }
    /// <summary>Something that lives between the tiles, given the grid and the part of it on screen.</summary>
    public Func<TilePanel, ScrollViewerView, Effect>? Crawler { get; init; }
    /// <summary>Plays on top of the logo.</summary>
    public Func<Effect>? LogoEffect { get; init; }
    /// <summary>Fresh brushes for a theme whose colors move, either moving or at rest.</summary>
    public Func<bool, Dictionary<string, Brush>>? MovingBrushes { get; init; }
    /// <summary>Something slow behind the whole window, if the theme has it.</summary>
    public Func<Effect>? Backdrop { get; init; }
}

public static class Theming
{
    public static Theme Current { get; private set; } = null!;

    static Theming() => Motion.Changed += on => Use(Current?.MovingBrushes?.Invoke(on));

    /// <summary>The themes on offer. The secret one isn't mentioned until it has been earned.</summary>
    public static IEnumerable<Theme> Available(bool secretUnlocked) => secretUnlocked ? [.. All, Secret.Value] : All;

    public static readonly IReadOnlyList<Theme> All =
    [
        new Theme
        {
            Id = "sunset", Name = "Sunset", Description = "Hot pink and purple neon",
            Brushes = Colors(
                accent: "#FF2D95", text: "#F6E9F5", softText: "#D0BCD2", mutedText: "#9A80A0", dimText: "#7D6681", dimActive: "#B8478A",
                dimLine: "#2C1530", panel: "#0E0711", panelHover: "#1F0F25", dialog: "#0D0610", field: "#1A0D20", edge: "#3A1A40",
                chosen: "#451545", mark: "#C81E8C", note: "#E0699F", heart: "#C23A80", scrollHover: "#6B2A66", cardText: "#E9BFE0",
                play: ["#F0207F", "#B818C9", "#7A2BE8"], card: ["#1B0A2B", "#3A0F45", "#5E1746", "#7A2C3A"]),
            TileEffect = () => new SunsetGlow(radius: 12, reach: 56, secondsPerLap: 7),
            ButtonEffect = () => new SunsetGlow(radius: 19, reach: 26, secondsPerLap: 5, strength: 0.8),
            LineEffect = () => new SunsetStreak(),
        },
        new Theme
        {
            Id = "nova", Name = "Nova", Description = "Deep space and bursting stars",
            Brushes = Colors(
                accent: "#8E7BFF", text: "#EDF0FF", softText: "#BFC6E6", mutedText: "#8089B0", dimText: "#666E96", dimActive: "#8375DE",
                dimLine: "#171C3A", panel: "#070918", panelHover: "#121735", dialog: "#060814", field: "#0F1330", edge: "#262E62",
                chosen: "#28256B", mark: "#6A5BE8", note: "#6FB7F2", heart: "#D65BA8", scrollHover: "#3F478F", cardText: "#C9D2FF",
                play: ["#3F7DFF", "#7A4DFF", "#D8489F"], card: ["#070B26", "#1A1650", "#43206B", "#0E4A6B"]),
            TileEffect = () => new NovaBurst(radius: 12, reach: 58, stars: 30, novas: 3),
            ButtonEffect = () => new NovaBurst(radius: 19, reach: 24, stars: 9, novas: 0),
            LineEffect = () => new NovaComet(),
            Backdrop = () => new NovaSky(),
        },
        new Theme
        {
            Id = "toxic", Name = "Toxic", Description = "Acid greens and drifting smoke",
            Brushes = Colors(
                accent: "#4CFF2E", text: "#ECFBE4", softText: "#BAD4AE", mutedText: "#7F9C74", dimText: "#62795A", dimActive: "#4FA83A",
                dimLine: "#142A10", panel: "#070E05", panelHover: "#10200C", dialog: "#060C04", field: "#0D1A09", edge: "#1F4018",
                chosen: "#1B4A12", mark: "#3C9E1E", note: "#A8D936", heart: "#7BC41E", scrollHover: "#33702A", cardText: "#C6F2AE",
                play: ["#8FBF0A", "#2E9E1C", "#0B6B3A"], card: ["#050F04", "#0D2B0C", "#1D4A10", "#4C5E0A"]),
            TileEffect = () => new ToxicSmoke(radius: 12, reach: 60, puffs: 46),
            ButtonEffect = () => new ToxicSmoke(radius: 19, reach: 24, puffs: 12),
            LineEffect = () => new ToxicTrail(),
            Backdrop = () => new ToxicHaze(),
        },
    ];

    /// <summary>Built only when it is needed, since its colors are all animated.</summary>
    private static readonly Lazy<Theme> Secret = new(() =>
    {
        var turning = new RainbowBrushes();
        // Text and panels stay neutral, so everything remains readable while the rest changes color.
        var brushes = Colors(
            accent: "#FFFFFF", text: "#F4F4F6", softText: "#C6C6CE", mutedText: "#8C8C96", dimText: "#6E6E78", dimActive: "#FFFFFF",
            dimLine: "#1E1E24", panel: "#0B0B0E", panelHover: "#1A1A20", dialog: "#08080A", field: "#141418", edge: "#2C2C34",
            chosen: "#2C2C38", mark: "#FFFFFF", note: "#FFFFFF", heart: "#FFFFFF", scrollHover: "#4A4A56", cardText: "#E4E4EA",
            play: ["#FFFFFF", "#FFFFFF"], card: ["#000000", "#000000"]);
        turning.Solid("Accent", 0, 0.85, 1);
        turning.Solid("Mark", 0.22, 0.85, 0.85);
        turning.Solid("Note", 0.5, 0.6, 1);
        turning.Solid("Heart", 0.35, 0.7, 0.8);
        turning.Solid("DimActive", 0, 0.55, 0.75);
        turning.Solid("Edge", 0.5, 0.5, 0.26);
        turning.Solid("Chosen", 0.1, 0.6, 0.32);
        turning.Fade("PlayFill", new Point(1, 0.6), new(0, 0.85, 0.85), new(0.2, 0.85, 0.75), new(0.4, 0.85, 0.75));
        turning.Fade("CardFill", new Point(0.4, 1), new(0, 0.8, 0.1), new(0.15, 0.75, 0.2), new(0.35, 0.7, 0.32));
        foreach (var (name, brush) in turning.Take(moving: false)) brushes[name] = brush;
        return new Theme
        {
            Id = "snake", Name = "Snake", Description = "Every color, always hungry", Brushes = brushes,
            TileEffect = () => new RainbowGlow(radius: 12, reach: 34),
            ButtonEffect = () => new RainbowGlow(radius: 19, reach: 16),
            LineEffect = () => new RainbowLine(),
            LogoEffect = () => new RainbowLogo(),
            Crawler = (tiles, view) => new RainbowCrawler(tiles, view),
            MovingBrushes = turning.Take,
        };
    });

    public static Theme Find(string id, bool secretUnlocked) => Available(secretUnlocked).FirstOrDefault(t => t.Id == id) ?? All[0];

    /// <summary>Swaps every color in the app. All of the XAML looks these names up dynamically.</summary>
    public static void Apply(Theme theme)
    {
        Current?.MovingBrushes?.Invoke(false); // Stops the clocks of the theme being left.
        Current = theme;
        Use(theme.Brushes);
        Use(theme.MovingBrushes?.Invoke(Motion.Enabled));
    }

    private static void Use(Dictionary<string, Brush>? brushes)
    {
        foreach (var (name, brush) in brushes ?? []) Application.Current.Resources[name] = brush;
    }

    private static Dictionary<string, Brush> Colors(
        string accent, string text, string softText, string mutedText, string dimText, string dimActive, string dimLine,
        string panel, string panelHover, string dialog, string field, string edge, string chosen, string mark, string note,
        string heart, string scrollHover, string cardText, string[] play, string[] card) => new()
    {
        // Bright: only for things that move or appear briefly.
        ["Accent"] = Solid(accent), ["Text"] = Solid(text), ["SoftText"] = Solid(softText), ["Note"] = Solid(note), ["Mark"] = Solid(mark),
        ["PlayFill"] = Fade(play, new Point(1, 0.6)),
        // Dim: for whatever stays in one place on the OLED.
        ["MutedText"] = Solid(mutedText), ["DimText"] = Solid(dimText), ["DimActive"] = Solid(dimActive), ["DimLine"] = Solid(dimLine),
        ["Panel"] = Solid(panel), ["PanelHover"] = Solid(panelHover), ["Dialog"] = Solid(dialog), ["Field"] = Solid(field), ["Edge"] = Solid(edge),
        ["Chosen"] = Solid(chosen), ["Heart"] = Solid(heart), ["ScrollHover"] = Solid(scrollHover), ["CardText"] = Solid(cardText),
        ["CardFill"] = Fade(card, new Point(0.25, 1)),
    };

    private static Brush Solid(string color) => Frozen(new SolidColorBrush(Parse(color)));

    private static Brush Fade(string[] colors, Point end) => Frozen(new LinearGradientBrush(
        new GradientStopCollection(colors.Select((c, i) => new GradientStop(Parse(c), i / (colors.Length - 1.0)))), new Point(0, 0), end));

    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
