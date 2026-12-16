using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Workspaces.DTOs;

public sealed class CreateWorkspaceRequest : IValidatableObject
{
    public const string DefaultTimeZone = "Europe/Istanbul";

    [Required]
    [StringLength(120, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(64)]
    public string? TimeZone { get; set; }

    public string GetNormalizedName()
    {
        return Name.Trim();
    }

    public string GetNormalizedTimeZone()
    {
        return TimeZone?.Trim() ?? DefaultTimeZone;
    }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Name is not null && Name.Contains('\0'))
        {
            yield return new ValidationResult(
                "Workspace name contains invalid characters.",
                new[] { nameof(Name) });
        }

        if (TimeZone is null)
        {
            yield break;
        }

        var timeZone = GetNormalizedTimeZone();

        var isIanaTimeZone =
            timeZone == "UTC" ||
            TimeZoneInfo.TryConvertIanaIdToWindowsId(
                timeZone, out _);

        var isValidTimeZone =
            isIanaTimeZone &&
            TimeZoneInfo.TryFindSystemTimeZoneById(
                timeZone, out _);

        if (!isValidTimeZone)
        {
            yield return new ValidationResult(
                "Time zone must be a supported IANA time zone ID.",
                new[] { nameof(TimeZone) });
        }
    }
}