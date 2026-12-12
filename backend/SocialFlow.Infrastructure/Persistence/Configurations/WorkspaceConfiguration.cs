using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        builder.ToTable("Workspaces", table =>
        {
            table.HasCheckConstraint(
                "CK_Workspaces_Name_NotBlank",
                "length(trim(name)) > 0"
            );

            table.HasCheckConstraint(
                "CK_Workspaces_Version_Positive",
                "version >= 1"
            );

            table.HasCheckConstraint(
                "CK_Workspaces_Name_NotBlank",
                "length(trim(name)) > 0"
            );
        });

        builder.HasKey(workspace => workspace.Id);

        builder.Property(workspace => workspace.Id).HasColumnName("id");

        builder.Property(workspace => workspace.CreatedByUserId)
            .HasColumnName("created_by_user_id")
            .IsRequired();

        builder.Property(workspace => workspace.Name)
            .HasColumnName("name")
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(workspace => workspace.TimeZone)
            .HasColumnName("timezone")
            .HasMaxLength(64)
            .HasDefaultValue("Europe/Istanbul")
            .IsRequired();

        builder.Property(workspace => workspace.Version)
            .HasColumnName("version")
            .HasDefaultValue(1L)
            .ValueGeneratedNever()
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(workspace => workspace.CreatedAtUtc)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(workspace => workspace.UpdatedAtUtc)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.Property(workspace => workspace.DisabledAtUtc)
            .HasColumnName("disabled_at");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(workspace => workspace.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(workspace => new
        {
            workspace.CreatedByUserId,
            workspace.CreatedAtUtc
        });
    }
}