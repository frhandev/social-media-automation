using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/workspaces/{workspaceId:guid}")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class WorkspaceSettingsController(
    IWorkspaceSettingsService settingsService
) : ControllerBase
{
    private const string WorkspaceHeader =
        "X-Workspace-Id";

    [HttpGet]
    [ProducesResponseType(
        typeof(WorkspaceResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkspaceResponse>>
        GetSettings(
            Guid workspaceId,
            CancellationToken cancellationToken)
    {
        if (!SessionClaims.TryRead(
                User,
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        var scopeError =
            ValidateWorkspaceHeader(workspaceId);

        if (scopeError is not null)
        {
            return scopeError;
        }

        var result = await settingsService.GetAsync(
            userId,
            sessionId,
            workspaceId,
            cancellationToken);

        return MapResult(result);
    }

    [HttpPatch]
    [ProducesResponseType(
        typeof(WorkspaceResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        StatusCodes.Status403Forbidden)]
    [ProducesResponseType(
        StatusCodes.Status404NotFound)]
    [ProducesResponseType(
        StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(
        StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<WorkspaceResponse>>
        UpdateSettings(
            Guid workspaceId,
            [FromBody] UpdateWorkspaceRequest request,
            CancellationToken cancellationToken)
    {
        if (!SessionClaims.TryRead(
                User,
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        var scopeError =
            ValidateWorkspaceHeader(workspaceId);

        if (scopeError is not null)
        {
            return scopeError;
        }

        if (!Request.Headers.TryGetValue(
                "If-Match",
                out var versions))
        {
            return Problem(
                statusCode:
                    StatusCodes.Status428PreconditionRequired,
                title:
                    "Workspace version is required.");
        }

        if (versions.Count != 1 ||
            !WorkspaceSettingsVersion.TryParse(
                versions[0],
                out var expectedVersion))
        {
            return Problem(
                statusCode:
                    StatusCodes.Status400BadRequest,
                title:
                    "Invalid workspace version.");
        }

        var result = await settingsService.UpdateAsync(
            userId,
            sessionId,
            workspaceId,
            request,
            expectedVersion,
            cancellationToken);

        return MapResult(result);
    }

    private ActionResult? ValidateWorkspaceHeader(
        Guid routeWorkspaceId)
    {
        if (routeWorkspaceId == Guid.Empty ||
            !Request.Headers.TryGetValue(
                WorkspaceHeader,
                out var values) ||
            values.Count != 1 ||
            !Guid.TryParseExact(
                values[0],
                "D",
                out var headerWorkspaceId) ||
            headerWorkspaceId == Guid.Empty)
        {
            return Problem(
                statusCode:
                    StatusCodes.Status400BadRequest,
                title:
                    "A valid workspace identifier is required.");
        }

        if (routeWorkspaceId != headerWorkspaceId)
        {
            return WorkspaceUnavailable();
        }

        return null;
    }

    private ActionResult WorkspaceUnavailable()
    {
        return Problem(
            statusCode:
                StatusCodes.Status404NotFound,
            title:
                "Workspace unavailable.");
    }

    private ActionResult<WorkspaceResponse> MapResult(
        WorkspaceSettingsResult result)
    {
        switch (result.Status)
        {
            case WorkspaceSettingsStatus.Success:

                var workspace = result.Workspace ??
                    throw new InvalidOperationException(
                        "Missing workspace settings response.");

                Response.Headers.ETag =
                    WorkspaceSettingsVersion.Format(
                        workspace.Version);

                return Ok(workspace);

            case WorkspaceSettingsStatus.InvalidInput:

                return BadRequest();

            case WorkspaceSettingsStatus.InvalidSession:

                return Unauthorized();

            case WorkspaceSettingsStatus.WorkspaceUnavailable:

                return WorkspaceUnavailable();

            case WorkspaceSettingsStatus.Forbidden:

                return Problem(
                    statusCode:
                        StatusCodes.Status403Forbidden,
                    title:
                        "Only the workspace owner may update settings.");

            case WorkspaceSettingsStatus.VersionConflict:

                return Problem(
                    statusCode:
                        StatusCodes.Status412PreconditionFailed,
                    title:
                        "Workspace settings version conflict.");

            default:

                throw new InvalidOperationException(
                    "Unexpected workspace settings result.");
        }
    }
}