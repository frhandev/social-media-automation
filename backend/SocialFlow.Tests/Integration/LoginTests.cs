
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public class LoginTests : IAsyncLifetime
{
    private const string Email = "alex@example.com";
    private const string Password = "ExamplePass123!";

    private readonly PostgreSqlContainer postgres =
        new PostgreSqlBuilder("postgres:18")
            .WithDatabase("socialflow_test")
            .WithUsername("test_user")
            .WithPassword("TestPassword123!")
            .Build();

    private SocialFlowApiFactory factory = null!;

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();

        factory = new SocialFlowApiFactory(
            postgres.GetConnectionString());

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        await db.Database.MigrateAsync();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var id = Guid.NewGuid();

        var result = await userManager.CreateAsync(
            new ApplicationUser
            {
                Id = id,
                UserName = id.ToString("N"),
                FullName = "Alex Morgan",
                Email = Email,
                EmailConfirmed = false
            },
            Password);

        Assert.True(result.Succeeded);
    }

    public async Task DisposeAsync()
    {
        factory?.Dispose();
        await postgres.DisposeAsync();
    }

    private HttpClient CreateClient()
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                HandleCookies = true,
                AllowAutoRedirect = false
            });
    }

    private async Task<HttpClient> CreateCsrfClientAsync()
    {
        var client = CreateClient();

        var csrf = await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN", csrf.CsrfToken);

        return client;
    }

    [Fact]
    public async Task Login_ValidCredentials_CreatesSession()
    {
        using var client = await CreateCsrfClientAsync();

        var before = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized, before.StatusCode);

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = "ALEX@EXAMPLE.COM",
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.OK, response.StatusCode);

        var user = await response.Content
            .ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(user);
        Assert.Equal(Email, user.Email);
        Assert.False(user.EmailConfirmed);

        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie")
                .Where(value =>
                    value.StartsWith("socialflow-dev=")));

        Assert.Contains(
            "httponly", cookie.ToLowerInvariant());

        Assert.Contains(
            "samesite=lax", cookie.ToLowerInvariant());

        var after = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.NoContent, after.StatusCode);
    }

    [Theory]
    [InlineData(Email, "WrongPassword123!")]
    [InlineData("unknown@example.com", Password)]
    public async Task Login_InvalidCredentials_ReturnsUnauthorized(
        string email, string password)
    {
        using var client = await CreateCsrfClientAsync();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = email,
                Password = password
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var problem = await response.Content
            .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal(
            "INVALID_CREDENTIALS",
            problem.GetProperty("code").GetString());

        var session = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            session.StatusCode);
    }

    [Fact]
    public async Task Login_WithoutCsrf_ReturnsBadRequest()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = Email,
                Password = Password
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var session = await client.GetAsync(
            "/api/v1/test/session");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            session.StatusCode);
    }
}
