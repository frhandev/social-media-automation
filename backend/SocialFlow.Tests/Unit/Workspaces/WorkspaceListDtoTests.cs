using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces.DTOs;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceListDtoTests
{
    private static List<ValidationResult> Validate(
        WorkspaceListRequest request)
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
    public void Request_UsesDefaultPagination()
    {
        var request = new WorkspaceListRequest();

        Assert.Equal(1, request.Page);
        Assert.Equal(20, request.PageSize);

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 20)]
    [InlineData(2, 20)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(1073741824, 2)]
    [InlineData(21474837, 100)]
    public void Request_AcceptsValidPagination(
        int page,
        int pageSize)
    {
        var request = new WorkspaceListRequest
        {
            Page = page,
            PageSize = pageSize
        };

        Assert.Empty(Validate(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Request_RejectsInvalidPage(int page)
    {
        var request = new WorkspaceListRequest
        {
            Page = page
        };

        var results = Validate(request);

        Assert.Contains(results, result =>
            result.MemberNames.Contains(
                nameof(WorkspaceListRequest.Page)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(int.MaxValue)]
    public void Request_RejectsInvalidPageSize(
        int pageSize)
    {
        var request = new WorkspaceListRequest
        {
            PageSize = pageSize
        };

        var results = Validate(request);

        Assert.Contains(results, result =>
            result.MemberNames.Contains(
                nameof(WorkspaceListRequest.PageSize)));
    }

    [Theory]
    [InlineData(int.MaxValue, 100)]
    [InlineData(1073741825, 2)]
    [InlineData(21474838, 100)]
    public void Request_RejectsOffsetOverflow(
        int page,
        int pageSize)
    {
        var request = new WorkspaceListRequest
        {
            Page = page,
            PageSize = pageSize
        };

        var results = Validate(request);

        Assert.Contains(results, result =>
            result.MemberNames.Contains(
                nameof(WorkspaceListRequest.Page)) &&
            result.MemberNames.Contains(
                nameof(WorkspaceListRequest.PageSize)));
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(45, 20, 3)]
    [InlineData(100, 20, 5)]
    [InlineData(int.MaxValue, 100, 21474837)]
    public void Response_CalculatesTotalPages(
        int totalItems,
        int pageSize,
        int expectedTotalPages)
    {
        var items = Enumerable
            .Range(1, Math.Min(totalItems, pageSize))
            .ToArray();

        var response = new PagedResponse<int>(
            items,
            1,
            pageSize,
            totalItems);

        Assert.Equal(
            expectedTotalPages,
            response.TotalPages);
    }

    [Theory]
    [InlineData(1, 20, 0, 0)]
    [InlineData(4, 20, 45, 3)]
    public void Response_SupportsEmptyPages(
        int page,
        int pageSize,
        int totalItems,
        int totalPages)
    {
        var response =
            new PagedResponse<WorkspaceResponse>(
                Array.Empty<WorkspaceResponse>(),
                page,
                pageSize,
                totalItems);

        Assert.Empty(response.Items);

        Assert.Equal(page, response.Page);

        Assert.Equal(pageSize, response.PageSize);

        Assert.Equal(totalItems, response.TotalItems);

        Assert.Equal(totalPages, response.TotalPages);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(-1, 20, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 20, -1)]
    public void Response_RejectsInvalidMetadata(
        int page,
        int pageSize,
        int totalItems)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PagedResponse<WorkspaceResponse>(
                Array.Empty<WorkspaceResponse>(),
                page,
                pageSize,
                totalItems));
    }

    [Fact]
    public void Response_RejectsNullItems()
    {
        Assert.Throws<ArgumentNullException>(
            () => new PagedResponse<WorkspaceResponse>(
                null!,
                1,
                20,
                0));
    }

    [Fact]
    public void Response_MatchesApiContract()
    {
        var workspaceId = Guid.NewGuid();

        var createdAt = new DateTime(
            2026, 12, 16, 9, 0, 0,
            DateTimeKind.Utc);

        var workspace = new WorkspaceResponse(
            workspaceId,
            "Creator Studio",
            "Europe/Istanbul",
            "owner",
            1L,
            createdAt);

        var response =
            new PagedResponse<WorkspaceResponse>(
                new[] { workspace },
                1,
                20,
                1);

        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(
                JsonSerializerDefaults.Web));

        using var document = JsonDocument.Parse(json);

        var root = document.RootElement;

        Assert.Equal(
            5,
            root.EnumerateObject().Count());

        Assert.Equal(
            1,
            root.GetProperty("page").GetInt32());

        Assert.Equal(
            20,
            root.GetProperty("pageSize").GetInt32());

        Assert.Equal(
            1,
            root.GetProperty("totalItems").GetInt32());

        Assert.Equal(
            1,
            root.GetProperty("totalPages").GetInt32());

        var items = root.GetProperty("items");

        Assert.Equal(1, items.GetArrayLength());

        var item = items[0];

        Assert.Equal(
            6,
            item.EnumerateObject().Count());

        Assert.Equal(
            workspaceId,
            item.GetProperty("id").GetGuid());

        Assert.Equal(
            "Creator Studio",
            item.GetProperty("name").GetString());

        Assert.Equal(
            "Europe/Istanbul",
            item.GetProperty("timeZone").GetString());

        Assert.Equal(
            "owner",
            item.GetProperty("currentUserRole").GetString());

        Assert.Equal(
            1L,
            item.GetProperty("version").GetInt64());

        Assert.Equal(
            "2026-12-16T09:00:00Z",
            item.GetProperty("createdAtUtc").GetString());
    }
}