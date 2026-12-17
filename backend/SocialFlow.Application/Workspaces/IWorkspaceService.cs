using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public interface IWorkspaceService
{
    Task<WorkspaceCreationResult> CreateAsync(
        Guid userId,
        CreateWorkspaceRequest request,
        CancellationToken cancellationToken = default
    );

    Task<WorkspaceStatusResponse?> GetStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task<WorkspaceListResult> ListAsync(
        Guid userId,
        WorkspaceListRequest request,
        CancellationToken cancellationToken = default
    );
}