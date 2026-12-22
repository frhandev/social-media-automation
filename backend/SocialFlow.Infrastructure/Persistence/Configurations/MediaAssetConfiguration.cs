using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Media;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("MediaAssets", table =>
        {
            table.HasCheckConstraint(
                "CK_MediaAssets_OriginalFileName",
                "length(trim(original_filename)) > 0"
            );

            table.HasCheckConstraint(
                "CK_MediaAssets_MediaType",
                "media_type IN ('image', 'video')"
            );

            table.HasCheckConstraint(
                "CK_MediaAssets_SizeBytes",
                $"size_bytes > 0 AND size_bytes <= {MediaAsset.MaxSizeBytes}"
            );

            table.HasCheckConstraint("CK_MediaAssets_MimeType", "length(trim(mime_type)) > 0");

            table.HasCheckConstraint(
                "CK_MediaAssets_StorageKey",
                """
                storage_key =
                replace(workspace_id::text, '-', '')
                || '/' ||
                replace(id::text, '-', '')
                """
            );
        });

        builder.HasKey(media => media.Id);

        builder.Property(media => media.Id).HasColumnName("id");

        builder.Property(media => media.WorkspaceId).HasColumnName("workspace_id").IsRequired();

        builder
            .Property(media => media.CreatedByUserId)
            .HasColumnName("created_by_user_id")
            .IsRequired();

        builder
            .Property(media => media.OriginalFileName)
            .HasColumnName("original_filename")
            .HasMaxLength(255)
            .IsRequired();

        builder
            .Property(media => media.StorageKey)
            .HasColumnName("storage_key")
            .HasMaxLength(65)
            .IsRequired();

        builder
            .Property(media => media.MediaType)
            .HasColumnName("media_type")
            .HasConversion(
                type => type.ToString().ToLowerInvariant(),
                value => Enum.Parse<MediaType>(value, true)
            )
            .HasMaxLength(16)
            .IsRequired();

        builder
            .Property(media => media.MimeType)
            .HasColumnName("mime_type")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(media => media.SizeBytes).HasColumnName("size_bytes").IsRequired();

        builder.Property(media => media.CreatedAtUtc).HasColumnName("created_at").IsRequired();

        builder.Property(media => media.UpdatedAtUtc).HasColumnName("updated_at").IsRequired();

        builder
            .HasOne(media => media.Workspace)
            .WithMany()
            .HasForeignKey(media => media.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(media => media.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(media => media.StorageKey).IsUnique();

        builder.HasAlternateKey(media => new { media.WorkspaceId, media.Id });

        builder
            .HasIndex(media => new
            {
                media.WorkspaceId,
                media.CreatedAtUtc,
                media.Id,
            })
            .IsDescending(false, true, true);
    }
}
