using System.Security.Claims;

namespace SocialFlow.Infrastructure.Identity;

public static class SessionClaims
{
    public const string SessionIdClaimType =
        "socialflow:session_id";

    public static bool TryRead(
        ClaimsPrincipal? principal,
        out Guid userId,
        out Guid sessionId)
    {
        userId = Guid.Empty;
        sessionId = Guid.Empty;

        if (principal?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var userClaims = principal
            .FindAll(ClaimTypes.NameIdentifier)
            .ToArray();

        var sessionClaims = principal
            .FindAll(SessionIdClaimType)
            .ToArray();

        return userClaims.Length == 1 &&
            sessionClaims.Length == 1 &&
            Guid.TryParse(
                userClaims[0].Value,
                out userId) &&
            Guid.TryParse(
                sessionClaims[0].Value,
                out sessionId) &&
            userId != Guid.Empty &&
            sessionId != Guid.Empty;
    }
}