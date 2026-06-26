namespace HackerNews.Api.Options;

public sealed class HackerNewsOptions
{
    public string BaseUrl                { get; set; } = "https://hacker-news.firebaseio.com/v0/";
    public int    CacheTtlSeconds        { get; set; } = 300;
    public int    MaxDegreeOfParallelism { get; set; } = 10;
    public int    MaxN                   { get; set; } = 500;
}
