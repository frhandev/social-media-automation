using SocialFlow.Domain.Workspaces;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceDomainTests
{
    [Fact]
    public void Workspace_HasExpectedDefaults()
    {
        var workspace = new Workspace();

        Assert.Equal("Europe/Istanbul", workspace.TimeZone);
        Assert.Equal(1L, workspace.Version);
        Assert.Null(workspace.DisabledAtUtc);
        Assert.Empty(workspace.Members);
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner, 1)]
    [InlineData(WorkspaceRole.Admin, 2)]
    [InlineData(WorkspaceRole.Member, 3)]
    public void WorkspaceRole_HasExpectedValue(
        WorkspaceRole role,
        int expected)
    {
        Assert.Equal(expected, (int)role);
    }

    [Fact]
    public void Workspace_CanContainOwnerMembership()
    {
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Name = "KodnaSoft Studio",
            CreatedByUserId = Guid.NewGuid()
        };

        var member = new WorkspaceMember
        {
            WorkspaceId = workspace.Id,
            UserId = workspace.CreatedByUserId,
            Role = WorkspaceRole.Owner,
            JoinedAtUtc = DateTime.UtcNow,
            Workspace = workspace
        };

        workspace.Members.Add(member);

        Assert.Single(workspace.Members);
        Assert.Equal(workspace.Id, member.WorkspaceId);
        Assert.Equal(workspace.CreatedByUserId, member.UserId);
        Assert.Equal(WorkspaceRole.Owner, member.Role);
        Assert.Null(member.RevokedAtUtc);
        Assert.Same(workspace, member.Workspace);
    }
}