using HackerNews.Api.Options;
using HackerNews.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace HackerNews.Api.Controllers;

[ApiController]
[Route("api/beststories")]
public sealed class BestStoriesController(
    IBestStoriesService service,
    IOptions<HackerNewsOptions> opts) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int n, CancellationToken ct)
    {
        if (n <= 0)
            return BadRequest($"'n' must be greater than 0.");

        if (n > opts.Value.MaxN)
            return BadRequest($"'n' must be ≤ {opts.Value.MaxN}.");

        var stories = await service.GetTopStoriesAsync(n, ct);
        return Ok(stories);
    }
}
