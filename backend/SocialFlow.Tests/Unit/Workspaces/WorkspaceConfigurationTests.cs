using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SocialFlow.Domain.Workspaces;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Infrastructure.Persistence.Configurations;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceConfigurationTests
{
    private sealed class TestDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfiguration(
                new WorkspaceConfiguration());

            modelBuilder.ApplyConfiguration(
                new WorkspaceMemberConfiguration());
        }
    }

    private static TestDbContext CreateContext()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(
                    "Host=localhost;Database=model_test;" +
                    "Username=test;Password=test")
                .Options;

        return new TestDbContext(options);
    }

    private static IModel GetModel(DbContext context)
    {
        return context
            .GetService<IDesignTimeModel>()
            .Model;
    }

    [Fact]
    public void Workspace_HasCorrectMapping()
    {
        using var context = CreateContext();

        var entity = GetModel(context)
            .FindEntityType(typeof(Workspace))!;

        Assert.Equal("Workspaces", entity.GetTableName());

        Assert.Equal(
            nameof(Workspace.Id),
            Assert.Single(
                entity.FindPrimaryKey()!.Properties).Name);

        var name = entity.FindProperty(
            nameof(Workspace.Name))!;

        Assert.Equal(120, name.GetMaxLength());
        Assert.False(name.IsNullable);

        var timeZone = entity.FindProperty(
            nameof(Workspace.TimeZone))!;

        Assert.Equal(64, timeZone.GetMaxLength());
        Assert.Equal(
            "Europe/Istanbul",
            timeZone.GetDefaultValue());

        var version = entity.FindProperty(
            nameof(Workspace.Version))!;

        Assert.True(version.IsConcurrencyToken);
        Assert.Equal(1L, version.GetDefaultValue());
        Assert.Equal(
            ValueGenerated.Never,
            version.ValueGenerated);

        Assert.True(entity.FindProperty(
            nameof(Workspace.DisabledAtUtc))!.IsNullable);
    }

    [Fact]
    public void Membership_HasCompositePrimaryKey()
    {
        using var context = CreateContext();

        var entity = GetModel(context)
            .FindEntityType(typeof(WorkspaceMember))!;

        Assert.Equal(
            "WorkspaceMembers",
            entity.GetTableName());

        var properties = entity.FindPrimaryKey()!
            .Properties
            .Select(property => property.Name)
            .ToArray();

        Assert.Equal(
            new[] { "WorkspaceId", "UserId" },
            properties);

        Assert.True(entity.FindProperty(
            nameof(WorkspaceMember.RevokedAtUtc))!
            .IsNullable);

        var table = StoreObjectIdentifier.Table(
    "WorkspaceMembers", null);

        Assert.Equal(
            "workspace_id",
            entity.FindProperty(
                nameof(WorkspaceMember.WorkspaceId))!
                .GetColumnName(table));

        Assert.Equal(
            "user_id",
            entity.FindProperty(
                nameof(WorkspaceMember.UserId))!
                .GetColumnName(table));
    }

    [Fact]
    public void Relationships_UseRestrictDeleteBehavior()
    {
        using var context = CreateContext();

        var model = GetModel(context);

        var workspace = model
            .FindEntityType(typeof(Workspace))!;

        var membership = model
            .FindEntityType(typeof(WorkspaceMember))!;

        var creatorForeignKey =
            Assert.Single(workspace.GetForeignKeys());

        Assert.Equal(
            typeof(ApplicationUser),
            creatorForeignKey.PrincipalEntityType.ClrType);

        Assert.Equal(
            nameof(Workspace.CreatedByUserId),
            Assert.Single(
                creatorForeignKey.Properties).Name);

        Assert.Equal(
            DeleteBehavior.Restrict,
            creatorForeignKey.DeleteBehavior);

        var memberForeignKeys =
            membership.GetForeignKeys().ToArray();

        Assert.Equal(2, memberForeignKeys.Length);

        Assert.All(memberForeignKeys, foreignKey =>
        {
            Assert.Equal(
                DeleteBehavior.Restrict,
                foreignKey.DeleteBehavior);

            Assert.True(foreignKey.IsRequired);
        });

        Assert.Contains(memberForeignKeys, foreignKey =>
            foreignKey.PrincipalEntityType.ClrType
                == typeof(ApplicationUser) &&
            foreignKey.Properties.Single().Name
                == nameof(WorkspaceMember.UserId));

        Assert.Contains(memberForeignKeys, foreignKey =>
            foreignKey.PrincipalEntityType.ClrType
                == typeof(Workspace) &&
            foreignKey.Properties.Single().Name
                == nameof(WorkspaceMember.WorkspaceId));
    }

    [Fact]
    public void Entities_HaveExpectedIndexes()
    {
        using var context = CreateContext();

        var model = GetModel(context);

        var workspace = model
            .FindEntityType(typeof(Workspace))!;

        var membership = model
            .FindEntityType(typeof(WorkspaceMember))!;

        Assert.Contains(
            workspace.GetIndexes(),
            index => index.Properties
                .Select(property => property.Name)
                .SequenceEqual(new[]
                {
                    "CreatedByUserId",
                    "CreatedAtUtc"
                }));

        Assert.Contains(
            membership.GetIndexes(),
            index => index.Properties
                .Select(property => property.Name)
                .SequenceEqual(new[]
                {
                    "UserId",
                    "RevokedAtUtc"
                }));
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner, "owner")]
    [InlineData(WorkspaceRole.Admin, "admin")]
    [InlineData(WorkspaceRole.Member, "member")]
    public void Role_IsConvertedCorrectly(
        WorkspaceRole role,
        string expected)
    {
        using var context = CreateContext();

        var property = GetModel(context)
            .FindEntityType(typeof(WorkspaceMember))!
            .FindProperty(nameof(WorkspaceMember.Role))!;

        var converter = property.GetValueConverter()!;

        Assert.Equal(16, property.GetMaxLength());

        Assert.Equal(
            expected,
            converter.ConvertToProvider(role));

        Assert.Equal(
            role,
            converter.ConvertFromProvider(expected));
    }

    [Fact]
    public void Entities_HaveExpectedCheckConstraints()
    {
        using var context = CreateContext();

        var model = GetModel(context);

        var workspace = model
            .FindEntityType(typeof(Workspace))!;

        var membership = model
            .FindEntityType(typeof(WorkspaceMember))!;

        var constraints = workspace.GetCheckConstraints()
            .ToDictionary(
                constraint => constraint.ModelName,
                constraint => constraint.Sql);

        Assert.Equal(
            "length(trim(name)) > 0",
            constraints["CK_Workspaces_Name_NotBlank"]);

        Assert.Equal(
            "version >= 1",
            constraints["CK_Workspaces_Version_Positive"]);

        Assert.Equal(
            "length(trim(timezone)) > 0",
            constraints["CK_Workspaces_TimeZone_NotBlank"]);

        var roleConstraint =
            Assert.Single(membership.GetCheckConstraints());

        Assert.Equal(
            "CK_WorkspaceMembers_Role",
            roleConstraint.ModelName);

        Assert.Equal(
            "role IN ('owner', 'admin', 'member')",
            roleConstraint.Sql);
    }
}