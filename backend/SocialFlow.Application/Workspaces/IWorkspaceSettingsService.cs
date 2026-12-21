using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public interface IWorkspaceSettingsService
{
    Task<WorkspaceSettingsResult> GetAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    Task<WorkspaceSettingsResult> UpdateAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        UpdateWorkspaceRequest request,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

public enum WorkspaceSettingsStatus
{
    Success,
    InvalidInput,
    InvalidSession,
    WorkspaceUnavailable,
    Forbidden,
    VersionConflict
}

public sealed record WorkspaceSettingsResult(
    WorkspaceSettingsStatus Status,
    WorkspaceResponse? Workspace = null
);