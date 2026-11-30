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

Authentication endpoints, workspace persistence,
platform OAuth, publishing jobs, media storage,
and real analytics are planned for future tasks.

The existing frontend business modules still use
mock data until their backend integrations are implemented.
