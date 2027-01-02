using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SocialFlow.Domain.Authentication;
using SocialFlow.Domain.Media;
using SocialFlow.Domain.Posts;
using SocialFlow.Domain.SocialAccounts;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence.Configurations;

namespace SocialFlow.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();

    public DbSet<AuthenticationSession> AuthenticationSessions => Set<AuthenticationSession>();

    public DbSet<WorkspaceContext> WorkspaceContexts => Set<WorkspaceContext>();

    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    public DbSet<Post> Posts => Set<Post>();

    public DbSet<PostPlatformContent> PostPlatformContents => Set<PostPlatformContent>();

    public DbSet<SocialAccount> SocialAccounts => Set<SocialAccount>();

    public DbSet<TokenCredential> TokenCredentials => Set<TokenCredential>();

    public DbSet<OAuthState> OAuthStates => Set<OAuthState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(e => e.FullName).IsRequired().HasMaxLength(120);

            entity.HasIndex(user => user.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
        });

        modelBuilder.ApplyConfiguration(new WorkspaceConfiguration());

        modelBuilder.ApplyConfiguration(new WorkspaceMemberConfiguration());

        modelBuilder.ApplyConfiguration(new AuthenticationSessionConfiguration());

        modelBuilder.ApplyConfiguration(new WorkspaceContextConfiguration());

        modelBuilder.ApplyConfiguration(new MediaAssetConfiguration());

        modelBuilder.ApplyConfiguration(new PostConfiguration());

        modelBuilder.ApplyConfiguration(new PostPlatformContentConfiguration());

        modelBuilder.ApplyConfiguration(new SocialAccountConfiguration());

        modelBuilder.ApplyConfiguration(new TokenCredentialConfiguration());

        modelBuilder.ApplyConfiguration(new OAuthStateConfiguration());
    }
}
