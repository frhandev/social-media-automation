using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Workspaces.DTOs;

public sealed class WorkspaceListRequest : IValidatableObject
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = DefaultPage;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Page < 1 ||
            PageSize < 1 ||
            PageSize > MaxPageSize)
        {
            yield break;
        }

        var offset = ((long)Page - 1) * PageSize;

        if (offset > int.MaxValue)
        {
            yield return new ValidationResult(
                "The requested pagination offset is too large.",
                new[] { nameof(Page), nameof(PageSize) });
        }
    }
}