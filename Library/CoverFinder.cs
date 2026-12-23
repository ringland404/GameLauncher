using System.Net.Http;
using System.Text.Json;

namespace GameLauncher.Library;

/// <summary>
/// Downloads tall covers from Steam's public store for games that have none on this PC.
/// Needs no account or key. Only used while something is missing, then disposed.
/// </summary>
public sealed class CoverFinder : SteamStore
{
    private const string Pictures = "https://shared.steamstatic.com/store_item_assets/";
    private static readonly TimeSpan RetryAfter = TimeSpan.FromDays(7);

    private readonly string _folder;

    public CoverFinder(string folder, HttpMessageHandler? handler = null) : base(handler) => _folder = folder;

    /// <summary>True for a game with no cover that hasn't been looked up in the last week.</summary>
    public static bool IsNeeded(Game game) =>
        !File.Exists(game.CoverPath)
        && DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(game.CoverCheckedAt) > RetryAfter;

    /// <summary>
    /// Yields each game as soon as its answer is known, with a null path when the store has no cover for it.
    /// Games that couldn't be checked, for example while offline, are left out so they get another try.
    /// </summary>
    public async IAsyncEnumerable<(Game Game, string? Path)> FindAsync(IReadOnlyList<Game> games)
    {
        var byApp = new List<(Game Game, string AppId)>();
        foreach (var game in games)
        {
            if (game.SteamAppId is { } known)
            {
                byApp.Add((game, known));
                continue;
            }
            var (answered, appId) = await SearchAsync(game);
            if (appId is not null) byApp.Add((game, appId));
            else if (answered) yield return (game, null);
        }

        foreach (var batch in byApp.Chunk(ItemsPerRequest))
        {
            if (await PictureUrlsAsync(batch.Select(b => b.AppId).Distinct()) is not { } urls) continue;
            foreach (var (game, appId) in batch)
            {
                if (!urls.TryGetValue(appId, out var url)) yield return (game, null);
                else if (await DownloadAsync(url, appId) is { } path) yield return (game, path);
            }
        }
    }

    /// <summary>Asks for many games at once. Returns null if the store couldn't be reached.</summary>
    private async Task<Dictionary<string, string>?> PictureUrlsAsync(IEnumerable<string> appIds)
    {
        using var json = await GetItemsAsync(appIds, "\"include_assets\":true");
        if (json is null) return null;

        var urls = new Dictionary<string, string>();
        foreach (var item in Items(json))
        {
            if (!item.TryGetProperty("appid", out var appId) || !item.TryGetProperty("assets", out var assets)) continue;
            var file = Text(assets, "library_capsule_2x") ?? Text(assets, "library_capsule");
            var format = Text(assets, "asset_url_format");
            if (file is not null && format is not null)
                urls[appId.GetRawText()] = Pictures + format.Replace("${FILENAME}", file);
        }
        return urls;

        static string? Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text ? text : null;
    }

    private async Task<string?> DownloadAsync(string url, string appId)
    {
        try
        {
            using var response = await Http.GetAsync(url);
            if (!response.IsSuccessStatusCode
                || response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.Ordinal) != true) return null;

            Directory.CreateDirectory(_folder);
            var path = Path.Combine(_folder, appId + ".jpg");
            await File.WriteAllBytesAsync(path + ".tmp", await response.Content.ReadAsByteArrayAsync());
            File.Move(path + ".tmp", path, overwrite: true);
            return path;
        }
        catch (Exception e) when (IsTemporary(e))
        {
            return null;
        }
    }
}
