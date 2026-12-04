using Microsoft.Extensions.Options;
using SocialFlow.Infrastructure.Email;

namespace SocialFlow.API.Authentication;

public sealed class PasswordRecoveryQueue(IOptions<EmailOptions> emailOptions)
    : EmailRequestQueue(emailOptions)
{
}