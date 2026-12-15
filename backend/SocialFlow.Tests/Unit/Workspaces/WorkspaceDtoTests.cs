using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceDtoTests
{
    private static List<ValidationResult> Validate(
        CreateWorkspaceRequest request)
    {
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        return results;
    }

    [Theory]
    [InlineData(null, "Europe/Istanbul")]
    [InlineData("Europe/Istanbul", "Europe/Istanbul")]
    [InlineData("Europe/Berlin", "Europe/Berlin")]
    [InlineData("America/New_York", "America/New_York")]
    [InlineData("UTC", "UTC")]
    [InlineData("  Europe/Istanbul  ", "Europe/Istanbul")]
    public void Request_AcceptsValidTimeZone(
        string? timeZone,
        string expected)
    {
        var request = new CreateWorkspaceRequest
        {
            Name = "Test Workspace",
            TimeZone = timeZone
        };

        Assert.Empty(Validate(request));

        Assert.Equal(
            expected,
            request.GetNormalizedTimeZone());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("Invalid\0Name")]
    public void Request_RejectsInvalidName(string? name)
    {
        var request = new CreateWorkspaceRequest
        {
            Name = name!
        };

        var results = Validate(request);

        Assert.Contains(results, result =>
            result.MemberNames.Contains(
                nameof(CreateWorkspaceRequest.Name)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(120, true)]
    [InlineData(121, false)]
    public void Request_ValidatesNameLength(
        int length,
        bool expectedValid)
    {
        var request = new CreateWorkspaceRequest
        {
            Name = new string('A', length)
        };

        Assert.Equal(
            expectedValid,
            Validate(request).Count == 0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid/Zone")]
    [InlineData("Turkey Standard Time")]
    [InlineData("UTC+3")]
    public void Request_RejectsInvalidTimeZone(
        string timeZone)
    {
        var request = new CreateWorkspaceRequest
        {
            Name = "Test Workspace",
            TimeZone = timeZone
        };

        var results = Validate(request);

        Assert.Contains(results, result =>
            result.MemberNames.Contains(
                nameof(CreateWorkspaceRequest.TimeZone)));
    }

    [Fact]
    public void Request_RejectsLongTimeZone()
    {
        var request = new CreateWorkspaceRequest
        {
            Name = "Test Workspace",
            TimeZone = new string('A', 65)
        };

        Assert.Contains(Validate(request), result =>
            result.MemberNames.Contains(
                nameof(CreateWorkspaceRequest.TimeZone)));
    }

    [Fact]
    public void Request_NormalizesWorkspaceName()
    {
        var request = new CreateWorkspaceRequest
        {
            Name = "   KodnaSoft Studio   "
        };

        Assert.Empty(Validate(request));

        Assert.Equal(
            "KodnaSoft Studio",
            request.GetNormalizedName());
    }

    [Fact]
    public void Request_DoesNotExposeServerControlledFields()
    {
        var request = new CreateWorkspaceRequest
        {
            Name = "Test Workspace",
            TimeZone = "Europe/Istanbul"
        };

        var json = JsonSerializer.Serialize(
            request,
            new JsonSerializerOptions(
                JsonSerializerDefaults.Web));

        using var document = JsonDocument.Parse(json);

        var properties = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[] { "name", "timeZone" },
            properties);
    }

    [Fact]
    public void Response_MatchesApiContract()
    {
        var id = Guid.NewGuid();

        var createdAt = new DateTime(
            2026, 12, 14, 14, 0, 0,
            DateTimeKind.Utc);

        var response = new WorkspaceResponse(
            id,
            "Test Workspace",
            "Europe/Istanbul",
            "owner",
            1L,
            createdAt);

        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(
                JsonSerializerDefaults.Web));

        using var document = JsonDocument.Parse(json);

        var root = document.RootElement;

        Assert.Equal(6, root.EnumerateObject().Count());

        Assert.Equal(
            id,
            root.GetProperty("id").GetGuid());

        Assert.Equal(
            "Test Workspace",
            root.GetProperty("name").GetString());

        Assert.Equal(
            "Europe/Istanbul",
            root.GetProperty("timeZone").GetString());

        Assert.Equal(
            "owner",
            root.GetProperty("currentUserRole").GetString());

        Assert.Equal(
            1L,
            root.GetProperty("version").GetInt64());

        Assert.Equal(
            "2026-12-14T14:00:00Z",
            root.GetProperty("createdAtUtc").GetString());
    }
}