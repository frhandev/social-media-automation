using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using SocialFlow.Application.Authentication;

namespace SocialFlow.Infrastructure.Identity;

public sealed class SessionCookieEvents(
    IAuthenticationSessionService sessions,
    TimeProvider clock
) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(
        CookieValidatePrincipalContext context)
    {
        var cancellationToken =
            context.HttpContext.RequestAborted;

        if (!SessionClaims.TryRead(
            context.Principal,
            out var userId,
            out var sessionId))
        {
            await RejectAsync(context);
            return;
        }

        var valid = await sessions.ValidateAsync(
            userId,
            sessionId,
            cancellationToken);

        if (!valid)
        {
            await RejectAsync(context);
            return;
        }

        // Preserve ASP.NET Core Identity validation.
        await SecurityStampValidator
            .ValidatePrincipalAsync(context);

        if (context.Principal is null)
        {
            await sessions.RevokeAsync(
                userId,
                sessionId,
                cancellationToken);

            return;
        }

        if (!SessionClaims.TryRead(
            context.Principal,
            out var refreshedUserId,
            out var refreshedSessionId) ||
            refreshedUserId != userId ||
            refreshedSessionId != sessionId)
        {
            await RejectAsync(context);
            return;
        }

        if (context.ShouldRenew)
        {
            var issuedAt = context.Properties.IssuedUtc;
            var expiresAt = context.Properties.ExpiresUtc;

            if (issuedAt is null || expiresAt is null)
            {
                await RejectAsync(context);
                return;
            }

            var lifetime =
                expiresAt.Value - issuedAt.Value;

            var newExpiration = clock.GetUtcNow()
                .Add(lifetime)
                .UtcDateTime;

            var renewed = await sessions.RenewAsync(
                userId,
                sessionId,
                newExpiration,
                cancellationToken);

            if (!renewed)
            {
                await RejectAsync(context);
            }
        }
    }

    public override async Task CheckSlidingExpiration(
        CookieSlidingExpirationContext context)
    {
        if (!context.ShouldRenew)
        {
            return;
        }

        if (!SessionClaims.TryRead(
            context.Principal,
            out var userId,
            out var sessionId))
        {
            context.ShouldRenew = false;
            return;
        }

        var lifetime =
            context.ElapsedTime + context.RemainingTime;

        var newExpiration = clock.GetUtcNow()
            .Add(lifetime)
            .UtcDateTime;

        context.ShouldRenew = await sessions.RenewAsync(
            userId,
            sessionId,
            newExpiration,
            context.HttpContext.RequestAborted);
    }

    public override Task RedirectToLogin(
    RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode =
            StatusCodes.Status401Unauthorized;

        context.Response.Headers.Remove("Location");

        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(
        RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode =
            StatusCodes.Status403Forbidden;

        context.Response.Headers.Remove("Location");

        return Task.CompletedTask;
    }

    private static async Task RejectAsync(
        CookieValidatePrincipalContext context)
    {
        context.ShouldRenew = false;

        context.RejectPrincipal();

        await context.HttpContext.SignOutAsync(
            IdentityConstants.ApplicationScheme);
    }
}