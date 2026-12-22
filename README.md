# SocialFlow AI

## Media Management — Task 26

Tasks 26.01–26.04 are implemented.

The media library uses real workspace-scoped API data,
PostgreSQL metadata and private local filesystem storage.

Active workspace members may read media. Upload and
permanent deletion are restricted to workspace owners.

Protected image previews, video playback, pagination,
search and filtering are implemented.

Task 26.05 covers final regression verification,
documentation and merge readiness.

See [Media Implementation](docs/MEDIA_IMPLEMENTATION.md).

Task 25.04 was merged into main via PR #22.

The earlier implementation status below is historical.

## Current Implementation Status

SocialFlow AI includes authenticated workspace creation, membership-scoped workspace listing, pagination, session-bound workspace selection, context restoration and workspace switching.

Server-side and client-side route guards protect application access. Workspace-scoped component state is reset when the verified workspace changes.

Tasks 25.03.01–25.03.15 have been implemented and pushed. Local verification was reported successful by the developer.

The workspace context implementation baseline is commit `1e1f2d006ce12c6dedd0ee9ec2df3b8ec3bb2de1` on `feature/workspace-context`.

Task 25.03 was merged via PR #21. Task 25.04 was subsequently merged via PR #22.

Resource-level tenant authorization and production deployment hardening remain separate implementation requirements.

## AI-Assisted Multi-Platform Social Media Content Management and Automation System

A Computer Engineering graduation project for managing, scheduling, publishing and analyzing social media content across multiple platforms.

## Project status

**Phase 2 — Backend Development & Frontend Integration**

Historical documentation baseline: `feature/workspace-management`, commit `bacb06cd431ca382e5f5dfbd25e73c8e2d5d3e06` (2026-12-15). Task #24 authentication and Task #25.01 workspace foundation and creation are implemented. Local regression and dependency advisory audit results have been reported; Task 25.01.16 was completed in the prior milestone review; the workspace-management branch was merged into main via [PR #19](https://github.com/frhandev/social-media-automation/pull/19) (merge commit `b3bfafc`). Production deployment is not approved by this record.

| Capability                                                                       | Current status                                  |
| -------------------------------------------------------------------------------- | ----------------------------------------------- |
| Identity, registration, login, logout and current user                           | Implemented                                     |
| Password recovery and email confirmation                                         | Implemented with local Mailpit verification     |
| Workspace creation, owner membership and PostgreSQL persistence                  | Implemented                                     |
| Workspace status and first-workspace onboarding                                  | Implemented                                     |
| Authenticated workspace listing, pagination and navigation                       | Implemented                                     |
| Workspace selection and basic settings | Implemented; local verification reported |
| Media Library | Implemented with real workspace-scoped backend data |
| Dashboard, posts, calendar, accounts, publishing and analytics interfaces | Implemented UI; business data remains demo data |
| YouTube, TikTok, Instagram OAuth and publishing                                  | Planned                                         |
| AI generation, background publishing and real analytics                          | Planned                                         |

The first planned publishing integration is YouTube. No live social platform integration is claimed at this milestone.

## Technology stack

| Layer                | Technologies                                                                                   |
| -------------------- | ---------------------------------------------------------------------------------------------- |
| Frontend             | Next.js 16.5.1, React 19.2.8, TypeScript                                                       |
| Styling              | Tailwind CSS v4, shadcn/ui components, Lucide                                                  |
| Backend              | ASP.NET Core Web API, .NET 10, C#                                                              |
| Persistence          | Entity Framework Core 10, PostgreSQL 18                                                        |
| Identity             | ASP.NET Core Identity, cookie authentication, antiforgery                                      |
| Local infrastructure | Docker Compose, PostgreSQL, Mailpit                                                            |
| Tests                | xUnit, WebApplicationFactory, PostgreSQL Testcontainers, Node test runner, Playwright Chromium |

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

The API is authoritative for identity, validation and persistence. Workspace creation inserts the workspace and initial owner membership atomically. Listing reads active memberships in non-disabled workspaces, scopes both items and totals to the signed-in user, and returns pages from PostgreSQL rather than client fixtures. The server-side onboarding gate checks membership existence; membership alone does not establish an active tenant context or replace resource-level authorization.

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

Latest developer-reported workspace regression (Task 25.02.12): **188/188 backend, 144/144 frontend logic/API and 19/19 Playwright** (351 workspace test cases; full backend and separate authentication totals are not included). Manual acceptance: 20/20; HTTP validation/no-store: 10/10; database integrity: 8/8. Full backend regression, authentication regression/smoke, lint, type-check and build passed. Advisory checks were reported successful, without current detailed counts.

The [Workspace Implementation](docs/WORKSPACE_IMPLEMENTATION.md) document is the authoritative milestone test and audit record. It distinguishes developer-reported local results, static code review and unresolved limitations. Independent CI verification and line/branch coverage are not claimed.

## Documentation

| Document                                                     | Purpose                                          |
| ------------------------------------------------------------ | ------------------------------------------------ |
| [Project Requirements](docs/PROJECT_REQUIREMENTS.md)         | Target scope and acceptance criteria             |
| [Backend Architecture](docs/BACKEND_ARCHITECTURE.md)         | Implemented architecture and future design       |
| [Backend Setup](docs/BACKEND_SETUP.md)                       | Configuration, migrations and verification       |
| [Database Design](docs/DATABASE_DESIGN.md)                   | Implemented schema and planned entities          |
| [API Contracts](docs/API_CONTRACTS.md)                       | Current and planned API contracts                |
| [Security Design](docs/SECURITY_DESIGN.md)                   | Security controls and remaining gates            |
| [Frontend Flow](docs/FRONTEND_FLOW.md)                       | Route protection and application workflows       |
| [Frontend Audit](docs/FRONTEND_AUDIT.md)                     | Historical frontend refinement review            |
| [Workspace Implementation](docs/WORKSPACE_IMPLEMENTATION.md) | Workspace task history and verification evidence |

## Development strategy and security

Frontend-first development, incremental backend implementation and real frontend/backend integration per module. Review and test each milestone before moving to the next. Keep credentials, cookies, email tokens and environment files out of Git. Production data protection key persistence, distributed session revocation and rate limiting, trusted proxies, real mail delivery, tenant-scoped resource authorization and deployment hardening remain future work. A clean dependency advisory audit is not proof that the application is vulnerability-free.

### Workspace Management Progress

- Workspace foundation and creation.
- Membership-scoped workspace listing and pagination.
- Session-bound workspace selection and context restoration.
- Workspace switching.
- Server-side and client-side route protection.
- Workspace-scoped UI state isolation.
- Context recovery and concurrency handling.
- Workspace settings with owner-only name and time zone
  updates, optimistic concurrency protection, and
  synchronized workspace context.

Consolidated local verification for Tasks 25.03.11–25.03.15 was reported successful. Task 25.03 was merged via PR #21; Task 25.04 final review verification is tracked in Workspace Implementation.

Workspace-owned business resources remain subject to their respective implementation and authorization milestones.

Resource-level authorization for business resources remains planned. Workspace settings conflict recovery revalidates the active context after explicit reload.
