# SocialFlow AI

## AI-Assisted Multi-Platform Social Media Content Management and Automation System

A Computer Engineering graduation project designed
to manage, schedule, publish, and analyze social
media content across multiple platforms.

## Project Status

**Phase 2 — Backend Development & Frontend Integration**

The project has progressed from requirements analysis
and frontend prototyping to backend development.

The ASP.NET Core backend foundation has been implemented
and integrated with the Next.js frontend.

## Implemented Features

### Frontend

- Landing page
- Authentication interfaces
- Dashboard
- Post management interface
- Post creation wizard
- Media library interface
- Content calendar
- Social accounts interface
- Publishing interface
- Analytics interface
- Responsive application layout

Business-facing frontend modules currently use
mock data.

### Backend Foundation

- ASP.NET Core Web API (.NET 10)
- Modular Monolith architecture
- Clean Architecture project structure
- PostgreSQL 18 with Docker Compose
- Entity Framework Core
- ASP.NET Core Identity infrastructure
- Database migrations
- Dependency Injection
- Options validation
- Global exception handling
- ProblemDetails error responses
- Liveness and readiness health checks

### Frontend–Backend Integration

- Next.js same-origin API proxy
- Typed API client
- Centralized HTTP error handling
- Network error handling
- Development-only backend connectivity indicator

### Testing

- xUnit integration tests
- WebApplicationFactory
- PostgreSQL Testcontainers
- Database migration verification
- Health check verification
- Safe error response verification
- Manual frontend integration testing

## Target Platforms

- YouTube — First planned integration
- TikTok — Planned
- Instagram — Planned

Platform OAuth and publishing integrations are not
implemented yet.

## Technology Stack

| Layer          | Technologies                                 |
| -------------- | -------------------------------------------- |
| Frontend       | Next.js 16, React, TypeScript                |
| Styling        | Tailwind CSS, shadcn/ui                      |
| Backend        | ASP.NET Core 10, C#                          |
| ORM            | Entity Framework Core 10                     |
| Database       | PostgreSQL 18                                |
| Identity       | ASP.NET Core Identity                        |
| Testing        | xUnit, WebApplicationFactory, Testcontainers |
| Infrastructure | Docker, Docker Compose                       |

### Planned Technologies

- Hangfire
- OpenAI API
- FFmpeg
- ffprobe
- GitHub Actions

## System Architecture

```text
Browser
   |
   v
Next.js Frontend
   |
   v
Same-Origin API Proxy
   |
   v
ASP.NET Core Web API
   |
   +--> Application
   +--> Domain
   +--> Infrastructure
             |
             v
         PostgreSQL
```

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
├── docs/
└── README.md
```

## Getting Started

### Prerequisites

- .NET 10 SDK
- EF Core CLI 10.x
- Node.js
- npm
- Docker Desktop
- Git

Follow the complete setup guide before running
the application:

[Backend Setup Guide](docs/BACKEND_SETUP.md)

### Run the Backend

```powershell
cd backend
docker compose up -d
dotnet run --project SocialFlow.API --launch-profile http
```

### Run the Frontend

In a separate terminal from the repository root:

```powershell
cd frontend
npm run dev
```

### Verify Integration

```powershell
curl.exe -i http://localhost:3000/api/v1/health/live
```

Expected response:

```text
HTTP 200 OK
Healthy
```

## Testing

### Backend

From the backend directory:

```powershell
dotnet test SocialFlow.slnx
```

Docker must be running for PostgreSQL integration tests.

### Frontend

From the frontend directory:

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

## Documentation

| Document                                             | Description                             |
| ---------------------------------------------------- | --------------------------------------- |
| [Backend Setup](docs/BACKEND_SETUP.md)               | Local development and integration setup |
| [Project Requirements](docs/PROJECT_REQUIREMENTS.md) | System requirements                     |
| [Backend Architecture](docs/BACKEND_ARCHITECTURE.md) | Backend architecture and design         |
| [Database Design](docs/DATABASE_DESIGN.md)           | Database schema and relationships       |
| [API Contracts](docs/API_CONTRACTS.md)               | API contracts and conventions           |
| [Security Design](docs/SECURITY_DESIGN.md)           | Security architecture                   |
| [Frontend Flow](docs/FRONTEND_FLOW.md)               | Frontend application workflows          |
| [Frontend Audit](docs/FRONTEND_AUDIT.md)             | Frontend audit and preparation          |

## Development Strategy

The project follows a frontend-first development
strategy with incremental backend implementation.

Each backend module is integrated with its corresponding
frontend functionality and tested before progressing
to the next module.

## Authentication Milestone — Final Verification Pending

Authentication backend and frontend integration (#24.01–#24.18):

- User registration
- User login and logout
- Session management
- Secure authentication cookies
- CSRF protection
- Authentication API integration
- Password recovery and email confirmation
- Shared session state and cross-tab revalidation
- Protected workspace routes (supplied; integrated verification pending)

The combined test suite contains 302 cases (220 frontend, 82 backend baseline). See the security and backend setup documents for verification evidence and production limitations. Run the full local suites, live HTTP smoke and browser checklist before approval or merge. Business modules still use demo data.

## Security

Actual environment files, database credentials,
authentication secrets, and access tokens must
never be committed to version control.

Production deployment and operational hardening
remain future milestones.

<!-- task-24.18-protected-routes -->
