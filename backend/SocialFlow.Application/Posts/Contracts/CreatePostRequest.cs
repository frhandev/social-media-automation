using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Posts.Contracts;

public sealed class CreatePostRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Title { get; init; } = string.Empty;

    [StringLength(5000)]
    public string? Description { get; init; }

    public Guid? MediaAssetId { get; init; }

    [Required]
    [MaxLength(3)]
    public PostPlatformContentRequest[] PlatformContents { get; init; } = [];
}
