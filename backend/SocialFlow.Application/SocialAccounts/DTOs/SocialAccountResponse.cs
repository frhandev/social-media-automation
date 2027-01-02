namespace SocialFlow.Application.SocialAccounts.DTOs;

public sealed record SocialAccountResponse(
    Guid Id,
    string Platform,
    string DisplayName,
    string ProviderAccountId,
    string Status,
    IReadOnlyList<string> Scopes,
    DateTimeOffset? LastVerifiedAtUtc
);
