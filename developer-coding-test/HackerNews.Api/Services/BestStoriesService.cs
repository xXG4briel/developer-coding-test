using HackerNews.Api.Clients;
using HackerNews.Api.Models;
using HackerNews.Api.Options;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace HackerNews.Api.Services;

public sealed class BestStoriesService : IBestStoriesService, IDisposable
{
    private const string CacheKey = "best_stories";

    private readonly IHackerNewsClient      _client;
    private readonly IMemoryCache           _cache;
    private readonly HackerNewsOptions      _opts;
    private readonly SemaphoreSlim          _semaphore = new(1, 1);

    public BestStoriesService(
        IHackerNewsClient client,
        IMemoryCache cache,
        IOptions<HackerNewsOptions> opts)
    {
        _client = client;
        _cache  = cache;
        _opts   = opts.Value;
    }

    public async Task<IReadOnlyList<StoryResponse>> GetTopStoriesAsync(int n, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey, out IReadOnlyList<StoryResponse>? cached))
            return Take(cached!, n);

        await _semaphore.WaitAsync(ct);
        try
        {
            if (_cache.TryGetValue(CacheKey, out cached))
                return Take(cached!, n);

            var stories = await FetchAndBuildAsync(ct);
            _cache.Set(CacheKey, stories, TimeSpan.FromSeconds(_opts.CacheTtlSeconds));
            return Take(stories, n);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<IReadOnlyList<StoryResponse>> FetchAndBuildAsync(CancellationToken ct)
    {
        var ids = await _client.GetBestStoryIdsAsync(ct);

        var items = new HnItem?[ids.Count];

        await Parallel.ForEachAsync(
            ids.Select((id, i) => (id, i)),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = _opts.MaxDegreeOfParallelism,
                CancellationToken      = ct
            },
            async (entry, innerCt) =>
            {
                items[entry.i] = await _client.GetItemAsync(entry.id, innerCt);
            });

        return items
            .Where(x => x is not null)
            .OrderByDescending(x => x!.Score)
            .Select(Map)
            .ToList();
    }

    private static IReadOnlyList<StoryResponse> Take(IReadOnlyList<StoryResponse> list, int n) =>
        n >= list.Count ? list : list.Take(n).ToList();

    private static StoryResponse Map(HnItem? item) => new(
        Title:        item!.Title ?? "",
        Uri:          item.Url,
        PostedBy:     item.By ?? "",
        Time:         DateTimeOffset.FromUnixTimeSeconds(item.Time).ToString("O"),
        Score:        item.Score,
        CommentCount: item.Descendants ?? 0
    );

    public void Dispose() => _semaphore.Dispose();
}
