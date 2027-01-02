using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.SocialAccounts.DTOs;

public sealed record ConnectYouTubeRequest(
    [Required] [StringLength(64)] [RegularExpression(@"\A/social-accounts\z")] string ReturnPath
);
