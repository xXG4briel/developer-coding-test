using HackerNews.Api.Clients;
using HackerNews.Api.Options;
using HackerNews.Api.Services;
using Microsoft.Extensions.Options;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddMemoryCache();

builder.Services.Configure<HackerNewsOptions>(
    builder.Configuration.GetSection("HackerNews"));

builder.Services
    .AddHttpClient<IHackerNewsClient, HackerNewsClient>((sp, client) =>
    {
        var opts = sp.GetRequiredService<IOptions<HackerNewsOptions>>().Value;
        client.BaseAddress = new Uri(opts.BaseUrl);
    })
    .AddStandardResilienceHandler();

builder.Services.AddSingleton<IBestStoriesService, BestStoriesService>();
builder.Services.AddHostedService<CacheWarmupService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();

// Exposed for WebApplicationFactory in tests.
public partial class Program;
