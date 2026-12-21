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
}