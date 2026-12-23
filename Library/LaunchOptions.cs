using System.Text.Json.Serialization;

namespace GameLauncher.Library;

/// <summary>One way to start a game. Everything is empty until the user fills it in.</summary>
public sealed class LaunchOptions
{
    /// <summary>What a mod profile is called. Empty for the game's own, "vanilla" way.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Name { get; set; }
    /// <summary>Started in place of the game, such as a mod manager.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Program { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Arguments { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool AsAdmin { get; set; }
    /// <summary>Opened a moment before the game, unless it is open already.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? OpenFirst { get; set; }

    [JsonIgnore] public bool IsEmpty => Program is null && Arguments is null && !AsAdmin && OpenFirst is null;

    public LaunchOptions Copy() => (LaunchOptions)MemberwiseClone();
}

public enum GameStatus { None, Playing, Finished, Backlog, Dropped }
