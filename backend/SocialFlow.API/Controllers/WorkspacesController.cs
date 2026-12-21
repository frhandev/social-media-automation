
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/workspaces")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class WorkspacesController(
    IWorkspaceService workspaceService,
    IWorkspaceContextService contextService
) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(
        typeof(PagedResponse<WorkspaceResponse>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<PagedResponse<WorkspaceResponse>>>
        List(
            [FromQuery] WorkspaceListRequest request,
            CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(
            ClaimTypes.NameIdentifier)?.Value;

        if (User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(userIdClaim, out var userId) ||
            userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var result = await workspaceService.ListAsync(
            userId,
            request,
            cancellationToken);

        if (result.Succeeded)
        {
            return Ok(result.Response!);
        }

        if (result.ErrorCode == "UNAUTHORIZED")
        {
            return Unauthorized();
        }

        if (result.ErrorCode == "VALIDATION_FAILED")
        {
            AddValidationErrors(
                result.Errors,
                "Invalid pagination parameters.");

            return ValidationProblem(ModelState);
        }

        throw new InvalidOperationException(
            "Unexpected workspace listing result.");
    }

    [HttpGet("status")]
    [ProducesResponseType(
        typeof(WorkspaceStatusResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<WorkspaceStatusResponse>>
        GetStatus(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(
            ClaimTypes.NameIdentifier)?.Value;

        if (User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(userIdClaim, out var userId) ||
            userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var status = await workspaceService.GetStatusAsync(
            userId,
            cancellationToken);

        if (status is null)
        {
            return Unauthorized();
        }

        return Ok(status);
    }

    [HttpPost]
    [ProducesResponseType(
        typeof(WorkspaceResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(
        typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<WorkspaceResponse>> Create(
        [FromBody] CreateWorkspaceRequest request,
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(
            ClaimTypes.NameIdentifier)?.Value;

        if (User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(userIdClaim, out var userId) ||
            userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var result = await workspaceService.CreateAsync(
            userId,
            request,
            cancellationToken);

        if (result.Succeeded)
        {
            var workspace = result.Workspace!;

            Response.Headers.ETag =
                FormattableString.Invariant(
                    $"\"rev-{workspace.Version}\"");

            return StatusCode(
                StatusCodes.Status201Created,
                workspace);
        }

        if (result.ErrorCode == "UNAUTHORIZED")
        {
            return Unauthorized();
        }

        if (result.ErrorCode == "VALIDATION_FAILED")
        {
            AddValidationErrors(
                result.Errors,
                "Invalid workspace data.");

            return ValidationProblem(ModelState);
        }

        throw new InvalidOperationException(
            "Unexpected workspace creation result.");
    }

    // GET /api/v1/workspaces/context
    [HttpGet("context")]
    [ProducesResponseType(
        typeof(WorkspaceContextResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WorkspaceContextResponse>>
        GetContext(CancellationToken cancellationToken)
    {
        if (!SessionClaims.TryRead(
                User,
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        var result = await contextService.GetAsync(
            userId,
            sessionId,
            cancellationToken);

        return MapContextResult(result);
    }

    // PUT /api/v1/workspaces/context
    [HttpPut("context")]
    [ProducesResponseType(
        typeof(WorkspaceContextResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(
        StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(
        StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WorkspaceContextResponse>>
        SelectContext(
            [FromBody] SelectWorkspaceRequest request,
            CancellationToken cancellationToken)
    {
        if (!SessionClaims.TryRead(
                User,
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        if (request?.WorkspaceId is not Guid workspaceId ||
            workspaceId == Guid.Empty)
        {
            return BadRequest();
        }

        var versionError =
            ReadContextVersion(out var expectedVersion);

        if (versionError is not null)
        {
            return versionError;
        }

        var result = await contextService.SelectAsync(
            userId,
            sessionId,
            workspaceId,
            expectedVersion,
            cancellationToken);

        return MapContextResult(result);
    }

    // DELETE /api/v1/workspaces/context
    [HttpDelete("context")]
    [ProducesResponseType(
        typeof(WorkspaceContextResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(
        StatusCodes.Status428PreconditionRequired)]
    [ProducesResponseType(
        StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<WorkspaceContextResponse>>
        ClearContext(CancellationToken cancellationToken)
    {
        if (!SessionClaims.TryRead(
                User,
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        var versionError =
            ReadContextVersion(out var expectedVersion);

        if (versionError is not null)
        {
            return versionError;
        }

        var result = await contextService.ClearAsync(
            userId,
            sessionId,
            expectedVersion,
            cancellationToken);

        return MapContextResult(result);
    }

    private ActionResult? ReadContextVersion(
        out long version)
    {
        var values = Request.Headers.TryGetValue(
            WorkspaceContextVersion.HeaderName,
            out var header)
                ? header.ToArray()
                : null;

        var status = WorkspaceContextVersion.Parse(
            values,
            out version);

        return status switch
        {
            WorkspaceContextVersionStatus.Valid => null,

            WorkspaceContextVersionStatus.Missing =>
                Problem(
                    statusCode:
                        StatusCodes.Status428PreconditionRequired,
                    title:
                        "Workspace context version is required."),

            WorkspaceContextVersionStatus.Invalid =>
                Problem(
                    statusCode:
                        StatusCodes.Status400BadRequest,
                    title:
                        "Invalid workspace context version."),

            _ => throw new InvalidOperationException(
                "Unexpected context version status.")
        };
    }

    private ActionResult<WorkspaceContextResponse>
        MapContextResult(WorkspaceContextResult result)
    {
        switch (result.Status)
        {
            case WorkspaceContextStatus.Success:
                return Ok(
                    result.Context ??
                    throw new InvalidOperationException(
                        "Missing workspace context response."));

            case WorkspaceContextStatus.InvalidInput:
                return BadRequest();

            case WorkspaceContextStatus.InvalidSession:
                return Unauthorized();

            case WorkspaceContextStatus.WorkspaceUnavailable:
                return Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Workspace unavailable.");

            case WorkspaceContextStatus.VersionConflict:
                return Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Workspace context version conflict.");

            case WorkspaceContextStatus.VersionExhausted:
                throw new InvalidOperationException(
                    "Workspace context version exhausted.");

            default:
                throw new InvalidOperationException(
                    "Unexpected workspace context result.");
        }
    }

    private void AddValidationErrors(
        IReadOnlyDictionary<string, string[]>? errors,
        string fallbackMessage)
    {
        if (errors is not null)
        {
            foreach (var field in errors)
            {
                foreach (var error in field.Value)
                {
                    ModelState.AddModelError(
                        field.Key,
                        error);
                }
            }
        }

        if (ModelState.IsValid)
        {
            ModelState.AddModelError(
                "request",
                fallbackMessage);
        }
    }
}
