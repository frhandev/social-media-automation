
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using SocialFlow.Tests.Infrastructure;

namespace SocialFlow.Tests.Integration;

public class HealthChecksTests
{
    private const string TestConnectionString =
        "Host=127.0.0.1;Port=1;" +
        "Database=socialflow_test;" +
        "Username=test;Password=test;Timeout=2";

    [Fact]
    public async Task Liveness_ReturnsOk()
    {
        // Arrange
        using var factory = new SocialFlowApiFactory(
            TestConnectionString);

        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync(
            "/api/v1/health/live");

        var content =
            await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal("Healthy", content.Trim());
    }

    [Fact]
    public async Task Readiness_InProduction_IsNotExposed()
    {
        using var factory = new SocialFlowApiFactory(
            TestConnectionString,
            "Production");

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        var response = await client.GetAsync(
            "/api/v1/health/ready");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }
}
