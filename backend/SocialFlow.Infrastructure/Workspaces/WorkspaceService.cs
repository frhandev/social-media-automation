using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Workspaces;

public sealed class WorkspaceService(
    ApplicationDbContext db
) : IWorkspaceService, IWorkspaceMembershipValidator
{
    public async Task<WorkspaceCreationResult> CreateAsync(
        Guid userId,
        CreateWorkspaceRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(request);

        if (userId == Guid.Empty)
        {
            return new WorkspaceCreationResult(
                null,
                "UNAUTHORIZED");
        }

        // Validate request.
        var validationResults = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true);

        if (!isValid)
        {
            return new WorkspaceCreationResult(
                null,
                "VALIDATION_FAILED",
                MapValidationErrors(validationResults));
        }

        // Verify that the user exists.
        var userExists = await db.Users.AnyAsync(
            user => user.Id == userId,
            cancellationToken);

        if (!userExists)
        {
            return new WorkspaceCreationResult(
                null,
                "UNAUTHORIZED");
        }

        var now = DateTime.UtcNow;

        // Create workspace.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            CreatedByUserId = userId,
            Name = request.GetNormalizedName(),
            TimeZone = request.GetNormalizedTimeZone(),
            Version = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        // Create owner membership.
        var owner = new WorkspaceMember
        {
            WorkspaceId = workspace.Id,
            UserId = userId,
            Role = WorkspaceRole.Owner,
            JoinedAtUtc = now,
            Workspace = workspace
        };

        workspace.Members.Add(owner);

        // Track both related entities.
        db.Workspaces.Add(workspace);

        // Persist both entities atomically.
        await db.SaveChangesAsync(cancellationToken);

        // Map entity to response DTO.
        var response = new WorkspaceResponse(
            workspace.Id,
            workspace.Name,
            workspace.TimeZone,
            owner.Role.ToString().ToLowerInvariant(),
            workspace.Version,
            workspace.CreatedAtUtc);

        return new WorkspaceCreationResult(response);
    }

    public Task<WorkspaceStatusResponse?> GetStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new WorkspaceStatusResponse(
                db.WorkspaceMembers.Any(member =>
                    member.UserId == user.Id &&
                    member.RevokedAtUtc == null &&
                    member.Workspace.DisabledAtUtc == null)
            ))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<WorkspaceListResult> ListAsync(
        Guid userId,
        WorkspaceListRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(request);

        if (userId == Guid.Empty)
        {
            return new WorkspaceListResult(
                null,
                "UNAUTHORIZED");
        }

        // Validate pagination parameters.
        var validationResults = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true);

        if (!isValid)
        {
            return new WorkspaceListResult(
                null,
                "VALIDATION_FAILED",
                MapValidationErrors(validationResults));
        }

        // Capture the validated pagination parameters.
        var page = request.Page;
        var pageSize = request.PageSize;

        var offset = checked((page - 1) * pageSize);

        // Verify that the user exists.
        var userExists = await db.Users.AnyAsync(
            user => user.Id == userId,
            cancellationToken);

        if (!userExists)
        {
            return new WorkspaceListResult(
                null,
                "UNAUTHORIZED");
        }

        // Build the membership-scoped query.
        var query = QueryActiveMemberships(userId);

        // Count eligible workspaces before pagination.
        var totalItems = await query.CountAsync(
            cancellationToken);

        // Avoid unnecessary queries for empty pages.
        if (offset >= totalItems)
        {
            var emptyResponse =
                new PagedResponse<WorkspaceResponse>(
                    Array.Empty<WorkspaceResponse>(),
                    page,
                    pageSize,
                    totalItems);

            return new WorkspaceListResult(emptyResponse);
        }

        // Apply deterministic ordering and pagination.
        var pagedQuery = query
            .OrderByDescending(member =>
                member.Workspace.CreatedAtUtc)
            .ThenByDescending(member =>
                member.WorkspaceId)
            .Skip(offset)
            .Take(pageSize);

        // Project only the requested page.
        var items = await ProjectWorkspaces(pagedQuery)
            .ToListAsync(cancellationToken);

        var response =
            new PagedResponse<WorkspaceResponse>(
                items,
                page,
                pageSize,
                totalItems);

        return new WorkspaceListResult(response);
    }

    public async Task<ActiveWorkspaceResponse?>
    ResolveActiveWorkspaceAsync(
        Guid userId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty ||
            workspaceId == Guid.Empty)
        {
            return null;
        }

        var membership = await QueryActiveMemberships(userId)
            .Where(member =>
                member.WorkspaceId == workspaceId)
            .Select(member => new
            {
                Id = member.WorkspaceId,
                Name = member.Workspace.Name,
                Role = member.Role
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (membership is null)
        {
            return null;
        }

        var role = membership.Role switch
        {
            WorkspaceRole.Owner => "owner",
            WorkspaceRole.Admin => "admin",
            WorkspaceRole.Member => "member",
            _ => null
        };

        if (role is null)
        {
            return null;
        }

        return new ActiveWorkspaceResponse(
            membership.Id,
            membership.Name,
            role);
    }

    // Build a read-only query scoped to the current user.
    internal IQueryable<WorkspaceMember> QueryActiveMemberships(
        Guid userId)
    {
        return db.WorkspaceMembers
            .AsNoTracking()
            .Where(member =>
                userId != Guid.Empty &&
                member.UserId == userId &&
                member.RevokedAtUtc == null &&
                member.Workspace.DisabledAtUtc == null);
    }

    // Project eligible memberships into workspace response DTOs.
    internal static IQueryable<WorkspaceResponse> ProjectWorkspaces(
        IQueryable<WorkspaceMember> memberships)
    {
        return memberships.Select(member =>
            new WorkspaceResponse(
                member.Workspace.Id,
                member.Workspace.Name,
                member.Workspace.TimeZone,
                member.Role == WorkspaceRole.Owner
                    ? "owner"
                    : member.Role == WorkspaceRole.Admin
                        ? "admin"
                        : "member",
                member.Workspace.Version,
                member.Workspace.CreatedAtUtc));
    }

    // Convert validation errors into the API field naming convention.
    private static IReadOnlyDictionary<string, string[]>
        MapValidationErrors(
            IEnumerable<ValidationResult> validationResults)
    {
        return validationResults
            .SelectMany(result =>
                result.MemberNames
                    .DefaultIfEmpty("request")
                    .Select(member => new
                    {
                        Member = JsonNamingPolicy
                            .CamelCase
                            .ConvertName(member),

                        Message = result.ErrorMessage
                            ?? "Invalid value."
                    }))
            .GroupBy(item => item.Member)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(item => item.Message)
                    .Distinct()
                    .ToArray());
    }
}