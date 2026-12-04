
using System.Net;
using System.Net.Http.Json;
using SocialFlow.Application.Authentication.DTOs;
using SocialFlow.Tests.Infrastructure;

namespace SocialFlow.Tests.Integration;

public class CsrfTests
{
    private const string ConnectionString =
        "Host=127.0.0.1;Port=1;Database=test;Username=test;Password=test";

    [Fact]
    public async Task Post_WithoutCsrfToken_ReturnsBadRequest()
    {
        using var factory =
            new SocialFlowApiFactory(ConnectionString);

        using var client = factory.CreateClient();

        await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        var response = await client.PostAsync(
            "/api/v1/test/csrf", null);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Post_WithInvalidCsrfToken_ReturnsBadRequest()
    {
        using var factory =
            new SocialFlowApiFactory(ConnectionString);

        using var client = factory.CreateClient();

        await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN", "invalid-token");

        var response = await client.PostAsync(
            "/api/v1/test/csrf", null);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Post_WithValidCsrfToken_ReturnsNoContent()
    {
        using var factory =
            new SocialFlowApiFactory(ConnectionString);

        using var client = factory.CreateClient();

        var csrf = await client.GetFromJsonAsync<CsrfResponse>(
            "/api/v1/auth/csrf");

        Assert.NotNull(csrf);
        Assert.False(string.IsNullOrWhiteSpace(csrf.CsrfToken));

        client.DefaultRequestHeaders.Add(
            "X-CSRF-TOKEN", csrf.CsrfToken);

        var response = await client.PostAsync(
            "/api/v1/test/csrf", null);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);
    }
}
