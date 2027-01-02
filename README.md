# SocialFlow AI

## AI-Assisted Multi-Platform Social Media Content Management and Automation System

A Computer Engineering graduation project designed to manage,
schedule, publish and analyze social media content across
multiple platforms with AI-assisted content generation.

## Project Status

**Phase 2 — Backend Development & Frontend Integration**

The application currently provides authentication,
workspace management, media management, workspace-scoped
post management and YouTube OAuth channel connections.

Task 26 was merged through
[PR #23](https://github.com/frhandev/social-media-automation/pull/23).

Task 27 was merged through
[PR #24](https://github.com/frhandev/social-media-automation/pull/24).

Task 28 implements YouTube authorization, protected
credential persistence, token refresh and connected
channel presentation.

See [YouTube OAuth Integration](docs/YOUTUBE_OAUTH.md)
for setup, security controls and verification evidence.

| Capability                               | Status       |
| ---------------------------------------- | ------------ |
| Authentication and session management    | Implemented  |
| Password recovery and email confirmation | Implemented  |
| Workspace creation and membership        | Implemented  |
| Workspace listing and selection          | Implemented  |
| Workspace settings                       | Implemented  |
| Media library                            | Implemented  |
| Post listing and details                 | Implemented  |
| Draft creation                           | Implemented  |
| Draft editing and deletion               | Implemented  |
| Multi-platform draft content             | Implemented  |
| YouTube OAuth                            | Implemented  |
| Post scheduling                          | Planned      |
| Social account management                | Partial      |
| Automated publishing                     | Planned      |
| Calendar integration                     | UI prototype |
| Analytics                                | UI prototype |
| Dashboard                                | UI prototype |
| AI-assisted content generation           | Planned      |

The first planned live publishing integration is YouTube.

No live social platform publishing integration is claimed
at this milestone.

## Implemented Features

### Authentication

- User registration and login.
- Cookie-based authentication.
- Session validation and logout.
- Password recovery.
- Email confirmation.
- CSRF protection.
- Authentication rate limiting.

### Workspace Management

- Workspace creation and onboarding.
- Membership-scoped workspace listing.
- Workspace pagination.
- Session-bound workspace selection.
- Workspace context restoration.
- Workspace switching.
- Owner-only workspace settings.
- Optimistic concurrency protection.
- Workspace-scoped frontend state isolation.

### Media Management

- Workspace-scoped media library.
- Image and video uploads.
- Private filesystem storage.
- PostgreSQL media metadata.
- Search, filtering and pagination.
- Authenticated media previews.
- Owner-only uploads and deletion.
- Protection against deletion of referenced media.

See [Media Implementation](docs/MEDIA_IMPLEMENTATION.md).

### Post Management

- Workspace-scoped post listing and details.
- Search, filtering and pagination.
- Draft creation, editing and deletion.
- Shared five-step post wizard.
- Optional media attachments.
- YouTube, TikTok and Instagram content fields.
- Independent platform content.
- Owner-only draft mutations.
- Explicit deletion confirmation.
- Optimistic concurrency protection.
- Media preservation after post deletion.
- Backend-enforced tenant isolation.

See [Post Management](docs/POST_MANAGEMENT.md).

### YouTube OAuth

- Workspace owner authorization.
- Confirmed email enforcement.
- Google authorization code flow with PKCE.
- Single-use OAuth state.
- YouTube channel identity retrieval.
- Protected access and refresh token storage.
- Automatic access token refresh.
- Refresh token rotation support.
- Connection and reconnection UI.
- Workspace-scoped account listing.
- Dashboard channel integration.

YouTube OAuth prepares credentials for future publishing.

Video publishing, scheduling, disconnect and provider
revocation remain outside the current milestone.

## Technology Stack

| Layer                | Technologies                                 |
| -------------------- | -------------------------------------------- |
| Frontend             | Next.js 16.5.1, React 19.2.8, TypeScript     |
| Styling              | Tailwind CSS v4, shadcn/ui, Lucide           |
| Backend              | ASP.NET Core Web API, .NET 10, C#            |
| Persistence          | Entity Framework Core 10, PostgreSQL 18      |
| Identity             | ASP.NET Core Identity, cookie authentication |
| Security             | Antiforgery, authorization, tenant isolation |
| Local infrastructure | Docker Compose, PostgreSQL, Mailpit          |
| Media storage        | Private local filesystem                     |
| Backend testing      | xUnit, WebApplicationFactory, Testcontainers |
| Frontend testing     | Node.js Test Runner, Playwright Chromium     |

The shadcn CLI and Playwright test runner are
development dependencies.

Background job processing, AI provider integration
and automated publishing remain planned capabilities.

## System Architecture

```mermaid
flowchart TD
    Browser[Browser / React] --> Next[Next.js App Router]
    Next -->|Same-origin API requests| API[ASP.NET Core API]
    API --> App[Application contracts and DTOs]
    API --> Infra[Infrastructure services]
    App --> Domain[Domain entities and rules]
    Infra --> App
    Infra --> Domain
    Infra --> DB[(PostgreSQL)]
    Infra --> Storage[Private media storage]
    Infra --> Mail[SMTP / Local Mailpit]
```

The backend is authoritative for authentication,
authorization, validation and persistence.

Workspace-scoped resources are protected by
session, membership and active workspace validation.

Database relationships provide additional
tenant consistency guarantees.

Frontend permission checks improve the user
experience but do not replace backend authorization.

## Repository Structure

```text
social-media-automation/
├── backend/
│   ├── SocialFlow.API/
│   ├── SocialFlow.Application/
│   ├── SocialFlow.Domain/
│   ├── SocialFlow.Infrastructure/
│   ├── SocialFlow.Tests/
│   ├── SocialFlow.slnx
│   └── compose.yml
├── frontend/
│   ├── src/
│   ├── tests/
│   └── scripts/
├── docs/
└── README.md
```

## Getting Started

### Prerequisites

- .NET 10 SDK.
- EF Core CLI 10.x.
- Node.js 22 or 24 LTS.
- npm.
- Docker Desktop.
- Git.

Follow [Backend Setup](docs/BACKEND_SETUP.md)
to configure PostgreSQL, User Secrets, SMTP
and the frontend environment.

Never commit credentials or overwrite
existing environment files.

### Start Backend

From the backend directory:

```powershell
docker compose --profile mail up -d

dotnet restore SocialFlow.slnx

dotnet ef database update `
    --project SocialFlow.Infrastructure `
    --startup-project SocialFlow.API `
    --context ApplicationDbContext

dotnet run --project SocialFlow.API --launch-profile http
```

### Start Frontend

From the frontend directory:

```powershell
npm ci

npm run dev
```

### Local Services

| Service    | Address               |
| ---------- | --------------------- |
| Frontend   | http://localhost:3000 |
| Backend    | http://localhost:5233 |
| Mailpit    | http://localhost:8025 |
| PostgreSQL | localhost:5433        |

Verify the application health:

```powershell
curl.exe -i http://localhost:3000/api/v1/health/live
```

## Testing and Verification

### YouTube OAuth Verification

The YouTube integration includes configuration tests,
PostgreSQL persistence tests, simulated OAuth integration
tests, token lifecycle tests, authorization security tests
and controlled Playwright browser scenarios.

See [YouTube OAuth verification](docs/YOUTUBE_OAUTH.md)
for execution instructions and evidence.

### Historical Post Management Verification

Milestone: TASK 27.05.03

| Verification                  | Result           |
| ----------------------------- | ---------------- |
| Acceptance criteria           | 12/12 passed     |
| Backend Release Build         | Passed           |
| Backend regression            | 448 tests passed |
| Post integration tests        | 5/5 passed       |
| Frontend regression suites    | 8/8 passed       |
| Frontend post tests           | 58/58 passed     |
| Post end-to-end tests         | 2/2 passed       |
| TypeScript validation         | Passed           |
| ESLint                        | Passed           |
| Frontend production build     | Passed           |
| Pending EF Core model changes | None             |

The post integration tests are included in the
backend regression total.

The frontend post tests are included in the
frontend regression suites.

Results were reported by the developer from
local execution. Independent CI verification
and code coverage measurements are not claimed.

### Backend Tests

From the backend directory with Docker running:

```powershell
dotnet test SocialFlow.slnx --configuration Release
```

### Frontend Tests

From the frontend directory:

```powershell
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run test:auth-session
npm run test:auth-routes
npm run test:workspace-unit
npm run test:media
npm run test:posts
```

### Post End-to-End Tests

Use only a disposable local test database
and isolated local application services.

```powershell
$env:SOCIALFLOW_E2E_ALLOW_WRITE = "1"

try {
    npx playwright test tests/e2e/posts.spec.mjs `
        --workers=1 `
        --retries=0
}
finally {
    Remove-Item Env:SOCIALFLOW_E2E_ALLOW_WRITE `
        -ErrorAction SilentlyContinue
}
```

The tests create users, workspaces, media
and post records.

Do not run write-enabled E2E tests against
production or personal development data.

### Production Build Verification

```powershell
npx tsc --noEmit
npm run lint
npm run build
```

## Documentation

| Document                                                     | Purpose                    |
| ------------------------------------------------------------ | -------------------------- |
| [Project Requirements](docs/PROJECT_REQUIREMENTS.md)         | Target scope               |
| [Backend Architecture](docs/BACKEND_ARCHITECTURE.md)         | Architecture               |
| [Backend Setup](docs/BACKEND_SETUP.md)                       | Local configuration        |
| [Database Design](docs/DATABASE_DESIGN.md)                   | Database schema            |
| [API Contracts](docs/API_CONTRACTS.md)                       | API specifications         |
| [Security Design](docs/SECURITY_DESIGN.md)                   | Security architecture      |
| [Frontend Flow](docs/FRONTEND_FLOW.md)                       | Application workflows      |
| [Frontend Audit](docs/FRONTEND_AUDIT.md)                     | Historical frontend review |
| [Workspace Implementation](docs/WORKSPACE_IMPLEMENTATION.md) | Workspace milestone        |
| [Media Implementation](docs/MEDIA_IMPLEMENTATION.md)         | Media milestone            |
| [Post Management](docs/POST_MANAGEMENT.md)                   | Post milestone             |
| [YouTube OAuth](docs/YOUTUBE_OAUTH.md)                       | OAuth and token lifecycle  |

Module-specific documents contain the latest
implementation details for their respective modules.

General architecture and planning documents may
include historical or planned capabilities.

## Development Strategy

- Frontend-first development.
- Explicit API contracts.
- Incremental backend integration.
- Workspace-scoped business resources.
- Security verification at each milestone.
- Automated regression testing.
- MVP-first feature delivery.
- GitHub review before merging.

## Known Limitations

- YouTube OAuth is implemented. Other providers remain planned.
- Disconnect and provider revocation are not yet implemented.
- Google OAuth Testing mode may require reauthorization after seven days.
- Scheduling and automated publishing are not implemented.
- AI-assisted content generation is not implemented.
- Platform-specific publishing requirements are deferred.
- Posts support one optional media attachment.
- Media uses private local filesystem storage.
- Production deployment hardening is incomplete.
- Distributed rate limiting and production infrastructure
  require separate implementation and verification.
- Local test success does not constitute a security audit
  or production deployment approval.

## Security

Never commit:

- Database credentials.
- Environment files containing secrets.
- Authentication cookies.
- CSRF tokens.
- SMTP credentials.
- Social platform access tokens.

Production data protection key persistence,
trusted proxy configuration, distributed session
management, real mail delivery and deployment
hardening require separate verification.

## Next Milestone

Continue the planned publishing workflow after review
and merge of the YouTube OAuth milestone.

Scheduling, publishing and expanded social account
management remain separate implementation tasks.
