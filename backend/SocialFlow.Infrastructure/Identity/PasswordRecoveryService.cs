using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using SocialFlow.Application.Authentication;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Email;

namespace SocialFlow.Infrastructure.Identity;

public sealed class PasswordRecoveryService(
    UserManager<ApplicationUser> userManager,
    IEmailService emailService)
    : IPasswordRecoveryService
{
    // Trusted local frontend URL.
    // Production URL configuration is deferred.
    private const string ResetPageUrl =
        "http://localhost:3000/reset-password";

    public async Task SendResetLinkAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(
            email.Trim());

        if (user is null ||
            !user.EmailConfirmed ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var token =
            await userManager.GeneratePasswordResetTokenAsync(
                user);

        var encodedToken =
            WebEncoders.Base64UrlEncode(
                Encoding.UTF8.GetBytes(token));

        var resetLink =
            $"{ResetPageUrl}" +
            $"#email={Uri.EscapeDataString(user.Email)}" +
            $"&resetToken={Uri.EscapeDataString(encodedToken)}";

        var subject =
            "Reset your SocialFlow AI password";

        var body =
            "A password reset was requested for your account.\n\n" +
            $"Open the following link:\n{resetLink}\n\n" +
            "This link expires 30 minutes after generation.\n\n" +
            "If you did not request a password reset, " +
            "you can ignore this message.";

        await emailService.SendAsync(
            user.Email,
            subject,
            body,
            cancellationToken);
    }

    public async Task<bool> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string token;

        try
        {
            var tokenBytes =
                WebEncoders.Base64UrlDecode(
                    request.ResetToken);

            token = new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true)
                .GetString(tokenBytes);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        var user = await userManager.FindByEmailAsync(
            request.Email.Trim());

        if (user is null || !user.EmailConfirmed)
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var result =
            await userManager.ResetPasswordAsync(
                user,
                token,
                request.NewPassword);

        return result.Succeeded;
    }
}