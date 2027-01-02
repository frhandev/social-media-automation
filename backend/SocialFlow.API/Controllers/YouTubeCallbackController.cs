using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.YouTube;

namespace SocialFlow.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/integrations/youtube")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class YouTubeCallbackController(
    YouTubeCallbackService callback,
    IWebHostEnvironment environment
) : ControllerBase
{
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(CancellationToken cancellationToken)
    {
        if (!SessionClaims.TryRead(User, out var userId, out var sessionId))
        {
            return Finish("session_required");
        }

        var query = Request.Query;

        if (
            !query.TryGetValue("state", out var states)
            || states.Count != 1
            || string.IsNullOrWhiteSpace(states[0])
        )
        {
            return Finish("invalid_state");
        }

        var hasCode = query.TryGetValue("code", out var codes);

        var hasError = query.TryGetValue("error", out var errors);

        if (hasCode == hasError || (hasCode && codes.Count != 1) || (hasError && errors.Count != 1))
        {
            return Finish("invalid_request");
        }

        var state = states[0]!;

        var code = hasCode ? codes[0] : null;

        var error = hasError ? errors[0] : null;

        if (
            state.Length != 43
            || (hasCode && (string.IsNullOrWhiteSpace(code) || code.Length > 4096))
            || (hasError && (string.IsNullOrWhiteSpace(error) || error.Length > 128))
        )
        {
            return Finish("invalid_request");
        }

        try
        {
            var result = await callback.CompleteAsync(
                userId,
                sessionId,
                state,
                code,
                error,
                cancellationToken
            );

            return Finish(result);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Finish("failed");
        }
    }

    private IActionResult Finish(string result)
    {
        var safeResult = result switch
        {
            "connected" => "connected",
            "denied" => "denied",
            "invalid_state" => "invalid_state",
            "invalid_request" => "invalid_request",
            "session_required" => "session_required",
            "authorization_failed" => "authorization_failed",
            "channel_unavailable" => "channel_unavailable",
            "offline_access_required" => "offline_access_required",
            "provider_unavailable" => "provider_unavailable",
            "conflict" => "conflict",
            _ => "failed",
        };

        var returnPath = environment.IsDevelopment()
            ? "http://localhost:3000/social-accounts"
            : "/social-accounts";

        Response.Headers["Location"] = $"{returnPath}?youtube={safeResult}";

        return StatusCode(StatusCodes.Status303SeeOther);
    }
}
