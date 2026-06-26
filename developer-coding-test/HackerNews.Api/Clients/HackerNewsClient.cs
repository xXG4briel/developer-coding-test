using System.Net.Http.Json;
using HackerNews.Api.Models;

namespace HackerNews.Api.Clients;

public sealed class HackerNewsClient(HttpClient http) : IHackerNewsClient
{
    public async Task<IReadOnlyList<long>> GetBestStoryIdsAsync(CancellationToken ct = default)
    {
        var ids = await http.GetFromJsonAsync<long[]>("beststories.json", ct);
        return ids ?? [];
    }

    public Task<HnItem?> GetItemAsync(long id, CancellationToken ct = default) =>
        http.GetFromJsonAsync<HnItem>($"item/{id}.json", ct);
}
