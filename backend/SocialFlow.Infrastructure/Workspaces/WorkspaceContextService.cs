using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Workspaces;

public sealed class WorkspaceContextService(
    ApplicationDbContext db,
    IWorkspaceMembershipValidator membershipValidator,
    TimeProvider clock
) : IWorkspaceContextService
{
    public Task<WorkspaceContextResult> GetAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            userId,
            sessionId,
            workspaceId: null,
            expectedVersion: null,
            cancellationToken);
    }

    public Task<WorkspaceContextResult> SelectAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty ||
            !WorkspaceContextVersion.IsValid(expectedVersion))
        {
            return Task.FromResult(
                new WorkspaceContextResult(
                    WorkspaceContextStatus.InvalidInput));
        }

        return ExecuteAsync(
            userId,
            sessionId,
            workspaceId,
            expectedVersion,
            cancellationToken);
    }

    public Task<WorkspaceContextResult> ClearAsync(
        Guid userId,
        Guid sessionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!WorkspaceContextVersion.IsValid(expectedVersion))
        {
            return Task.FromResult(
                new WorkspaceContextResult(
                    WorkspaceContextStatus.InvalidInput));
        }

        return ExecuteAsync(
            userId,
            sessionId,
            workspaceId: null,
            expectedVersion,
            cancellationToken);
    }

    private async Task<WorkspaceContextResult> ExecuteAsync(
        Guid userId,
        Guid sessionId,
        Guid? workspaceId,
        long? expectedVersion,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty ||
            sessionId == Guid.Empty)
        {
            return Failure(
                WorkspaceContextStatus.InvalidSession);
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        // Lock the authentication session first.
        var sessions = await db.AuthenticationSessions
            .FromSqlInterpolated($"""
                SELECT *
                FROM "AuthenticationSessions"
                WHERE "SessionId" = {sessionId}
                  AND "UserId" = {userId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var session = sessions.SingleOrDefault();

        if (session is null ||
            session.RevokedAtUtc is not null ||
            session.ExpiresAtUtc <=
                clock.GetUtcNow().UtcDateTime)
        {
            return Failure(
                WorkspaceContextStatus.InvalidSession);
        }

        // Lock the context associated with the session.
        var contexts = await db.WorkspaceContexts
            .FromSqlInterpolated($"""
                SELECT *
                FROM "WorkspaceContexts"
                WHERE "SessionId" = {sessionId}
                  AND "UserId" = {userId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var context = contexts.SingleOrDefault();

        if (context is null ||
            context.RetiredAtUtc is not null ||
            context.ExpiresAtUtc <=
                clock.GetUtcNow().UtcDateTime ||
            context.ExpiresAtUtc > session.ExpiresAtUtc)
        {
            return Failure(
                WorkspaceContextStatus.InvalidSession);
        }

        var isMutation = expectedVersion.HasValue;

        if (isMutation &&
            expectedVersion != context.ContextVersion)
        {
            return Failure(
                WorkspaceContextStatus.VersionConflict);
        }

        var targetWorkspaceId = isMutation
            ? workspaceId
            : context.WorkspaceId;

        ActiveWorkspaceResponse? activeWorkspace = null;

        if (targetWorkspaceId.HasValue)
        {
            activeWorkspace = await ResolveLockedWorkspaceAsync(
                userId,
                targetWorkspaceId.Value,
                cancellationToken);

            if (isMutation && activeWorkspace is null)
            {
                return Failure(
                    WorkspaceContextStatus.WorkspaceUnavailable);
            }
        }

        // Recheck expiration after waiting for resource locks.
        var now = clock.GetUtcNow().UtcDateTime;

        if (session.ExpiresAtUtc <= now ||
            context.ExpiresAtUtc <= now)
        {
            return Failure(
                WorkspaceContextStatus.InvalidSession);
        }

        // GET or current-version no-op.
        if (expectedVersion is not long requiredVersion ||
                context.WorkspaceId == targetWorkspaceId)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return Success(
                context.ContextVersion,
                activeWorkspace);
        }

        if (context.ContextVersion ==
            WorkspaceContextVersion.MaxValue)
        {
            return Failure(
                WorkspaceContextStatus.VersionExhausted);
        }

        var affectedRows = await db.WorkspaceContexts
            .Where(item =>
                item.SessionId == sessionId &&
                item.UserId == userId &&
                item.ContextVersion == requiredVersion &&
                item.ContextVersion <
                    WorkspaceContextVersion.MaxValue &&
                item.RetiredAtUtc == null &&
                item.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        item => item.WorkspaceId,
                        targetWorkspaceId)
                    .SetProperty(
                        item => item.ContextVersion,
                        item => item.ContextVersion + 1),
                cancellationToken);

        if (affectedRows != 1)
        {
            return Failure(
                WorkspaceContextStatus.VersionConflict);
        }

        await transaction.CommitAsync(cancellationToken);

        return Success(
            context.ContextVersion + 1,
            activeWorkspace);
    }

    private async Task<ActiveWorkspaceResponse?>
        ResolveLockedWorkspaceAsync(
            Guid userId,
            Guid workspaceId,
            CancellationToken cancellationToken)
    {
        // Lock the workspace before checking its membership.
        var workspaces = await db.Workspaces
            .FromSqlInterpolated($"""
                SELECT *
                FROM "Workspaces"
                WHERE id = {workspaceId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var workspace = workspaces.SingleOrDefault();

        if (workspace is null ||
            workspace.DisabledAtUtc is not null)
        {
            return null;
        }

        // Lock the membership so it cannot be revoked or
        // modified before the context transaction completes.
        var memberships = await db.WorkspaceMembers
            .FromSqlInterpolated($"""
                SELECT *
                FROM "WorkspaceMembers"
                WHERE workspace_id = {workspaceId}
                  AND user_id = {userId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (memberships.Count != 1 ||
            memberships[0].RevokedAtUtc is not null)
        {
            return null;
        }

        return await membershipValidator
            .ResolveActiveWorkspaceAsync(
                userId,
                workspaceId,
                cancellationToken);
    }

    private static WorkspaceContextResult Success(
        long version,
        ActiveWorkspaceResponse? activeWorkspace)
    {
        return new WorkspaceContextResult(
            WorkspaceContextStatus.Success,
            new WorkspaceContextResponse(
                version,
                activeWorkspace));
    }

    private static WorkspaceContextResult Failure(
        WorkspaceContextStatus status)
    {
        return new WorkspaceContextResult(status);
    }
}