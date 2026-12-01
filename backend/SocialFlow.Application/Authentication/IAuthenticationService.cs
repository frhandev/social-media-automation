
using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.Application.Authentication;

public interface IAuthenticationService
{
    Task<AuthenticationResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default
    );
}
