using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SocialFlow.Application.Workspaces;
using SocialFlow.Domain.Workspaces;

namespace SocialFlow.Infrastructure.Persistence.Configurations;

public sealed class WorkspaceContextConfiguration
    : IEntityTypeConfiguration<WorkspaceContext>
{
    public void Configure(
        EntityTypeBuilder<WorkspaceContext> builder)
    {
        builder.ToTable("WorkspaceContexts", table =>
        {
            table.HasCheckConstraint(
                "CK_WorkspaceContexts_Version",
                $"\"ContextVersion\" BETWEEN 0 AND " +
                $"{WorkspaceContextVersion.MaxValue}");

            table.HasCheckConstraint(
                "CK_WorkspaceContexts_InitialState",
                "\"ContextVersion\" <> 0 OR " +
                "\"WorkspaceId\" IS NULL");

            table.HasCheckConstraint(
                "CK_WorkspaceContexts_Expiration",
                "\"ExpiresAtUtc\" > \"IssuedAtUtc\"");

            table.HasCheckConstraint(
                "CK_WorkspaceContexts_Retirement",
                "\"RetiredAtUtc\" IS NULL OR " +
                "\"RetiredAtUtc\" >= \"IssuedAtUtc\"");
        });

        builder.HasKey(context => context.SessionId);

        builder.Property(context => context.SessionId)
            .ValueGeneratedNever();

        builder.Property(context => context.ContextVersion)
            .HasDefaultValue(0L)
            .ValueGeneratedNever()
            .IsConcurrencyToken();

        builder.HasOne(context => context.Session)
            .WithOne()
            .HasForeignKey<WorkspaceContext>(context => new
            {
                context.SessionId,
                context.UserId
            })
            .HasPrincipalKey<SocialFlow.Domain.Authentication.AuthenticationSession>(
                session => new
                {
                    session.SessionId,
                    session.UserId
                })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(context => context.Workspace)
            .WithMany()
            .HasForeignKey(context => context.WorkspaceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(context => context.UserId);

        builder.HasIndex(context => context.WorkspaceId);

        builder.HasIndex(context => context.ExpiresAtUtc);
    }
}