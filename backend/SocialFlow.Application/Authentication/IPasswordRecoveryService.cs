using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.Application.Authentication;

public interface IPasswordRecoveryService
{
    Task SendResetLinkAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
}