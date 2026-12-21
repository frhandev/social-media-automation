using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public enum WorkspaceContextStatus
{
    Success,
    InvalidInput,
    InvalidSession,
    WorkspaceUnavailable,
    VersionConflict,
    VersionExhausted
}

public sealed record WorkspaceContextResult(
    WorkspaceContextStatus Status,
    WorkspaceContextResponse? Context = null);