namespace GameLauncher.Library;

/// <summary>Looks up what kind of game each one is in Steam's public store. Only used when the user turned on automatic sorting.</summary>
public sealed class CategoryFinder : SteamStore
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromDays(7);

    /// <summary>True for a game that the user hasn't sorted, and that has no answer yet or got none over a week ago.</summary>
    public static bool IsNeeded(Game game) =>
        !game.CategoriesChosenByUser && game.Categories is not { Count: > 0 }
        && DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(game.CategoriesCheckedAt) > RetryAfter;

    /// <summary>Yields each game with its categories, or none if the store doesn't know it. Leaves out what couldn't be checked.</summary>
    public async IAsyncEnumerable<(Game Game, List<string> Categories)> FindAsync(IReadOnlyList<Game> games)
    {
        var byApp = new List<(Game Game, string AppId)>();
        foreach (var game in games)
        {
            if (Categories.KnownFor(game) is { } known)
            {
                yield return (game, known);
                continue;
            }
            if (game.SteamAppId is { } steam)
            {
                byApp.Add((game, steam));
                continue;
            }
            var (answered, appId) = await SearchAsync(game);
            if (appId is not null) byApp.Add((game, appId));
            else if (answered) yield return (game, []);
        }

        foreach (var batch in byApp.Chunk(ItemsPerRequest))
        {
            if (await TagsAsync(batch.Select(b => b.AppId).Distinct()) is not { } tags) continue;
            foreach (var (game, appId) in batch) yield return (game, Categories.FromTags(tags.GetValueOrDefault(appId) ?? []));
        }
    }

    private async Task<Dictionary<string, List<(int, int)>>?> TagsAsync(IEnumerable<string> appIds)
    {
        using var json = await GetItemsAsync(appIds, "\"include_tag_count\":20");
        if (json is null) return null;
        var tags = new Dictionary<string, List<(int, int)>>();
        foreach (var item in Items(json))
        {
            if (!item.TryGetProperty("appid", out var appId) || !item.TryGetProperty("tags", out var list)) continue;
            tags[appId.GetRawText()] = [.. list.EnumerateArray()
                .Where(t => t.TryGetProperty("tagid", out _) && t.TryGetProperty("weight", out _))
                .Select(t => (t.GetProperty("tagid").GetInt32(), t.GetProperty("weight").GetInt32()))];
        }
        return tags;
    }
}
