namespace SocialFlow.Domain.SocialAccounts;

public sealed class OAuthState
{
    public Guid Id { get; set; }

    public Guid WorkspaceId { get; set; }

    public Guid UserId { get; set; }

    public Guid SessionId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string StateHash { get; set; } = string.Empty;

    public string? ProtectedCodeVerifier { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ConsumedAtUtc { get; set; }

    public uint Version { get; private set; }
}
