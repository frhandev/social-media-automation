namespace SocialFlow.Domain.SocialAccounts;

public sealed class TokenCredential
{
    public Guid SocialAccountId { get; set; }

    public Guid WorkspaceId { get; set; }

    public string ProtectedAccessToken { get; set; } = string.Empty;

    public string ProtectedRefreshToken { get; set; } = string.Empty;

    public DateTime AccessTokenExpiresAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public uint Version { get; private set; }
}
