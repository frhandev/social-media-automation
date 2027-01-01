using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Posts.Contracts;

public sealed class PostListRequest : IValidatableObject
{
    public const int DefaultPage = 1;

    public const int DefaultPageSize = 20;

    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = DefaultPage;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;

    public string? Status { get; set; }

    public string? Platform { get; set; }

    [StringLength(255)]
    public string? Search { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Page >= 1 && PageSize >= 1 && PageSize <= MaxPageSize)
        {
            var offset = ((long)Page - 1) * PageSize;

            if (offset > int.MaxValue)
            {
                yield return new ValidationResult(
                    "The requested pagination offset is too large.",
                    new[] { nameof(Page), nameof(PageSize) }
                );
            }
        }

        if (Status is not (null or "draft" or "ready"))
        {
            yield return new ValidationResult(
                "Post status must be draft or ready.",
                new[] { nameof(Status) }
            );
        }

        if (Platform is not (null or "youtube" or "tiktok" or "instagram"))
        {
            yield return new ValidationResult(
                "Unsupported post platform.",
                new[] { nameof(Platform) }
            );
        }

        if (Search?.Contains('\0') == true)
        {
            yield return new ValidationResult("Invalid search value.", new[] { nameof(Search) });
        }
    }
}
