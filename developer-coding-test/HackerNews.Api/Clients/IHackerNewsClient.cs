using HackerNews.Api.Models;

namespace HackerNews.Api.Clients;

public interface IHackerNewsClient
{
    Task<IReadOnlyList<long>> GetBestStoryIdsAsync(CancellationToken ct = default);
    Task<HnItem?>             GetItemAsync(long id, CancellationToken ct = default);
}
