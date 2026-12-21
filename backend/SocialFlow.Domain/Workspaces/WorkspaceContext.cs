using SocialFlow.Domain.Authentication;

namespace SocialFlow.Domain.Workspaces;

public sealed class WorkspaceContext
{
    public Guid SessionId { get; set; }

    public Guid UserId { get; set; }

    public Guid? WorkspaceId { get; set; }

    public long ContextVersion { get; set; }

    public DateTime IssuedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? RetiredAtUtc { get; set; }

    public AuthenticationSession Session { get; set; }
        = null!;

    public Workspace? Workspace { get; set; }
}