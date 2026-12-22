using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Media.DTOs;

public sealed class MediaListRequest : IValidatableObject
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = DefaultPage;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;

    public string? Type { get; set; }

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

        if (Type is not (null or "image" or "video"))
        {
            yield return new ValidationResult(
                "Media type must be image or video.",
                new[] { nameof(Type) }
            );
        }

        if (Search?.Contains('\0') == true)
        {
            yield return new ValidationResult("Invalid search value.", new[] { nameof(Search) });
        }
    }
}
