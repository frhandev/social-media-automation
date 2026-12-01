namespace SocialFlow.Application.Authentication.DTOs;

public sealed record UserResponse(
    Guid Id,
     string FullName,
      string Email,
       bool EmailConfirmed
);