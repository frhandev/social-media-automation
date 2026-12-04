using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SocialFlow.Infrastructure.Identity;

public sealed class EmailConfirmationTokenOptions
    : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "SocialFlowEmailConfirmation";

    public EmailConfirmationTokenOptions()
    {
        Name = ProviderName;

        TokenLifespan = TimeSpan.FromHours(24);
    }
}

public sealed class EmailConfirmationTokenProvider(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<EmailConfirmationTokenOptions> options,
    ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(
        dataProtectionProvider,
        options,
        logger)
{
}
