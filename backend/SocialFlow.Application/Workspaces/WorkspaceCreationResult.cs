using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public sealed record WorkspaceCreationResult(
    WorkspaceResponse? Workspace,
    string? ErrorCode = null,
    IReadOnlyDictionary<string, string[]>? Errors = null
)
{
    public bool Succeeded =>
        Workspace is not null && ErrorCode is null;
}