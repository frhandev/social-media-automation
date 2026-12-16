namespace SocialFlow.Application.Workspaces.DTOs;

public sealed record WorkspaceResponse(
    Guid Id,
    string Name,
    string TimeZone,
    string CurrentUserRole,
    long Version,
    DateTime CreatedAtUtc
);