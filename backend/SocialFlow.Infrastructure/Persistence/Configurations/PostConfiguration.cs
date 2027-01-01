using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Posts;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> builder)
    {
        builder.ToTable("Posts", table =>
        {
            table.HasCheckConstraint("CK_Posts_Title_NotBlank", "length(trim(title)) > 0");

            table.HasCheckConstraint(
                "CK_Posts_WorkflowStatus",
                "workflow_status IN ('draft', 'ready')"
            );

            table.HasCheckConstraint("CK_Posts_Version_Positive", "version >= 1");
        });

        builder.HasKey(post => post.Id);

        builder.Property(post => post.Id).HasColumnName("id");

        builder.Property(post => post.WorkspaceId).HasColumnName("workspace_id").IsRequired();

        builder
            .Property(post => post.CreatedByUserId)
            .HasColumnName("created_by_user_id")
            .IsRequired();

        builder.Property(post => post.MediaAssetId).HasColumnName("media_asset_id");

        builder.Property(post => post.Title).HasColumnName("title").HasMaxLength(200).IsRequired();

        builder.Property(post => post.Description).HasColumnName("description").HasMaxLength(5000);

        builder
            .Property(post => post.WorkflowStatus)
            .HasColumnName("workflow_status")
            .HasConversion(
                status => status.ToString().ToLowerInvariant(),
                value => Enum.Parse<PostWorkflowStatus>(value, true)
            )
            .HasMaxLength(16)
            .IsRequired();

        builder
            .Property(post => post.Version)
            .HasColumnName("version")
            .HasDefaultValue(1L)
            .ValueGeneratedNever()
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(post => post.CreatedAtUtc).HasColumnName("created_at").IsRequired();

        builder.Property(post => post.UpdatedAtUtc).HasColumnName("updated_at").IsRequired();

        builder.HasAlternateKey(post => new { post.WorkspaceId, post.Id });

        builder
            .HasOne(post => post.Workspace)
            .WithMany()
            .HasForeignKey(post => post.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(post => post.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(post => post.MediaAsset)
            .WithMany()
            .HasForeignKey(post => new { post.WorkspaceId, post.MediaAssetId })
            .HasPrincipalKey(media => new { media.WorkspaceId, media.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasIndex(post => new
            {
                post.WorkspaceId,
                post.CreatedAtUtc,
                post.Id,
            })
            .IsDescending(false, true, true);
    }
}
