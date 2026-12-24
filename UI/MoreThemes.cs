using System.Windows;
using System.Windows.Media;
using GameLauncher.UI.Effects;

namespace GameLauncher.UI;

/// <summary>The themes that get all of their colors, and their logo, from just three.</summary>
internal static class MoreThemes
{
    // Corner radius of the things being lit: a tile and its Play button.
    private const double Tile = 12, Button = 19;

    public static IEnumerable<Theme> All =>
    [
        Make("inferno", "Inferno", "Embers and licking flames", "#FF6A1A", "#C8140A", "#FFC24A", new(0.5, 1.12),
            () => new InfernoFlames(Tile, 58, flames: 84, sparks: 16), () => new InfernoFlames(Button, 24, flames: 22, sparks: 5),
            () => new InfernoFuse(), () => new InfernoCoals()),
        Make("tempest", "Tempest", "Lightning over dim rain", "#35E0FF", "#1C6CE0", "#DDF8FF", new(0.6, -0.12),
            () => new TempestArcs(Tile, 56, arcs: 8), () => new TempestArcs(Button, 22, arcs: 3),
            () => new TempestBolt(), () => new TempestRain()),
        Make("zone", "Zone", "Burnt sky, storm and anomalies", "#F08214", "#4F6B58", "#E8E030", new(0.25, 1.12),
            () => new ZoneAnomaly(Tile, 56, scraps: 26), () => new ZoneAnomaly(Button, 22, scraps: 6),
            () => new ZoneGeiger(), () => new ZoneAsh(), cover => new ZoneWarp(Tile, cover)),
        Make("frost", "Frost", "Ice crystals and light snow", "#9BDCFF", "#4C8FD0", "#E4EDF5", new(0.7, -0.12),
            () => new FrostRim(Tile, 50, splinters: 30), () => new FrostRim(Button, 20, splinters: 8),
            () => new FrostLine(), () => new FrostSnow(), _ => new FrostCrystals(Tile)),
        Make("abyss", "Abyss", "Glowing life in deep water", "#2CF0D8", "#0A8C86", "#7BE8FF", new(0.4, -0.12),
            () => new AbyssSwirl(Tile, 54, plankton: 42, bubbles: 16), () => new AbyssSwirl(Button, 22, plankton: 14, bubbles: 5),
            () => new AbyssCurrent(), () => new AbyssDeep()),
        Make("glitch", "Glitch", "A signal coming apart", "#FF2A4D", "#12B8D0", "#29F0FF", new(0.8, 1.12),
            () => new GlitchFrame(Tile, 52, blocks: 26), () => new GlitchFrame(Button, 20, blocks: 7),
            () => new GlitchLine(), overlay: cover => new GlitchCover(Tile, cover)),
        Make("terminal", "Terminal", "Binary code, always falling", "#00F050", "#00802C", "#C8FFD8", new(0.5, 1.12),
            () => new TerminalRain(Tile, 56, size: 13), () => new TerminalRain(Button, 22, size: 9),
            () => new TerminalCursor()),
        Make("bloodmoon", "Blood Moon", "Red mist and restless bats", "#E0182E", "#8A0F22", "#F0E6D2", new(0.6, -0.12),
            () => new BloodMist(Tile, 58, puffs: 40, bats: 9), () => new BloodMist(Button, 24, puffs: 10, bats: 0),
            () => new BloodFlight(), () => new BloodMoonRise()),
        Make("goldrush", "Gold Rush", "Coins, glints and jackpots", "#FFC83A", "#B07A10", "#FFF3D0", new(0.66, 1.12),
            () => new GoldBurst(Tile, 58, coins: 26, glints: 18), () => new GoldBurst(Button, 24, coins: 6, glints: 6),
            () => new GoldRoll()),
    ];

    private static Theme Make(string id, string name, string description, string main, string second, string third, Point glowAt,
        Func<Effect> tile, Func<Effect> button, Func<Effect> line, Func<Effect>? backdrop = null, Func<Func<Brush?>, Effect>? overlay = null) =>
        CustomTheme.Build(id, name, description, Read(main), Read(second), Read(third), glowAt, tile, button, line, backdrop, overlay);

    private static Color Read(string color) => CustomTheme.Parse(color)!.Value;
}