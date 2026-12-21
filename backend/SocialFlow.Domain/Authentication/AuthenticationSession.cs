namespace SocialFlow.Domain.Authentication;

public sealed class AuthenticationSession
{
    public Guid SessionId { get; set; }

    public Guid UserId { get; set; }

    public DateTime IssuedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }
}