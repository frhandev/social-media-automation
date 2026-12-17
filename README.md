# SocialFlow AI

<!-- task-25.02.07 -->
## Current milestone - Task 25.02.08

Authenticated workspace listing now uses the real API and backend pagination. Workspace creation and onboarding remain unchanged. Workspace selection, switching, active tenant context and reusable resource authorization remain pending. Task 25.02.07 passed static review and developer-reported local verification. Task 25.02.08 adds listing UI states and navigation; see the Workspace Implementation record for verification status. Production deployment is not approved by this record.
<!-- /task-25.02.07 -->


## AI-Assisted Multi-Platform Social Media Content Management and Automation System

A Computer Engineering graduation project for managing, scheduling, publishing and analyzing social media content across multiple platforms.

## Project status

**Phase 2 — Backend Development & Frontend Integration**

Historical documentation baseline: `feature/workspace-management`, commit `bacb06cd431ca382e5f5dfbd25e73c8e2d5d3e06` (2026-12-15). Task #24 authentication and Task #25.01 workspace foundation and creation are implemented. Local regression and dependency advisory audit results have been reported; Task 25.01.16 final GitHub review is still pending. Production deployment is not approved by this record.

| Capability | Current status |
|---|---|
| Identity, registration, login, logout and current user | Implemented |
| Password recovery and email confirmation | Implemented with local Mailpit verification |
| Workspace creation, owner membership and PostgreSQL persistence | Implemented |
| Workspace status and first-workspace onboarding | Implemented |
| Authenticated workspace listing, pagination and navigation | Implemented |
| Workspace selection, settings and reusable tenant authorization | Planned |
| Dashboard, posts, media, calendar, accounts, publishing and analytics interfaces | Implemented UI; business data remains demo data |
| YouTube, TikTok, Instagram OAuth and publishing | Planned |
| AI generation, background publishing and real analytics | Planned |

The first planned publishing integration is YouTube. No live social platform integration is claimed at this milestone.

## Technology stack

| Layer | Technologies |
|---|---|
| Frontend | Next.js 16.5.1, React 19.2.8, TypeScript |
| Styling | Tailwind CSS v4, shadcn/ui components, Lucide |
| Backend | ASP.NET Core Web API, .NET 10, C# |
| Persistence | Entity Framework Core 10, PostgreSQL 18 |
| Identity | ASP.NET Core Identity, cookie authentication, antiforgery |
| Local infrastructure | Docker Compose, PostgreSQL, Mailpit |
| Tests | xUnit, WebApplicationFactory, PostgreSQL Testcontainers, Node test runner, Playwright Chromium |

The shadcn CLI and Playwright test runner are development dependencies. Hangfire, OpenAI API, FFmpeg/ffprobe and automated CI are planned, not implemented production capabilities.

## System architecture

```mermaid
flowchart TD
    Browser[Browser / React] --> Next[Next.js App Router]
    Next -->|Same-origin API rewrite and server checks| API[ASP.NET Core API]
    API --> App[Application contracts and DTOs]
    API --> Infra[Infrastructure services]
    Infra --> App
    Infra --> Domain[Domain entities and roles]
    App --> Domain
    Infra --> DB[(PostgreSQL)]
    Infra --> Mail[Local Mailpit SMTP]
```

The API is authoritative for identity, validation and persistence. Workspace creation inserts the workspace and initial owner membership atomically. The server-side onboarding gate checks membership existence; it does not establish an active tenant context or replace resource-level authorization.

## Repository structure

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

## Getting started

Install .NET 10 SDK, EF Core CLI 10.x, Node.js 22 or 24 LTS, npm, Docker Desktop and Git. Follow [Backend Setup](docs/BACKEND_SETUP.md) to configure a local database, User Secrets, SMTP capture and `frontend/.env.local`. Never commit credentials or overwrite existing environment files.

From `backend`, after configuration:

```powershell
docker compose --profile mail up -d
dotnet restore SocialFlow.slnx
dotnet ef database update --project SocialFlow.Infrastructure --startup-project SocialFlow.API --context ApplicationDbContext
dotnet run --project SocialFlow.API --launch-profile http
```

In another terminal, from `frontend`:

```powershell
npm ci
npm run dev
```

Open <http://localhost:3000>. The backend is at <http://localhost:5233>; Mailpit is at <http://localhost:8025>. PostgreSQL is bound to loopback on port 5433 by default.

```powershell
curl.exe -i http://localhost:3000/api/v1/health/live
```

## Testing and verification

Run `dotnet test SocialFlow.slnx` from `backend` with Docker running. See [Frontend README](frontend/README.md) for frontend commands and [Backend Setup](docs/BACKEND_SETUP.md) for the full regression procedure.

The [Workspace Implementation](docs/WORKSPACE_IMPLEMENTATION.md) document is the authoritative milestone test and audit record. It distinguishes developer-reported local results, static code review and unresolved limitations. Independent CI verification and line/branch coverage are not claimed.

## Documentation

| Document | Purpose |
|---|---|
| [Project Requirements](docs/PROJECT_REQUIREMENTS.md) | Target scope and acceptance criteria |
| [Backend Architecture](docs/BACKEND_ARCHITECTURE.md) | Implemented architecture and future design |
| [Backend Setup](docs/BACKEND_SETUP.md) | Configuration, migrations and verification |
| [Database Design](docs/DATABASE_DESIGN.md) | Implemented schema and planned entities |
| [API Contracts](docs/API_CONTRACTS.md) | Current and planned API contracts |
| [Security Design](docs/SECURITY_DESIGN.md) | Security controls and remaining gates |
| [Frontend Flow](docs/FRONTEND_FLOW.md) | Route protection and application workflows |
| [Frontend Audit](docs/FRONTEND_AUDIT.md) | Historical frontend refinement review |
| [Workspace Implementation](docs/WORKSPACE_IMPLEMENTATION.md) | Workspace task history and verification evidence |

## Development strategy and security

Frontend-first development, incremental backend implementation and real frontend/backend integration per module. Review and test each milestone before moving to the next. Keep credentials, cookies, email tokens and environment files out of Git. Production data protection key persistence, distributed session revocation and rate limiting, trusted proxies, real mail delivery, tenant-scoped resource authorization and deployment hardening remain future work. A clean dependency advisory audit is not proof that the application is vulnerability-free.
