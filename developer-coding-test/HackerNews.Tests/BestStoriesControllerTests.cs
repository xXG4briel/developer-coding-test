using HackerNews.Api.Controllers;
using HackerNews.Api.Models;
using HackerNews.Api.Options;
using HackerNews.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace HackerNews.Tests;

public sealed class BestStoriesControllerTests
{
    private static readonly HackerNewsOptions Opts = new() { MaxN = 500 };

    private static BestStoriesController CreateSut(IBestStoriesService? service = null) =>
        new(service ?? Substitute.For<IBestStoriesService>(), Options.Create(Opts));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task Get_NLessThanOrEqualZero_Returns400(int n)
    {
        var result = await CreateSut().Get(n, default);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Get_NExceedsMaxN_Returns400()
    {
        var result = await CreateSut().Get(Opts.MaxN + 1, default);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Get_ValidN_Returns200WithStories()
    {
        var service = Substitute.For<IBestStoriesService>();
        var stories = new List<StoryResponse> { new("T", null, "u", "2024-01-01T00:00:00+00:00", 42, 0) };
        service.GetTopStoriesAsync(1, default).ReturnsForAnyArgs(stories);

        var result = await CreateSut(service).Get(1, default);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(stories, ok.Value);
    }
}
