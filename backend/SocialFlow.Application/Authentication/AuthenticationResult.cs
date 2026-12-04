
using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.Application.Authentication;

public sealed record AuthenticationResult(
    UserResponse? User,
    string? ErrorCode = null,
    IReadOnlyDictionary<string, string[]>? Errors = null
)
{
    public bool Succeeded => User is not null && ErrorCode is null;
}