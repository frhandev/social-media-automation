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
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PasswordRecoveryController(
    PasswordRecoveryQueue queue,
    ILookupNormalizer normalizer,
    IPasswordRecoveryService recoveryService) : ControllerBase
{
    [HttpPost("forgot-password")]
    [EnableRateLimiting(RateLimitingConfiguration.ForgotPasswordPolicy)]
    public ActionResult ForgotPassword(ForgotPasswordRequest request)
    {
        var normalizedEmail = normalizer.NormalizeEmail(request.Email.Trim()) ?? request.Email.Trim();

        var admission = queue.TryEnqueue(normalizedEmail, out var retryAfterSeconds);

        if (admission == RecoveryAdmission.RateLimited)
        {
            Response.Headers["Retry-After"] = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

            return RecoveryProblem(StatusCodes.Status429TooManyRequests, "RATE_LIMITED", "Too many requests. Please try again later.");
        }

        if (admission == RecoveryAdmission.Unavailable)
        {
            return RecoveryProblem(StatusCodes.Status503ServiceUnavailable, "EMAIL_DELIVERY_UNAVAILABLE", "Password recovery is temporarily unavailable.");
        }

        return Accepted(new { message = "If the account is eligible, password recovery instructions will be sent." });
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitingConfiguration.ResetPasswordPolicy)]
    public async Task<ActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var success = await recoveryService.ResetPasswordAsync(request, cancellationToken);

        if (!success)
        {
            return RecoveryProblem(StatusCodes.Status400BadRequest, "PASSWORD_RESET_FAILED", "The reset token is invalid or has expired, or the password does not meet requirements.");
        }

        return NoContent();
    }

    private ObjectResult RecoveryProblem(int statusCode, string code, string title)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode: statusCode, title: title);

        problem.Extensions["code"] = code;

        return StatusCode(statusCode, problem);
    }
}