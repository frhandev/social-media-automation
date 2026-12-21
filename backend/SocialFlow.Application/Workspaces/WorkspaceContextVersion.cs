using System.Globalization;

namespace SocialFlow.Application.Workspaces;

public enum WorkspaceContextVersionStatus
{
    Invalid,
    Missing,
    Valid
}

public static class WorkspaceContextVersion
{
    public const string HeaderName = "X-Workspace-Context-Version";

    // JavaScript Number.MAX_SAFE_INTEGER (2^53 - 1).
    public const long MaxValue = 9_007_199_254_740_991L;

    public static bool IsValid(long version)
    {
        return version >= 0 && version <= MaxValue;
    }

    public static WorkspaceContextVersionStatus Parse(
        IReadOnlyList<string?>? values,
        out long version)
    {
        version = 0;

        // null means the HTTP header was absent.
        if (values is null)
        {
            return WorkspaceContextVersionStatus.Missing;
        }

        // A present header must have exactly one value.
        if (values.Count != 1 ||
            string.IsNullOrEmpty(values[0]))
        {
            return WorkspaceContextVersionStatus.Invalid;
        }

        var raw = values[0]!;

        // Only ASCII decimal digits; no signs, whitespace or lists.
        foreach (var character in raw)
        {
            if (character is < '0' or > '9')
            {
                return WorkspaceContextVersionStatus.Invalid;
            }
        }

        if (!long.TryParse(
                raw,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedVersion) ||
            !IsValid(parsedVersion))
        {
            return WorkspaceContextVersionStatus.Invalid;
        }

        version = parsedVersion;

        return WorkspaceContextVersionStatus.Valid;
    }
}
