using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SocialFlow.API.Configuration;
using SocialFlow.Application.Media;
using SocialFlow.Application.Media.DTOs;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/media")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MediaController(IMediaUploadService uploadService) : ControllerBase
{
    private const long MaxRequestBytes = MediaUploadValidator.MaxVideoBytes + 1024L * 1024;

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
            userId,
            sessionId,
            workspaceId,
            file.FileName,
            file.ContentType,
            content,
            cancellationToken
        );

        return result.Status switch
        {
            MediaUploadStatus.Success => StatusCode(
                StatusCodes.Status201Created,
                result.Media ?? throw new InvalidOperationException("Missing media response.")
            ),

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
}
