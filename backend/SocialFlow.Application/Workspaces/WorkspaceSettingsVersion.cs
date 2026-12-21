using System.Globalization;

namespace SocialFlow.Application.Workspaces;

public static class WorkspaceSettingsVersion
{
    // Maximum integer represented exactly by JavaScript.
    public const long MaxValue =
        9_007_199_254_740_991L;

    public static bool IsValid(long version)
    {
        return version >= 1 &&
               version <= MaxValue;
    }

    public static string Format(long version)
    {
        return FormattableString.Invariant(
            $"\"rev-{version}\"");
    }

    public static bool TryParse(
        string? value,
        out long version)
    {
        version = 0;

        if (string.IsNullOrEmpty(value) ||
            !value.StartsWith(
                "\"rev-",
                StringComparison.Ordinal) ||
            !value.EndsWith(
                "\"",
                StringComparison.Ordinal))
        {
            return false;
        }

        var number = value[5..^1];

        if (!long.TryParse(
                number,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedVersion) ||
            !IsValid(parsedVersion))
        {
            return false;
        }

        // Accept only a canonical, strong revision tag.
        if (value != Format(parsedVersion))
        {
            return false;
        }

        version = parsedVersion;

        return true;
    }
}