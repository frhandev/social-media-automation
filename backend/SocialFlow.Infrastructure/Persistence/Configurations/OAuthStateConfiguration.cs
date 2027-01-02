using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Authentication;
using SocialFlow.Domain.SocialAccounts;
using SocialFlow.Domain.Workspaces;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class OAuthStateConfiguration : IEntityTypeConfiguration<OAuthState>
{
    public void Configure(EntityTypeBuilder<OAuthState> builder)
    {
        builder.ToTable("OAuthStates", table =>
        {
            table.HasCheckConstraint("CK_OAuthStates_Provider", "\"Provider\" = 'youtube'");

            table.HasCheckConstraint(
                "CK_OAuthStates_StateHash",
                "\"StateHash\" ~ '^[0-9A-F]{64}$'"
            );

            table.HasCheckConstraint(
                "CK_OAuthStates_Expiration",
                "\"ExpiresAtUtc\" > \"CreatedAtUtc\" "
                    + "AND \"ExpiresAtUtc\" <= "
                    + "\"CreatedAtUtc\" + interval '10 minutes'"
            );

            table.HasCheckConstraint(
                "CK_OAuthStates_Consumption",
                "\"ConsumedAtUtc\" IS NULL OR "
                    + "(\"ConsumedAtUtc\" >= \"CreatedAtUtc\" "
                    + "AND \"ConsumedAtUtc\" < \"ExpiresAtUtc\")"
            );

            table.HasCheckConstraint(
                "CK_OAuthStates_CodeVerifier",
                "\"ProtectedCodeVerifier\" IS NULL OR "
                    + "length(btrim(\"ProtectedCodeVerifier\")) > 0"
            );
        });

        builder.HasKey(state => state.Id);

        builder.Property(state => state.Id).ValueGeneratedNever();

        builder.Property(state => state.Provider).IsRequired().HasMaxLength(32);

        builder.Property(state => state.StateHash).IsRequired().HasMaxLength(64);

        builder.Property(state => state.ProtectedCodeVerifier).HasColumnType("text");

        builder.Property(state => state.Version).IsRowVersion();

        builder
            .HasIndex(state => state.StateHash)
            .IsUnique()
            .HasDatabaseName("UX_OAuthStates_StateHash");

        builder.HasIndex(state => state.ExpiresAtUtc);

        builder
            .HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(state => state.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<AuthenticationSession>()
            .WithMany()
            .HasForeignKey(state => new { state.SessionId, state.UserId })
            .HasPrincipalKey(session => new { session.SessionId, session.UserId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
