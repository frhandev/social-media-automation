using System.ComponentModel.DataAnnotations;

namespace SocialFlow.Application.SocialAccounts.DTOs;

public sealed record ConnectYouTubeRequest(
    [property: Required]
    [property: StringLength(64)]
    [property: RegularExpression(@"\A/social-accounts\z")]
        string ReturnPath
);
