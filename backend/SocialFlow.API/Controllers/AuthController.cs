using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SocialFlow.API.Configuration;
using SocialFlow.Application.Authentication;
using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(
    IAntiforgery antiforgery,
    IAuthenticationService authenticationService)
    : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public ActionResult<CsrfResponse> GetCsrfToken()
    {
        var tokens =
            antiforgery.GetAndStoreTokens(HttpContext);

        return Ok(new CsrfResponse(tokens.RequestToken!));
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitingConfiguration.RegisterPolicy)]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<UserResponse>> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result =
            await authenticationService.RegisterAsync(
                request,
                cancellationToken);

        if (result.Succeeded)
        {
            return StatusCode(
                StatusCodes.Status201Created,
                result.User);
        }

        if (result.ErrorCode == "EMAIL_ALREADY_EXISTS")
        {
            var problem = ProblemDetailsFactory.CreateProblemDetails(
                HttpContext,
                statusCode: StatusCodes.Status409Conflict,
                title: "Unable to register with this email.");

            problem.Extensions["code"] = "EMAIL_ALREADY_EXISTS";

            return Conflict(problem);
        }

        if (result.Errors is not null)
        {
            foreach (var field in result.Errors)
            {
                foreach (var error in field.Value)
                {
                    ModelState.AddModelError(
                        field.Key,
                        error);
                }
            }
        }

        return ValidationProblem(ModelState);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitingConfiguration.LoginPolicy)]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<UserResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await authenticationService.LoginAsync(request, cancellationToken);

        if (result.Succeeded)
        {
            return Ok(result.User);
        }

        var problem = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext,
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Invalid email or password.");

        problem.Extensions["code"] = "INVALID_CREDENTIALS";

        return Unauthorized(problem);
    }

    [Authorize]
    [HttpGet("me")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var user = await authenticationService.GetCurrentUserAsync(userId, cancellationToken);

        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(user);
    }

    [Authorize]
    [HttpPost("logout")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> Logout(CancellationToken cancellationToken)
    {
        await authenticationService.LogoutAsync(cancellationToken);

        return NoContent();
    }

}
