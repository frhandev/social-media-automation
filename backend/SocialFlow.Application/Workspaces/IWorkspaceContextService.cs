namespace SocialFlow.Application.Workspaces;

public interface IWorkspaceContextService
{
    Task<WorkspaceContextResult> GetAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<WorkspaceContextResult> SelectAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<WorkspaceContextResult> ClearAsync(
        Guid userId,
        Guid sessionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}