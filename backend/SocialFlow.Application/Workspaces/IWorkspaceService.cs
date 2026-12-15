using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public interface IWorkspaceService
{
    Task<WorkspaceCreationResult> CreateAsync(
        Guid userId,
        CreateWorkspaceRequest request,
        CancellationToken cancellationToken = default
    );
}