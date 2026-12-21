using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceContextDtoTests
{
    private const string ValidId =
        "550e8400-e29b-41d4-a716-446655440000";

    private static readonly Guid WorkspaceId = Guid.Parse(ValidId);

    private static readonly JsonSerializerOptions WebOptions =
        new(JsonSerializerDefaults.Web);

    private static List<ValidationResult> Validate(
        SelectWorkspaceRequest request)
    {
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        return results;
    }

    [Fact]
    public void Request_AcceptsNonEmptyWorkspaceId()
    {
        var request = new SelectWorkspaceRequest
        {
            WorkspaceId = WorkspaceId
        };

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Request_RejectsMissingOrEmptyId(string? id)
    {
        var request = new SelectWorkspaceRequest
        {
            WorkspaceId = id is null ? null : Guid.Parse(id)
        };

        Assert.Contains(Validate(request), result =>
            result.MemberNames.Contains(
                nameof(SelectWorkspaceRequest.WorkspaceId)));
    }

    [Fact]
    public void Request_DeserializesValidJson()
    {
        var request = JsonSerializer.Deserialize<SelectWorkspaceRequest>(
            """{"workspaceId":"550e8400-e29b-41d4-a716-446655440000"}""",
            WebOptions);

        Assert.NotNull(request);
        Assert.Equal<Guid?>(WorkspaceId, request.WorkspaceId);
        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"workspaceId":null}""")]
    [InlineData("""{"workspaceId":"00000000-0000-0000-0000-000000000000"}""")]
    public void Request_RejectsInvalidDeserializedId(string json)
    {
        var request = JsonSerializer.Deserialize<SelectWorkspaceRequest>(
            json, WebOptions);

        Assert.NotNull(request);
        Assert.NotEmpty(Validate(request));
    }

    [Theory]
    [InlineData("""{"workspaceId":"not-a-guid"}""")]
    [InlineData("""{"workspaceId":""}""")]
    [InlineData("""{"workspaceId":123}""")]
    [InlineData("""{"workspaceId":true}""")]
    [InlineData("""{"workspaceId":{}}""")]
    [InlineData("""{"workspaceId":[]}""")]
    [InlineData("{")]
    public void Request_RejectsMalformedJsonOrId(string json)
    {
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<SelectWorkspaceRequest>(
                json, WebOptions));
    }

    [Theory]
    [InlineData("userId")]
    [InlineData("sessionId")]
    [InlineData("role")]
    [InlineData("contextVersion")]
    [InlineData("version")]
    [InlineData("activeWorkspace")]
    [InlineData("unexpected")]
    public void Request_RejectsUnknownFields(string field)
    {
        var json = JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["workspaceId"] = ValidId,
                [field] = "untrusted"
            });

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<SelectWorkspaceRequest>(
                json, WebOptions));
    }

    [Fact]
    public void Request_ExposesOnlyWorkspaceId()
    {
        var request = new SelectWorkspaceRequest
        {
            WorkspaceId = WorkspaceId
        };

        using var document = JsonDocument.Parse(
            JsonSerializer.Serialize(request, WebOptions));

        var root = document.RootElement;

        Assert.Single(root.EnumerateObject().ToArray());
        Assert.Equal(WorkspaceId, root.GetProperty("workspaceId").GetGuid());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(WorkspaceContextVersion.MaxValue)]
    public void Response_SerializesEmptyContext(long version)
    {
        var response = new WorkspaceContextResponse(version, null);

        using var document = JsonDocument.Parse(
            JsonSerializer.Serialize(response, WebOptions));

        var root = document.RootElement;

        Assert.Equal(2, root.EnumerateObject().Count());
        Assert.Equal(version, root.GetProperty("contextVersion").GetInt64());
        Assert.Equal(JsonValueKind.Null,
            root.GetProperty("activeWorkspace").ValueKind);
    }

    [Fact]
    public void Response_PreservesNullEvenWhenNullsAreIgnored()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        using var document = JsonDocument.Parse(
            JsonSerializer.Serialize(
                new WorkspaceContextResponse(0, null),
                options));

        Assert.Equal(JsonValueKind.Null,
            document.RootElement.GetProperty("activeWorkspace").ValueKind);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("admin")]
    [InlineData("member")]
    public void Response_MatchesSelectedWorkspaceContract(string role)
    {
        var response = new WorkspaceContextResponse(
            1,
            new ActiveWorkspaceResponse(
                WorkspaceId, "Creator Studio", role));

        using var document = JsonDocument.Parse(
            JsonSerializer.Serialize(response, WebOptions));

        var root = document.RootElement;
        var active = root.GetProperty("activeWorkspace");

        Assert.Equal(2, root.EnumerateObject().Count());
        Assert.Equal(1L, root.GetProperty("contextVersion").GetInt64());
        Assert.Equal(3, active.EnumerateObject().Count());
        Assert.Equal(WorkspaceId, active.GetProperty("id").GetGuid());
        Assert.Equal("Creator Studio", active.GetProperty("name").GetString());
        Assert.Equal(role, active.GetProperty("role").GetString());
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(WorkspaceContextVersion.MaxValue + 1L)]
    [InlineData(long.MaxValue)]
    public void Response_RejectsInvalidContextVersion(long version)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorkspaceContextResponse(version, null));
    }

    [Fact]
    public void Response_RejectsActiveWorkspaceAtVersionZero()
    {
        var active = new ActiveWorkspaceResponse(
            WorkspaceId, "Creator Studio", "owner");

        Assert.Throws<ArgumentException>(() =>
            new WorkspaceContextResponse(0, active));
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("superadmin")]
    [InlineData("")]
    [InlineData(null)]
    public void ActiveWorkspace_RejectsInvalidRole(string? role)
    {
        Assert.Throws<ArgumentException>(() =>
            new ActiveWorkspaceResponse(
                WorkspaceId, "Creator Studio", role!));
    }

    [Fact]
    public void ActiveWorkspace_RejectsEmptyId()
    {
        Assert.Throws<ArgumentException>(() =>
            new ActiveWorkspaceResponse(Guid.Empty, "Creator Studio", "owner"));
    }

    [Fact]
    public void ActiveWorkspace_RejectsBlankName()
    {
        Assert.Throws<ArgumentException>(() =>
            new ActiveWorkspaceResponse(WorkspaceId, "   ", "owner"));
    }
}
