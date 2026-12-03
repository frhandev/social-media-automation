using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SocialFlow.Infrastructure.Identity;

public sealed class PasswordResetTokenOptions : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "SocialFlowPasswordReset";

    public PasswordResetTokenOptions()
    {
        Name = ProviderName;
        TokenLifespan = TimeSpan.FromMinutes(30);
    }
}

public sealed class PasswordResetTokenProvider(IDataProtectionProvider dataProtectionProvider
    , IOptions<PasswordResetTokenOptions> options
    , ILogger<DataProtectorTokenProvider<ApplicationUser>> logger) : DataProtectorTokenProvider<ApplicationUser>(dataProtectionProvider, options, logger)
{

}