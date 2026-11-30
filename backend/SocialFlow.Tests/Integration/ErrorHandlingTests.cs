
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SocialFlow.Tests.Infrastructure;

namespace SocialFlow.Tests.Integration;

public class ErrorHandlingTests
{
    [Fact]
    public async Task UnexpectedException_ReturnsSafeProblemDetails()
    {
        // Arrange
        using var factory = new SocialFlowApiFactory(
            "Host=127.0.0.1;Port=1;" +
            "Database=socialflow_test;" +
            "Username=test;Password=test",
            "Production");

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        // Act
        var response = await client.GetAsync(
            "/api/v1/test/exception");

        var body =
            await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(
            HttpStatusCode.InternalServerError,
            response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var json = JsonDocument.Parse(body);

        var problem = json.RootElement;

        Assert.Equal(
            500,
            problem.GetProperty("status").GetInt32());

        Assert.Equal(
            "INTERNAL_ERROR",
            problem.GetProperty("code").GetString());

        Assert.Equal(
            "/api/v1/test/exception",
            problem.GetProperty("instance").GetString());

        Assert.Equal(
            "An unexpected error occurred.",
            problem.GetProperty("detail").GetString());

        Assert.False(
            string.IsNullOrWhiteSpace(
                problem.GetProperty("traceId").GetString()));

        Assert.DoesNotContain(
            "TEST_SENSITIVE_INFORMATION",
            body);

        Assert.DoesNotContain(
            "InvalidOperationException",
            body);

        Assert.False(
            problem.TryGetProperty("stackTrace", out _));
    }
}
