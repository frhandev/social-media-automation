using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Authentication.DTOs;

public sealed class ConfirmEmailRequest
{
    [Required]
    public Guid? UserId { get; set; }
    [Required]
    [MaxLength(2048)]
    public string ConfirmationToken { get; set; } = string.Empty;
}