
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.Persistence;
using SocialFlow.Tests.Infrastructure;
using Testcontainers.PostgreSql;

namespace SocialFlow.Tests.Integration;

public class RegistrationTests : IAsyncLifetime
{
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
    }

    public async Task DisposeAsync()
    {
        factory?.Dispose();
        await postgres.DisposeAsync();
    }

    private async Task<HttpClient> CreateCsrfClientAsync()
    {
        var client = factory.CreateClient();

        var csrf = await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        Assert.NotNull(csrf);

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN", csrf.CsrfToken);

        return client;
    }

    private static RegisterRequest CreateRequest(
        string email = "alex@example.com",
        string password = Password)
    {
        return new RegisterRequest
        {
            FullName = "Alex Morgan",
            Email = email,
            Password = password
        };
    }

    [Fact]
    public async Task Register_ValidRequest_CreatesUser()
    {
        using var client = await CreateCsrfClientAsync();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            CreateRequest());

        Assert.Equal(
            HttpStatusCode.Created, response.StatusCode);

        var result =
            await response.Content.ReadFromJsonAsync<UserResponse>();

        Assert.NotNull(result);
        Assert.False(result.EmailConfirmed);

        var json = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("passwordHash", json);
        Assert.DoesNotContain("securityStamp", json);
        Assert.DoesNotContain(Password, json);

        Assert.False(
            response.Headers.TryGetValues(
                "Set-Cookie", out var cookies)
            && cookies.Any(cookie =>
                cookie.StartsWith("socialflow-dev=")));

        using var scope = factory.Services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await userManager.FindByEmailAsync(
            result.Email);

        Assert.NotNull(user);
        Assert.Equal(result.Id, user.Id);
        Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
        Assert.NotEqual(Password, user.PasswordHash);

        Assert.True(await userManager.CheckPasswordAsync(
            user, Password));
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        using var client = await CreateCsrfClientAsync();

        var first = await client.PostAsJsonAsync(
            "/api/v1/auth/register", CreateRequest());

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            CreateRequest(email: "ALEX@EXAMPLE.COM"));

        Assert.Equal(
            HttpStatusCode.Conflict, second.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Equal(1, await db.Users.CountAsync());

        var problem = await second.Content
    .ReadFromJsonAsync<System.Text.Json.JsonElement>();

        Assert.Equal(
            "EMAIL_ALREADY_EXISTS",
            problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("invalid-email", Password)]
    [InlineData("alex@example.com", "123")]
    [InlineData("alex@example.com", "abcdefghijkl")]
    public async Task Register_InvalidInput_ReturnsBadRequest(
        string email, string password)
    {
        using var client = await CreateCsrfClientAsync();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            CreateRequest(email, password));

        Assert.Equal(
            HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Register_WithoutCsrf_ReturnsBadRequest()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            CreateRequest());

        Assert.Equal(
            HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Fact]
    public async Task Register_ExceedingLimit_ReturnsTooManyRequests()
    {
        using var client = await CreateCsrfClientAsync();

        for (var i = 0; i < 5; i++)
        {
            var response = await client.PostAsJsonAsync(
                "/api/v1/auth/register",
                CreateRequest(password: "123"));

            Assert.Equal(
                HttpStatusCode.BadRequest,
                response.StatusCode);
        }

        var rejected = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            CreateRequest());

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(rejected.Headers.Contains("Retry-After"));

        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = "unknown@example.com",
                Password = "ExamplePass123!"
            });

        // Login has a separate rate-limiting policy.
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            login.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await db.Users.CountAsync());
    }
}
