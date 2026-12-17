using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Application.Workspaces;

public sealed record WorkspaceListResult(
    PagedResponse<WorkspaceResponse>? Response,
    string? ErrorCode = null,
    IReadOnlyDictionary<string, string[]>? Errors = null
)
{
    public bool Succeeded =>
        Response is not null && ErrorCode is null;
}