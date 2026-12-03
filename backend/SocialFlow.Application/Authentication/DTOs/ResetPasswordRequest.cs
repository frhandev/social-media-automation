using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Authentication.DTOs;

public sealed class ResetPasswordRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(2048)]
    public string ResetToken { get; set; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 12)]
    public string NewPassword { get; set; } = string.Empty;
}