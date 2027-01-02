using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.SocialAccounts;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class TokenCredentialConfiguration : IEntityTypeConfiguration<TokenCredential>
{
    public void Configure(EntityTypeBuilder<TokenCredential> builder)
    {
        builder.ToTable("TokenCredentials", table =>
        {
            table.HasCheckConstraint(
                "CK_TokenCredentials_AccessToken",
                "length(btrim(\"ProtectedAccessToken\")) > 0"
            );

            table.HasCheckConstraint(
                "CK_TokenCredentials_RefreshToken",
                "length(btrim(\"ProtectedRefreshToken\")) > 0"
            );
        });

        builder.HasKey(credential => credential.SocialAccountId);

        builder.Property(credential => credential.SocialAccountId).ValueGeneratedNever();

        builder
            .Property(credential => credential.ProtectedAccessToken)
            .IsRequired()
            .HasColumnType("text");

        builder
            .Property(credential => credential.ProtectedRefreshToken)
            .IsRequired()
            .HasColumnType("text");

        builder.Property(credential => credential.Version).IsRowVersion();

        builder
            .HasOne<SocialAccount>()
            .WithOne()
            .HasForeignKey<TokenCredential>(credential => new
            {
                credential.SocialAccountId,
                credential.WorkspaceId,
            })
            .HasPrincipalKey<SocialAccount>(account => new { account.Id, account.WorkspaceId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
