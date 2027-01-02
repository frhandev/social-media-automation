using Microsoft.AspNetCore.DataProtection;

namespace SocialFlow.Infrastructure.YouTube;

public sealed class YouTubeCredentialProtector(IDataProtectionProvider provider)
{
    private IDataProtector Create(string purpose, Guid workspaceId, Guid resourceId)
    {
        return provider.CreateProtector(
            "SocialFlow.YouTube",
            "v1",
            purpose,
            workspaceId.ToString("N"),
            resourceId.ToString("N")
        );
    }

    public string ProtectAccessToken(Guid workspaceId, Guid accountId, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return Create("access-token", workspaceId, accountId).Protect(token);
    }

    public string UnprotectAccessToken(Guid workspaceId, Guid accountId, string protectedToken)
    {
        return Create("access-token", workspaceId, accountId).Unprotect(protectedToken);
    }

    public string ProtectRefreshToken(Guid workspaceId, Guid accountId, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return Create("refresh-token", workspaceId, accountId).Protect(token);
    }

    public string UnprotectRefreshToken(Guid workspaceId, Guid accountId, string protectedToken)
    {
        return Create("refresh-token", workspaceId, accountId).Unprotect(protectedToken);
    }

    public string ProtectVerifier(
        Guid workspaceId,
        Guid stateId,
        long contextVersion,
        string verifier
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(verifier);

        return Create("pkce-verifier", workspaceId, stateId)
            .CreateProtector(
                contextVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)
            )
            .Protect(verifier);
    }

    public string UnprotectVerifier(
        Guid workspaceId,
        Guid stateId,
        long contextVersion,
        string protectedVerifier
    )
    {
        return Create("pkce-verifier", workspaceId, stateId)
            .CreateProtector(
                contextVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)
            )
            .Unprotect(protectedVerifier);
    }
}
