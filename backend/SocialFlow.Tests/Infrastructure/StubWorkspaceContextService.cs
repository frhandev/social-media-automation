using SocialFlow.Application.Workspaces;

namespace SocialFlow.Tests.Infrastructure;

public sealed class StubWorkspaceContextService
    : IWorkspaceContextService
{
    public Task<WorkspaceContextResult> GetAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<WorkspaceContextResult> SelectAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<WorkspaceContextResult> ClearAsync(
        Guid userId,
        Guid sessionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }
}