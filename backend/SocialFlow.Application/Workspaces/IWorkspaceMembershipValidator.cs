using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public interface IWorkspaceMembershipValidator
{
    Task<ActiveWorkspaceResponse?> ResolveActiveWorkspaceAsync(
        Guid userId,
        Guid workspaceId,
        CancellationToken cancellationToken = default
    );
}