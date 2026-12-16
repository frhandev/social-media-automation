using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/workspaces")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class WorkspacesController(
    IWorkspaceService workspaceService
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
    public async Task<ActionResult<WorkspaceStatusResponse>> GetStatus(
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