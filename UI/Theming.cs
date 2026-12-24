using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameLauncher.Library;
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
    /// <summary>
    /// Replaces some of them when OLED mode is off: a background, and quiet text and lines that can still be read on it.
    /// </summary>
    public required Dictionary<string, Brush> OpenBrushes { get; init; }

    /// <summary>Whose logo and icons it uses, if not its own.</summary>
    public string? Pictures { get; init; }
    /// <summary>Repaints those in its own colors.</summary>
    public Func<BitmapSource, BitmapSource>? Tint { get; init; }

    public BitmapSource Logo => Paint(new BitmapImage(Asset($"logo-{Pictures ?? Id}.png")));

    /// <summary>Also what the taskbar shows.</summary>
    public BitmapSource WindowIcon
    {
        get
        {
            var icon = BitmapFrame.Create(Asset($"icon-{Pictures ?? Id}.ico")); // Windows picks the size it needs out of this.
            return Tint is null ? icon : Paint(icon.Decoder.Frames.OrderBy(f => f.PixelWidth).FirstOrDefault(f => f.PixelWidth >= 48) ?? icon);
        }
    }

    /// <summary>A .png file.</summary>
    public byte[] TrayIcon
    {
        get
        {
            using var file = new MemoryStream();
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(Paint(new BitmapImage(Asset($"tray-{Pictures ?? Id}.png")))) } }.Save(file);
            return file.ToArray();
        }
    }

    private BitmapSource Paint(BitmapSource picture) => Tint?.Invoke(picture) ?? picture;
    private static Uri Asset(string file) => new("pack://application:,,,/Assets/" + file);

    /// <summary>The animation around a hovered tile.</summary>
    public required Func<Effect> TileEffect { get; init; }
    /// <summary>One on top of its cover. It gets a way to ask for the cover's picture, which is null while there is none.</summary>
    public Func<Func<Brush?>, Effect>? TileOverlay { get; init; }
    /// <summary>The smaller one around its Play button.</summary>
    public required Func<Effect> ButtonEffect { get; init; }
    /// <summary>The animation for a tile, or a still glow while animations are off.</summary>
    public Effect LightTile() => Motion.Off ? new StillGlow(radius: 12, reach: 22) : TileEffect();
    public Effect LightButton() => Motion.Off ? new StillGlow(radius: 19, reach: 9) : ButtonEffect();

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

    /// <summary>The themes on offer, with the user's own last. The secret one isn't mentioned until it has been earned.</summary>
    public static IEnumerable<Theme> Available(Settings settings)
    {
        foreach (var theme in All) yield return theme;
        if (settings.SnakeThemeUnlocked) yield return Secret.Value;
        if (CustomTheme.Read(settings.CustomColors) is { } colors) yield return CustomTheme.Make(colors);
    }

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
            // Dusk, with the last light of the sun below the horizon.
            OpenBrushes = Open(new Point(0, 1), ["#130720", "#1F0D34", "#331242", "#4A1A40"],
                Glow(0.66, 1.12, 0.8, 0.62, "#70FF7A4C", "#3AFF2D95", "#00FF2D95"),
                mutedText: "#BBA3C1", dimText: "#A78DAD", dimLine: "#55295F", edge: "#5E2F68"),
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
            // Night sky, with a nebula in one corner.
            OpenBrushes = Open(new Point(0.8, 1), ["#060A20", "#0C1138", "#171548", "#0A1E3E"],
                Glow(0.86, 0.16, 0.75, 0.8, "#4A8A4DFF", "#224A6BFF", "#003D7BFF"),
                mutedText: "#A3ABD0", dimText: "#8F98C2", dimLine: "#2E3670", edge: "#3A4486"),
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
            // A swamp at night, glowing from below.
            OpenBrushes = Open(new Point(0, 1), ["#061208", "#0A1E0D", "#103012", "#1A3F12"],
                Glow(0.3, 1.12, 0.85, 0.6, "#3C8FD41E", "#1C4CFF2E", "#004CFF2E"),
                mutedText: "#B2CDA8", dimText: "#A6C29B", dimLine: "#27501F", edge: "#2F5F26"),
            TileEffect = () => new ToxicSmoke(radius: 12, reach: 60, puffs: 46),
            ButtonEffect = () => new ToxicSmoke(radius: 19, reach: 24, puffs: 12),
            LineEffect = () => new ToxicTrail(),
            Backdrop = () => new ToxicHaze(),
        },
        .. MoreThemes.All,
    ];

    /// <summary>The ones the user keeps at hand, in the order they were added. To begin with, those that were there first.</summary>
    public static List<Theme> Favorites(Settings settings)
    {
        var themes = Available(settings).ToDictionary(t => t.Id);
        IEnumerable<string> wanted = settings.FavoriteThemes ?? ["sunset", "nova", "toxic", "snake", CustomTheme.Id];
        return [.. wanted.Distinct().Where(themes.ContainsKey).Take(Settings.MostFavoriteThemes).Select(id => themes[id])];
    }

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
            // Dark grey, with a breath of every color across it.
            OpenBrushes = Open(new Point(0, 1), ["#0F0F14", "#16161E", "#1D1D28"],
                Fade(["#22FF3B5C", "#22FFB03B", "#2240E070", "#2236B8FF", "#22A050FF"], new Point(1, 1)),
                mutedText: "#A9A9B4", dimText: "#93939E", dimLine: "#3A3A46", edge: "#44444F"),
            TileEffect = () => new RainbowGlow(radius: 12, reach: 34),
            ButtonEffect = () => new RainbowGlow(radius: 19, reach: 16),
            LineEffect = () => new RainbowLine(),
            LogoEffect = () => new RainbowLogo(),
            Crawler = (tiles, view) => new RainbowCrawler(tiles, view),
            MovingBrushes = turning.Take,
        };
    });

    /// <summary>The theme the user has chosen.</summary>
    public static Theme Find(Settings settings) => Available(settings).FirstOrDefault(t => t.Id == settings.Theme) ?? All[0];

    /// <summary>Swaps every color in the app. All of the XAML looks these names up dynamically.</summary>
    public static void Apply(Theme theme, bool oled)
    {
        Current?.MovingBrushes?.Invoke(false); // Stops the clocks of the theme being left.
        Current = theme;
        Use(theme.Brushes);
        if (!oled) Use(theme.OpenBrushes);
        Use(theme.MovingBrushes?.Invoke(Motion.Enabled));
    }

    private static void Use(Dictionary<string, Brush>? brushes)
    {
        foreach (var (name, brush) in brushes ?? []) Application.Current.Resources[name] = brush;
    }

    internal static Dictionary<string, Brush> Open(Point end, string[] ground, Brush glow, string mutedText, string dimText, string dimLine, string edge) => new()
    {
        ["Ground"] = Fade(ground, end), ["GroundGlow"] = glow,
        ["MutedText"] = Solid(mutedText), ["DimText"] = Solid(dimText), ["DimLine"] = Solid(dimLine), ["Edge"] = Solid(edge),
        ["Panel"] = Solid("#12FFFFFF"), ["PanelHover"] = Solid("#20FFFFFF"),
    };

    internal static Dictionary<string, Brush> Colors(
        string accent, string text, string softText, string mutedText, string dimText, string dimActive, string dimLine,
        string panel, string panelHover, string dialog, string field, string edge, string chosen, string mark, string note,
        string heart, string scrollHover, string cardText, string[] play, string[] card) => new()
    {
        ["Ground"] = System.Windows.Media.Brushes.Black, ["GroundGlow"] = System.Windows.Media.Brushes.Transparent,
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

    /// <summary>A soft light. The place and size are shares of the window.</summary>
    internal static Brush Glow(double x, double y, double width, double height, string center, string middle, string rim) => Frozen(
        new RadialGradientBrush([new(Parse(center), 0), new(Parse(middle), 0.45), new(Parse(rim), 1)])
        {
            Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = width, RadiusY = height,
        });

    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
