using System.Net.Http;
using System.Text.Json;

namespace GameLauncher.Library;

/// <summary>Asks Steam's public store about games. Needs no account or key.</summary>
public abstract class SteamStore : IDisposable
{
    private const string StoreSearch = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=";
    private const string StoreItems = "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=";
    protected const int ItemsPerRequest = 25;

    protected readonly HttpClient Http;

    protected SteamStore(HttpMessageHandler? handler = null) =>
        Http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>Finds the store's app with the same title. A near miss is not accepted: no answer beats a wrong one.</summary>
    protected async Task<(bool Answered, string? AppId)> SearchAsync(Game game)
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
    /// <param name="wanted">What to tell about each, as JSON.</param>
    protected Task<JsonDocument?> GetItemsAsync(IEnumerable<string> appIds, string wanted)
    {
        var ids = string.Join(",", appIds.Select(id => $$"""{"appid":{{id}}}"""));
        var query = $$$"""{"ids":[{{{ids}}}],"context":{"language":"english","country_code":"US"},"data_request":{{{{wanted}}}}}""";
        return GetJsonAsync(StoreItems + Uri.EscapeDataString(query));
    }

    protected static IEnumerable<JsonElement> Items(JsonDocument json) =>
        json.RootElement.TryGetProperty("response", out var response) && response.TryGetProperty("store_items", out var items)
            ? items.EnumerateArray() : [];

    private async Task<JsonDocument?> GetJsonAsync(string url)
    {
        try
        {
            using var response = await Http.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }
        catch (Exception e) when (IsTemporary(e))
        {
            return null;
        }
    }

    protected static bool IsTemporary(Exception e) =>
        e is HttpRequestException or TaskCanceledException or JsonException or IOException or UnauthorizedAccessException;

    public void Dispose() => Http.Dispose();
}
