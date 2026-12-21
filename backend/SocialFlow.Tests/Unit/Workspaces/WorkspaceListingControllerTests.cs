using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.API.Controllers;
using SocialFlow.Application.Common.DTOs;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Tests.Infrastructure;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceListingControllerTests
{
    private static WorkspacesController CreateController(
        IWorkspaceService service,
        string? userId,
        bool authenticated = true)
    {
        var claims = new List<Claim>();

        if (userId is not null)
        {
            claims.Add(
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId));
        }

        var identity = new ClaimsIdentity(
            claims,
            authenticated ? "TestAuthentication" : null);

        return new WorkspacesController(
            service,
            new StubWorkspaceContextService())   
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            }
        };
    }

    private static PagedResponse<WorkspaceResponse>
        CreateResponse()
    {
        var workspace = new WorkspaceResponse(
            Guid.NewGuid(),
            "Test Workspace",
            "Europe/Istanbul",
            "owner",
            1L,
            DateTime.UtcNow);

        return new PagedResponse<WorkspaceResponse>(
            new[] { workspace },
            1,
            20,
            1);
    }

    [Fact]
    public async Task List_Returns200AndPagedResponse()
    {
        var userId = Guid.NewGuid();

        var response = CreateResponse();

        var service = new StubWorkspaceService(
            new WorkspaceListResult(response));

        var controller = CreateController(
            service,
            userId.ToString());

        var request = new WorkspaceListRequest();

        using var cancellation =
            new CancellationTokenSource();

        var result = await controller.List(
            request,
            cancellation.Token);

        var ok = Assert.IsType<OkObjectResult>(
            result.Result);

        Assert.Equal(
            StatusCodes.Status200OK,
            ok.StatusCode);

        Assert.Same(response, ok.Value);

        Assert.Equal(userId, service.ReceivedUserId);
        Assert.Same(request, service.ReceivedRequest);
        Assert.Equal(
            cancellation.Token,
            service.ReceivedToken);

        Assert.Equal(1, service.CallCount);

        Assert.Equal(
            0, controller.Response.Headers.ETag.Count);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("invalid-guid", true)]
    [InlineData(
        "00000000-0000-0000-0000-000000000000",
        true)]
    [InlineData(
        "550e8400-e29b-41d4-a716-446655440000",
        false)]
    public async Task List_RejectsInvalidIdentity(
        string? userId,
        bool authenticated)
    {
        var service = new StubWorkspaceService(
            new WorkspaceListResult(CreateResponse()));

        var controller = CreateController(
            service,
            userId,
            authenticated);

        var result = await controller.List(
            new WorkspaceListRequest(),
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(
            result.Result);

        Assert.Equal(0, service.CallCount);
    }

    [Fact]
    public async Task List_Returns401ForUnknownUser()
    {
        var service = new StubWorkspaceService(
            new WorkspaceListResult(
                null,
                "UNAUTHORIZED"));

        var controller = CreateController(
            service,
            Guid.NewGuid().ToString());

        var result = await controller.List(
            new WorkspaceListRequest(),
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(
            result.Result);

        Assert.Equal(1, service.CallCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task List_Returns400ForValidationFailure(
        bool includeErrors)
    {
        using var factory = new SocialFlowApiFactory(
            "Host=localhost;Database=model_test;" +
            "Username=test;Password=test");

        using var scope =
            factory.Services.CreateScope();

        IReadOnlyDictionary<string, string[]>? errors =
            includeErrors
                ? new Dictionary<string, string[]>
                {
                    ["pageSize"] =
                    [
                        "Invalid page size."
                    ]
                }
                : null;

        var service = new StubWorkspaceService(
            new WorkspaceListResult(
                null,
                "VALIDATION_FAILED",
                errors));

        var controller = CreateController(
            service,
            Guid.NewGuid().ToString());

        controller.HttpContext.RequestServices =
            scope.ServiceProvider;

        var result = await controller.List(
            new WorkspaceListRequest(),
            CancellationToken.None);

        var objectResult =
            Assert.IsAssignableFrom<ObjectResult>(
                result.Result);

        Assert.Equal(
            StatusCodes.Status400BadRequest,
            objectResult.StatusCode);

        var problem =
            Assert.IsType<ValidationProblemDetails>(
                objectResult.Value);

        Assert.Equal(
            "VALIDATION_FAILED",
            problem.Extensions["code"]);

        var expectedField = includeErrors
            ? "pageSize"
            : "request";

        Assert.Contains(
            expectedField,
            problem.Errors.Keys);

        Assert.NotEmpty(
            problem.Errors[expectedField]);

        Assert.Equal(1, service.CallCount);
    }

    [Fact]
    public async Task List_RejectsUnexpectedServiceResult()
    {
        var service = new StubWorkspaceService(
            new WorkspaceListResult(
                null,
                "UNKNOWN_ERROR"));

        var controller = CreateController(
            service,
            Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await controller.List(
                    new WorkspaceListRequest(),
                    CancellationToken.None);
            });

        Assert.Equal(1, service.CallCount);
    }

    private sealed class StubWorkspaceService(
        WorkspaceListResult result
    ) : IWorkspaceService
    {
        public int CallCount { get; private set; }

        public Guid ReceivedUserId { get; private set; }

        public WorkspaceListRequest? ReceivedRequest
        {
            get;
            private set;
        }

        public CancellationToken ReceivedToken
        {
            get;
            private set;
        }

        public Task<WorkspaceListResult> ListAsync(
            Guid userId,
            WorkspaceListRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;

            ReceivedUserId = userId;
            ReceivedRequest = request;
            ReceivedToken = cancellationToken;

            return Task.FromResult(result);
        }

        public Task<WorkspaceCreationResult> CreateAsync(
            Guid userId,
            CreateWorkspaceRequest request,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<WorkspaceStatusResponse?> GetStatusAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}