using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Authentication;
using SocialFlow.Domain.Authentication;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Identity;

public sealed class AuthenticationSessionService(
    ApplicationDbContext db,
    TimeProvider clock
) : IAuthenticationSessionService
{
    public async Task<Guid> CreateAsync(
        Guid userId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User ID is required.",
                nameof(userId));
        }

        if (expiresAtUtc.Kind != DateTimeKind.Utc ||
            expiresAtUtc <= now)
        {
            throw new ArgumentException(
                "A valid UTC expiration is required.",
                nameof(expiresAtUtc));
        }

        var sessionId = Guid.NewGuid();

        db.AuthenticationSessions.Add(
            new AuthenticationSession
            {
                SessionId = sessionId,
                UserId = userId,
                IssuedAtUtc = now,
                ExpiresAtUtc = expiresAtUtc
            });

        db.WorkspaceContexts.Add(
            new WorkspaceContext
            {
                SessionId = sessionId,
                UserId = userId,
                WorkspaceId = null,
                ContextVersion = 0,
                IssuedAtUtc = now,
                ExpiresAtUtc = expiresAtUtc
            });

        await db.SaveChangesAsync(cancellationToken);

        return sessionId;
    }

    public async Task RevokeAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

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
            session.RevokedAtUtc is not null)
        {
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;

        await db.AuthenticationSessions
            .Where(item =>
                item.SessionId == sessionId &&
                item.UserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    item => item.RevokedAtUtc,
                    (DateTime?)now),
                cancellationToken);

        await db.WorkspaceContexts
            .Where(item =>
                item.SessionId == sessionId &&
                item.UserId == userId &&
                item.RetiredAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    item => item.RetiredAtUtc,
                    (DateTime?)now),
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<bool> ValidateAsync(
    Guid userId,
    Guid sessionId,
    CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty ||
            sessionId == Guid.Empty)
        {
            return false;
        }

        var now = clock.GetUtcNow().UtcDateTime;

        return await db.WorkspaceContexts
            .AsNoTracking()
            .AnyAsync(context =>
                context.SessionId == sessionId &&
                context.UserId == userId &&
                context.RetiredAtUtc == null &&
                context.ExpiresAtUtc > now &&
                context.Session.RevokedAtUtc == null &&
                context.Session.ExpiresAtUtc > now &&
                context.ExpiresAtUtc <=
                    context.Session.ExpiresAtUtc,
                cancellationToken);
    }

    public async Task<bool> RenewAsync(
    Guid userId,
    Guid sessionId,
    DateTime expiresAtUtc,
    CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty ||
            sessionId == Guid.Empty ||
            expiresAtUtc.Kind != DateTimeKind.Utc)
        {
            return false;
        }

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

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

        var now = clock.GetUtcNow().UtcDateTime;

        if (session is null ||
            context is null ||
            session.RevokedAtUtc is not null ||
            context.RetiredAtUtc is not null ||
            session.ExpiresAtUtc <= now ||
            context.ExpiresAtUtc <= now ||
            context.ExpiresAtUtc > session.ExpiresAtUtc ||
            expiresAtUtc <= now)
        {
            return false;
        }

        var newExpiration =
            expiresAtUtc > session.ExpiresAtUtc
                ? expiresAtUtc
                : session.ExpiresAtUtc;

        var sessionRows = await db.AuthenticationSessions
            .Where(item =>
                item.SessionId == sessionId &&
                item.UserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    item => item.ExpiresAtUtc,
                    newExpiration),
                cancellationToken);

        var contextRows = await db.WorkspaceContexts
            .Where(item =>
                item.SessionId == sessionId &&
                item.UserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    item => item.ExpiresAtUtc,
                    newExpiration),
                cancellationToken);

        if (sessionRows != 1 || contextRows != 1)
        {
            return false;
        }

        await transaction.CommitAsync(cancellationToken);

        return true;
    }
}