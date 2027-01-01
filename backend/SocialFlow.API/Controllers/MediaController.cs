using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SocialFlow.API.Configuration;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Media;
using SocialFlow.Application.Media.DTOs;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/media")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MediaController(
    IMediaUploadService uploadService,
    IMediaResourceService resourceService
) : ControllerBase
{
    private const long MaxRequestBytes = MediaUploadValidator.MaxVideoBytes + 1024L * 1024;

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<MediaResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<MediaResponse>>> GetList(
        [FromQuery] MediaListRequest request,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await resourceService.ListAsync(context, request, cancellationToken);

        if (result.Status != MediaResourceStatus.Success)
        {
            return ResourceError(result.Status);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(MediaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MediaResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await resourceService.GetAsync(context, id, cancellationToken);

        if (result.Status != MediaResourceStatus.Success)
        {
            return ResourceError(result.Status);
        }

        return Ok(result.Value);
    }

    [HttpGet("{id:guid}/content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status416RangeNotSatisfiable)]
    public async Task<IActionResult> GetContent(Guid id, CancellationToken cancellationToken)
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var result = await resourceService.OpenContentAsync(context, id, cancellationToken);

        if (result.Status != MediaResourceStatus.Success)
        {
            return ResourceError(result.Status);
        }

        var media = result.Value ?? throw new InvalidOperationException("Missing media content.");

        Response.Headers["X-Content-Type-Options"] = "nosniff";

        return File(media.Content, media.MimeType, enableRangeProcessing: true);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        var status = await resourceService.DeleteAsync(context, id, cancellationToken);

        if (status != MediaResourceStatus.Success)
        {
            return ResourceError(status);
        }

        return NoContent();
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting(RateLimitingConfiguration.MediaUploadPolicy)]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType(typeof(MediaResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<MediaResponse>> Upload(
        [FromForm] IFormFile? file,
        CancellationToken cancellationToken
    )
    {
        var error = ReadContext(out var context);

        if (error is not null)
        {
            return error;
        }

        if (
            file is null
            || file.Name != "file"
            || Request.Form.Files.Count != 1
            || Request.Form.Count != 0
            || file.Length <= 0
        )
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Exactly one nonempty file is required."
            );
        }

        if (file.Length > MediaUploadValidator.MaxVideoBytes)
        {
            return Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "The file exceeds the allowed size."
            );
        }

        await using var content = file.OpenReadStream();

        var result = await uploadService.UploadAsync(
            context.UserId,
            context.SessionId,
            context.WorkspaceId,
            file.FileName,
            file.ContentType,
            content,
            cancellationToken
        );

        if (result.Status == MediaUploadStatus.Success)
        {
            var media = result.Media
                ?? throw new InvalidOperationException("Missing media response.");

            return CreatedAtAction(nameof(GetById), new { id = media.Id }, media);
        }

        return result.Status switch
        {
            MediaUploadStatus.InvalidInput => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid media file."
            ),

            MediaUploadStatus.InvalidSession => Unauthorized(),

            MediaUploadStatus.WorkspaceUnavailable => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Workspace unavailable."
            ),

            MediaUploadStatus.Forbidden => Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Only workspace owners can upload media."
            ),

            MediaUploadStatus.FileTooLarge => Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "The file exceeds the allowed size."
            ),

            MediaUploadStatus.UnsupportedMediaType => Problem(
                statusCode: StatusCodes.Status415UnsupportedMediaType,
                title: "Unsupported or invalid media format."
            ),

            _ => throw new InvalidOperationException("Unexpected media upload result."),
        };
    }

    private ActionResult? ReadContext(out MediaRequestContext context)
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

        context = new MediaRequestContext(userId, sessionId, workspaceId);

        return null;
    }

    private ActionResult ResourceError(MediaResourceStatus status)
    {
        return status switch
        {
            MediaResourceStatus.InvalidInput => Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid media request."
            ),

            MediaResourceStatus.InvalidSession => Unauthorized(),

            MediaResourceStatus.WorkspaceUnavailable => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Workspace unavailable."
            ),

            MediaResourceStatus.Forbidden => Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Only workspace owners can delete media."
            ),

            MediaResourceStatus.NotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Media unavailable."
            ),

            MediaResourceStatus.InUse => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Media is in use.",
                detail: "This media is linked to one or more posts."
            ),

            _ => throw new InvalidOperationException("Unexpected media resource result."),
        };
    }
}
