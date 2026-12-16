using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Persistence;

namespace SocialFlow.Infrastructure.Workspaces;

public sealed class WorkspaceService(
    ApplicationDbContext db
) : IWorkspaceService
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
            var errors = validationResults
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

            return new WorkspaceCreationResult(
                null,
                "VALIDATION_FAILED",
                errors);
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
}