using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SocialFlow.Application.Authentication;
using SocialFlow.Application.Authentication.DTOs;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace SocialFlow.Infrastructure.Identity;

public class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IAuthenticationSessionService sessionService,
    IHttpContextAccessor httpContextAccessor,
    IOptionsMonitor<CookieAuthenticationOptions> cookieOptions,
    TimeProvider clock
) : SocialFlow.Application.Authentication.IAuthenticationService
{
    public async Task<AuthenticationResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var email = request.Email.Trim();
        var userId = Guid.NewGuid();

        var user = new ApplicationUser
        {
            Id = userId,
            FullName = request.FullName.Trim(),
            Email = email,
            UserName = userId.ToString("N"),
            EmailConfirmed = false,
        };

        IdentityResult result;

        try
        {
            result = await userManager.CreateAsync(user, request.Password);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException postgres
                && postgres.SqlState == PostgresErrorCodes.UniqueViolation
                && postgres.ConstraintName == "EmailIndex")
        {
            return new AuthenticationResult(null, "EMAIL_ALREADY_EXISTS");
        }

        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code == "DuplicateEmail"))
            {
                return new AuthenticationResult(null, "EMAIL_ALREADY_EXISTS");
            }

            var errors = result.Errors
                .GroupBy(error =>
                    error.Code.StartsWith("Password",
                        StringComparison.Ordinal)
                        ? "password"
                        : "registration")
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error =>
                        error.Code.StartsWith("Password",
                            StringComparison.Ordinal)
                            ? error.Description
                            : "Invalid registration data.")
                        .Distinct()
                        .ToArray());

            return new AuthenticationResult(null, "VALIDATION_FAILED", errors);
        }

        return new AuthenticationResult(
            new UserResponse(
                user.Id,
                user.FullName,
                user.Email!,
                user.EmailConfirmed));
    }

    public async Task<AuthenticationResult> LoginAsync(
    LoginRequest request,
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(
            request.Email.Trim());

        if (user is null)
        {
            return new AuthenticationResult(
                null,
                "INVALID_CREDENTIALS");
        }

        var result = await signInManager
            .CheckPasswordSignInAsync(
                user,
                request.Password,
                lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            return new AuthenticationResult(
                null,
                "INVALID_CREDENTIALS");
        }

        // Do not bypass a future two-factor authentication flow.
        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            return new AuthenticationResult(
                null,
                "INVALID_CREDENTIALS");
        }

        var httpContext = httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException(
                "HTTP context is unavailable.");

        // Retire the previous session when replacing its cookie.
        if (SessionClaims.TryRead(
            httpContext.User,
            out var previousUserId,
            out var previousSessionId))
        {
            await sessionService.RevokeAsync(
                previousUserId,
                previousSessionId,
                cancellationToken);
        }

        var issuedAt = clock.GetUtcNow();

        var lifetime = cookieOptions
            .Get(IdentityConstants.ApplicationScheme)
            .ExpireTimeSpan;

        var expiresAt = issuedAt.Add(lifetime);

        var sessionId = await sessionService.CreateAsync(
            user.Id,
            expiresAt.UtcDateTime,
            cancellationToken);

        try
        {
            var properties = new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = true,
                IssuedUtc = issuedAt,
                ExpiresUtc = expiresAt
            };

            await signInManager.SignInWithClaimsAsync(
                user,
                properties,
                [
                    new Claim(
                    SessionClaims.SessionIdClaimType,
                    sessionId.ToString())
                ]);
        }
        catch
        {
            await sessionService.RevokeAsync(
                user.Id,
                sessionId,
                CancellationToken.None);

            throw;
        }

        return new AuthenticationResult(
            new UserResponse(
                user.Id,
                user.FullName,
                user.Email!,
                user.EmailConfirmed));
    }


    public async Task<UserResponse?> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
        {
            return null;
        }

        return new UserResponse(user.Id, user.FullName, user.Email!, user.EmailConfirmed);
    }

    public async Task LogoutAsync(
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var principal =
            httpContextAccessor.HttpContext?.User;

        if (SessionClaims.TryRead(
            principal,
            out var userId,
            out var sessionId))
        {
            await sessionService.RevokeAsync(
                userId,
                sessionId,
                cancellationToken);
        }

        await signInManager.SignOutAsync();
    }

}