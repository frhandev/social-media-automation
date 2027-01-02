using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.SocialAccounts.DTOs;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.YouTube;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/social-accounts/youtube")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class YouTubeController(YouTubeAuthorizationService authorization) : ControllerBase
{
    [HttpPost("connect")]
    public async Task<ActionResult<AuthorizationUrlResponse>> Connect(
        [FromBody] ConnectYouTubeRequest request,
        CancellationToken cancellationToken
    )
    {
        if (!SessionClaims.TryRead(User, out var userId, out var sessionId))
        {
            return Unauthorized();
        }

        if (
            !Request.Headers.TryGetValue("X-Workspace-Id", out var values)
            || values.Count != 1
            || !Guid.TryParseExact(values[0], "D", out var workspaceId)
            || workspaceId == Guid.Empty
        )
        {
            return Problem(statusCode: 400, title: "A valid workspace identifier is required.");
        }

        var result = await authorization.StartAsync(
            userId,
            sessionId,
            workspaceId,
            request.ReturnPath,
            cancellationToken
        );

        if (result.Status != 200 || result.Url is null)
        {
            return Problem(
                statusCode: result.Status,
                title: result.Status switch
                {
                    400 => "Invalid authorization request.",
                    401 => "Authentication required.",
                    403 => "A verified workspace owner is required.",
                    404 => "Workspace unavailable.",
                    503 => "YouTube integration is unavailable.",
                    _ => "Authorization failed.",
                }
            );
        }

        return Ok(new AuthorizationUrlResponse(result.Url));
    }
}
