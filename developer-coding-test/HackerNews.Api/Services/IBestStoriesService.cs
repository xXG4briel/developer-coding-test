using HackerNews.Api.Models;

namespace HackerNews.Api.Services;

public interface IBestStoriesService
{
    Task<IReadOnlyList<StoryResponse>> GetTopStoriesAsync(int n, CancellationToken ct = default);
}
