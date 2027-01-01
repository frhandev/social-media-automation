using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Posts.Contracts;

public sealed class UpdatePostRequest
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

    [Range(typeof(long), "1", "9223372036854775807")]
    public long Version { get; init; }
}
