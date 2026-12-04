using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SocialFlow.API.Authentication;
using SocialFlow.API.Configuration;
using SocialFlow.Application.Authentication;
using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/auth")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class EmailConfirmationController(
    EmailConfirmationQueue queue,
    ILookupNormalizer normalizer,
    IEmailConfirmationService confirmationService)
    : ControllerBase
{
    [HttpPost("confirm-email")]
    [EnableRateLimiting(
        RateLimitingConfiguration.ConfirmEmailPolicy)]
    public async Task<ActionResult> ConfirmEmail(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        var succeeded =
            await confirmationService.ConfirmEmailAsync(
                request,
                cancellationToken);

        if (!succeeded)
        {
            return ConfirmationProblem(
                StatusCodes.Status400BadRequest,
                "EMAIL_CONFIRMATION_FAILED",
                "The confirmation link is invalid, " +
                "expired or has already been used.");
        }

        return NoContent();

    }

    [HttpPost("resend-confirmation")]
    [EnableRateLimiting(
        RateLimitingConfiguration.ResendConfirmationPolicy)]
    public ActionResult ResendConfirmation(ResendConfirmationRequest request)
    {
        var normalizedEmail =
            normalizer.NormalizeEmail(
                request.Email.Trim())
                ?? request.Email.Trim();

        var admission = queue.TryEnqueue(
            normalizedEmail,
            out var retryAfterSeconds);

        if (admission == RecoveryAdmission.RateLimited)
        {
            Response.Headers["Retry-After"] =
                retryAfterSeconds.ToString(
                    CultureInfo.InvariantCulture);

            return ConfirmationProblem(
                StatusCodes.Status429TooManyRequests,
                "RATE_LIMITED",
                "Too many requests. Please try again later.");
        }

        if (admission == RecoveryAdmission.Unavailable)
        {
            return ConfirmationProblem(
                StatusCodes.Status503ServiceUnavailable,
                "EMAIL_DELIVERY_UNAVAILABLE",
                "Email confirmation is temporarily unavailable.");
        }

        return Accepted(new
        {
            message =
                "If the account is eligible, " +
                "email confirmation instructions will be sent."
        });
    }

    private ObjectResult ConfirmationProblem(int statusCode, string code, string title)
    {
        var problem =
            ProblemDetailsFactory.CreateProblemDetails(
                HttpContext,
                statusCode: statusCode,
                title: title);

        problem.Extensions["code"] = code;

        return StatusCode(statusCode, problem);
    }
}