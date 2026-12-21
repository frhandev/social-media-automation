using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Workspaces;

public sealed class WorkspaceSettingsService(
    ApplicationDbContext db,
    TimeProvider clock
) : IWorkspaceSettingsService
{
    public Task<WorkspaceSettingsResult> GetAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            userId,
            sessionId,
            workspaceId,
            request: null,
            expectedVersion: null,
            cancellationToken);
    }

    public Task<WorkspaceSettingsResult> UpdateAsync(
        Guid userId,
        Guid sessionId,
        Guid workspaceId,
        UpdateWorkspaceRequest request,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(request);

        var isValidRequest = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults: null,
            validateAllProperties: true);

        if (!isValidRequest ||
            !WorkspaceSettingsVersion.IsValid(
                expectedVersion))
        {
            return Task.FromResult(
                Failure(
                    WorkspaceSettingsStatus.InvalidInput));
        }

        return ExecuteAsync(
            userId,
            sessionId,
            workspaceId,
            request,
            expectedVersion,
            cancellationToken);
    }

    private async Task<WorkspaceSettingsResult>
        ExecuteAsync(
            Guid userId,
            Guid sessionId,
            Guid workspaceId,
            UpdateWorkspaceRequest? request,
            long? expectedVersion,
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty ||
            sessionId == Guid.Empty)
        {
            return Failure(
                WorkspaceSettingsStatus.InvalidSession);
        }

        if (workspaceId == Guid.Empty)
        {
            return Failure(
                WorkspaceSettingsStatus.InvalidInput);
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        // 1. Lock and validate the authentication session.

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
                WorkspaceSettingsStatus.InvalidSession);
        }

        // 2. Lock and validate the active workspace context.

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
                WorkspaceSettingsStatus.InvalidSession);
        }

        if (context.WorkspaceId != workspaceId)
        {
            return Failure(
                WorkspaceSettingsStatus.WorkspaceUnavailable);
        }

        // 3. Lock the requested workspace.

        var workspaces = await db.Workspaces
            .FromSqlInterpolated($"""
                SELECT *
                FROM "Workspaces"
                WHERE id = {workspaceId}
                FOR UPDATE
                """)
            .AsTracking()
            .ToListAsync(cancellationToken);

        var workspace = workspaces.SingleOrDefault();

        if (workspace is null ||
            workspace.DisabledAtUtc is not null)
        {
            return Failure(
                WorkspaceSettingsStatus.WorkspaceUnavailable);
        }

        // 4. Lock the authenticated user's membership.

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

        var membership = memberships.SingleOrDefault();

        // Recheck expiration after waiting for locks.

        var now = clock.GetUtcNow().UtcDateTime;

        if (session.ExpiresAtUtc <= now ||
            context.ExpiresAtUtc <= now)
        {
            return Failure(
                WorkspaceSettingsStatus.InvalidSession);
        }

        if (membership is null ||
            membership.RevokedAtUtc is not null)
        {
            return Failure(
                WorkspaceSettingsStatus.WorkspaceUnavailable);
        }

        // Fail closed for unknown roles.

        var role = membership.Role switch
        {
            WorkspaceRole.Owner => "owner",
            WorkspaceRole.Admin => "admin",
            WorkspaceRole.Member => "member",
            _ => null
        };

        if (role is null)
        {
            return Failure(
                WorkspaceSettingsStatus.WorkspaceUnavailable);
        }

        // 5. Reading is allowed for all active roles.
        // Updating is restricted to the Owner.

        if (request is not null &&
            membership.Role != WorkspaceRole.Owner)
        {
            return Failure(
                WorkspaceSettingsStatus.Forbidden);
        }

        if (!WorkspaceSettingsVersion.IsValid(
                workspace.Version))
        {
            throw new InvalidOperationException(
                "Invalid persisted workspace version.");
        }

        // 6. Validate optimistic concurrency.

        if (request is not null)
        {
            if (workspace.Version != expectedVersion)
            {
                return Failure(
                    WorkspaceSettingsStatus.VersionConflict);
            }

            var updatedName =
                request.GetNormalizedName() ??
                workspace.Name;

            var updatedTimeZone =
                request.GetNormalizedTimeZone() ??
                workspace.TimeZone;

            var hasChanges =
                workspace.Name != updatedName ||
                workspace.TimeZone != updatedTimeZone;

            // A valid no-op does not increment the version.

            if (hasChanges)
            {
                if (workspace.Version ==
                    WorkspaceSettingsVersion.MaxValue)
                {
                    throw new InvalidOperationException(
                        "Workspace version exhausted.");
                }

                workspace.Name = updatedName;
                workspace.TimeZone = updatedTimeZone;
                workspace.UpdatedAtUtc = now;
                workspace.Version++;

                try
                {
                    await db.SaveChangesAsync(
                        cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return Failure(
                        WorkspaceSettingsStatus.VersionConflict);
                }
            }
        }

        // 7. Return only the approved response fields.

        var response = new WorkspaceResponse(
            workspace.Id,
            workspace.Name,
            workspace.TimeZone,
            role,
            workspace.Version,
            workspace.CreatedAtUtc);

        await transaction.CommitAsync(
            cancellationToken);

        return new WorkspaceSettingsResult(
            WorkspaceSettingsStatus.Success,
            response);
    }

    private static WorkspaceSettingsResult Failure(
        WorkspaceSettingsStatus status)
    {
        return new WorkspaceSettingsResult(status);
    }
}