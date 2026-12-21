using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Authentication;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class AuthenticationSessionConfiguration
    : IEntityTypeConfiguration<AuthenticationSession>
{
    public void Configure(
        EntityTypeBuilder<AuthenticationSession> builder)
    {
        builder.ToTable("AuthenticationSessions", table =>
        {
            table.HasCheckConstraint(
                "CK_AuthenticationSessions_Expiration",
                "\"ExpiresAtUtc\" > \"IssuedAtUtc\"");

            table.HasCheckConstraint(
                "CK_AuthenticationSessions_Revocation",
                "\"RevokedAtUtc\" IS NULL OR " +
                "\"RevokedAtUtc\" >= \"IssuedAtUtc\"");
        });

        builder.HasKey(session => session.SessionId);

        builder.Property(session => session.SessionId)
            .ValueGeneratedNever();

        builder.HasAlternateKey(session => new
        {
            session.SessionId,
            session.UserId
        });

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(session => session.UserId);

        builder.HasIndex(session => session.ExpiresAtUtc);
    }
}