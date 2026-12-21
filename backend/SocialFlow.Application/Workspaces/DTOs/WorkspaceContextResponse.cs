using System.Text.Json.Serialization;
using SocialFlow.Application.Workspaces;

namespace SocialFlow.Application.Workspaces.DTOs;

public sealed record WorkspaceContextResponse
{
    public long ContextVersion { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ActiveWorkspaceResponse? ActiveWorkspace { get; }

    public WorkspaceContextResponse(
        long contextVersion,
        ActiveWorkspaceResponse? activeWorkspace)
    {
        if (!WorkspaceContextVersion.IsValid(contextVersion))
        {
            throw new ArgumentOutOfRangeException(
                nameof(contextVersion));
        }

        if (contextVersion == 0 && activeWorkspace is not null)
        {
            throw new ArgumentException(
                "Version zero cannot have an active workspace.",
                nameof(activeWorkspace));
        }

        ContextVersion = contextVersion;
        ActiveWorkspace = activeWorkspace;
    }
}
