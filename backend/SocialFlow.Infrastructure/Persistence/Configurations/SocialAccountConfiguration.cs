using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.SocialAccounts;
using SocialFlow.Domain.Workspaces;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class SocialAccountConfiguration : IEntityTypeConfiguration<SocialAccount>
{
    public void Configure(EntityTypeBuilder<SocialAccount> builder)
    {
        builder.ToTable("SocialAccounts", table =>
        {
            table.HasCheckConstraint("CK_SocialAccounts_Provider", "\"Provider\" = 'youtube'");

            table.HasCheckConstraint(
                "CK_SocialAccounts_Status",
                "\"Status\" IN ('connected', 'expired', 'error')"
            );

            table.HasCheckConstraint(
                "CK_SocialAccounts_ProviderAccountId",
                "length(btrim(\"ProviderAccountId\")) > 0 "
                    + "AND \"ProviderAccountId\" = btrim(\"ProviderAccountId\")"
            );

            table.HasCheckConstraint(
                "CK_SocialAccounts_DisplayName",
                "length(btrim(\"DisplayName\")) > 0"
            );

            table.HasCheckConstraint(
                "CK_SocialAccounts_GrantedScopes",
                "length(btrim(\"GrantedScopes\")) > 0"
            );

            table.HasCheckConstraint(
                "CK_SocialAccounts_Timestamps",
                "\"UpdatedAtUtc\" >= \"CreatedAtUtc\""
            );
        });

        builder.HasKey(account => account.Id);

        builder.Property(account => account.Id).ValueGeneratedNever();

        builder.HasAlternateKey(account => new { account.Id, account.WorkspaceId });

        builder.Property(account => account.Provider).IsRequired().HasMaxLength(32);

        builder.Property(account => account.ProviderAccountId).IsRequired().HasMaxLength(128);

        builder.Property(account => account.DisplayName).IsRequired().HasMaxLength(256);

        builder.Property(account => account.Status).IsRequired().HasMaxLength(32);

        builder.Property(account => account.GrantedScopes).IsRequired().HasMaxLength(4096);

        builder.Property(account => account.Version).IsRowVersion();

        builder
            .HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(account => account.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasIndex(account => new
            {
                account.WorkspaceId,
                account.Provider,
                account.ProviderAccountId,
            })
            .IsUnique()
            .HasDatabaseName("UX_SocialAccounts_Workspace_Provider_Account");
    }
}
