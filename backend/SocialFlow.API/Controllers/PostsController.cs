using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Posts;
using SocialFlow.Application.Posts.Contracts;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/posts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PostsController(IPostQueryService queryService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<PostListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<PostListItemResponse>>> GetList(
        [FromQuery] PostListRequest request,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await queryService.ListAsync(context, request, cancellationToken);

        if (result.Status != PostQueryStatus.Success)
        {
            return QueryError(result.Status);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PostDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PostDetailsResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await queryService.GetAsync(context, id, cancellationToken);

        if (result.Status != PostQueryStatus.Success)
        {
            return QueryError(result.Status);
        }

        return Ok(result.Value);
    }

    private ActionResult? ReadContext(out PostRequestContext context)
    {
        context = default;

        if (!SessionClaims.TryRead(User, out var userId, out var sessionId))
        {
            return Unauthorized();
        }

        if (
            !Request.Headers.TryGetValue("X-Workspace-Id", out var workspaceValues)
            || workspaceValues.Count != 1
            || !Guid.TryParseExact(workspaceValues[0], "D", out var workspaceId)
            || workspaceId == Guid.Empty
        )
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "A valid workspace identifier is required."
            );
        }

        context = new PostRequestContext(userId, sessionId, workspaceId);

        return null;
    }

    private ActionResult QueryError(PostQueryStatus status)
    {
        return status switch
        {
            PostQueryStatus.InvalidInput => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid post request."
            ),

            PostQueryStatus.InvalidSession => Unauthorized(),

            PostQueryStatus.WorkspaceUnavailable => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Workspace unavailable."
            ),

            PostQueryStatus.Forbidden => Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Access to posts is forbidden."
            ),

            PostQueryStatus.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Post unavailable."
            ),

            _ => throw new InvalidOperationException("Unexpected post query result."),
        };
    }
}
