using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SocialFlow.Application.Workspaces.DTOs;

[JsonUnmappedMemberHandling(
    JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateWorkspaceRequest
    : IValidatableObject
{
    private string? name;
    private string? timeZone;

    private bool nameProvided;
    private bool timeZoneProvided;

    public string? Name
    {
        get => name;
        init
        {
            name = value;
            nameProvided = true;
        }
    }

    public string? TimeZone
    {
        get => timeZone;
        init
        {
            timeZone = value;
            timeZoneProvided = true;
        }
    }

    public string? GetNormalizedName()
    {
        return Name?.Trim();
    }

    public string? GetNormalizedTimeZone()
    {
        return TimeZone?.Trim();
    }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (!nameProvided && !timeZoneProvided)
        {
            yield return new ValidationResult(
                "At least one workspace setting is required.",
                new[] { "request" });
        }

        if (nameProvided)
        {
            if (string.IsNullOrWhiteSpace(Name) ||
                Name.Length > 120 ||
                Name.Contains('\0'))
            {
                yield return new ValidationResult(
                    "Workspace name must contain 1 to 120 valid characters.",
                    new[] { nameof(Name) });
            }
        }

        if (timeZoneProvided)
        {
            var normalizedTimeZone =
                GetNormalizedTimeZone();

            if (string.IsNullOrWhiteSpace(
                    normalizedTimeZone) ||
                TimeZone!.Length > 64 ||
                TimeZone.Contains('\0'))
            {
                yield return new ValidationResult(
                    "Time zone must contain 1 to 64 valid characters.",
                    new[] { nameof(TimeZone) });

                yield break;
            }

            var isIanaTimeZone =
                normalizedTimeZone == "UTC" ||
                TimeZoneInfo.TryConvertIanaIdToWindowsId(
                    normalizedTimeZone,
                    out _);

            if (!isIanaTimeZone ||
                !TimeZoneInfo.TryFindSystemTimeZoneById(
                    normalizedTimeZone,
                    out _))
            {
                yield return new ValidationResult(
                    "Time zone must be a supported IANA time zone ID.",
                    new[] { nameof(TimeZone) });
            }
        }
    }
}