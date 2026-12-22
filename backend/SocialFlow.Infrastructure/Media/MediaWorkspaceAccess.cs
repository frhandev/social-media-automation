using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Media;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Media;

internal static class MediaWorkspaceAccess
{
    public static async Task<MediaUploadStatus> ValidateAsync(
        ApplicationDbContext db,
        TimeProvider clock,
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        bool requireOwner,
        CancellationToken cancellationToken
    )
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("An active database transaction is required.");
        }

        if (userId == Guid.Empty || sessionId == Guid.Empty)
        {
            return MediaUploadStatus.InvalidSession;
        }

        if (workspaceId == Guid.Empty)
        {
            return MediaUploadStatus.InvalidInput;
        }

        var sessions = await db
            .AuthenticationSessions.FromSqlInterpolated(
                $"""
                SELECT *
                FROM "AuthenticationSessions"
                WHERE "SessionId" = {sessionId}
                  AND "UserId" = {userId}
                FOR UPDATE
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var session = sessions.SingleOrDefault();

        if (
            session is null
            || session.RevokedAtUtc is not null
            || session.ExpiresAtUtc <= clock.GetUtcNow().UtcDateTime
        )
        {
            return MediaUploadStatus.InvalidSession;
        }

        var contexts = await db
            .WorkspaceContexts.FromSqlInterpolated(
                $"""
                SELECT *
                FROM "WorkspaceContexts"
                WHERE "SessionId" = {sessionId}
                  AND "UserId" = {userId}
                FOR UPDATE
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var context = contexts.SingleOrDefault();

        if (
            context is null
            || context.RetiredAtUtc is not null
            || context.ExpiresAtUtc <= clock.GetUtcNow().UtcDateTime
            || context.ExpiresAtUtc > session.ExpiresAtUtc
        )
        {
            return MediaUploadStatus.InvalidSession;
        }

        if (context.WorkspaceId != workspaceId)
        {
            return MediaUploadStatus.WorkspaceUnavailable;
        }

        var workspaces = await db
            .Workspaces.FromSqlInterpolated(
                $"""
                SELECT *
                FROM "Workspaces"
                WHERE id = {workspaceId}
                FOR UPDATE
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var workspace = workspaces.SingleOrDefault();

        if (workspace is null || workspace.DisabledAtUtc is not null)
        {
            return MediaUploadStatus.WorkspaceUnavailable;
        }

        var memberships = await db
            .WorkspaceMembers.FromSqlInterpolated(
                $"""
                SELECT *
                FROM "WorkspaceMembers"
                WHERE workspace_id = {workspaceId}
                  AND user_id = {userId}
                FOR UPDATE
                """
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var membership = memberships.SingleOrDefault();

        var now = clock.GetUtcNow().UtcDateTime;

        if (session.ExpiresAtUtc <= now || context.ExpiresAtUtc <= now)
        {
            return MediaUploadStatus.InvalidSession;
        }

        if (
            membership is null
            || membership.RevokedAtUtc is not null
            || membership.Role
                is not (WorkspaceRole.Owner or WorkspaceRole.Admin or WorkspaceRole.Member)
        )
        {
            return MediaUploadStatus.WorkspaceUnavailable;
        }

        if (requireOwner && membership.Role != WorkspaceRole.Owner)
        {
            return MediaUploadStatus.Forbidden;
        }

        return MediaUploadStatus.Success;
    }
}
