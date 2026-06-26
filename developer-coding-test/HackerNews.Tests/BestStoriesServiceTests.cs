using HackerNews.Api.Clients;
using HackerNews.Api.Models;
using HackerNews.Api.Options;
using HackerNews.Api.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace HackerNews.Tests;

public sealed class BestStoriesServiceTests : IDisposable
{
    private readonly IHackerNewsClient _client = Substitute.For<IHackerNewsClient>();
    private readonly IMemoryCache      _cache  = new MemoryCache(new MemoryCacheOptions());
    private readonly HackerNewsOptions _opts   = new() { CacheTtlSeconds = 60, MaxDegreeOfParallelism = 4, MaxN = 500 };

    private BestStoriesService CreateSut() =>
        new(_client, _cache, Options.Create(_opts));

    // --- sort order ---

    [Fact]
    public async Task GetTopStoriesAsync_ReturnsSortedByScoreDescending()
    {
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1, 2, 3]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1, score: 100));
        _client.GetItemAsync(2, Arg.Any<CancellationToken>()).Returns(MakeItem(2, score: 300));
        _client.GetItemAsync(3, Arg.Any<CancellationToken>()).Returns(MakeItem(3, score: 200));

        var result = await CreateSut().GetTopStoriesAsync(3);

        Assert.Equal([300, 200, 100], result.Select(s => s.Score));
    }

    // --- cache hit ---

    [Fact]
    public async Task GetTopStoriesAsync_CacheHit_DoesNotCallClient()
    {
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1, score: 42));
        var sut = CreateSut();

        await sut.GetTopStoriesAsync(1); // cold — populates cache
        await sut.GetTopStoriesAsync(1); // warm — must not call client again

        await _client.Received(1).GetBestStoryIdsAsync(Arg.Any<CancellationToken>());
    }

    // --- stampede: concurrent misses fire exactly one fetch ---

    [Fact]
    public async Task GetTopStoriesAsync_ConcurrentMisses_FetchesOnce()
    {
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1, score: 10));
        var sut = CreateSut();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => sut.GetTopStoriesAsync(1)));

        await _client.Received(1).GetBestStoryIdsAsync(Arg.Any<CancellationToken>());
    }

    // --- null-safe mapping: missing url ---

    [Fact]
    public async Task GetTopStoriesAsync_MissingUrl_UriIsNull()
    {
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1, url: null));

        var result = await CreateSut().GetTopStoriesAsync(1);

        Assert.Null(result[0].Uri);
    }

    // --- null-safe mapping: missing descendants ---

    [Fact]
    public async Task GetTopStoriesAsync_MissingDescendants_CommentCountIsZero()
    {
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1, descendants: null));

        var result = await CreateSut().GetTopStoriesAsync(1);

        Assert.Equal(0, result[0].CommentCount);
    }

    // --- n larger than available ---

    [Fact]
    public async Task GetTopStoriesAsync_NLargerThanAvailable_ReturnsAll()
    {
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1, 2]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1));
        _client.GetItemAsync(2, Arg.Any<CancellationToken>()).Returns(MakeItem(2));

        var result = await CreateSut().GetTopStoriesAsync(999);

        Assert.Equal(2, result.Count);
    }

    // --- time conversion ---

    [Fact]
    public async Task GetTopStoriesAsync_TimeIsISO8601WithOffset()
    {
        // Unix epoch 0 → 1970-01-01T00:00:00.0000000+00:00
        _client.GetBestStoryIdsAsync(Arg.Any<CancellationToken>())
               .Returns(Task.FromResult<IReadOnlyList<long>>([1]));
        _client.GetItemAsync(1, Arg.Any<CancellationToken>()).Returns(MakeItem(1, time: 0));

        var result = await CreateSut().GetTopStoriesAsync(1);

        Assert.Equal("1970-01-01T00:00:00.0000000+00:00", result[0].Time);
    }

    // --- helpers ---

    private static HnItem MakeItem(
        long    id,
        int     score       = 1,
        string? url         = "https://example.com",
        int?    descendants = 5,
        long    time        = 0) =>
        new(id, $"Title {id}", url, "user", time, score, descendants, "story");

    public void Dispose() => _cache.Dispose();
}
