using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.SocialAccounts.DTOs;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.YouTube;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/social-accounts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SocialAccountsController(YouTubeAccountQueryService queryService)
    : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SocialAccountResponse>>> List(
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

        var result = await queryService.ListAsync(
            userId,
            sessionId,
            workspaceId,
            cancellationToken
        );

        if (result.Status != 200)
        {
            return Problem(statusCode: result.Status, title: "Social accounts are unavailable.");
        }

        return Ok(result.Accounts);
    }
}
