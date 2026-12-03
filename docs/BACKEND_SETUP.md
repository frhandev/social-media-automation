# SocialFlow AI — Backend Setup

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

While Task 23 is under development, use:

```powershell
git switch feature/backend-foundation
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

| Configuration | Development value | Notes |
| --- | --- | --- |
| `Email:Enabled` | `true` | Base configuration defaults to `false` |
| `Email:Host` | `127.0.0.1` | Enabled local SMTP allows `127.0.0.1` or `localhost` only |
| `Email:Port` | `1025` | Validated range 1–65535 |
| `Email:FromName` | `SocialFlow AI` | Nonblank when enabled |
| `Email:FromAddress` | `no-reply@socialflow.test` | Parsed mailbox when enabled |
| `Email:TimeoutSeconds` | `10` | Validated range 1–60 seconds |

The local implementation uses unauthenticated SMTP with `SecureSocketOptions.None`. Enabling it outside Development is rejected by the options validator. Do not use it in Production, including by overriding the environment to Development. A disabled service throws `EmailDeliveryException` if called rather than reporting successful delivery. To disable mail locally, set `Email__Enabled=false` in the process environment or use a local configuration override.

A new SMTP client and plain-text MIME message are created per send. No mail-sending HTTP endpoint, mail credentials, email templates, token-generation workflow or account-recovery API is introduced by this task. The service is not yet invoked by registration, recovery or confirmation flows. SMTP acceptance is not proof of delivery to a real mailbox.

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

| Service            | Address                |
| ------------------ | ---------------------- |
| Next.js            | http://localhost:3000  |
| ASP.NET Core HTTP  | http://127.0.0.1:5233  |
| ASP.NET Core HTTPS | https://localhost:7287 |
| PostgreSQL         | 127.0.0.1:5433         |
| Mailpit SMTP (optional) | 127.0.0.1:1025 |
| Mailpit UI/API (optional) | http://localhost:8025 |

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

| Run | Passed / total | Failed | Skipped | Test duration | Command duration |
| --- | ---: | ---: | ---: | ---: | ---: |
| Initial email integration tests | 5/6 | 1 | 0 | 4.8s | 5.1s |
| Email integration tests after fix | 6/6 | 0 | 0 | 3.9s | 4.2s |
| Full backend regression after fix | 40/40 | 0 | 0 | 62.1s | 62.5s |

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

| Run | Passed / total | Failed | Skipped | Test duration | Command duration |
| --- | ---: | ---: | ---: | ---: | ---: |
| In-flight caller cancellation test | 1/1 | 0 | 0 | 1.4s | 1.8s |
| Email integration tests before readiness correction | 7/7 | 0 | 0 | 4.6s | 4.9s |
| Full regression before readiness correction | 40/41 | 1 | 0 | 58.8s | 59.2s |
| Email integration tests after readiness correction | 7/7 | 0 | 0 | 5.8s | 6.2s |
| Full regression after readiness correction, run 1 | 41/41 | 0 | 0 | 52.3s | 52.6s |
| Full regression after readiness correction, run 2 | 41/41 | 0 | 0 | 54.1s | 54.5s |

The failed regression case was `Email_SendAsync_DeliversMessageToMailpit`. The generic `EmailDeliveryException` at `SmtpEmailService.cs:86` concealed the original transport exception; its exact cause remains unknown. The developer applied the recommended `UntilContainerIsHealthy()` wait condition in addition to external TCP readiness checks on the isolated Mailpit Testcontainer. Subsequent targeted tests and two consecutive complete regression runs passed. These results support local acceptance but do not prove the original root cause or eliminate all future intermittent failures. No automatic SMTP retry is introduced by this correction.

Local verification is complete. The above results are developer-reported, not independently executed CI results. The final readiness change and documentation still require GitHub review. Real mailbox delivery, production SMTP/TLS configuration, recovery and confirmation endpoints, and the associated token and abuse controls remain outside this milestone.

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

## 18. Troubleshooting

| Problem                       | Recommended action                            |
| ----------------------------- | --------------------------------------------- |
| PostgreSQL port conflict      | Check the host port and connection string     |
| Authentication failed (28P01) | Verify existing database credentials          |
| Missing DefaultConnection     | Configure API User Secrets                    |
| ECONNREFUSED                  | Check backend availability and BACKEND_ORIGIN |
| Unexpected HTTPS redirect     | Use the Development HTTP launch profile       |
| Readiness returns 503         | Verify PostgreSQL connectivity                |
| Testcontainers cannot connect | Start Docker Desktop                          |
| NuGet security warnings       | Identify and update affected dependencies     |
| Mailpit SMTP unavailable      | Start the `mail` profile and verify port 1025 |
| Email options validation fails | Check environment, enabled flag and local SMTP settings |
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

## 20. Current Scope

The backend foundation is implemented.

Registration, login, current-user and logout APIs, cookie authentication, CSRF and login/register rate limiting are implemented. #24.10 passed final static review at `ba724a5`. #24.11 introduces local email transport; the cancellation correction and local verification are complete, with final GitHub review of the readiness correction and documentation pending. Password recovery, email confirmation, real mail delivery, complete frontend authentication, workspace persistence, platform OAuth, publishing jobs, media storage and real analytics remain planned.

The existing frontend business modules still use
mock data until their backend integrations are implemented.
