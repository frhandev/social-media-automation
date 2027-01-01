namespace SocialFlow.Domain.Posts;

public sealed class PostPlatformContent
{
    public Guid Id { get; set; }

    public Guid WorkspaceId { get; set; }

    public Guid PostId { get; set; }

    public PostPlatform Platform { get; set; }

    public string? Title { get; set; }

    public string Body { get; set; } = string.Empty;

    public string[] Tags { get; set; } = [];

    public string? CallToAction { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public Post Post { get; set; } = null!;
}
