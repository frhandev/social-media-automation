# YouTube OAuth Integration

## Overview

SocialFlow AI supports workspace-scoped YouTube channel
authorization through the Google OAuth 2.0 authorization
code flow.

The integration prepares channel credentials for future
publishing operations.

Video publishing, scheduled publishing, analytics,
disconnection and provider revocation are separate features.

## Implementation Scope

The implementation includes:

- Google OAuth web application authorization.
- Workspace owner authorization.
- Confirmed email enforcement.
- Server-side session validation.
- Active workspace and membership validation.
- CSRF protection for authorization initiation.
- Single-use authorization state.
- PKCE S256.
- Server-side authorization code exchange.
- Granted scope validation.
- YouTube channel identity retrieval.
- Protected OAuth credentials.
- Automatic access token refresh.
- Refresh token rotation support.
- Workspace-scoped account listing.
- Frontend connection and reconnection actions.
- Dashboard channel integration.

## Architecture

The implementation follows the existing modular monolith.

| Layer          | Responsibility                                                   |
| -------------- | ---------------------------------------------------------------- |
| Domain         | Social account, credential and OAuth state entities              |
| Application    | Public request and response contracts                            |
| Infrastructure | Google communication, persistence and credential protection      |
| API            | Authentication, authorization and HTTP endpoints                 |
| Frontend       | Account presentation and authorization actions                   |
| Tests          | Provider simulation, database integrity and browser verification |

## Local Development

| Service         | Address                                                    |
| --------------- | ---------------------------------------------------------- |
| Frontend        | http://localhost:3000                                      |
| Backend         | http://localhost:5233                                      |
| OAuth callback  | http://localhost:5233/api/v1/integrations/youtube/callback |
| Social accounts | http://localhost:3000/social-accounts                      |

Use localhost consistently during browser authorization.

The development callback must match the authorized redirect
URI registered in Google Cloud.

## Google Cloud Configuration

1. Create a Google Cloud project.
2. Enable YouTube Data API v3.
3. Configure Google Auth Platform branding.
4. Select an external audience.
5. Keep the application in Testing during development.
6. Add authorized test users.
7. Configure the required YouTube scopes.
8. Create a Web application OAuth client.
9. Register the exact development callback URI.
10. Store credentials outside the repository.

### Required Scopes

| Scope                                            | Purpose                                 |
| ------------------------------------------------ | --------------------------------------- |
| https://www.googleapis.com/auth/youtube.readonly | Retrieve authorized channel information |
| https://www.googleapis.com/auth/youtube.upload   | Authorize future video uploads          |

The application does not request YouTube Analytics permissions.

The authorization request uses offline access and explicit consent.

## Configuration

The API uses ASP.NET Core configuration and development
User Secrets.

| Key                       | Purpose                            |
| ------------------------- | ---------------------------------- |
| YouTubeOAuth:Enabled      | Enable the integration             |
| YouTubeOAuth:ClientId     | Google OAuth web client identifier |
| YouTubeOAuth:ClientSecret | Confidential web client credential |
| YouTubeOAuth:RedirectUri  | Exact authorization callback       |

The existing API project already contains a UserSecretsId.

From the backend/SocialFlow.API directory, use PowerShell
to enter credentials interactively.

```powershell
$clientId = Read-Host "Google OAuth Client ID"

$secret = Read-Host `
    "Google OAuth Client Secret" `
    -AsSecureString

try {
    $value = [System.Net.NetworkCredential]::new(
        "",
        $secret
    ).Password

    if (
        [string]::IsNullOrWhiteSpace($clientId) -or
        [string]::IsNullOrWhiteSpace($value)
    ) {
        throw "Missing OAuth credentials."
    }

    $settings = @{
        "YouTubeOAuth:Enabled" = "true"
        "YouTubeOAuth:ClientId" = $clientId.Trim()
        "YouTubeOAuth:ClientSecret" = $value
        "YouTubeOAuth:RedirectUri" = `
            "http://localhost:5233/api/v1/integrations/youtube/callback"
    }

    $settings |
        ConvertTo-Json -Compress |
        dotnet user-secrets set

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to save OAuth settings."
    }
}
finally {
    if ($null -ne $secret) {
        $secret.Dispose()
    }

    Remove-Variable value -ErrorAction SilentlyContinue
    Remove-Variable settings -ErrorAction SilentlyContinue
    Remove-Variable clientId -ErrorAction SilentlyContinue
    Remove-Variable secret -ErrorAction SilentlyContinue
}
```

User Secrets are intended for development and do not provide
encrypted secret storage.

Never commit downloaded OAuth credential files.

The integration is disabled by default when no configuration
is supplied.

Enabled configurations are validated during application startup.

## Authorization Flow

```mermaid
sequenceDiagram
    actor User
    participant UI as Next.js
    participant API as ASP.NET Core
    participant DB as PostgreSQL
    participant Google
    participant YouTube

    User->>UI: Connect YouTube
    UI->>API: Start authorization
    API->>DB: Validate access
    API->>DB: Store state hash and protected verifier
    API-->>UI: Authorization URL
    UI->>Google: Request consent
    Google-->>API: Authorization callback
    API->>DB: Validate and consume state
    API->>Google: Exchange authorization code
    Google-->>API: OAuth credentials
    API->>YouTube: Retrieve channel identity
    YouTube-->>API: Channel information
    API->>DB: Revalidate access and save connection
    API-->>UI: Safe callback redirect
```

## API Endpoints

### Start Authorization

```http
POST /api/v1/social-accounts/youtube/connect
```

Required conditions:

- Authenticated application user.
- Valid server-side session.
- Confirmed email.
- Active workspace.
- Active owner membership.
- Valid X-Workspace-Id header.
- Valid X-CSRF-TOKEN header.

Request:

```json
{
  "returnPath": "/social-accounts"
}
```

Successful responses contain an authorizationUrl property.

The URL is temporary and must not be logged or persisted
in browser storage.

### OAuth Callback

```http
GET /api/v1/integrations/youtube/callback
```

The callback validates the application session, OAuth state,
workspace identity, authorization parameters and current access.

The callback returns an HTTP 303 redirect to the social
accounts page with a predefined outcome.

### List Accounts

```http
GET /api/v1/social-accounts
```

Requires an authenticated session, active workspace
membership and X-Workspace-Id.

The response includes:

- Internal account identifier.
- Platform.
- Display name.
- Public channel identifier.
- Connection status.
- Granted scopes.
- Last verification timestamp.

Credential values are excluded from response contracts.

## Database Persistence

Migration:

```text
20270102130159_AddYouTubeOAuthPersistence
```

### SocialAccounts

Stores workspace-owned public channel metadata.

A unique index prevents duplicate provider account identifiers
within the same workspace.

### TokenCredentials

Stores protected access and refresh tokens separately
from public account metadata.

A composite foreign key binds credentials to the correct
account and workspace.

### OAuthStates

Stores temporary authorization records.

The database contains a state hash and a protected PKCE
verifier.

The raw state value is not stored.

OAuth state is bound to the initiating user, session,
workspace and provider.

Authorization states have a maximum lifetime of ten minutes.

## Credential Protection

ASP.NET Core Data Protection protects token values and
PKCE verifiers.

Protection purposes distinguish:

- Access tokens.
- Refresh tokens.
- PKCE verifiers.

Protection is scoped to the workspace and resource identifier.

The PKCE verifier additionally depends on workspace context
version.

On Windows, the application explicitly configures persistent
Data Protection keys protected with DPAPI.

The current local key directory is:

```text
%LOCALAPPDATA%\ASP.NET\DataProtection-Keys
```

Applications must retain the required key ring across restarts.

Production environments require separately verified persistent
and protected key storage.

## Token Lifecycle

The internal token service checks access token expiry before use.

Access tokens within five minutes of expiry are eligible for
refresh.

The maintenance worker checks eligible accounts every two
minutes.

The refresh implementation:

- Uses workspace-specific account ownership.
- Serializes concurrent refresh operations through PostgreSQL.
- Rechecks token expiry after obtaining locks.
- Preserves existing refresh tokens when no replacement is returned.
- Stores newly issued refresh tokens when rotation occurs.
- Marks revoked authorization as expired.
- Preserves existing connection state during temporary failures.

The internal token service must never be exposed directly
through an HTTP response.

## Connection Status

| Status        | Meaning                               |
| ------------- | ------------------------------------- |
| connected     | Stored authorization is available     |
| expired       | Reauthorization is required           |
| error         | Connection requires attention         |
| not_connected | Frontend state when no account exists |

The account listing reflects stored connection state.
Provider-side revocation may only become visible after
a refresh or another provider operation.

## Security Controls

- Cookie authentication.
- Server-side session validation.
- Confirmed email enforcement.
- Owner-only authorization initiation.
- Active membership revalidation.
- Workspace-specific authorization.
- CSRF protection.
- One-time OAuth state consumption.
- PKCE S256.
- Fixed authorization destinations.
- Safe callback outcome mapping.
- Protected token storage.
- Separate protection purposes.
- PostgreSQL integrity constraints.
- Optimistic concurrency.
- Row locking during refresh.
- No-store responses.
- Referrer protection for integration routes.

Sensitive OAuth values must not appear in application logs,
proxy logs, browser storage, telemetry or public API responses.

## Automated Verification

Backend test groups:

- YouTubeOAuthOptionsTests
- SocialAccountPersistenceTests
- YouTubeAuthorizationTests
- YouTubeTokenLifecycleTests
- YouTubeAccessSecurityTests

From the backend directory:

```powershell
dotnet test SocialFlow.slnx -c Release `
    --filter "FullyQualifiedName~YouTube|FullyQualifiedName~SocialAccountPersistenceTests"
```

Frontend API tests:

```powershell
npx tsc -p tsconfig.social-accounts-tests.json

node --test tests/social-accounts-api.test.mjs
```

Controlled browser simulation:

```powershell
$env:SOCIALFLOW_E2E_ALLOW_WRITE = "1"

try {
    npx playwright test tests/e2e/youtube-oauth.spec.mjs `
        --workers=1
}
finally {
    Remove-Item Env:SOCIALFLOW_E2E_ALLOW_WRITE `
        -ErrorAction SilentlyContinue
}
```

Browser tests require a disposable local E2E database.

The browser simulation intercepts authorization and account
responses. Backend integration tests separately exercise
the server-side OAuth flow with controlled provider responses.

Real Google account credentials must never be automated.

## Verification Evidence

| Verification                                | Evidence                                      |
| ------------------------------------------- | --------------------------------------------- |
| OAuth foundation                            | Developer-reported acceptance                 |
| Persistence                                 | Developer-reported 16/16 persistence tests    |
| Authorization                               | Developer-reported 14/14 acceptance criteria  |
| Token lifecycle and frontend                | Developer-reported 11/11 acceptance criteria  |
| Social accounts API tests                   | 13/13 independently executed using Node.js 24 |
| Final backend regression                    | Pending final execution                       |
| Final browser regression                    | Pending final execution                       |
| Real authorization and restart verification | Pending final evidence                        |
| GitHub Actions                              | No successful workflow result claimed         |

These entries distinguish developer reports from independent
execution and automated CI evidence.

## Known Limitations

- External Google OAuth applications in Testing that request
  YouTube scopes generally receive refresh tokens with a
  seven-day lifetime.
- Reauthorization may be necessary during development.
- Google verification and production publishing requirements
  require separate assessment.
- Video upload and scheduled publishing are not implemented.
- Disconnect and provider revocation are reserved for a later task.
- Advanced multi-channel management is outside this milestone.
- Reconnect can authorize another channel without replacing
  credentials belonging to the previous channel.
- A new authorization without refresh credentials does not
  overwrite existing credentials or establish a new offline connection.
- Production Linux and container key protection require deployment-specific
  configuration and verification.
- The development callback uses localhost HTTP.
- Production requires HTTPS and a trusted frontend return destination.
- Provider failures and revocation may be detected asynchronously.
- Existing OAuth state records require a future retention cleanup policy.
- The maintenance worker is designed for the current MVP workload.

## Official References

- [Google OAuth Web Server Applications](https://developers.google.com/identity/protocols/oauth2/web-server)
- [Google OAuth Token Expiration](https://developers.google.com/identity/protocols/oauth2)
- [YouTube Channels List](https://developers.google.com/youtube/v3/docs/channels/list)
- [YouTube Videos Insert](https://developers.google.com/youtube/v3/docs/videos/insert)
- [ASP.NET Core Data Protection](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview)
- [Npgsql Concurrency Tokens](https://www.npgsql.org/efcore/modeling/concurrency.html)
