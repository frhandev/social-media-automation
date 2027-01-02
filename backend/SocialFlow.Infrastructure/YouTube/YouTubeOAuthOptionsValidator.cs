using Microsoft.Extensions.Options;

namespace SocialFlow.Infrastructure.YouTube;

public sealed class YouTubeOAuthOptionsValidator(bool isDevelopment)
    : IValidateOptions<YouTubeOAuthOptions>
{
    private const string GoogleClientIdSuffix = ".apps.googleusercontent.com";

    public ValidateOptionsResult Validate(string? name, YouTubeOAuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        var failures = new List<string>();

        if (!IsValidClientId(options.ClientId))
        {
            failures.Add("YouTubeOAuth:ClientId must be a valid Google OAuth client ID.");
        }

        if (!IsValidClientSecret(options.ClientSecret))
        {
            failures.Add("YouTubeOAuth:ClientSecret is missing or malformed.");
        }

        if (!IsValidRedirectUri(options.RedirectUri))
        {
            failures.Add("YouTubeOAuth:RedirectUri is not an allowed callback URI.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsValidClientId(string? clientId)
    {
        if (
            string.IsNullOrWhiteSpace(clientId)
            || clientId.Length > 512
            || !clientId.EndsWith(GoogleClientIdSuffix, StringComparison.Ordinal)
        )
        {
            return false;
        }

        var prefix = clientId[..^GoogleClientIdSuffix.Length];

        return prefix.Length > 0
            && prefix.All(character =>
                char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_'
            );
    }

    private static bool IsValidClientSecret(string? clientSecret)
    {
        return !string.IsNullOrWhiteSpace(clientSecret)
            && clientSecret.Length <= 2048
            && !clientSecret.Any(character =>
                char.IsWhiteSpace(character) || char.IsControl(character)
            );
    }

    private bool IsValidRedirectUri(string? redirectUri)
    {
        if (string.IsNullOrWhiteSpace(redirectUri))
        {
            return false;
        }

        if (isDevelopment)
        {
            return string.Equals(
                redirectUri,
                YouTubeOAuthOptions.DevelopmentRedirectUri,
                StringComparison.Ordinal
            );
        }

        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (
            uri.Scheme != Uri.UriSchemeHttps
            || uri.IsLoopback
            || uri.HostNameType != UriHostNameType.Dns
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.Equals(
                uri.AbsolutePath,
                YouTubeOAuthOptions.CallbackPath,
                StringComparison.Ordinal
            )
        )
        {
            return false;
        }

        var expectedUri = uri.GetLeftPart(UriPartial.Authority) + YouTubeOAuthOptions.CallbackPath;

        return string.Equals(redirectUri, expectedUri, StringComparison.Ordinal);
    }
}
