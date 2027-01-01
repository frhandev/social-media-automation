using System.ComponentModel.DataAnnotations;
using SocialFlow.Application.Posts.Contracts;

namespace SocialFlow.Application.Posts;

public static class PostContentValidator
{
    public const int MaxTagLength = 100;

    public static string? Validate(CreatePostRequest? request)
    {
        if (request is null)
        {
            return "A post request is required.";
        }

        if (
            !Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                new List<ValidationResult>(),
                validateAllProperties: true
            )
        )
        {
            return "Invalid post data.";
        }

        if (string.IsNullOrWhiteSpace(request.Title) || ContainsNullCharacter(request.Title))
        {
            return "A valid post title is required.";
        }

        if (ContainsNullCharacter(request.Description))
        {
            return "Invalid post description.";
        }

        if (request.MediaAssetId == Guid.Empty)
        {
            return "Invalid media identifier.";
        }

        if (request.PlatformContents is null || request.PlatformContents.Length > 3)
        {
            return "A maximum of three platforms is allowed.";
        }

        var platforms = new HashSet<string>(StringComparer.Ordinal);

        foreach (var content in request.PlatformContents)
        {
            if (content is null)
            {
                return "Invalid platform content.";
            }

            if (
                !Validator.TryValidateObject(
                    content,
                    new ValidationContext(content),
                    new List<ValidationResult>(),
                    validateAllProperties: true
                )
            )
            {
                return "Invalid platform content.";
            }

            if (content.Platform is not ("youtube" or "tiktok" or "instagram"))
            {
                return "Unsupported platform.";
            }

            if (!platforms.Add(content.Platform))
            {
                return "Duplicate platforms are not allowed.";
            }

            if (
                ContainsNullCharacter(content.Title)
                || ContainsNullCharacter(content.Body)
                || ContainsNullCharacter(content.CallToAction)
            )
            {
                return "Invalid platform text.";
            }

            if (content.Tags is null || content.Tags.Length > 30)
            {
                return "A maximum of 30 tags is allowed.";
            }

            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var tag in content.Tags)
            {
                if (
                    string.IsNullOrWhiteSpace(tag)
                    || tag.Length > MaxTagLength
                    || ContainsNullCharacter(tag)
                )
                {
                    return "Invalid platform tag.";
                }

                var normalized = NormalizeTag(tag);

                if (normalized.Length == 0)
                {
                    return "Empty tags are not allowed.";
                }

                if (!tags.Add(normalized))
                {
                    return "Duplicate tags are not allowed.";
                }
            }
        }

        return null;
    }

    public static string NormalizeTag(string tag)
    {
        return tag.Trim().TrimStart('#').Trim();
    }

    public static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool ContainsNullCharacter(string? value)
    {
        return value?.Contains('\0') == true;
    }
}
