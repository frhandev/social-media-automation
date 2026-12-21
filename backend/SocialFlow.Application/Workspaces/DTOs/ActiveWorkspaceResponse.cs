namespace SocialFlow.Application.Workspaces.DTOs;

public sealed record ActiveWorkspaceResponse
{
    public Guid Id { get; }
    public string Name { get; }
    public string Role { get; }

    public ActiveWorkspaceResponse(
        Guid id,
        string name,
        string role)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Workspace ID must not be empty.",
                nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (role is not ("owner" or "admin" or "member"))
        {
            throw new ArgumentException(
                "Workspace role must be owner, admin or member.",
                nameof(role));
        }

        Id = id;
        Name = name;
        Role = role;
    }
}
