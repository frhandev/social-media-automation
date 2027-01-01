using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Posts.Contracts;

public sealed class PostPlatformContentRequest
{
    [Required]
    [RegularExpression("^(youtube|tiktok|instagram)$")]
    public string Platform { get; init; } = string.Empty;

    [StringLength(200)]
    public string? Title { get; init; }

    [Required(AllowEmptyStrings = true)]
    [StringLength(5000)]
    public string Body { get; init; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string[] Tags { get; init; } = [];

    [StringLength(500)]
    public string? CallToAction { get; init; }
}
