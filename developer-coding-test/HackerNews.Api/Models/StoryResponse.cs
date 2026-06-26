namespace HackerNews.Api.Models;

public record StoryResponse(
    string  Title,
    string? Uri,
    string  PostedBy,
    string  Time,
    int     Score,
    int     CommentCount
);
