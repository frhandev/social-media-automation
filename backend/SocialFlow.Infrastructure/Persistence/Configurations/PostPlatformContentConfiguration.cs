using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Posts;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class PostPlatformContentConfiguration : IEntityTypeConfiguration<PostPlatformContent>
{
    public void Configure(EntityTypeBuilder<PostPlatformContent> builder)
    {
        builder.ToTable("PostPlatformContents", table =>
        {
            table.HasCheckConstraint(
                "CK_PostPlatformContents_Platform",
                "platform IN ('youtube', 'tiktok', 'instagram')"
            );
        });

        builder.HasKey(content => content.Id);

        builder.Property(content => content.Id).HasColumnName("id");

        builder.Property(content => content.WorkspaceId).HasColumnName("workspace_id").IsRequired();

        builder.Property(content => content.PostId).HasColumnName("post_id").IsRequired();

        builder
            .Property(content => content.Platform)
            .HasColumnName("platform")
            .HasConversion(
                platform => platform.ToString().ToLowerInvariant(),
                value => Enum.Parse<PostPlatform>(value, true)
            )
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(content => content.Title).HasColumnName("title").HasMaxLength(200);

        builder
            .Property(content => content.Body)
            .HasColumnName("body")
            .HasMaxLength(5000)
            .IsRequired();

        builder
            .Property(content => content.Tags)
            .HasColumnName("tags")
            .HasColumnType("text[]")
            .IsRequired();

        builder
            .Property(content => content.CallToAction)
            .HasColumnName("call_to_action")
            .HasMaxLength(500);

        builder.Property(content => content.CreatedAtUtc).HasColumnName("created_at").IsRequired();

        builder.Property(content => content.UpdatedAtUtc).HasColumnName("updated_at").IsRequired();

        builder
            .HasOne(content => content.Post)
            .WithMany(post => post.PlatformContents)
            .HasForeignKey(content => new { content.WorkspaceId, content.PostId })
            .HasPrincipalKey(post => new { post.WorkspaceId, post.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(content => new { content.PostId, content.Platform }).IsUnique();
    }
}
