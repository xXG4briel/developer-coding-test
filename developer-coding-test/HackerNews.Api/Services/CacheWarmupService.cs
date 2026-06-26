using HackerNews.Api.Options;
using Microsoft.Extensions.Options;

namespace HackerNews.Api.Services;

internal sealed class CacheWarmupService(
    IBestStoriesService service,
    IOptions<HackerNewsOptions> opts,
    ILogger<CacheWarmupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await service.GetTopStoriesAsync(opts.Value.MaxN, stoppingToken);
            logger.LogInformation("Cache warmed up successfully.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Cache warm-up failed; first request will be slow.");
        }
    }
}
