using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SocialFlow.Application.Workspaces.DTOs;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SelectWorkspaceRequest : IValidatableObject
{
    [Required]
    public Guid? WorkspaceId { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (WorkspaceId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Workspace ID must not be empty.",
                new[] { nameof(WorkspaceId) });
        }
    }
}
