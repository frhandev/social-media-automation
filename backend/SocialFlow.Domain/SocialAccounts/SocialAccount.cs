namespace SocialFlow.Domain.SocialAccounts;

public sealed class SocialAccount
{
    public Guid Id { get; set; }

    public Guid WorkspaceId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string ProviderAccountId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string GrantedScopes { get; set; } = string.Empty;

    public DateTime? LastVerifiedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public uint Version { get; private set; }
}
