namespace SocialFlow.Domain.Workspaces;

public sealed class WorkspaceMember
{
    public Guid UserId { get; set; }
    public Guid WorkspaceId { get; set; }
    public WorkspaceRole Role { get; set; }
    public DateTime JoinedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Workspace Workspace { get; set; } = null!;
}