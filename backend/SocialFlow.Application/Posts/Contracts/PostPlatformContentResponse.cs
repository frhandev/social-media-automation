namespace SocialFlow.Application.Posts.Contracts;

public sealed record PostPlatformContentResponse(
    string Platform,
    string? Title,
    string Body,
    IReadOnlyList<string> Tags,
    string? CallToAction
);
