using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.Application.Authentication;

public interface IEmailConfirmationService
{
    Task SendConfirmationLinkAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken = default);
}