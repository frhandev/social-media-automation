using Microsoft.Extensions.Options;
using SocialFlow.Infrastructure.Email;

namespace SocialFlow.API.Authentication;

public sealed class EmailConfirmationQueue(IOptions<EmailOptions> emailOptions)
    : EmailRequestQueue(emailOptions)
{
}