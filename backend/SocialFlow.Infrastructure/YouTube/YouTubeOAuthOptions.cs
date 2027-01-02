namespace SocialFlow.Infrastructure.YouTube;

public sealed class YouTubeOAuthOptions
{
    public const string SectionName = "YouTubeOAuth";

    public const string CallbackPath = "/api/v1/integrations/youtube/callback";

    public const string DevelopmentRedirectUri = "http://localhost:5233" + CallbackPath;

    public const string ReturnPath = "/social-accounts";

    public const string ReadOnlyScope = "https://www.googleapis.com/auth/youtube.readonly";

    public const string UploadScope = "https://www.googleapis.com/auth/youtube.upload";

    public static IReadOnlyList<string> RequiredScopes { get; } =
        Array.AsReadOnly(new[] { ReadOnlyScope, UploadScope });

    public bool Enabled { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string RedirectUri { get; set; } = string.Empty;
}
