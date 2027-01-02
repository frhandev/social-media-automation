using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SocialFlow.Application.SocialAccounts.DTOs;
using SocialFlow.Infrastructure.DependencyInjection;
using SocialFlow.Infrastructure.YouTube;

namespace SocialFlow.Tests.Unit.YouTube;

public sealed class YouTubeOAuthOptionsTests
{
    private const string TestClientId = "123456789-test-client.apps.googleusercontent.com";

    private const string TestClientSecret = "synthetic-test-only-secret";

    [Fact]
    public void Disabled_integration_allows_missing_credentials()
    {
        var options = new YouTubeOAuthOptions();

        var result = Validate(options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Valid_development_settings_are_accepted()
    {
        var options = CreateValidOptions();

        var result = Validate(options);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("invalid-client")]
    [InlineData(".apps.googleusercontent.com")]
    [InlineData("invalid client.apps.googleusercontent.com")]
    [InlineData("123.apps.googleusercontent.com.example.org")]
    public void Invalid_client_id_is_rejected(string clientId)
    {
        var options = CreateValidOptions();

        options.ClientId = clientId;

        var result = Validate(options);

        Assert.True(result.Failed);

        Assert.Contains("ClientId", result.FailureMessage ?? string.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("invalid secret")]
    [InlineData("invalid\nsecret")]
    public void Invalid_client_secret_is_rejected(string clientSecret)
    {
        var options = CreateValidOptions();

        options.ClientSecret = clientSecret;

        var result = Validate(options);

        Assert.True(result.Failed);

        Assert.Contains("ClientSecret", result.FailureMessage ?? string.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://example.org/api/v1/integrations/youtube/callback")]
    [InlineData("http://localhost:3000/api/v1/integrations/youtube/callback")]
    [InlineData("http://127.0.0.1:5233/api/v1/integrations/youtube/callback")]
    [InlineData("http://localhost:5233/api/v1/integrations/youtube/callback/")]
    [InlineData("http://localhost:5233/api/v1/integrations/youtube/callback?x=1")]
    [InlineData("http://localhost:5233/api/v1/integrations/youtube/callback#x")]
    [InlineData("http://localhost:5233/other")]
    public void Unexpected_development_redirect_uri_is_rejected(string redirectUri)
    {
        var options = CreateValidOptions();

        options.RedirectUri = redirectUri;

        var result = Validate(options);

        Assert.True(result.Failed);

        Assert.Contains("RedirectUri", result.FailureMessage ?? string.Empty);
    }

    [Fact]
    public void Production_accepts_canonical_https_callback()
    {
        var options = CreateValidOptions();

        options.RedirectUri = "https://app.example.org/api/v1/integrations/youtube/callback";

        var result = Validate(options, isDevelopment: false);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("http://app.example.org/api/v1/integrations/youtube/callback")]
    [InlineData("https://localhost/api/v1/integrations/youtube/callback")]
    [InlineData("https://127.0.0.1/api/v1/integrations/youtube/callback")]
    [InlineData("https://app.example.org/api/v1/integrations/youtube/callback?x=1")]
    [InlineData("https://app.example.org/api/v1/integrations/youtube/callback#x")]
    [InlineData("https://user@app.example.org/api/v1/integrations/youtube/callback")]
    [InlineData("https://app.example.org/other")]
    public void Unsafe_production_redirect_uri_is_rejected(string redirectUri)
    {
        var options = CreateValidOptions();

        options.RedirectUri = redirectUri;

        var result = Validate(options, isDevelopment: false);

        Assert.True(result.Failed);
    }

    [Fact]
    public void Validation_errors_do_not_expose_configuration_values()
    {
        var options = CreateValidOptions();

        options.ClientId = "invalid-private-test-id";
        options.ClientSecret = "invalid private test secret";
        options.RedirectUri = "invalid-private-test-uri";

        var result = Validate(options);

        Assert.True(result.Failed);

        var message = result.FailureMessage ?? string.Empty;

        Assert.DoesNotContain(options.ClientId, message);
        Assert.DoesNotContain(options.ClientSecret, message);
        Assert.DoesNotContain(options.RedirectUri, message);
    }

    [Fact]
    public void Required_scopes_are_limited_to_channel_read_and_upload()
    {
        var expected = new[]
        {
            "https://www.googleapis.com/auth/youtube.readonly",
            "https://www.googleapis.com/auth/youtube.upload",
        };

        Assert.Equal(expected, YouTubeOAuthOptions.RequiredScopes.ToArray());
    }

    [Fact]
    public void Configuration_binds_valid_settings()
    {
        using var provider = CreateServiceProvider(
            new Dictionary<string, string?>
            {
                ["YouTubeOAuth:Enabled"] = "true",
                ["YouTubeOAuth:ClientId"] = TestClientId,
                ["YouTubeOAuth:ClientSecret"] = TestClientSecret,
                ["YouTubeOAuth:RedirectUri"] = YouTubeOAuthOptions.DevelopmentRedirectUri,
            }
        );

        var options = provider.GetRequiredService<IOptions<YouTubeOAuthOptions>>().Value;

        Assert.True(options.Enabled);
        Assert.Equal(TestClientId, options.ClientId);
        Assert.Equal(TestClientSecret, options.ClientSecret);

        Assert.Equal(YouTubeOAuthOptions.DevelopmentRedirectUri, options.RedirectUri);
    }

    [Fact]
    public void Missing_configuration_keeps_integration_disabled()
    {
        using var provider = CreateServiceProvider(new Dictionary<string, string?>());

        var options = provider.GetRequiredService<IOptions<YouTubeOAuthOptions>>().Value;

        Assert.False(options.Enabled);
    }

    [Fact]
    public void Startup_validation_rejects_incomplete_enabled_configuration()
    {
        using var provider = CreateServiceProvider(
            new Dictionary<string, string?> { ["YouTubeOAuth:Enabled"] = "true" }
        );

        var startupValidator = provider.GetRequiredService<IStartupValidator>();

        var exception = Assert.Throws<OptionsValidationException>(() =>
            startupValidator.Validate()
        );

        Assert.Contains("ClientId", exception.Message);
        Assert.Contains("ClientSecret", exception.Message);
        Assert.Contains("RedirectUri", exception.Message);
    }

    [Fact]
    public void Startup_validation_accepts_disabled_integration()
    {
        using var provider = CreateServiceProvider(new Dictionary<string, string?>());

        var startupValidator = provider.GetRequiredService<IStartupValidator>();

        var exception = Record.Exception(() => startupValidator.Validate());

        Assert.Null(exception);
    }

    [Fact]
    public void Social_account_response_exposes_only_public_contract_fields()
    {
        var response = new SocialAccountResponse(
            Guid.NewGuid(),
            "youtube",
            "Test Channel",
            "UC1234567890abcdefghij12",
            "connected",
            YouTubeOAuthOptions.RequiredScopes,
            null
        );

        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        using var document = JsonDocument.Parse(json);

        var properties = document
            .RootElement.EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();

        var expected = new[]
        {
            "displayName",
            "id",
            "lastVerifiedAtUtc",
            "platform",
            "providerAccountId",
            "scopes",
            "status",
        };

        Assert.Equal(expected, properties);
    }

    [Fact]
    public void Authorization_response_has_only_authorization_url()
    {
        var response = new AuthorizationUrlResponse("https://accounts.google.com/o/oauth2/v2/auth");

        var json = JsonSerializer.Serialize(
            response,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        using var document = JsonDocument.Parse(json);

        var properties = document.RootElement.EnumerateObject().ToArray();

        var property = Assert.Single(properties);

        Assert.Equal("authorizationUrl", property.Name);
    }

    [Fact]
    public void Connect_request_uses_return_path_contract()
    {
        var request = new ConnectYouTubeRequest(YouTubeOAuthOptions.ReturnPath);

        var json = JsonSerializer.Serialize(
            request,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );

        using var document = JsonDocument.Parse(json);

        var properties = document.RootElement.EnumerateObject().ToArray();

        var property = Assert.Single(properties);

        Assert.Equal("returnPath", property.Name);

        Assert.Equal("/social-accounts", property.Value.GetString());
    }

    private static YouTubeOAuthOptions CreateValidOptions()
    {
        return new YouTubeOAuthOptions
        {
            Enabled = true,
            ClientId = TestClientId,
            ClientSecret = TestClientSecret,
            RedirectUri = YouTubeOAuthOptions.DevelopmentRedirectUri,
        };
    }

    private static ValidateOptionsResult Validate(
        YouTubeOAuthOptions options,
        bool isDevelopment = true
    )
    {
        var validator = new YouTubeOAuthOptionsValidator(isDevelopment);

        return validator.Validate(Options.DefaultName, options);
    }

    private static ServiceProvider CreateServiceProvider(Dictionary<string, string?> settings)
    {
        settings["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=socialflow_test";

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddInfrastructure(configuration, isDevelopment: true);

        return services.BuildServiceProvider();
    }
}
