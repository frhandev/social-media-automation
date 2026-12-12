using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class WorkspaceMemberConfiguration : IEntityTypeConfiguration<WorkspaceMember>
{
    public void Configure(EntityTypeBuilder<WorkspaceMember> builder)
    {
        builder.ToTable("WorkspaceMembers", table =>
        {
            table.HasCheckConstraint(
                "CK_WorkspaceMembers_Role",
                "role IN ('owner', 'admin', 'member')");
        });

        builder.HasKey(member => new
        {
            member.WorkspaceId,
            member.UserId
        });

        builder.Property(member => member.WorkspaceId)
            .HasColumnName("workspace_id");

        builder.Property(member => member.UserId)
            .HasColumnName("user_id");

        builder.Property(member => member.Role)
            .HasColumnName("role")
            .HasConversion(
                role => role.ToString().ToLowerInvariant(),
                value => Enum.Parse<WorkspaceRole>(value, true)
            ).HasMaxLength(16)
            .IsRequired();

        builder.Property(member => member.JoinedAtUtc)
            .HasColumnName("joined_at")
            .IsRequired();

        builder.Property(member => member.RevokedAtUtc)
            .HasColumnName("revoked_at");

        builder.HasOne(member => member.Workspace)
            .WithMany(workspace => workspace.Members)
            .HasForeignKey(member => member.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(member => member.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(member => new
        {
            member.UserId,
            member.RevokedAtUtc
        });
    }
}