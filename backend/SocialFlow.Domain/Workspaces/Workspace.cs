namespace SocialFlow.Domain.Workspaces;

public sealed class Workspace
{
    public Guid Id { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TimeZone { get; set; } = "Europe/Istanbul";
    public long Version { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? DisabledAtUtc { get; set; }
    public ICollection<WorkspaceMember> Members { get; set; } = new List<WorkspaceMember>();

}