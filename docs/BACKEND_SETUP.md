# SocialFlow AI — Backend Setup

## Media Storage and Verification — Task 26

Apply the existing AddMediaFoundation migration to the
intended development database.

MediaStorage:RootPath may configure an absolute private
storage directory.

The default storage location is SocialFlowAI/media
under the application's LocalApplicationData directory.

The storage directory must not be publicly served.

An environment override can use MediaStorage__RootPath.

Persistent storage, backup and filesystem permissions
must be considered before deployment.

Run the existing media and full backend test suites.
Verify that EF Core has no pending model changes.

See [Media Implementation](MEDIA_IMPLEMENTATION.md).

## Current development verification — Task 25.02.13 (2026-12-18)

Use .NET 10 / EF Core 10, PostgreSQL 18, Node.js 22 or 24 LTS and Next.js 16.5.1. The older task-specific transcripts below retain their original versions and expected counts as historical records. Use this procedure for the current milestone; [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md) owns the results and audit evidence.

Stop existing app servers. In `backend`, with Docker Desktop running and the local database/SMTP configured as described below:

```powershell
docker compose --profile mail up -d
docker compose --profile mail ps
dotnet clean SocialFlow.slnx
dotnet restore SocialFlow.slnx
dotnet build SocialFlow.slnx --no-restore
dotnet test SocialFlow.Tests --no-build --filter "FullyQualifiedName~Workspace"
dotnet test SocialFlow.slnx --no-build
dotnet package list --project SocialFlow.slnx --vulnerable --include-transitive
dotnet ef migrations list --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
dotnet ef migrations has-pending-model-changes --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

Apply existing migrations to the intended development database if needed:

```powershell
dotnet ef database update --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

From `frontend` in another terminal:

```powershell
npm ci
npm run test:workspace-unit
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run test:auth-session
npm run test:auth-routes
npm run lint
npx tsc --noEmit
npm run build
npm audit
npm audit --omit=dev
```

Run the API with `dotnet run --project SocialFlow.API --launch-profile http` from `backend`. Run `npm run start` from `frontend` to verify the built app on localhost:3000. Use an isolated local database and Mailpit; never point this stack at production credentials.

### HTTP smoke regression

Clear both credential environment variables for the guest-only run (22 checks). Then run the authenticated sequence twice, with one disposable account with active membership and one without membership (51 checks per account). Do not put real credentials in the repository or logs.

```powershell
Remove-Item Env:SOCIALFLOW_SMOKE_EMAIL -ErrorAction SilentlyContinue
Remove-Item Env:SOCIALFLOW_SMOKE_PASSWORD -ErrorAction SilentlyContinue
npm run test:auth-smoke

# Repeat this block once per account type.
$env:SOCIALFLOW_SMOKE_EMAIL = Read-Host 'Disposable test email'
$secret = Read-Host 'Disposable test password' -AsSecureString
$env:SOCIALFLOW_SMOKE_PASSWORD = [System.Net.NetworkCredential]::new('', $secret).Password
try {
    npm run test:auth-smoke
    if ($LASTEXITCODE -ne 0) { throw 'HTTP smoke test failed' }
} finally {
    Remove-Item Env:SOCIALFLOW_SMOKE_EMAIL -ErrorAction SilentlyContinue
    Remove-Item Env:SOCIALFLOW_SMOKE_PASSWORD -ErrorAction SilentlyContinue
    Remove-Variable secret -ErrorAction SilentlyContinue
}
```

### Playwright browser regression

See [Frontend README](../frontend/README.md#live-browser-tests) for the complete 19-case browser suite (7 creation + 12 listing) and explicit `SOCIALFLOW_E2E_ALLOW_WRITE=1` opt-in. Run on the local stack only, with a disposable database and Mailpit. A complete run creates four accounts and nine workspaces; it does not clean them up. Never remove persistent Docker volumes merely to troubleshoot migrations.

### Workspace listing verification

For a signed-in disposable account, use browser DevTools Network while opening `/workspaces`. Verify the real `GET /api/v1/workspaces?page=1&pageSize=20` request, `Cache-Control: no-store`, membership-scoped items/totals, page-size reset and explicit recovery. A separate anonymous request must return 401; valid out-of-range pages return 200 with empty items. Keep cookies and CSRF tokens out of shared logs. Use read-only SQL against the intended isolated development database to verify membership/creator integrity and compare eligible memberships with the API. Do not modify the production schema or data for this verification.

Use the manual/HTTP/database checklists and actual results in [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md#task-250212---manual--regression-testing). Re-run the commands on a fresh checkout when needed; old results do not certify the new environment.

Local health, build, test and advisory checks are not production deployment or security certification.

This guide describes how to configure, run, and test
the SocialFlow AI backend and frontend locally.

## 1. Prerequisites

- .NET 10 SDK
- EF Core CLI 10.x
- Node.js 22 or 24 LTS
- npm
- Docker Desktop with Linux containers
- Docker Compose
- Git

Verify the required tools:

```powershell
dotnet --version
dotnet ef --version
node --version
npm --version
docker --version
docker compose version
git --version
```

If the EF Core CLI is not installed:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.0
```

Keep the EF Core CLI compatible with the project's
EF Core package versions.

## 2. Clone the Repository

```powershell
git clone https://github.com/frhandev/social-media-automation.git
cd social-media-automation
```

For the Task 25.01 development baseline, use:

```powershell
git switch feature/workspace-management
```

After the branch is merged, use the main branch.

## 3. Backend Architecture

The backend follows a modular monolith architecture
with Clean Architecture project boundaries.

| Project                   | Responsibility                     |
| ------------------------- | ---------------------------------- |
| SocialFlow.API            | HTTP endpoints and middleware      |
| SocialFlow.Application    | Application services and use cases |
| SocialFlow.Domain         | Domain entities and business rules |
| SocialFlow.Infrastructure | EF Core, Identity and persistence  |
| SocialFlow.Tests          | Automated integration tests        |

## 4. PostgreSQL Configuration

Navigate to the backend directory:

```powershell
cd backend
```

On a fresh setup, create the local environment file:

```powershell
Copy-Item .env.example .env
```

Configure the `.env` file:

```dotenv
POSTGRES_USER=socialflow_dev
POSTGRES_PASSWORD=replace_with_your_password
POSTGRES_DB=socialflow_db
POSTGRES_PORT=5433
```

Replace the password placeholder with a strong local
password. Never commit the actual `.env` file.

Start PostgreSQL:

```powershell
docker compose up -d
docker compose ps
```

The PostgreSQL 18 container uses a persistent
Docker volume and a database health check.

The default host port is 5433, bound to 127.0.0.1.

Wait until the database container is healthy.

### 4.1 Local email testing with Mailpit (#24.11)

Mailpit is an optional local SMTP capture service, not a production mail relay. `backend/compose.yml` pins `axllent/mailpit:v1.34.1` and assigns the service to the `mail` profile. Both host ports are bound to IPv4 loopback. PostgreSQL configuration and its persistent volume are unchanged.

From `backend`, with Docker Desktop running:

```powershell
docker compose --profile mail up -d
docker compose --profile mail ps
Test-NetConnection 127.0.0.1 -Port 1025
```

Open <http://localhost:8025> to inspect captured development messages. SMTP is on `127.0.0.1:1025`. The TCP check should report `TcpTestSucceeded : True`. The HTTP API under `/api/v1` on port 8025 belongs to Mailpit, not SocialFlow. Never expose either port publicly; do not configure relay or forwarding to real recipients.

To stop only the optional mail service:

```powershell
docker compose --profile mail stop mailpit
```

Do not remove PostgreSQL volumes to troubleshoot mail delivery. No database migration is required for #24.11.

## 5. Backend Configuration

The backend reads its database connection string
from application configuration.

Configure .NET User Secrets from the backend directory:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5433;Database=socialflow_db;Username=socialflow_dev;Password=YOUR_LOCAL_PASSWORD" --project SocialFlow.API
```

Replace `YOUR_LOCAL_PASSWORD` with the password
configured in `.env`.

Run this command privately. Actual credentials may
be recorded in local shell history.

User Secrets are intended for local development
and must not be treated as encrypted secret storage.

The connection string is validated at application
startup using the Options Pattern.

For non-development environments, use secure
configuration such as `ConnectionStrings__DefaultConnection`
or an appropriate secret provider.

### 5.1 Email configuration

The application defines `IEmailService` and `EmailDeliveryException` in `SocialFlow.Application/Email`. `SocialFlow.Infrastructure/Email` contains `SmtpEmailService`, `EmailOptions` and `EmailConfiguration`. Infrastructure references MailKit 5.0.0 and MimeKit 5.0.0. `Program.cs` registers the scoped implementation through `AddSocialFlowEmail` and binds validated options from the `Email` section using `ValidateOnStart()`.

| Configuration          | Development value          | Notes                                                     |
| ---------------------- | -------------------------- | --------------------------------------------------------- |
| `Email:Enabled`        | `true`                     | Base configuration defaults to `false`                    |
| `Email:Host`           | `127.0.0.1`                | Enabled local SMTP allows `127.0.0.1` or `localhost` only |
| `Email:Port`           | `1025`                     | Validated range 1–65535                                   |
| `Email:FromName`       | `SocialFlow AI`            | Nonblank when enabled                                     |
| `Email:FromAddress`    | `no-reply@socialflow.test` | Parsed mailbox when enabled                               |
| `Email:TimeoutSeconds` | `10`                       | Validated range 1–60 seconds                              |

The local implementation uses unauthenticated SMTP with `SecureSocketOptions.None`. Enabling it outside Development is rejected by the options validator. Do not use it in Production, including by overriding the environment to Development. A disabled service throws `EmailDeliveryException` if called rather than reporting successful delivery. To disable mail locally, set `Email__Enabled=false` in the process environment or use a local configuration override.

A new SMTP client and plain-text MIME message are created per send. #24.11 added no arbitrary mail-sending endpoint or mail credentials. In #24.12 recovery invokes this transport; #24.13 adds background confirmation triggered by registration and resend. SMTP acceptance is not proof of delivery to a real mailbox.

**Resolved review item:** commit `1905296` links the caller cancellation token and SMTP timeout, passes the linked token to connect/send, and adds a cancellation-during-handshake regression test. The developer reported this test passing.

## 6. Restore and Build

From the backend directory:

```powershell
dotnet restore SocialFlow.slnx
dotnet build SocialFlow.slnx
```

## 7. Entity Framework Core Migrations

### Apply Existing Migrations

The InitialIdentity migration is already included
in the repository.

Apply it to the configured development database:

```powershell
dotnet ef database update --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

### List Migrations

```powershell
dotnet ef migrations list --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

### Create a New Migration

Create migrations only after making an intentional
change to the EF Core model.

```powershell
dotnet ef migrations add MigrationName --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

Review the generated migration before applying it:

```powershell
dotnet ef database update --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

Do not recreate the InitialIdentity migration or
manually modify an already applied migration.

## 8. Run the Backend

From the backend directory:

```powershell
dotnet run --project SocialFlow.API --launch-profile http
```

For development with automatic reload:

```powershell
dotnet watch --project SocialFlow.API --launch-profile http
```

The backend HTTP address is:

http://localhost:5233

The HTTPS launch profile additionally supports:

https://localhost:7287

The HTTP profile is used for local Next.js integration.

## 9. Run the Frontend

Open a separate terminal from the repository root:

```powershell
cd frontend
npm ci
```

On a fresh setup, create the local environment file:

```powershell
Copy-Item .env.example .env.local
```

Configure `.env.local`:

```dotenv
BACKEND_ORIGIN=http://127.0.0.1:5233
```

Start Next.js:

```powershell
npm run dev
```

Open:

http://localhost:3000

Restart Next.js after changing the environment
configuration.

Do not commit `.env.local`.

## 10. Local Service Addresses

| Service                   | Address                |
| ------------------------- | ---------------------- |
| Next.js                   | http://localhost:3000  |
| ASP.NET Core HTTP         | http://127.0.0.1:5233  |
| ASP.NET Core HTTPS        | https://localhost:7287 |
| PostgreSQL                | 127.0.0.1:5433         |
| Mailpit SMTP (optional)   | 127.0.0.1:1025         |
| Mailpit UI/API (optional) | http://localhost:8025  |

## 11. Same-Origin API Proxy

The frontend communicates with the backend through
Next.js rewrites.

```text
Browser
   |
   v
Next.js — localhost:3000
   |
   v
/api/v1/* — Same-Origin Proxy
   |
   v
ASP.NET Core — 127.0.0.1:5233
   |
   v
PostgreSQL (when required)
```

The rewrite configuration is defined in:

`frontend/next.config.ts`

The browser sends requests to `/api/v1/*` rather than
connecting directly to the backend port.

The shared API client is located in:

`frontend/src/lib/api/`

It provides:

- Typed requests using TypeScript generics.
- Centralized HTTP and network error handling.
- ProblemDetails parsing.
- Same-origin credentials.
- No-store request caching.
- JSON, plain-text and HTTP 204 response handling.

TypeScript generics do not provide runtime schema
validation.

## 12. Health Checks

### Liveness

```http
GET /api/v1/health/live
```

Liveness checks whether the API is running.

It does not depend on PostgreSQL.

```powershell
curl.exe -i http://127.0.0.1:5233/api/v1/health/live
```

Expected result:

```text
HTTP 200 OK
Healthy
```

### Readiness

```http
GET /api/v1/health/ready
```

Readiness checks PostgreSQL connectivity.

```powershell
curl.exe -i http://127.0.0.1:5233/api/v1/health/ready
```

Expected results:

| Database state | HTTP Status             |
| -------------- | ----------------------- |
| Available      | 200 OK                  |
| Unavailable    | 503 Service Unavailable |

The readiness endpoint is currently mapped only
in Development.

Protected internal readiness monitoring must be
configured before production deployment.

### Verify Frontend Integration

With both application services running:

```powershell
curl.exe -i http://localhost:3000/api/v1/health/live
curl.exe -i http://localhost:3000/api/v1/health/ready
curl.exe -i http://localhost:3000/api/v1/nonexistent
```

Expected status codes:

- Liveness: 200
- Readiness: 200 when PostgreSQL is available
- Nonexistent endpoint: 404 with ProblemDetails

The development-only BackendStatus component
displays the current API connectivity state.

## 13. Database Failure Testing

From the backend directory:

```powershell
docker compose stop db
```

Verify that:

- Liveness returns 200.
- Readiness returns 503.
- The frontend connectivity indicator remains connected.

Restart PostgreSQL:

```powershell
docker compose start db
```

Verify that readiness returns 200 again after
PostgreSQL becomes available.

Do not use `docker compose down -v` unless database
volume deletion is intentional.

## 14. Backend Integration Tests

The backend test project uses:

- xUnit
- WebApplicationFactory
- Testcontainers for PostgreSQL

Docker must be running before executing the suite.

From the backend directory:

```powershell
dotnet test SocialFlow.slnx
```

The integration tests cover:

- API liveness.
- PostgreSQL readiness.
- Database outage behavior.
- Identity migrations.
- Safe ProblemDetails responses.
- Readiness exposure in Production.

The tests use isolated PostgreSQL containers instead
of the development database.

Some error logs are expected during intentional
failure tests. Check the final test summary.

Optional code coverage:

```powershell
dotnet test SocialFlow.slnx --collect:"XPlat Code Coverage"
```

### 14.1 Email service integration tests (#24.11)

The email tests use an isolated Mailpit Testcontainer with randomly mapped SMTP and HTTP ports. They do not depend on the manually started Mailpit container or its inbox. Existing PostgreSQL integration tests continue to use isolated databases.

Stop manually running API instances and other build/test processes before rebuilding. Keep Docker running. Execute the following sequentially from `backend`:

```powershell
dotnet restore
dotnet build
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --list-tests
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --filter "FullyQualifiedName~EmailServiceTests"
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build
```

The seven email cases cover actual SMTP capture, disabled-service failure, cancellation before sending, rejection of enabled email in Production (including the expected validation message), invalid SMTP port, a failed SMTP conversation, and caller cancellation after TCP connection acceptance while waiting for the SMTP greeting. The Mailpit test now also waits for container health in addition to external TCP availability, as reported by the developer. The two options-validation tests evaluate `IOptions<EmailOptions>.Value`; they are not separate real-host startup tests.

Developer-reported local verification for #24.11 (results supplied through 2026-12-03):

| Run                               | Passed / total | Failed | Skipped | Test duration | Command duration |
| --------------------------------- | -------------: | -----: | ------: | ------------: | ---------------: |
| Initial email integration tests   |            5/6 |      1 |       0 |          4.8s |             5.1s |
| Email integration tests after fix |            6/6 |      0 |       0 |          3.9s |             4.2s |
| Full backend regression after fix |          40/40 |      0 |       0 |         62.1s |            62.5s |

The initial restore completed in 0.7s (command completed in 0.8s). The initial backend build succeeded in 2.3s with no warnings or errors shown in the supplied build output. Six email tests were discovered. The initial failure was `Email_EnabledInProduction_RejectsConfiguration`, which did not throw the expected `OptionsValidationException`. The corrected source registers the development-only validation rule, passes the actual environment flag, and asserts the expected validation failure message. The subsequent six-test and full-suite runs passed. The precise cause of the initial failure was not established from the earlier local source.

Additional local checks:

- `dotnet list package --vulnerable --include-transitive`: no vulnerable packages reported for SocialFlow.API, SocialFlow.Application, SocialFlow.Domain, SocialFlow.Infrastructure or SocialFlow.Tests by the configured NuGet sources (command completed in 0.8s). This is a point-in-time NuGet audit, not an image scan or a guarantee of absence of vulnerabilities.
- `docker compose --profile mail ps`: Mailpit (`axllent/mailpit:v1.34.1`) and PostgreSQL (`postgres:18`) reported healthy. Mailpit host bindings were `127.0.0.1:1025` and `127.0.0.1:8025`.
- `Test-NetConnection 127.0.0.1 -Port 1025`: `TcpTestSucceeded : True`.
- `dotnet run --project SocialFlow.API --launch-profile http`: application started in Development on `http://localhost:5233` without a reported startup validation error.
- The isolated Mailpit integration test verified the sender, recipient, subject and plain-text body through the Mailpit HTTP API. A separate manual browser check of the local Mailpit UI was not supplied.

These earlier results are developer-reported local evidence and are retained for historical traceability.

#### Final local verification for #24.11 (2026-12-03)

Static review of `1905296a25c70cfd8e56a03165cca75895266789` confirmed that the caller cancellation token is linked to the SMTP timeout token via `CancellationTokenSource.CreateLinkedTokenSource`, with `CancelAfter` preserving the configured timeout. The resulting token is supplied to both `ConnectAsync` and `SendAsync`. The seventh test, `Email_CancelledDuringSmtp_ThrowsCancellation`, cancels a call after a TCP connection is accepted while the test server withholds the SMTP greeting. It verifies cancellation during the connection/SMTP handshake, not every possible cancellation phase during message transmission.

The developer initially reported 40/40 tests passing in 58.0s (58.3s command duration) and an empty filtered test-discovery output after the corrective commit. Git confirmed a clean working tree at `1905296`, and the local source contained seven email `[Fact]` methods. Sequential clean (1.3s), restore (0.8s; 0.9s command duration) and non-incremental build (7.6s) succeeded. Explicit discovery against `SocialFlow.Tests/SocialFlow.Tests.csproj` then listed all 41 test cases, including seven email cases. The cause of the earlier discovery discrepancy was not conclusively established.

| Run                                                 | Passed / total | Failed | Skipped | Test duration | Command duration |
| --------------------------------------------------- | -------------: | -----: | ------: | ------------: | ---------------: |
| In-flight caller cancellation test                  |            1/1 |      0 |       0 |          1.4s |             1.8s |
| Email integration tests before readiness correction |            7/7 |      0 |       0 |          4.6s |             4.9s |
| Full regression before readiness correction         |          40/41 |      1 |       0 |         58.8s |            59.2s |
| Email integration tests after readiness correction  |            7/7 |      0 |       0 |          5.8s |             6.2s |
| Full regression after readiness correction, run 1   |          41/41 |      0 |       0 |         52.3s |            52.6s |
| Full regression after readiness correction, run 2   |          41/41 |      0 |       0 |         54.1s |            54.5s |

The failed regression case was `Email_SendAsync_DeliversMessageToMailpit`. The generic `EmailDeliveryException` at `SmtpEmailService.cs:86` concealed the original transport exception; its exact cause remains unknown. The developer applied the recommended `UntilContainerIsHealthy()` wait condition in addition to external TCP readiness checks on the isolated Mailpit Testcontainer. Subsequent targeted tests and two consecutive complete regression runs passed. These results support local acceptance but do not prove the original root cause or eliminate all future intermittent failures. No automatic SMTP retry is introduced by this correction.

Final local verification for #24.11 is complete. The above results are developer-reported, not independently executed CI results. Final static code and documentation review passed at `823dd7a1e4a88bde721fffb85a2f837b20a9ba0c` on 2026-12-03. Real mailbox delivery, production SMTP/TLS configuration and account-recovery/confirmation workflows were outside #24.11; subsequent milestones are tracked separately.

### 14.2 Password recovery integration tests (#24.12)

From `backend`, start the local development dependencies:

```powershell
docker compose --profile mail up -d
docker compose --profile mail ps
```

Mailpit UI: `http://localhost:8025`; SMTP: `127.0.0.1:1025`. No additional NuGet dependency, paid service or schema migration is planned for #24.12. Recovery uses the existing PostgreSQL Identity tables and the development-only email transport. The queue is in memory; keep the API running while checking mail. A successful `202 Accepted` is not a delivery receipt.

Stop manually running API instances and avoid parallel clean/build/test commands. Keep Docker running. Run sequentially from `backend`:

```powershell
dotnet build-server shutdown
dotnet clean
dotnet restore
dotnet build --no-incremental
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --list-tests
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --filter "FullyQualifiedName~PasswordRecoveryTests"
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build
```

The reported test suite uses isolated PostgreSQL Testcontainers and a test `IEmailService` that captures messages and simulates delivery failure. Existing #24.11 tests exercise actual SMTP in an isolated Mailpit container with TCP and Docker health readiness checks. Neither suite depends on messages in the manually started Mailpit inbox.

For manual testing, use a deliberately prepared, confirmed development-only fixture account. Newly registered users start unconfirmed; use the #24.13 confirmation workflow to confirm them. Do not weaken confirmation checks for real users. Start the API with `dotnet run --project SocialFlow.API --launch-profile http` (local HTTP port 5233). Obtain `/api/v1/auth/csrf`, retain the antiforgery cookie, then post a JSON email to `/api/v1/auth/forgot-password` with `X-CSRF-TOKEN`. Inspect Mailpit for an eligible account's message; the link contains sensitive email/token values in its fragment. Use the token only in the reset JSON request; do not paste actual tokens or credentials into logs, screenshots, shell history or documentation. A successful reset returns 204 and the old password should no longer authenticate. The reset page is implemented in #24.16; see section 15.3 for the UI workflow.

From `frontend`, verify the shared typed API helper:

```powershell
npm run lint
npx tsc --noEmit
npm run build
```

Latest locally reported test totals: 20 recovery cases and 61 full regression cases after the corrective update. Initial totals (17 and 58) are retained in the verification record below.

#### Local verification record (#24.12)

The 17 discovered and passing cases in `PasswordRecoveryTests` are:

|   # | Test / case                                                     | Expected coverage                                                          |
| --: | --------------------------------------------------------------- | -------------------------------------------------------------------------- |
|   1 | `Forgot_ExistingUnknownAndUnconfirmed_ReturnSameResponse`       | Generic acknowledgment and eligible-account mail capture                   |
|   2 | `Forgot_InvalidEmail_ReturnsBadRequest`                         | DTO validation                                                             |
|   3 | `Forgot_WithoutCsrf_ReturnsBadRequest`                          | Missing antiforgery token                                                  |
|   4 | `Forgot_DisabledEmail_ReturnsUnavailable`                       | Uniform service-unavailable response                                       |
|   5 | `Forgot_IpQuota_ReturnsTooManyRequests`                         | Observed-IP quota                                                          |
|   6 | `Forgot_AccountQuota_LimitsNormalizedEmail`                     | Independent queue-level normalized-email quota                             |
|   7 | `Forgot_DeliveryFailure_WorkerContinues`                        | Worker continues after simulated delivery failure                          |
|   8 | `Reset_ValidToken_ChangesPassword`                              | Password change, old login rejected, new login works; no automatic sign-in |
|   9 | `Reset_InvalidTokenOrAccount_ReturnsBadRequest` (invalid token) | Invalid token rejected                                                     |
|  10 | Same theory (unknown account)                                   | Unknown account rejected                                                   |
|  11 | Same theory (different account)                                 | Cross-account token rejected                                               |
|  12 | `Reset_ExpiredToken_ReturnsBadRequest`                          | Simulated token expiration                                                 |
|  13 | `Reset_WeakPassword_ReturnsBadRequest`                          | Identity password policy                                                   |
|  14 | `Reset_ReusedToken_ReturnsBadRequest`                           | Sequential replay rejected                                                 |
|  15 | `Reset_WithoutCsrf_ReturnsBadRequest`                           | Missing CSRF rejected                                                      |
|  16 | `Reset_Quota_ReturnsTooManyRequests`                            | Reset endpoint quota                                                       |
|  17 | `Reset_UnconfirmedUser_IsRejected`                              | Confirmed-email eligibility                                                |

Coverage descriptions reflect the supplied implementation plan and discovered test names; final review must verify the actual assertions. Expiration is simulated, not a 30-minute wall-clock test. The normalized-email quota case is a direct queue test, not an end-to-end multi-IP test. Sequential replay coverage does not establish concurrent-reset behavior or immediate revocation of all existing sessions.

Developer-reported local verification on 2026-12-03:

| Operation                                   | Result                                       | Test / operation duration | Command duration |
| ------------------------------------------- | -------------------------------------------- | ------------------------: | ---------------: |
| Build-server shutdown                       | MSBuild and VB/C# compiler servers shut down |                         — |                — |
| Clean                                       | Successful                                   |                         — |             1.3s |
| Restore                                     | Successful                                   |                      0.8s |             0.9s |
| Non-incremental backend build               | Successful, all five projects                |                         — |             7.9s |
| Explicit test discovery                     | 58 cases, including 17 recovery cases        |                      0.8s |             1.2s |
| Targeted PasswordRecoveryTests              | 17/17 passed; 0 failed; 0 skipped            |                     49.0s |            49.4s |
| Full backend regression                     | 58/58 passed; 0 failed; 0 skipped            |                     65.9s |            66.3s |
| Frontend ESLint (`npm run lint`)            | Reported successful                          |                         — |                — |
| Frontend TypeScript (`npx tsc --noEmit`)    | Reported successful                          |                         — |                — |
| Next.js 16.3.7 production build (Turbopack) | Successful; 13/13 static-generation entries  |                         — |                — |
| Manual verification                         | Reported successful by developer             |                         — |                — |

No warnings or errors appear in the supplied successful backend build output. The previous verified regression baseline was 41 cases; the new total is 58. The production frontend build reports successful compilation, TypeScript checking, page-data collection, static generation and optimization. It lists `/forgot-password`, `/login` and `/register`; `/reset-password` and `/confirm-email` are not yet listed. A production frontend build is not proof of production deployment or end-to-end browser integration.

The initial manual check was reported successful, without detailed HTTP responses, a Mailpit message capture or a browser trace. Do not infer individual manual steps or record secret-bearing links. Initial recovery tests used isolated PostgreSQL/Identity and a captured-mail fixture; SMTP capture was covered separately by #24.11. The initial verification above preceded the static review and corrective tests described below.

#### Corrective local verification (#24.12)

Initial static review at `3e5f27de83f922aeeb4f7c3feea23ad96903229f` confirmed the core recovery implementation, dedicated Identity reset-token provider, bounded in-process queue, rate-limit policies, global CSRF protection and frontend recovery API helpers. It identified two corrective items:

- The controller used `Retry After` rather than `Retry-After` on the normalized-email quota rejection path. The prescribed correction uses the standard hyphenated header with positive integer seconds. The original IP-quota HTTP test and direct queue-quota test did not exercise this controller branch together.
- The worker handled `OperationCanceledException` as a delivery failure and did not distinguish `EmailDeliveryException` from other processing failures. The prescribed correction treats application shutdown cancellation as normal (including cancellation while reading the channel), logs generic delivery warnings separately from unexpected processing errors, and continues after recoverable delivery failures. No email, password, reset token or message body should be logged. The corrected worker source passed final static review at `ad29287146aaba88aac4a81ad72a8fb757468026`; the new targeted tests do not independently verify shutdown logging.

The developer reports implementing these corrections and passing the following additional cases:

|   # | Test / case                                                         | Expected coverage                                                                                                                              |
| --: | ------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------- |
|  18 | `Forgot_AccountQuota_ReturnsCorrectHttpResponse` (existing address) | 429, positive `Retry-After`, `RATE_LIMITED`, no-store, normalized case and independent quota for another address                               |
|  19 | `Forgot_AccountQuota_ReturnsCorrectHttpResponse` (unknown address)  | Same HTTP quota contract for a nonexistent account                                                                                             |
|  20 | `Reset_ConcurrentRequests_OnlyOneSucceeds`                          | Exactly one 204 and one 400 for two concurrent reset submissions; only the winning password remains valid and the original password is invalid |

The account-quota HTTP tests prefill the queue directly before making HTTP requests to isolate the per-email rejection branch from the IP quota. They do not establish behavior for distinct real network clients. The concurrent reset test exercises two simultaneous submissions; it does not force overlap at a specific database write or prove all race conditions impossible.

| Corrective verification           | Result                                                                                   | Test / operation duration | Command duration |
| --------------------------------- | ---------------------------------------------------------------------------------------- | ------------------------: | ---------------: |
| Backend build                     | Successful; all five projects                                                            |                         — |             8.0s |
| Three additional regression cases | 3/3 passed; 0 failed; 0 skipped                                                          |                     13.7s |            14.2s |
| Targeted PasswordRecoveryTests    | 20/20 passed; 0 failed; 0 skipped                                                        |                     59.6s |            60.1s |
| Full backend regression           | 61/61 passed; 0 failed; 0 skipped                                                        |                     79.9s |            80.3s |
| NuGet vulnerability audit         | No vulnerable packages reported for any of the five projects against the current sources |              Restore 0.7s |             0.8s |

Audit command: `dotnet list package --vulnerable --include-transitive`. Sources reported: `https://api.nuget.org/v3/index.json` and `C:\Program Files (x86)\Microsoft SDKs\NuGetPackages\`. The output lists SocialFlow.API, SocialFlow.Application, SocialFlow.Domain, SocialFlow.Infrastructure and SocialFlow.Tests as having no vulnerable packages given the current sources. This is a point-in-time advisory check of direct and transitive packages, not proof that all dependencies or application code are vulnerability-free.

The previous 17/17 recovery and 58/58 full regression results above remain historical evidence. The latest reported totals are 20 recovery cases and 61 full regression cases (41 baseline + 20 recovery). Frontend lint, TypeScript and production build results remain the earlier successful checks; no frontend change or repeat frontend build was reported for this backend-only correction. Manual verification remains developer-reported without detailed HTTP or browser evidence.

The corrective results are developer-reported local evidence, not independently executed tests or CI results. Final static review of the corrected files and added tests passed at `ad29287146aaba88aac4a81ad72a8fb757468026` within task scope. Session revocation after reset, durable queue and Data Protection keys, distributed rate limits, timing measurements, production mail delivery and full browser integration remain deployment gates.

### 14.3 Email confirmation integration tests (#24.13)

The confirmation workflow reuses the existing Identity schema and development SMTP transport. No additional database migration, paid service or NuGet package is required by the implementation plan. Start PostgreSQL and Mailpit from `backend`:

```powershell
docker compose --profile mail up -d
docker compose --profile mail ps
```

Mailpit UI: http://localhost:8025; SMTP: 127.0.0.1:1025. Run the local API with `dotnet run --project SocialFlow.API --launch-profile http`. `SocialFlowApiFactory` uses a test-only discard email implementation by default; confirmation and recovery suites replace it with their capturing implementation. The existing dedicated EmailServiceTests still use actual SMTP with isolated Mailpit. Do not substitute the discard service into production DI.

```powershell
dotnet build --no-incremental
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --list-tests
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --filter "FullyQualifiedName~EmailConfirmationTests"
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build --filter "FullyQualifiedName~PasswordRecoveryTests"
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build
dotnet list package --vulnerable --include-transitive
```

Latest locally reported totals: 21 confirmation cases, 20 recovery cases, 82 full backend cases. Run the suites sequentially after building. From `frontend`, run `npm run lint`, `npx tsc --noEmit`, and `npm run build`.

Manual procedure: obtain `/api/v1/auth/csrf` with cookie retention, register a fresh local test account with the header, inspect Mailpit for the confirmation message, submit `userId` and `confirmationToken` from its fragment to `/api/v1/auth/confirm-email` in JSON with the same CSRF session, and expect 204. Verify updated `emailConfirmed` using login/current-user retrieval; fetch fresh CSRF after login. Resend should return a generic response without sending a new confirmation to an already-confirmed account. Never include live tokens, credentials or complete links in logs or documentation. The confirmation page is implemented in #24.16; see section 15.3 for the UI workflow.

#### Verification record (#24.13 — 2026-12-04)

The previous approved backend baseline was 61 cases. The developer reported a successful initial non-incremental build (8.1s), explicit discovery of 82 cases including 21 confirmation cases (test discovery 0.9s; command 1.2s), and the following execution history:

| Verification                                           | Passed / total | Failed | Skipped | Test duration | Command duration |
| ------------------------------------------------------ | -------------: | -----: | ------: | ------------: | ---------------: |
| Initial confirmation suite                             |          17/21 |      4 |       0 |         52.4s |            52.8s |
| After subject correction                               |          17/21 |      4 |       0 |         52.8s |            53.2s |
| Four previously failing cases after corrective changes |            4/4 |      0 |       0 |         15.0s |            15.4s |
| Final confirmation suite                               |          21/21 |      0 |       0 |         49.8s |            50.2s |
| Password recovery regression                           |          20/20 |      0 |       0 |         48.4s |            48.8s |
| Full backend regression                                |          82/82 |      0 |       0 |         77.6s |            78.0s |

**Corrective history:** The first four failures occurred in the shared email-reading helper because the subject was `Confirm your SocialFow AI Email` rather than `Confirm your SocialFlow AI email`. After correcting the subject, the same four cases failed on a missing `userId` fragment key. Static review at `64e385c9489f72a14c3cd016d446f4d3382b11f5` confirmed that the service generated `#userIf` followed by the UUID instead of `#userId=`. The required correction restores the exact fragment parameter and preserves the test contract. The same review requested strict UTF-8 decoding (`throwOnInvalidBytes: true`) and consistent `UserId` naming in the DTO, service and test helper. The developer subsequently reported all four targeted cases and the full suite passing; the exact corrected source passed final static review at `05e5b98f248cb8f0bcfef1bd115995af234c95e7`. The subject and fragment failures did not establish a token-validation defect, and the strict-decoding and naming changes were confirmed by that review.

|     # | Test / case                                                                                                 | Verified behavior by reported passing suite                                                               |
| ----: | ----------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
|     1 | `Register_QueuesConfirmationAndCanConfirm`                                                                  | 201, captured confirmation link, 204, no automatic login, recovery eligibility                            |
|     2 | `Register_DisabledEmail_StillCreatesUser`                                                                   | Account created without mail, remains unconfirmed                                                         |
|     3 | `Resend_AccountsReceiveSameResponse`                                                                        | Identical admitted responses; only eligible account receives message                                      |
|     4 | `Resend_DisabledEmail_ReturnsUnavailable`                                                                   | Generic 503                                                                                               |
|     5 | `Resend_IpQuota_ReturnsTooManyRequests`                                                                     | IP quota rejection and Retry-After                                                                        |
|   6–7 | `Resend_AccountQuota_ReturnsCorrectHttpResponse` (existing / missing address)                               | 429, positive Retry-After, RATE_LIMITED, no-store, normalization, independent address and recovery quotas |
|     8 | `Resend_DeliveryFailure_WorkerContinues`                                                                    | Later message captured after simulated failure                                                            |
|  9–12 | `Confirm_InvalidTokenOrUser_ReturnsBadRequest` (invalid / wrong-user / missing-user / password-reset-token) | Generic 400; no confirmation state change                                                                 |
|    13 | `Confirm_ExpiredToken_ReturnsBadRequest`                                                                    | Configured 24-hour lifetime checked; expiry simulated in isolated host                                    |
| 14–15 | `ConfirmationEndpoints_WithoutCsrf_AreRejected` (confirm / resend)                                          | 400                                                                                                       |
|    16 | `Confirm_IpQuota_ReturnsTooManyRequests`                                                                    | 429 after ten attempts                                                                                    |
| 17–18 | `ConfirmationEndpoints_InvalidDto_IsRejected` (missing user ID / invalid email)                             | 400                                                                                                       |
|    19 | `Confirm_ConcurrentRequests_OnlyOneSucceeds`                                                                | One 204 and one 400 in two submitted requests                                                             |
|    20 | `Reset_ConfirmationToken_IsRejected`                                                                        | Confirmation token cannot reset password                                                                  |
|    21 | `Confirm_AfterSuccessfulConfirmation_OtherLinksRejected`                                                    | Used and older links rejected after confirmation                                                          |

The tests use actual Identity and isolated PostgreSQL with captured email, not real mailbox delivery. Account-quota tests prefill the queue to isolate the controller branch; they do not simulate distinct real network clients. The concurrency test does not force simultaneous database writes or prove all races impossible. No dedicated malformed UTF-8 or worker shutdown logging assertion is claimed. Existing SMTP tests continue to cover isolated Mailpit.

**Frontend evidence:** Next.js 16.3.7 development server ready in 1372ms; ESLint and `npx tsc --noEmit` reported without errors; `npm run build` completed successfully (compilation 1892ms, TypeScript 2.8s, page-data collection 1910ms, static generation 13/13 in 768ms, optimization 32ms). The build lists `/forgot-password`, `/login` and `/register`, but not `/confirm-email` or `/reset-password`. This does not demonstrate production deployment or completed browser integration.

**Dependency audit:** `dotnet list package --vulnerable --include-transitive` reported no vulnerable packages for SocialFlow.API, SocialFlow.Application, SocialFlow.Domain, SocialFlow.Infrastructure and SocialFlow.Tests against `https://api.nuget.org/v3/index.json` and the local Microsoft SDK NuGetPackages source (restore 0.7s, command 0.8s). This is a point-in-time advisory check, not proof of absence of vulnerabilities.

**Manual check:** the developer reported success. No detailed HTTP trace, Mailpit capture or browser trace was supplied; do not infer specific manual steps or store secret-bearing URLs. All execution results above are developer-reported, not independently reproduced CI results. Final corrective static review passed at `05e5b98f248cb8f0bcfef1bd115995af234c95e7` within the task scope.

## 15. Frontend Quality Checks

From the frontend directory:

```powershell
npm run lint
npx tsc --noEmit
npm run build
```

To verify the production build, stop the development
server and run:

```powershell
npm run start
```

The backend connectivity indicator and its polling
requests must be absent in the production build.

Stop the production server before starting the
development server on the same port.

### 15.1 Frontend authentication API service tests (#24.14)

From `frontend`, use Node.js 22 or later and existing TypeScript dependencies. No additional testing framework is required. Add the package script `"test:auth": "tsc -p tsconfig.auth-tests.json && node --test tests/auth-api.test.mjs"`. The dedicated TypeScript configuration emits the authentication modules into the already ignored `build/auth-tests` directory. Do not commit emitted JavaScript.

```powershell
npm ci
npm run test:auth
npm run lint
npx tsc --noEmit
npm run build
```

The supplied unit tests use Node's test runner, per-test fetch mocks and real Fetch Response objects. They check request methods, same-origin credentials, no-store, redirect policy, exact JSON fields and success statuses, fresh CSRF tokens, 204 handling, field errors and stable codes, 400/401/403/409/429/503, malformed responses, Retry-After, network failure and cancellation. They also preserve plain-text health response compatibility. There is no live network or cookie jar in the mock suite.

The supplied implementation compiled and passed 36/36 isolated tests with Node 22.16.0 and TypeScript 5.8.3. The developer subsequently reported 36/36 project-local frontend auth tests and 82/82 backend regression tests. No backend code changes or migrations are introduced in #24.14.

For live smoke verification, run the local API and Next.js frontend, obtain CSRF via `http://localhost:3000/api/v1/auth/csrf`, retain the cookie in the same session, and verify register/login/me/logout through the rewrite. Fetch a fresh CSRF request token after login or logout. Check HTTP status and cookie behavior without recording sensitive values. The browser forms are still deferred, so UI login is not a valid test of this milestone until #24.15.

Project-local tests, lint/type-check/build and local proxy smoke testing are recorded below. Static review passed at `2e4db94ccb4455329e328a171898071147099c62` within task scope; CI and full form integration remain unconfirmed. Preserve the #24.13 results as historical evidence.

### 15.2 Login and registration form tests (#24.15)

The existing Next.js pages use the existing AuthLayout, LoginForm, RegisterForm and PasswordInput. No new dependency or backend migration is required. Add the `test:auth-forms` npm script and compile the pure helpers with `tsconfig.auth-form-tests.json` into the ignored `build/auth-form-tests` directory.

```powershell
npm run test:auth
npm run test:auth-forms
npm run lint
npx tsc --noEmit
npm run build
```

The supplied isolated helper suite compiled and passed 37/37 cases with Node 22.16.0 and TypeScript 5.8.3. Developer-reported repository-local totals: 36/36 existing API tests + 37/37 form-helper tests = 73 frontend cases, and 82/82 backend integration cases (155/155 total automated cases). From `backend`, run `dotnet build` then `dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build`.

Manual browser verification: start PostgreSQL/Mailpit, backend and Next.js; use a fresh incognito session. Verify empty/invalid fields send no auth POST; password mismatch is rejected locally; real registration returns 201 and the account-created notice; `/auth/me` before sign-in returns 401; Mailpit may capture a confirmation email but 201 is not proof of delivery. Verify duplicate registration 409, generic wrong-credential 401, successful login 200 followed by `/dashboard` and `/auth/me` 200. Use Network throttling to observe pending state and confirm one mutation for repeated clicks/Enter; exercise 429 in an isolated local session with disposable test identities, verify the countdown and no automatic retry; stop the local API to verify a safe failure and explicit retry. Confirm desktop/mobile layout and keyboard navigation. The sidebar logout, recovery forms and route protection are subsequent work; use a fresh incognito session or the existing verified logout API to reset test state. Never record passwords, tokens or cookie values.

Project-local results and developer-reported manual verification are recorded below. Static review passed within scope. No fresh dependency advisory audit, detailed manual screenshots/statuses or independent CI result is claimed.

### 15.3 Recovery and confirmation UI tests (#24.16)

Add `test:auth-recovery` to the frontend npm scripts. The test configuration compiles the pure helpers and authentication API service into the ignored `build/auth-recovery-tests` directory. No new dependency or database migration is required.

```powershell
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run lint
npx tsc --noEmit
npm run build
```

Isolated fixture verification using Node 22.16.0 and TypeScript 5.8.3: 55/55 new cases (158.725763ms final runner duration), 37/37 form-helper cases (80.614646ms) and 36/36 API cases (122.726393ms). The 14 supplied TS/TSX files passed a transpilation-only syntax check. This is not a project-wide Next.js type/lint/build result. Subsequent developer-reported repository-local results were 128/128 frontend and 82/82 backend cases (210/210 total). Run `dotnet build` and `dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build` from `backend` to confirm the existing backend suite.

Manual flow: run PostgreSQL/Mailpit, the local ASP.NET Core API and Next.js at localhost:3000. Register a disposable account, inspect the confirmation email in Mailpit, open the original link in a fresh incognito session, verify the URL is cleaned and no confirmation POST occurs before clicking Confirm email. Submit once and verify 204 and an account with EmailConfirmed=true via sign-in/current user. Use the same confirmed account on `/forgot-password`, verify 202 and read the reset email; open the original link, verify cleanup, reject invalid/mismatched passwords locally, then submit a valid new password and verify 204. Verify old password fails and new password succeeds in fresh sessions. Reopen the already-used links and verify safe 400 errors. Verify the resend form gives generic 202 for known, unknown and already-confirmed emails; exercise missing, malformed, duplicate and query-string links without real credentials, refresh after cleanup, hash changes, pending state, duplicate clicks, 429 countdown and 503/network errors. Verify a genuine expired link only after the appropriate lifetime or via a separately controlled test fixture; don't claim expiry from a malformed token. Check mobile layout and keyboard navigation. Do not record tokens, passwords, cookies, message bodies containing links or real query-string credentials.

Project-local test, lint, type-check and build results passed. The developer reported successful manual browser/Mailpit testing. Detailed manual evidence, a fresh dependency advisory audit and independent CI remain unconfirmed; see final verification below.

### 15.4 Authentication session tests (#24.17)

Apply the supplied source and integration changes against the approved #24.16 baseline. Add `test:auth-session` to package.json; TypeScript compiles the pure session controller to the ignored `build/auth-session-tests` folder.

```powershell
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run test:auth-session
npm run lint
npx tsc --noEmit
npm run build
```

Isolated verification with Node 22.16.0 and TypeScript 5.8.3: 39/39 new controller tests and 128/128 existing frontend cases passed. These tests use injected fake session APIs, controlled deferred promises and simulated notification callbacks; they do not mount React or use real BroadcastChannel/browser cookies. The supplied local frontend log records 167/167 cases; the previous backend baseline is 82/82, for a combined suite size of 249 cases. Run `dotnet build` and `dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build` from backend. Local frontend build and type-check passed; both initial lint warnings were corrected in source. Backend and manual verification were reported successful. Corrective static review passed within scope; see final verification below.

Manual checks: sign in with a local disposable account, verify actual account name, email and initials in dashboard/sidebar/topbar and read-only settings. Reload and navigate between pages, confirm `/auth/me` restores session. Open two tabs in the same browser profile and origin; sign out in one, verify the other rechecks and hides identity. Sign in again and verify cross-tab restoration; if BroadcastChannel is unavailable, focus or navigate to recheck. Try simultaneous sign-out clicks and failed logout; do not claim success on a failure. Stop the local backend and trigger revalidation; verify an error state rather than an invented user or false logout. Restart and retry. Test expired or invalidated session via controlled cookie deletion in DevTools (this simulates absence, not expiration). Verify confirm/reset success causes a recheck, without automatic sign-in. Check mobile drawer, keyboard actions and absence of persisted app credentials. Dashboard remains a demo and is not protected by this task. Do not save cookies or tokens in logs or screenshots.

### 15.5 Protected route verification (#24.18)

Apply `apply_task_24_18.py` against the approved #24.17 source. The script checks the protected page inventory before writing. No new npm or NuGet dependency or migration is required. Run all suites from `frontend`:

```powershell
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run test:auth-session
npm run test:auth-routes
npm run lint
npx tsc --noEmit
npm run build
```

Isolated fixture verification on Node 22.16.0 / TypeScript 5.8.3: API 36/36 (132.322625ms), form helpers 37/37 (90.287613ms), recovery 55/55 (128.761312ms), session controller 39/39 (158.895354ms), and route helpers 53/53 (147.60069ms); total 220/220. The fixture uses the supplied previous task source, mocked Fetch and minimal auth form types. This is not a full project build or live browser test. Expected combined automated unit/integration suite size is 302 (220 frontend + previous 82 backend cases), excluding the HTTP smoke checks. From `backend`, run `dotnet build` then `dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build`. Run fresh `dotnet list package --vulnerable --include-transitive` and `npm audit` and record actual findings, not a presumed clean audit.

Start PostgreSQL/Mailpit, ASP.NET Core API and Next.js locally. Run `npm run test:auth-smoke` from frontend. With neither `SOCIALFLOW_SMOKE_EMAIL` nor `SOCIALFLOW_SMOKE_PASSWORD`, the smoke script checks public routes, anonymous protected routes, a malicious query and a fake ticket (20 checks), not valid authentication. Provide both variables with a disposable local test account for the full 45-check HTTP sequence (login, me, all protected routes, logout, me, all denied after logout). Do not commit the values, use an account with real data or run against production. The script is restricted to localhost/127.0.0.1 HTTP. HTTP smoke does not execute React or browser scripts; actual browser verification is separate. No live smoke result is claimed yet.

Manual: visit all ten protected routes in a fresh guest browser; verify sign-in redirects and no workspace UI. Sign in, reload each route, check identity and profile. Try fake/missing cookies, a malformed `next`/`returnUrl` (login destination remains fixed), Back after logout, direct access after logout, client-side navigation, cross-tab logout/login with the same and different accounts, backend interruption with a previously authenticated cookie and recovery, mobile/keyboard behavior, no stored credentials, and Mailpit recovery/confirmation regression. Deleting a cookie is a missing-cookie test, not a genuine expiry test; use an expired ticket or controlled time fixture to separately verify actual expiry. Test a production build (`npm run start`) as well as dev; do not assume successful static checks prove server protection. All ten protected routes should be dynamic in the build report. Preserve only redacted screenshots/status logs. Integrated static source review has since passed within scope; full live checks and final merge approval remain pending.

## 16. Frontend Integration Testing

Use Chrome DevTools to verify:

- API requests use localhost:3000.
- Successful liveness requests return 200.
- BackendStatus displays Connected.
- Stopping ASP.NET Core changes the state to Offline.
- Restarting ASP.NET Core restores Connected.
- HTTP errors are handled without crashing React.
- No direct browser requests use backend ports.
- No unexpected CORS or hydration errors occur.

## 17. Dependency Security

Audit backend dependencies:

```powershell
dotnet package list --project SocialFlow.slnx --vulnerable --include-transitive
```

Trace vulnerable transitive packages using:

```powershell
dotnet nuget why PROJECT_FILE PACKAGE_NAME
```

Update affected dependencies and rerun the tests.

Do not suppress security warnings merely to obtain
a clean build.

Latest #24.13 local NuGet advisory check: no vulnerable direct or transitive packages reported for all five projects against the configured sources; see §14.3 for recorded evidence and limits.

## 18. Troubleshooting

| Problem                            | Recommended action                                                           |
| ---------------------------------- | ---------------------------------------------------------------------------- |
| PostgreSQL port conflict           | Check the host port and connection string                                    |
| Authentication failed (28P01)      | Verify existing database credentials                                         |
| Missing DefaultConnection          | Configure API User Secrets                                                   |
| ECONNREFUSED                       | Check backend availability and BACKEND_ORIGIN                                |
| Unexpected HTTPS redirect          | Use the Development HTTP launch profile                                      |
| Readiness returns 503              | Verify PostgreSQL connectivity                                               |
| Testcontainers cannot connect      | Start Docker Desktop                                                         |
| NuGet security warnings            | Identify and update affected dependencies                                    |
| Mailpit SMTP unavailable           | Start the `mail` profile and verify port 1025                                |
| Email options validation fails     | Check environment, enabled flag and local SMTP settings                      |
| Missing `SocialFlow.API.deps.json` | Stop competing build/test processes; clean, restore and rebuild sequentially |

Existing PostgreSQL volumes retain initialized
credentials. Changing `.env` alone does not change
an existing database user's password.

## 19. Security Notes

- Never commit credentials or secrets.
- Keep actual environment files out of Git.
- Use HTTPS for production traffic.
- Configure trusted reverse proxy settings.
- Protect internal operational endpoints.
- Prevent sensitive data from entering application logs.
- Do not expose test-only endpoints publicly.

## 20. Historical Scope — Task 24

> This section retains the Task 24 implementation timeline. Use the current development verification section above and [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md) for current workspace status.

The backend foundation is implemented.

Registration, login, current-user, logout, password recovery, email confirmation and resend APIs are implemented locally. #24.10 passed static review at `ba724a5`; #24.11 at `823dd7a`; #24.12 passed at `ad29287146aaba88aac4a81ad72a8fb757468026`. #24.13 local evidence records 21/21 confirmation, 20/20 recovery and 82/82 backend tests, plus frontend checks and a NuGet audit with no reported vulnerable packages. Final corrective static review passed at `05e5b98f248cb8f0bcfef1bd115995af234c95e7` within the task scope. Production mail delivery, complete frontend authentication, workspace persistence, platform OAuth, publishing jobs, media storage and real analytics remain planned.

#24.14 adds the reviewed browser-oriented frontend authentication API service (`2e4db94ccb4455329e328a171898071147099c62`), with 36/36 frontend tests, 82/82 backend regression cases and a successful local proxy smoke test reported. Real form wiring, AuthContext and route protection remain planned.

#24.15 integrates real login/register forms, passed static review at `0f68d55d839bf3b01aca96b35089bf0496a11553` within scope, and has developer-reported 155/155 automated cases and successful manual verification. Recovery forms, AuthContext and route protection remain planned.

#24.16 integrates recovery and confirmation browser forms and passed static review at `9c4518ecf512962ba056710190a2eed612a76565` within scope. Developer-reported project-local verification passed 210/210 automated cases and manual browser/Mailpit testing.

#24.17 integrates client session management; local frontend tests and build passed, backend and manual checks were reported successful, and corrective static review passed within scope. #24.18 implements route guards and passed integrated static source review; isolated tests passed, project-local regression and live checks remain pending.

The existing frontend business modules still use
mock data until their backend integrations are implemented.

<!-- task-24.12-documentation-update -->

<!-- task-24.12-corrective-verification -->

<!-- task-24.13-verification -->

<!-- task-24.14-auth-api-service -->

### Final verification record (#24.14 — 2026-12-04)

The implementation and test source at `2e4db94ccb4455329e328a171898071147099c62` passed static review within the task scope. No backend source files or dependency manifests for backend packages were changed. The earlier isolated 36/36 result (Node 22.16.0, TypeScript 5.8.3) is historical evidence, not a statement of the developer's local tool versions.

| Project-local verification                         | Result                                             |                   Duration |
| -------------------------------------------------- | -------------------------------------------------- | -------------------------: |
| `npm run test:auth`                                | 36/36 passed; 0 failed, cancelled, skipped or todo |   132.8412ms (test runner) |
| `npm run lint`                                     | No errors reported                                 |               Not supplied |
| `npx tsc --noEmit`                                 | No errors reported                                 |               Not supplied |
| Next.js 16.3.7 production build — compilation      | Successful                                         |                     1452ms |
| Build TypeScript checking                          | Successful                                         |                       2.6s |
| Page-data collection                               | Successful                                         |                       2.4s |
| Static generation                                  | 13/13                                              |                      692ms |
| Page optimization                                  | Successful                                         |                       22ms |
| Full backend regression (`dotnet test --no-build`) | 82/82 passed; 0 failed or skipped                  | 78.7s tests; 79.6s command |

Total automated cases: 118/118 across two separate suites (36 frontend + 82 backend). The manual smoke-test observations below are not included in this count. No fresh dependency advisory audit was supplied for #24.14; the earlier #24.13 backend audit remains historical evidence only.

Browser/Next.js rewrite smoke test (supplied console screenshot, local origin `http://localhost:3000`):

| Operation                 | Expected | Observed |
| ------------------------- | -------: | -------: |
| Register                  |      201 |      201 |
| Current user before login |      401 |      401 |
| Login                     |      200 |      200 |
| Current user after login  |      200 |      200 |
| Logout                    |      204 |      204 |
| Current user after logout |      401 |      401 |

The two 401 console entries are expected. These observations support the local browser/proxy cookie-session lifecycle and the CSRF-protected POST sequence. The manual console script uses fetch directly, not the exported auth service or UI forms. The mock-based frontend suite verifies the service contract but does not establish real-browser integration of the forms. Full cookie-attribute inspection, concurrent first-time CSRF acquisition and overlapping identity changes, user-facing cooldowns, production topology and server-side route protection are not established by this evidence. Abort cancels the client operation, not necessarily a committed server-side mutation. No automatic mutation retry is introduced.

The local execution logs were developer-supplied. The reviewed commit had no returned combined statuses or workflow runs; independent CI execution is not confirmed. Static approval is limited to #24.14, not production security readiness. Continue to avoid logging sensitive request bodies and raw server diagnostic data; render validated field errors as text, and use HTTP status and stable codes for decisions.

<!-- task-24.14-final-verification -->

<!-- task-24.15-login-register-forms -->

### Final verification record (#24.15 — 2026-12-04)

Static review of the implementation at `0f68d55d839bf3b01aca96b35089bf0496a11553` found no blocking code issues within the task scope. Existing AuthLayout, input components, password visibility controls, headings and primary button style are retained in source; exact visual equivalence was not independently inspected. The original implementation commit includes the temporary documentation updater rather than updated Markdown files; this documentation update records the actual results.

| Project-local verification                    | Result                                             |                   Duration |
| --------------------------------------------- | -------------------------------------------------- | -------------------------: |
| `npm run test:auth`                           | 36/36 passed; 0 failed, cancelled, skipped or todo |                 128.6443ms |
| `npm run test:auth-forms`                     | 37/37 passed; 0 failed, cancelled, skipped or todo |                 104.1258ms |
| `npm run lint`                                | No errors reported                                 |               Not supplied |
| `npx tsc --noEmit`                            | No errors reported                                 |               Not supplied |
| Next.js 16.3.7 production build — compilation | Successful                                         |                     1331ms |
| Build TypeScript checking                     | Successful                                         |                       2.3s |
| Page-data collection                          | Successful                                         |                       2.2s |
| Static generation                             | 13/13                                              |                      746ms |
| Page optimization                             | Successful                                         |                       23ms |
| Full backend regression                       | 82/82 passed; 0 failed or skipped                  | 74.6s tests; 75.0s command |

Total: 155/155 automated cases across three suites (73 frontend, 82 backend). The earlier isolated 37-case result remains historical evidence; it does not establish the developer's local tool versions. The frontend helper tests exercise pure validation, fixed error mapping, cooldown calculation, and the synchronous submission gate, not mounted React components. No new dependency or backend source changes were introduced by the reviewed commit. No fresh dependency advisory audit was supplied.

**Manual verification:** The developer reported the entire manual checklist successful, including the intended registration and login flows, invalid input, errors, rate limiting, duplicate submission, and layout checks. No individual screenshots, network traces, status logs or per-case timings were supplied for this milestone. Treat the checklist as developer-reported, not independently observed. Do not infer individual HTTP responses or email delivery evidence. The earlier #24.14 direct-fetch smoke test is separate historical evidence.

**Remaining constraints:** The local cooldown is per mounted form, not server enforcement; navigation, reloads and other tabs may bypass it. A successful register response does not guarantee delivery or create a login session. Existing demo links and unprotected dashboard navigation remain until #24.18. Cancellation cannot undo committed server mutations. Mounted React component tests, overlapping first-time CSRF requests and cross-tab identity transitions remain unverified. The explicit duplicate-email response remains an enumeration risk. The reviewed implementation commit returned no combined status entries or workflow runs; independent CI is unconfirmed. Approval is limited to #24.15, not production readiness.

<!-- task-24.15-final-verification -->

<!-- task-24.16-recovery-ui -->

### Final verification record (#24.16 — 2026-12-04)

Static source review of the implementation at `9c4518ecf512962ba056710190a2eed612a76565` found no blocking issues within the reviewed scope. The previous approved documentation baseline is `37074ecb25185003ca834c27dfd01acb89effa37`. The commit introduces browser recovery/confirmation routes, shared components, the recovery-link hook, fragment validation, safe error mapping and tests. The reset and confirmation pages declare `no-referrer` and noindex/nofollow metadata. No backend source or new dependency changes were introduced by this commit. Exact visual equivalence and full browser lifecycle behavior were not independently inspected.

| Project-local verification            | Result                                             |                   Duration |
| ------------------------------------- | -------------------------------------------------- | -------------------------: |
| `npm run test:auth`                   | 36/36 passed; 0 failed, cancelled, skipped or todo |                 147.6986ms |
| `npm run test:auth-forms`             | 37/37 passed; 0 failed, cancelled, skipped or todo |                 105.3533ms |
| `npm run test:auth-recovery`          | 55/55 passed; 0 failed, cancelled, skipped or todo |                 151.6235ms |
| `npm run lint`                        | No errors reported                                 |               Not supplied |
| `npx tsc --noEmit`                    | No errors reported                                 |               Not supplied |
| Next.js 16.3.7 production compilation | Successful                                         |                       2.6s |
| Build TypeScript checking             | Successful                                         |                       4.1s |
| Page-data collection                  | Successful                                         |                     1666ms |
| Static generation                     | 16/16                                              |                      930ms |
| Page optimization                     | Successful                                         |                       15ms |
| Full backend regression               | 82/82 passed; 0 failed or skipped                  | 74.4s tests; 74.9s command |

Total: 210/210 automated cases across four suites (128 frontend, 82 backend). The 55 new cases cover 30 fragment parser cases, 8 URL cleanup cases, 11 validation/error mapping cases and 6 API workflow/submission guard cases. These frontend tests exercise pure helpers, simulated location/history and mocked Fetch, not mounted React components or actual browser navigation. The isolated fixture results remain historical evidence, not a statement of the developer's local tool versions. The production build lists `/forgot-password`, `/reset-password`, `/confirm-email` and `/resend-confirmation` as static routes; no live HTTP behavior is established by the build alone.

**Manual verification:** The developer reported that the entire manual browser/Mailpit checklist passed, covering account confirmation, password recovery, resending, URL cleanup, explicit submission, invalid or reused links, password validation, cooldowns and UI behavior. No individual mail captures, HTTP traces, screenshots or per-case timings were supplied in this milestone; do not infer independent evidence of delivery, individual status codes, expiration testing, cookie revocation or exact visual equivalence. Genuine expiration requires a timed or controlled fixture; malformed-token rejection is not expiration evidence.

**Security boundaries:** Fragment cleanup removes the current address-bar values but cannot guarantee erasure from browser history/restoration, extensions, memory, copied links or developer tools. Query-string credentials are rejected and cleaned, but may already have been transmitted to the server/proxy. Token shape validation is not cryptographic validation; Identity is authoritative for validity, purpose, expiry and replay. Explicit confirmation is not a complete defense against account pre-hijacking. A 202 response is a generic queue acknowledgment, not proof of existence or email delivery. No automatic sign-in is introduced on password reset or email confirmation. The local cooldown and submission gate are per mounted form, not cross-tab or server-side enforcement; cancellation cannot undo committed mutations. Mounted React lifecycle tests, overlapping identity changes, immediate global session revocation, production mail, protected routes and production hardening remain outside this milestone. The reviewed commit returned no combined status entries or workflow runs; independent CI remains unconfirmed. No fresh dependency advisory audit was supplied.

<!-- task-24.16-final-verification -->

<!-- task-24.17-session-management -->

## Task #24.17 — Final verification (2026-12-04)

Implementation commit `7d64700b6bac74ea5a0519f89d4873f8c9f6499d` initially omitted seven integration files. Corrective commit `956bda33332f19c5b819d21c1bc189f3175d7d46` supplies the root AuthProvider mount, dashboard header, SettingsPage integration, reset/confirmation session-change callbacks, npm test script and AuthLayout label. It removes the unused dashboard `user` and sidebar `LogOut` imports. Corrective static review confirms these integrations are present. No backend implementation change or new dependency is required.

| Developer-local verification | Result                                                   | Recorded duration             |
| ---------------------------- | -------------------------------------------------------- | ----------------------------- |
| Auth API                     | 36/36                                                    | 157.963 ms                    |
| Auth form helpers            | 37/37                                                    | 102.6518 ms                   |
| Auth recovery                | 55/55                                                    | 144.4944 ms                   |
| Auth session controller      | 39/39                                                    | 175.4994 ms                   |
| Frontend total               | 167/167; no failures, cancellations or skips             | Not separately measured       |
| ESLint, initial run          | 0 errors, 2 warnings                                     | Not supplied                  |
| ESLint, corrective follow-up | Both unused imports removed; developer reports checks OK | Fresh transcript not supplied |
| TypeScript                   | Successful                                               | Not supplied                  |
| Next.js 16.3.7 compilation   | Successful                                               | 3.5 s                         |
| Build TypeScript phase       | Successful                                               | 4.3 s                         |
| Page data collection         | Successful                                               | 2.1 s                         |
| Static generation            | 16/16                                                    | 732 ms                        |
| Page optimization            | Successful                                               | 24 ms                         |
| Backend regression           | Developer reports OK; previous baseline 82/82            | Fresh log not supplied        |
| Manual browser checks        | Developer reports OK                                     | No per-case evidence supplied |

The combined suite contains 249 cases (167 frontend and 82 backend baseline); this is not a newly supplied detailed 249/249 run. The 39 session tests exercise injected APIs and simulated notification callbacks, not mounted React or real browser tabs. Independent CI is unconfirmed (no combined status entries or workflow runs were returned). No fresh dependency audit or independent visual verification was supplied.

**Security boundaries:** AuthContext is a client-side UX mechanism, not authorization. Current-user API and backend cookie validation remain authoritative. BroadcastChannel carries only an invalidation string; tabs revalidate. Event-driven refresh avoids periodic sliding-cookie renewal but idle tabs may remain stale until revalidation. Login/logout are serialized within a provider, not across tabs. Cancellation and timeouts cannot undo server mutations or guarantee that old HTTP responses cannot affect cookies. Reset/confirmation triggers revalidation rather than automatic sign-in or immediate global revocation. Absolute session lifetime, production deployment, real workspace authorization and route protection remain outside this milestone. Demo business data is retained; profile identity is real and read-only. Route protection and final authentication testing remain #24.18.

<!-- task-24.17-final-verification -->

<!-- task-24.18-protected-routes -->

### Final verification record (#24.18 — 2026-12-04)

**Reviewed revision:** `7df909bf495d4e59be64d793a5e5cd15ab93afb1` (`feature/authentication`). The branch was 34 commits ahead and 0 behind `main` at review time. Integrated static review is accepted within the local development scope. The developer declared Task #24 complete; that declaration does not independently establish individual test outcomes.

| Automated suite                  | Cases | Latest available evidence                                                                                                         |
| -------------------------------- | ----: | --------------------------------------------------------------------------------------------------------------------------------- |
| Frontend auth API                |    36 | 36/36 in isolated #24.18 fixture                                                                                                  |
| Frontend auth form helpers       |    37 | 37/37 in isolated #24.18 fixture                                                                                                  |
| Frontend recovery helpers        |    55 | 55/55 in isolated #24.18 fixture                                                                                                  |
| Frontend session controller      |    39 | 39/39 in isolated #24.18 fixture                                                                                                  |
| Frontend protected-route helpers |    53 | 53/53 in isolated #24.18 fixture                                                                                                  |
| Backend regression               |    82 | Last detailed developer-local baseline: 82/82 in #24.16; subsequent #24.17 checks reported OK without a fresh detailed transcript |
| Combined expected suite          |   302 | 220 frontend + 82 backend; **not a fresh 302/302 execution result**                                                               |

The isolated frontend fixture used Node 22.16.0 and TypeScript 5.8.3 with supplied source and mocked Fetch. It does not establish the developer's installed tool versions, integrated build success or real browser behavior. Historical verification remains in the preceding records.

| Final gate for the reviewed revision                 | Recorded result                                   |
| ---------------------------------------------------- | ------------------------------------------------- |
| Project-local five frontend test scripts             | Pending — fresh output not supplied               |
| Backend build and full regression                    | Pending — fresh output not supplied               |
| ESLint / TypeScript / Next.js production build       | Pending — fresh output not supplied               |
| Live HTTP smoke (guest 20 / full 45 expected checks) | Pending — no execution result supplied            |
| Manual browser and Mailpit regression                | Pending — no #24.18 per-check outcome supplied    |
| Dependency advisory audit                            | Pending — no fresh audit supplied                 |
| Independent CI                                       | No GitHub check runs returned for reviewed commit |

**Decision:** Static code review approved for local development; final merge remains conditional on successful local verification and recording its evidence. No production security certification, full browser sign-off or successful deployment is claimed. Task #25 may use the authentication implementation as its development baseline, but do not merge Task #24 before satisfying the final local gate. Record actual counts, failures, skips, warnings, execution date and tested commit; do not replace pending results with assumed passes.

### Historical Task 24.18 local verification procedure

Run from the repository root using separate PowerShell terminals. Start Docker Desktop, configure the local database and email settings according to the earlier setup sections, and apply the existing migrations before starting the application. Do not use a real user account or production credentials.

Backend verification:

```powershell
Set-Location backend
dotnet restore SocialFlow.slnx
dotnet build SocialFlow.slnx
dotnet test .\SocialFlow.Tests\SocialFlow.Tests.csproj --no-build
dotnet list package --vulnerable --include-transitive
```

Frontend verification (from the repository root):

```powershell
Set-Location frontend
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run test:auth-session
npm run test:auth-routes
npm run lint
npx tsc --noEmit
npm run build
npm audit
```

For live checks, start PostgreSQL and Mailpit (`docker compose --profile mail up -d` from `backend`), run the API with `dotnet run --project SocialFlow.API --launch-profile http`, and start Next.js in a separate terminal (`npm run dev` from `frontend`). The local frontend origin is `http://localhost:3000`; the configured backend development origin is `http://127.0.0.1:5233`.

From `frontend`, run `npm run test:auth-smoke` with no smoke credential variables for the guest-only sequence (20 expected checks). For the full sequence, set both `SOCIALFLOW_SMOKE_EMAIL` and `SOCIALFLOW_SMOKE_PASSWORD` in the current terminal using a disposable local test account, then run the same script (45 expected checks). Clear both variables immediately afterward. Do not store the values in repository files or documentation. The script targets local HTTP only. It does not exercise React rendering or browser behavior.

```powershell
# Full smoke: supply a disposable account interactively.
$env:SOCIALFLOW_SMOKE_EMAIL = Read-Host 'Disposable test email'
$secret = Read-Host 'Disposable test password' -AsSecureString
$env:SOCIALFLOW_SMOKE_PASSWORD = [System.Net.NetworkCredential]::new('', $secret).Password
try {
    npm run test:auth-smoke
    if ($LASTEXITCODE -ne 0) { throw 'HTTP smoke test failed' }
} finally {
    Remove-Item Env:SOCIALFLOW_SMOKE_EMAIL -ErrorAction SilentlyContinue
    Remove-Item Env:SOCIALFLOW_SMOKE_PASSWORD -ErrorAction SilentlyContinue
    Remove-Variable secret -ErrorAction SilentlyContinue
}
```

Manual checklist (record actual results for #24.18): guest access to all ten protected routes; valid login and direct access/reload; current user identity; logout and browser Back; missing/fake/expired tickets (distinguish actual expiry from cookie removal); fixed login redirects; cross-tab account changes; backend outage and recovery; mobile/keyboard behavior; no persisted credentials in browser storage; Mailpit recovery/confirmation regression. Repeat key checks with `npm run start` after building, using the local development API. Do not treat local production frontend build as a production deployment test.

<!-- task-24.18-final-verification -->

## Workspace Foundation Migration — Task 25.01.03

The AddWorkspaceFoundation migration introduces
the Workspaces and WorkspaceMembers tables.

From the backend directory, start PostgreSQL:

```powershell
docker compose up -d db
```

Back up the development database and review the
migration before applying it.

```powershell
dotnet ef database update --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

Verify migration consistency:

```powershell
dotnet ef migrations has-pending-model-changes --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
```

Run workspace tests:

```powershell
dotnet test SocialFlow.Tests --filter "FullyQualifiedName~Workspace"
```

Existing Identity data must be preserved.
Never remove persistent PostgreSQL volumes
to resolve migration problems.

## Workspace Context Setup — Task 25.03

Status: Planned.

### Infrastructure

The workspace context feature shall use the existing:

- ASP.NET Core application.
- Entity Framework Core infrastructure.
- PostgreSQL database.
- ASP.NET Core Identity authentication.
- Antiforgery configuration.
- Docker development environment.
- xUnit and Testcontainers testing infrastructure.

### Future Setup Changes

Implementation will require:

- Authentication session persistence.
- Workspace context persistence.
- Entity Framework Core configurations.
- Database migration.
- Dependency injection registration.
- Session lifecycle integration.
- Integration and security tests.

### Configuration

Session expiration settings must be coordinated with the
existing authentication policy.

No new session lifetime value is approved by Task 25.03.01.

No additional paid service or Redis dependency is required.

### Current Task

Task 25.03.01 is documentation-only.

No new packages, environment variables, migrations or
runtime configuration changes are required.
