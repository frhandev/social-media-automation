using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SocialFlow.Infrastructure.YouTube;

public sealed class GoogleYouTubeClient(HttpClient http, IOptions<YouTubeOAuthOptions> options)
{
    private readonly YouTubeOAuthOptions _options = options.Value;

    public sealed class TokenResult
    {
        public required string AccessToken { get; init; }

        public string? RefreshToken { get; init; }

        public required int ExpiresIn { get; init; }

        public required string[] Scopes { get; init; }
    }

    public sealed record ChannelResult(string Id, string Title);

    public async Task<TokenResult?> ExchangeAsync(
        string code,
        string verifier,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://oauth2.googleapis.com/token"
        );

        request.Content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["client_id"] = _options.ClientId,
                ["client_secret"] = _options.ClientSecret,
                ["code"] = code,
                ["redirect_uri"] = _options.RedirectUri,
                ["grant_type"] = "authorization_code",
                ["code_verifier"] = verifier,
            }
        );

        using var response = await http.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsByteArrayAsync(cancellationToken)
        );

        var root = document.RootElement;

        if (
            root.ValueKind != JsonValueKind.Object
            || !TryReadString(root, "access_token", out var accessToken)
            || !TryReadString(root, "token_type", out var tokenType)
            || !string.Equals(tokenType, "Bearer", StringComparison.OrdinalIgnoreCase)
            || !TryReadString(root, "scope", out var scope)
            || !root.TryGetProperty("expires_in", out var expires)
            || expires.ValueKind != JsonValueKind.Number
            || !expires.TryGetInt32(out var expiresIn)
            || expiresIn <= 0
            || expiresIn > 86400
        )
        {
            return null;
        }

        var scopes = scope.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        if (
            !YouTubeOAuthOptions.RequiredScopes.All(required =>
                scopes.Contains(required, StringComparer.Ordinal)
            )
        )
        {
            return null;
        }

        TryReadString(root, "refresh_token", out var refreshToken);

        return new TokenResult
        {
            AccessToken = accessToken,
            RefreshToken = string.IsNullOrWhiteSpace(refreshToken) ? null : refreshToken,
            ExpiresIn = expiresIn,
            Scopes = scopes.Distinct(StringComparer.Ordinal).ToArray(),
        };
    }

    public async Task<ChannelResult?> GetChannelAsync(
        string accessToken,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://www.googleapis.com/youtube/v3/channels"
                + "?part=snippet&mine=true&maxResults=2&fields=items(id,snippet(title)),nextPageToken"
        );

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await http.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsByteArrayAsync(cancellationToken)
        );

        var root = document.RootElement;

        if (
            root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("items", out var items)
            || items.ValueKind != JsonValueKind.Array
            || items.GetArrayLength() != 1
            || root.TryGetProperty("nextPageToken", out _)
        )
        {
            return null;
        }

        var item = items[0];

        if (
            item.ValueKind != JsonValueKind.Object
            || !TryReadString(item, "id", out var id)
            || id.Length > 128
            || !id.StartsWith("UC", StringComparison.Ordinal)
            || !id.All(character =>
                char.IsAsciiLetterOrDigit(character) || character == '-' || character == '_'
            )
            || !item.TryGetProperty("snippet", out var snippet)
            || snippet.ValueKind != JsonValueKind.Object
            || !TryReadString(snippet, "title", out var title)
            || title.Length > 256
        )
        {
            return null;
        }

        return new ChannelResult(id, title.Trim());
    }

    private static bool TryReadString(JsonElement element, string propertyName, out string value)
    {
        value = string.Empty;

        if (
            !element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.String
        )
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;

        return !string.IsNullOrWhiteSpace(value);
    }
}
