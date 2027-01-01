using System.ComponentModel.DataAnnotations;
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
public sealed class PostsController(
    IPostQueryService queryService,
    IPostCommandService commandService
) : ControllerBase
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

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PostDetailsResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<PostDetailsResponse>> Create(
        [FromBody] CreatePostRequest request,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await commandService.CreateAsync(context, request, cancellationToken);

        if (result.Status != PostCommandStatus.Success)
        {
            return CommandError(result.Status, result.Error);
        }

        var post = result.Value
            ?? throw new InvalidOperationException("Post creation succeeded without a response.");

        return CreatedAtAction(nameof(GetById), new { id = post.Id }, post);
    }

    [HttpPut("{id:guid}")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PostDetailsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<PostDetailsResponse>> Update(
        Guid id,
        [FromBody] UpdatePostRequest request,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await commandService.UpdateAsync(context, id, request, cancellationToken);

        if (result.Status != PostCommandStatus.Success)
        {
            return CommandError(result.Status, result.Error);
        }

        var post = result.Value
            ?? throw new InvalidOperationException("Post update succeeded without a response.");

        return Ok(post);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] [Range(typeof(long), "1", "9223372036854775807")] long version,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await commandService.DeleteAsync(context, id, version, cancellationToken);

        if (result.Status != PostCommandStatus.Success)
        {
            return CommandError(result.Status, result.Error);
        }

        return NoContent();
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

    private ActionResult CommandError(PostCommandStatus status, string? error)
    {
        return status switch
        {
            PostCommandStatus.InvalidInput => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid post request.",
                detail: error
            ),

            PostCommandStatus.InvalidSession => Unauthorized(),

            PostCommandStatus.WorkspaceUnavailable => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Workspace unavailable."
            ),

            PostCommandStatus.Forbidden => Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Post operation is forbidden."
            ),

            PostCommandStatus.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Post or selected media unavailable.",
                detail: error
            ),

            PostCommandStatus.Conflict => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Post operation conflict.",
                detail: error
            ),

            _ => throw new InvalidOperationException("Unexpected post command result."),
        };
    }
}
