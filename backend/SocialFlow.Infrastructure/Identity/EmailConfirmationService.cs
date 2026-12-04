using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using SocialFlow.Application.Authentication;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Application.Email;

namespace SocialFlow.Infrastructure.Identity;

public sealed class EmailConfirmationService(
    UserManager<ApplicationUser> userManager,
    IEmailService emailService)
    : IEmailConfirmationService
{
    private const string ConfirmationPageUrl =
        "http://localhost:3000/confirm-email";

    public async Task SendConfirmationLinkAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByEmailAsync(
            email.Trim());

        if (user is null ||
            user.EmailConfirmed ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var token = await userManager
            .GenerateEmailConfirmationTokenAsync(user);

        var encodedToken = WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(token));

        var confirmationLink =
            $"{ConfirmationPageUrl}" +
            $"#userId={user.Id:D}" +
            $"&confirmationToken={Uri.EscapeDataString(encodedToken)}";

        const string subject =
            "Confirm your SocialFlow AI email";

        var body =
            "Welcome to SocialFlow AI.\n\n" +
            "Please confirm your email address:\n" +
            $"{confirmationLink}\n\n" +
            "This link expires 24 hours after generation.\n\n" +
            "If you did not create this account, " +
            "ignore this message. Do not confirm an " +
            "account you did not create.";

        await emailService.SendAsync(
            user.Email,
            subject,
            body,
            cancellationToken);
    }

    public async Task<bool> ConfirmEmailAsync(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.UserId is not Guid userId ||
            userId == Guid.Empty)
        {
            return false;
        }

        string token;

        try
        {
            var bytes = WebEncoders.Base64UrlDecode(
                request.ConfirmationToken);

            token = new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true
            ).GetString(bytes);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(
            userId.ToString());

        if (user is null ||
            user.EmailConfirmed ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return false;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var result = await userManager.ConfirmEmailAsync(
            user,
            token);

        return result.Succeeded;
    }
}