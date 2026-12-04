using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.Authentication.DTOs;

public sealed class ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;
}