using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace GameLauncher.Library;

public sealed record GridGame(long Id, string Name, int? Year);
public sealed record GridCover(string Url, string Thumbnail, int Width, int Height, string? Author);

/// <summary>Something the user can act on. <see cref="BadKey"/> means the API key was refused.</summary>
public sealed class GridDbException(string message, bool badKey = false) : Exception(message)
{
    public bool BadKey { get; } = badKey;
}

/// <summary>Searches SteamGridDB for community covers, using the user's own API key.</summary>
public sealed class GridDb : IDisposable
{
    public const string KeyPage = "https://www.steamgriddb.com/profile/preferences/api";
    public const int PageSize = 50;
    private const string Api = "https://www.steamgriddb.com/api/v2/";

    // Tall, still pictures in formats every Windows can open. The site leaves out adult and joke covers by default,
    // but asking for it outright means a changed default can't surprise anyone.
    private const string Filters = "dimensions=600x900,342x482,660x930&types=static&mimes=image/png,image/jpeg&nsfw=false&humor=false";

    private readonly string _key;
    private readonly HttpClient _http;

    public GridDb(string key, HttpMessageHandler? handler = null)
    {
        _key = key;
        _http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(25) };
    }

    public async Task<List<GridGame>> SearchAsync(string title, CancellationToken cancel)
    {
        using var json = await GetAsync("search/autocomplete/" + Uri.EscapeDataString(title), cancel);
        var games = new List<GridGame>();
        if (json is null) return games;
        foreach (var item in json.RootElement.GetProperty("data").EnumerateArray())
        {
            int? year = item.TryGetProperty("release_date", out var date) && date.ValueKind == JsonValueKind.Number
                ? DateTimeOffset.FromUnixTimeSeconds(date.GetInt64()).Year : null;
            games.Add(new(item.GetProperty("id").GetInt64(), item.GetProperty("name").GetString() ?? "", year));
        }
        return games;
    }

    /// <returns>One page of covers, best rated first, and how many there are in all.</returns>
    public async Task<(List<GridCover> Covers, int Total)> CoversAsync(long gameId, int page, CancellationToken cancel)
    {
        using var json = await GetAsync($"grids/game/{gameId}?{Filters}&limit={PageSize}&page={page}", cancel);
        var covers = new List<GridCover>();
        if (json is null) return (covers, 0);
        foreach (var item in json.RootElement.GetProperty("data").EnumerateArray())
        {
            var url = item.GetProperty("url").GetString();
            if (!IsSecure(url)) continue;
            var thumb = item.TryGetProperty("thumb", out var t) ? t.GetString() : null;
            var author = item.TryGetProperty("author", out var a) && a.ValueKind == JsonValueKind.Object
                         && a.TryGetProperty("name", out var n) ? n.GetString() : null;
            covers.Add(new(url!, IsSecure(thumb) ? thumb! : url!,
                item.GetProperty("width").GetInt32(), item.GetProperty("height").GetInt32(), author));
        }
        var total = json.RootElement.TryGetProperty("total", out var all) ? all.GetInt32() : covers.Count;
        return (covers, total);
    }

    /// <summary>Downloads a picture. The key is not sent along; only the API needs it.</summary>
    public async Task<byte[]> PictureAsync(string url, CancellationToken cancel)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await _http.GetByteArrayAsync(url, cancel);
            }
            catch (Exception e) when (IsNetworkTrouble(e, cancel))
            {
                // One dropped connection shouldn't cost a cover.
                if (attempt == 2) throw new GridDbException("That picture couldn't be downloaded. Try another one.");
            }
        }
    }

    private static bool IsSecure(string? url) => url?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Returns null when the site has nothing under that address.</summary>
    private async Task<JsonDocument?> GetAsync(string path, CancellationToken cancel)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
            using var response = await _http.SendAsync(request, cancel);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new GridDbException("SteamGridDB didn't accept that key. Copy it again and make sure it's complete.", badKey: true);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new GridDbException("SteamGridDB is asking for a short break. Try again in a minute.");
            if (!response.IsSuccessStatusCode)
                throw new GridDbException($"SteamGridDB had a problem (error {(int)response.StatusCode}). Try again later.");

            var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancel));
            if (json.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array) return json;
            json.Dispose();
            return null;
        }
        catch (Exception e) when (IsNetworkTrouble(e, cancel) || e is JsonException)
        {
            throw new GridDbException("Couldn't reach SteamGridDB. Check your internet connection.");
        }
    }

    /// <summary>A timeout also arrives as a cancellation, so tell it apart from the user moving on.</summary>
    private static bool IsNetworkTrouble(Exception e, CancellationToken cancel) =>
        e is HttpRequestException or IOException || (e is OperationCanceledException && !cancel.IsCancellationRequested);

    public void Dispose() => _http.Dispose();
}
