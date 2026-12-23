using System.Net.Http;
using System.Text.Json;

namespace GameLauncher.Library;

/// <summary>
/// Downloads tall covers from Steam's public store for games that have none on this PC.
/// Needs no account or key. Only used while something is missing, then disposed.
/// </summary>
public sealed class CoverFinder : IDisposable
{
    private const string StoreSearch = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=";
    private const string StoreItems = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=";
    private const string Pictures = "https://shared.steamstatic.com/store_item_assets/";
    private const int ItemsPerRequest = 25;
    private static readonly TimeSpan RetryAfter = TimeSpan.FromDays(7);

    private readonly HttpClient _http;
    private readonly string _folder;

    public CoverFinder(string folder, HttpMessageHandler? handler = null)
    {
        _folder = folder;
        _http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(20) };
    }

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

    /// <summary>Finds the store's app with the same title. A near miss is not accepted: no cover beats a wrong one.</summary>
    private async Task<(bool Answered, string? AppId)> SearchAsync(Game game)
    {
        if (game.SearchKey.Length == 0) return (true, null);
        using var json = await GetJsonAsync(StoreSearch + Uri.EscapeDataString(game.Name));
        if (json is null) return (false, null);
        if (!json.RootElement.TryGetProperty("items", out var items)) return (true, null);

        foreach (var item in items.EnumerateArray())
        {
            if (item.TryGetProperty("name", out var name) && item.TryGetProperty("id", out var id)
                && Names.SearchKey(name.GetString() ?? "") == game.SearchKey)
                return (true, id.GetRawText());
        }
        return (true, null);
    }

    /// <summary>Asks for many games at once. Returns null if the store couldn't be reached.</summary>
    private async Task<Dictionary<string, string>?> PictureUrlsAsync(IEnumerable<string> appIds)
    {
        var ids = string.Join(",", appIds.Select(id => $$"""{"appid":{{id}}}"""));
        var query = $$$"""{"ids":[{{{ids}}}],"context":{"language":"english","country_code":"US"},"data_request":{"include_assets":true}}""";
        using var json = await GetJsonAsync(StoreItems + Uri.EscapeDataString(query));
        if (json is null) return null;

        var urls = new Dictionary<string, string>();
        if (!json.RootElement.TryGetProperty("response", out var response)
            || !response.TryGetProperty("store_items", out var items)) return urls;

        foreach (var item in items.EnumerateArray())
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
            using var response = await _http.GetAsync(url);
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

    private async Task<JsonDocument?> GetJsonAsync(string url)
    {
        try
        {
            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }
        catch (Exception e) when (IsTemporary(e))
        {
            return null;
        }
    }

    private static bool IsTemporary(Exception e) =>
        e is HttpRequestException or TaskCanceledException or JsonException or IOException or UnauthorizedAccessException;

    public void Dispose() => _http.Dispose();
}
