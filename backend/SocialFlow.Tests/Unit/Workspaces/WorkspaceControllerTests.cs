using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.API.Controllers;
using SocialFlow.Application.Workspaces;
using SocialFlow.Application.Workspaces.DTOs;
using SocialFlow.Infrastructure.Workspaces;
using SocialFlow.Tests.Infrastructure;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceControllerTests
{
    private static SocialFlowApiFactory CreateFactory()
    {
        return new SocialFlowApiFactory(
            "Host=localhost;Database=model_test;" +
            "Username=test;Password=test");
    }

    private static WorkspacesController CreateController(
        IWorkspaceService service,
        string? userId,
        bool authenticated = true)
    {
        var claims = new List<Claim>();

        if (userId is not null)
        {
            claims.Add(new Claim(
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

    private static WorkspaceResponse CreateResponse()
    {
        return new WorkspaceResponse(
            Guid.NewGuid(),
            "Test Workspace",
            "Europe/Istanbul",
            "owner",
            1L,
            DateTime.UtcNow);
    }

    [Fact]
    public async Task Create_Returns201AndETag()
    {
        var userId = Guid.NewGuid();
        var response = CreateResponse();

        var service = new StubWorkspaceService(
            new WorkspaceCreationResult(response));

        var controller = CreateController(
            service,
            userId.ToString());

        var request = new CreateWorkspaceRequest
        {
            Name = "Test Workspace"
        };

        using var cancellation =
            new CancellationTokenSource();

        var result = await controller.Create(
            request,
            cancellation.Token);

        var objectResult =
            Assert.IsType<ObjectResult>(result.Result);

        Assert.Equal(
            StatusCodes.Status201Created,
            objectResult.StatusCode);

        Assert.Same(response, objectResult.Value);

        Assert.Equal(
            "\"rev-1\"",
            controller.Response.Headers.ETag.ToString());

        Assert.Equal(userId, service.ReceivedUserId);
        Assert.Same(request, service.ReceivedRequest);
        Assert.Equal(cancellation.Token, service.ReceivedToken);
        Assert.Equal(1, service.CallCount);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("invalid-guid", true)]
    [InlineData("00000000-0000-0000-0000-000000000000", true)]
    [InlineData("550e8400-e29b-41d4-a716-446655440000", false)]
    public async Task Create_RejectsInvalidIdentity(
        string? userId,
        bool authenticated)
    {
        var service = new StubWorkspaceService(
            new WorkspaceCreationResult(CreateResponse()));

        var controller = CreateController(
            service,
            userId,
            authenticated);

        var result = await controller.Create(
            new CreateWorkspaceRequest
            {
                Name = "Test Workspace"
            },
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(
            result.Result);

        Assert.Equal(0, service.CallCount);
    }

    [Fact]
    public async Task Create_Returns401WhenUserDoesNotExist()
    {
        var service = new StubWorkspaceService(
            new WorkspaceCreationResult(
                null,
                "UNAUTHORIZED"));

        var controller = CreateController(
            service,
            Guid.NewGuid().ToString());

        var result = await controller.Create(
            new CreateWorkspaceRequest
            {
                Name = "Test Workspace"
            },
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(
            result.Result);

        Assert.Equal(1, service.CallCount);
    }

    [Fact]
    public async Task Create_Returns400ForValidationFailure()
    {
        using var factory = CreateFactory();

        using var scope = factory.Services.CreateScope();

        var errors = new Dictionary<string, string[]>
        {
            ["name"] = ["Workspace name is invalid."]
        };

        var service = new StubWorkspaceService(
            new WorkspaceCreationResult(
                null,
                "VALIDATION_FAILED",
                errors));

        var controller = CreateController(
            service,
            Guid.NewGuid().ToString());

        controller.HttpContext.RequestServices =
            scope.ServiceProvider;

        var result = await controller.Create(
            new CreateWorkspaceRequest(),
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

        Assert.Contains("name", problem.Errors.Keys);

        Assert.Equal(
            "VALIDATION_FAILED",
            problem.Extensions["code"]);

        Assert.Equal(1, service.CallCount);
    }

    [Fact]
    public async Task Create_RejectsUnexpectedServiceResult()
    {
        var service = new StubWorkspaceService(
            new WorkspaceCreationResult(
                null,
                "UNKNOWN_ERROR"));

        var controller = CreateController(
            service,
            Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await controller.Create(
                    new CreateWorkspaceRequest
                    {
                        Name = "Test Workspace"
                    },
                    CancellationToken.None);
            });
    }

    [Fact]
    public void DependencyInjection_RegistersScopedWorkspaceService()
    {
        using var factory = CreateFactory();

        using var firstScope =
            factory.Services.CreateScope();

        using var secondScope =
            factory.Services.CreateScope();

        var first = firstScope.ServiceProvider
            .GetRequiredService<IWorkspaceService>();

        var sameScope = firstScope.ServiceProvider
            .GetRequiredService<IWorkspaceService>();

        var differentScope = secondScope.ServiceProvider
            .GetRequiredService<IWorkspaceService>();

        Assert.IsType<WorkspaceService>(first);

        Assert.Same(first, sameScope);

        Assert.NotSame(first, differentScope);
    }

    private sealed class StubWorkspaceService(
        WorkspaceCreationResult result
    ) : IWorkspaceService
    {
        public Task<WorkspaceStatusResponse?> GetStatusAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException(
                "Status is not used by workspace creation unit tests.");
        }

        public Task<WorkspaceListResult> ListAsync(
            Guid userId,
            WorkspaceListRequest request,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException(
                "Listing is not used by workspace creation unit tests.");
        }

        public int CallCount { get; private set; }

        public Guid ReceivedUserId { get; private set; }

        public CreateWorkspaceRequest? ReceivedRequest
        {
            get;
            private set;
        }

        public CancellationToken ReceivedToken
        {
            get;
            private set;
        }

        public Task<WorkspaceCreationResult> CreateAsync(
            Guid userId,
            CreateWorkspaceRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;

            ReceivedUserId = userId;

            ReceivedRequest = request;

            ReceivedToken = cancellationToken;

            return Task.FromResult(result);
        }
    }
}