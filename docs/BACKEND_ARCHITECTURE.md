# SocialFlow AI — Backend Architecture

## Implemented Media Architecture — Task 26

MediaController exposes the workspace-scoped API.

The Application layer defines media contracts,
validation and storage/service interfaces.

The Infrastructure layer implements LocalMediaStorage,
MediaUploadService, MediaResourceService and
MediaWorkspaceAccess.

The Domain layer contains MediaAsset and MediaType.

PostgreSQL stores media metadata, while private local
filesystem storage contains the actual bytes.

The existing authentication, antiforgery, workspace
context and authorization architecture is reused.

Cloud object storage, asynchronous media processing,
transcoding and thumbnail generation are not required
by the current MVP.

See [Media Implementation](MEDIA_IMPLEMENTATION.md).

## Workspace Settings Backend — Task 25.04.01

WorkspaceSettingsController exposes the authenticated
workspace details and settings endpoints.

IWorkspaceSettingsService defines the application
contract. WorkspaceSettingsService implements session,
context, membership, role and workspace version validation.

The existing WorkspaceResponse DTO, database schema,
Identity authentication, antiforgery configuration,
TimeProvider and EF Core persistence are reused.

Settings operations acquire database row locks in the
existing workspace context lock order:

1. Authentication session.
2. Workspace context.
3. Workspace.
4. Workspace membership.

Authorization and persistence execute within one database
transaction to prevent authorization state changes from
invalidating the checks before completion.

Workspace settings updates require an active Owner
membership.

Workspace.Version is reused as an EF Core concurrency
token. No new migration or dependency is introduced.

The existing workspace creation, listing and context
services remain unchanged.

## Current integration — Task 25.02.13

The authenticated listing is a read-only vertical slice, not a selected-tenant authorization system. Next.js uses the typed client and request/session-aware loader; ASP.NET Core owns validation and identity, EF Core owns membership filtering, count and pagination. No new production code or schema changes are introduced by documentation. Task-level tests and local regression through 25.02.12 are recorded in [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md); integrated final review is approved within the development scope.

## Implemented architecture — workspace listing

As of 2026-12-18, ASP.NET Core (.NET 10), EF Core 10, PostgreSQL 18 and Identity are integrated with Next.js. The architecture diagrams and ADRs below also describe future media, OAuth, publishing and analytics modules; they do not imply those modules are implemented.

```mermaid
flowchart TD
    Browser[Browser] --> Next[Next.js]
    Next -->|Browser rewrite / server verification| API[SocialFlow.API]
    API --> App[SocialFlow.Application contracts and DTOs]
    API --> Infra[SocialFlow.Infrastructure]
    Infra --> App
    App --> Domain[SocialFlow.Domain]
    Infra --> Domain
    Infra --> Db[ApplicationDbContext]
    Db --> Pg[(PostgreSQL 18)]
```

- API: Identity/antiforgery middleware, ProblemDetails, `WorkspacesController` and scoped DI.
- Application: `IWorkspaceService`, `WorkspaceCreationResult`, `CreateWorkspaceRequest`, `WorkspaceResponse`, `WorkspaceStatusResponse`, `WorkspaceListRequest`, `WorkspaceListResult`, `PagedResponse<WorkspaceResponse>`.
- Domain: `Workspace`, `WorkspaceMember`, `WorkspaceRole`.
- Infrastructure: `WorkspaceService`, EF configurations, migrations, `ApplicationDbContext`.
- Tests: xUnit, WebApplicationFactory and isolated PostgreSQL Testcontainers.

`CreateAsync` validates input and existing user, creates the workspace and initial owner graph, and commits both through a single `SaveChangesAsync`. `GetStatusAsync` projects one boolean existence result for the authenticated user's active memberships; deleted users return no result. Neither method trusts caller-provided workspace roles. `IWorkspaceService` is registered as scoped. Application does not reference Infrastructure.

`ListAsync` verifies the user, filters eligible memberships, calculates scoped pagination totals and returns a deterministically ordered `PagedResponse<WorkspaceResponse>`. The `WorkspacesController.List` action exposes this response through the authenticated GET endpoint. The existing authentication, antiforgery, ProblemDetails and no-store infrastructure is reused.

The list query uses `AsNoTracking` over eligible memberships, counts before paging, and uses creation timestamp descending then workspace ID descending. If the offset is outside the result set, it returns an empty page without materializing rows. Otherwise, `Skip/Take` and DTO projection are translated to SQL. Both statements use the same membership filter but no snapshot transaction; concurrent changes may temporarily make totals and items differ. The cancellation token reaches asynchronous database operations.

```mermaid
flowchart TD
    Page["/workspaces: requireSession"] --> Gate[ProtectedSessionGate]
    Gate --> Listing[WorkspaceListing]
    Listing --> Loader[WorkspaceListingLoader]
    Loader --> Client["getWorkspaces / shared API client"]
    Client --> Controller["GET /api/v1/workspaces"]
    Controller --> Service["IWorkspaceService.ListAsync"]
    Service --> Filter["Active membership + enabled workspace"]
    Filter --> Count[Scoped count]
    Filter --> Query["Order + Skip/Take + DTO projection"]
    Count --> Response[PagedResponse]
    Query --> Response
    Response --> Loader
    Loader --> View[WorkspaceListingView / WorkspaceCard]
```

Next.js uses `requireSession` followed by `requireWorkspace` in the application layout. The independent creation and listing routes require authentication only (no existing membership). Authenticated workspace listing is implemented through GET /api/v1/workspaces as of Task 25.02.04. Frontend listing integration is implemented in Task 25.02.07, with UI states and navigation refined in Task 25.02.08. Workspace selection, current workspace context, settings/If-Match handling and reusable resource-level tenant authorization remain pending. See [API Contracts](API_CONTRACTS.md), [Database Design](DATABASE_DESIGN.md) and [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md).

**Task:** #22 (documentation only) · **Baseline:** `main` `a89903237de5`, inspected 2026-11-11  
**Status:** Identity, workspace foundation, creation and the authenticated paginated listing API are implemented. Frontend listing integration is implemented. Remaining business modules are pending.  
**Companion documents:** [Database](DATABASE_DESIGN.md) · [API](API_CONTRACTS.md) · [Security](SECURITY_DESIGN.md) · [Requirements](PROJECT_REQUIREMENTS.md)

## 1. Scope and decisions

The first end-to-end MVP is **YouTube**: Register/Login → create workspace → upload video → connect YouTube → create post/content → approve → schedule → background publish → track status. This follows `PROJECT_REQUIREMENTS.md` §6. The remaining business-module Next.js screens still use mock data; authentication, workspace onboarding, creation and listing use real data.

| ADR | Decision                                                                         | Why                                                                       |
| --- | -------------------------------------------------------------------------------- | ------------------------------------------------------------------------- |
| A01 | Modular monolith: single ASP.NET Core API and PostgreSQL, with Hangfire          | Simple deployment and clear module boundaries; not microservices          |
| A02 | Controllers → Application Services → Domain policies → Infrastructure            | Business rules never belong in controllers or UI                          |
| A03 | ASP.NET Core Identity + HttpOnly cookie through same-origin `/api` reverse proxy | No bearer token storage in browser; CSRF protection mandatory             |
| A04 | Every tenant record is scoped by `workspace_id`; authorize each read and write   | Workspace URL/headers alone cannot grant membership                       |
| A05 | Post ≠ Publication ≠ PublicationAttempt                                          | One post may succeed on YouTube and fail on another platform              |
| A06 | PostgreSQL/EF Core domain tables; Hangfire PostgreSQL storage separately         | Atomic domain transactions plus persistent job queue                      |
| A07 | Media bytes in private object storage, metadata in PostgreSQL                    | No video blobs in DB by default                                           |
| A08 | All instants stored UTC; workspace timezone defaults to `Europe/Istanbul`        | Explicit consistent scheduling/display                                    |
| A09 | HTTP idempotency + DB leases + reconciliation                                    | Prevent duplicate commands; cannot guarantee exactly-once YouTube uploads |
| A10 | `needs_review` for ambiguous external success                                    | Do not blindly retry an uncertain upload                                  |

```mermaid
flowchart TB
    UI["Next.js Browser UI\nForms, typed API client"] --> Proxy["HTTPS same-origin /api proxy"]
    Proxy --> API["ASP.NET Core API\nControllers / Application / Domain"]
    API --> DB[(PostgreSQL)]
    API --> OBJ[(Private Object Storage)]
    API --> OAUTH["Google OAuth / YouTube API"]
    API --> H["Hangfire Queue / Dispatcher"]
    H --> DB
    H --> OBJ
    H --> OAUTH
    API -. later .-> Future["TikTok / Instagram / AI"]
```

**Deployment:** one reverse proxy, Next.js runtime, ASP.NET Core API and Hangfire worker (same process in local MVP; a separate **process**, not a new business service, is possible later), PostgreSQL, private object storage. `Hangfire.PostgreSql` is a third-party storage provider; select/pin and integration-test its supported version during implementation.

## 2. Modules and responsibility boundaries

| Module         | Owns                                                                       | Application use cases                                         |
| -------------- | -------------------------------------------------------------------------- | ------------------------------------------------------------- |
| Identity       | Identity users + sessions                                                  | Register, login, logout, current user, password reset         |
| Workspaces     | Workspaces, WorkspaceMembers                                               | Create/list/select workspace; owner/admin/member permissions  |
| Media          | MediaAssets and storage abstraction                                        | Stream, validate, store, inspect media; access control        |
| Posts          | Posts and PostPlatformContents                                             | Drafts, per-platform content, review/approval, version checks |
| SocialAccounts | SocialAccounts, OAuthStates, TokenCredentials                              | Connect/disconnect, callbacks, token refresh                  |
| Publishing     | Publications, PublicationAttempts, IdempotencyKeys                         | Schedule/now/cancel/retry, job dispatch, reconciliation       |
| Analytics      | AnalyticsDailyRecords                                                      | Tenant-scoped reads/aggregation; deferred ingestion           |
| Infrastructure | EF Core, Identity adapter, Hangfire, YouTube client, object store, logging | Technical adapters only, no domain rules                      |

**Per-request path:** controller validates DTO/HTTP → application service loads `ActorContext(userId, authorizedWorkspaceId, role)` → domain enforces invariants → EF Core and external adapters. Workers invoke application services directly, not controllers. The `X-Workspace-Id` header chooses an already-authorized workspace; it is never sufficient proof of access.

**Conceptual future layout (do not create this task):**

```text
backend/
  SocialFlow.Api/              # API controllers, middleware, DI
  SocialFlow.Application/      # use cases, contracts, ports, policies
  SocialFlow.Domain/           # entities, statuses, transition rules
  SocialFlow.Infrastructure/   # EF Core, Identity, OAuth, storage, Hangfire
  SocialFlow.Tests/            # unit/integration/security/worker tests
```

## 3. End-to-end sequence

```mermaid
sequenceDiagram
  autonumber
  participant U as Next.js Browser
  participant API as ASP.NET API
  participant DB as PostgreSQL
  participant S as Private Storage
  participant G as Google/YouTube
  participant W as Hangfire Worker
  U->>API: GET auth/csrf, POST auth/login
  API->>DB: Verify Identity and issue session
  API-->>U: HttpOnly session cookie
  U->>API: POST workspaces (create owner)
  API->>DB: Save workspace + membership
  U->>API: POST media (streamed multipart)
  API->>S: Save private bytes
  API->>DB: Save MediaAsset + readiness
  U->>API: POST social-accounts/youtube/connect
  API->>DB: Persist hashed state / PKCE verifier
  API-->>U: Google authorization URL
  U->>G: Grant YouTube scope
  G->>API: GET OAuth callback (code, state)
  API->>DB: Validate state and store encrypted credentials
  U->>API: POST post; POST post/{id}/schedule
  API->>DB: Verify ownership, ready media, valid account, approval; create Publication
  API-->>U: 202 publication IDs + scheduled status
  W->>DB: Claim due Publication with lease
  W->>S: Read approved media stream
  W->>G: Resume/upload video
  G-->>W: Video ID / error / ambiguous result
  W->>DB: Append Attempt; transition state
  U->>API: GET publications and post details
  API-->>U: Tenant-filtered statuses and attempts
```

**Publishing semantics:** for the first MVP, `scheduledAtUtc` is the earliest time a worker **starts uploading**; completing the upload and YouTube processing may take longer. Exact public visibility at the requested minute is **not promised**. An optional future strategy is upload private ahead of time and use YouTube `status.publishAt`, which has separate eligibility and privacy rules.

## 4. Publishing domain and state machine

Each Publication is tied to one Post, one SocialAccount, and one immutable snapshot of its platform content at approval time. New edits to a post must not silently modify an in-flight upload.

```mermaid
stateDiagram-v2
  [*] --> scheduled: approved schedule
  [*] --> queued: publish now
  scheduled --> queued: due dispatcher
  scheduled --> cancelled: cancel
  queued --> publishing: claim job
  queued --> cancelled: cancel before provider call
  publishing --> published: confirmed YouTube video ID
  publishing --> failed: definitive failure
  publishing --> needs_review: uncertain outcome
  failed --> queued: authorized retry of retryable failure
  failed --> cancelled: abandon pending retry
  needs_review --> published: provider reconciliation confirms
  needs_review --> failed: verified non-publication
```

- `published` is confirmed remote acceptance; separate `providerProcessingStatus` can track processing/public visibility. The initial MVP must not equate remote acceptance with fully processed/public video.
- `needs_review` blocks new uploads until reconciled. If YouTube accepted upload and response was lost, a blind second `videos.insert` may duplicate a video.
- Cancellation of a **started** upload is best-effort; never claim that cancellation undid an already-accepted external operation.
- Overall Post status is a **derived read-model**: all publications published → published; mixed published and failed → partial; pending/in-progress aggregate appropriately. Never update stored publications from `posts.status` alone.

### Idempotency, concurrency, recovery

1. Mutating publish commands require `Idempotency-Key` with unique `(workspace_id, actor_user_id, operation, key)` and stored canonical request hash. Repeat same payload → original result; different payload for same key → 409. Retain key/results at least 24h (document exact TTL when implemented).
2. Enforce unique `(workspace_id, post_id, social_account_id)` in Publications. Protect post edits with `version BIGINT` + `If-Match` / `412 Precondition Failed`.
3. A recurring Hangfire dispatcher queries due `scheduled` rows using bounded batches and transactional row locks (`SELECT ... FOR UPDATE SKIP LOCKED`) and claims a `lease_token` + `lease_until_utc`. Queue job args contain only IDs and claim token, **never** tokens or file contents.
4. Hangfire enqueue is not atomic with an EF Core transaction. Reconciliation checks stale queued/publishing claims and re-enqueues safely after lease expiry. Workers must re-check lease ownership and state on every transition. Never hold DB transactions while uploading a video.
5. Persist a resumable YouTube session URL/checkpoint **encrypted** when available, use status query/resume to recover transient faults. If result cannot be determined, set `needs_review`, with operator/user resolution rather than a new upload.
6. Initial transient retry proposal: 3 retries after first attempt with backoff around 1/5/15 minutes plus jitter; honor server `Retry-After`, actual Google quotas and upload guidance. Permanent invalid media, revoked credentials, insufficient scope or validation errors require user intervention.
7. Attempt rows are append-only for outcome evidence: attempt number, lease, start/end, provider request/session reference, normalized code, retryable flag, sanitized message; never include access tokens or entire third-party responses.

**Exactly-once is not guaranteed across a database and the YouTube API.** A combination of client idempotency, DB constraints, fencing/leases and external reconciliation offers bounded, explainable risk, not a proof of exactly-once behavior.

## 5. Media storage and external integrations

Store **video/image bytes in private object storage**, not PostgreSQL by default. PostgreSQL stores object key, content type, bytes, SHA-256, dimensions, duration, processing status, workspace and ownership. For MVP, `POST /api/v1/media` streams multipart requests to a private bucket, with configurable max 1 GiB, request throttles and metadata extraction; large direct multipart object-store uploads are deferred. Do not buffer whole videos in RAM. Use sanitized/synthetic object keys rather than filenames, MIME sniffing, scoped reads, least-privilege credentials, FFmpeg/ffprobe resource isolation and cleanup of incomplete uploads.

**YouTube:** official Google OAuth authorization-code flow, narrowly scoped `https://www.googleapis.com/auth/youtube.upload` when sufficient; request `access_type=offline` for refresh tokens; validate state, exact redirect, PKCE if supported; handle revoked credentials. Use resumable `videos.insert`, explicit user-approved privacy, save confirmed provider video ID. Consult the **current** quota model: YouTube's 2026 documentation describes a separate videos.insert quota bucket (default 100 uploads/day; cost 1 unit in that bucket). November 2026 changed old default-private restrictions for unverified projects. Recheck actual project quota/policies at implementation time.

Sources: [YouTube videos.insert](https://developers.google.com/youtube/data/reference/rest/v3/videos/insert) · [YouTube revision history](https://developers.google.com/youtube/data/revision_history) · [resumable upload](https://developers.google.com/youtube/data/guides/using_resumable_upload_protocol) · [OAuth](https://developers.google.com/identity/protocols/oauth2/web-server) · [Hangfire PostgreSQL package](https://www.nuget.org/packages/Hangfire.PostgreSql/).

## 6. MVP boundary vs later work

| Area        | YouTube MVP required                                        | Later, after vertical proof                               |
| ----------- | ----------------------------------------------------------- | --------------------------------------------------------- |
| Accounts    | Secure register/login/logout, owner workspace               | Invitations and advanced roles                            |
| Media       | Video stream upload, validation and private storage         | Bulk uploads and advanced conversions                     |
| Connections | Single selected YouTube account, OAuth and refresh          | TikTok/Instagram OAuth                                    |
| Posts       | Draft + YouTube-specific title/description/tags, approval   | Cross-platform content and automatic adaptation           |
| Publishing  | Due worker, now/schedule, attempts, status, retry/ambiguity | Native YouTube `publishAt` scheduling and other providers |
| Analytics   | Publish status/history only; API contract reserved          | Platform metrics ingestion / multi-platform analytics     |
| AI          | No dependency                                               | Transcript-based suggestions, always human-approved       |
| Reliability | Tenant security, leases, idempotency, integration tests     | Advanced operations/analytics                             |

## 7. Implementation sequence and verification gates (future tasks)

1. Host skeleton, configuration, Identity and migrations; `ProblemDetails` contract tests.
2. Workspace authorization: prove user A cannot access user B's media, posts, credentials, publications or analytics by changing IDs/headers.
3. Media + Posts: upload streaming/storage safety, per-platform content validation, optimistic concurrency.
4. Google OAuth: one-time state, callback binding, encrypted token storage, revoked/expired token handling.
5. Publishing: transition unit tests, concurrent worker/claim tests, lost enqueue recovery, resumable session recovery, duplicate-delivery simulation.
6. End-to-end YouTube video upload on an authorized test channel; verify provider ID and status; inspect no duplicate after intentional restart.
7. Replace Next.js mock services with typed API clients incrementally; implement UI for `needs_review` and explicit visibility approval.

### Open decisions / explicit risks

- Decide whether **start upload at scheduled time** meets the product's intended meaning. Exact-time visibility would need a separately tested YouTube-native scheduling approach.
- Frontend shows a read-only demo workspace: real workspace selection must use server-authorized IDs, not hidden query strings.
- Existing frontend status unions lack `needs_review`; adapt the UI before live publishing.
- The README now distinguishes the implemented local milestone from the planned publishing architecture.
- Verify real OAuth and quota/account eligibility, privacy visibility and deployment proxy topology before implementation.

**Design approval gate:** review this document together with [DATABASE_DESIGN.md](DATABASE_DESIGN.md), [API_CONTRACTS.md](API_CONTRACTS.md), and [SECURITY_DESIGN.md](SECURITY_DESIGN.md); do not create a backend project during TASK #22.

## Workspace Service — Task 25.01.05

Workspace creation follows the existing
Application interface and Infrastructure
implementation pattern.

### Application

IWorkspaceService defines the workspace
creation contract.

WorkspaceCreationResult represents successful
creation and expected business failures.

### Infrastructure

WorkspaceService implements the application
contract using ApplicationDbContext.

Workspace creation and initial owner membership
are persisted through a single SaveChangesAsync
operation.

Application does not depend on Infrastructure.

At Task 25.01.05 the implementation was not yet registered; scoped registration was added in Task 25.01.06.

## Workspace Controller Integration — Task 25.01.06

IWorkspaceService is registered with a scoped
lifetime through AddInfrastructure.

WorkspacesController depends on the Application
interface rather than the Infrastructure
implementation.

The controller handles HTTP concerns while
WorkspaceService owns validation and persistence.

## Workspace Backend Integration — Task 25.01.08

The workspace creation flow consists of:

HTTP Request
-> Authentication and Antiforgery
-> Request Validation
-> WorkspacesController
-> IWorkspaceService
-> WorkspaceService
-> ApplicationDbContext
-> PostgreSQL

Integration tests exercise the real application
pipeline using WebApplicationFactory and
isolated PostgreSQL Testcontainers.

The backend creation phase requires passing
integration and regression tests before
frontend integration begins.

> The following task-specific sections are historical implementation snapshots. Their deferred-feature notes describe those tasks, not the current milestone.

## Workspace Listing Query — Task 25.02.02

### Architecture

The workspace listing query is implemented
inside the Infrastructure layer.

WorkspaceService introduces two internal
query-building methods:

- QueryActiveMemberships
- ProjectWorkspaces

IQueryable is not exposed through the
IWorkspaceService application interface.

### Query Pipeline

```mermaid
flowchart TD
    A[Server-verified user ID] --> B[WorkspaceMembers]
    B --> C[AsNoTracking]
    C --> D[Filter by UserId]
    D --> E[Exclude revoked memberships]
    E --> F[Exclude disabled workspaces]
    F --> G[Filtered IQueryable]
    G --> H[WorkspaceResponse projection]
```

### Authorization Boundary

Workspace visibility is determined by the
current user's active membership rather than
the workspace creator identifier.

The internal query excludes:

- Memberships belonging to other users.
- Revoked memberships.
- Disabled workspaces.
- Empty user identifiers.

The projection must receive the filtered
membership query.

Authentication and identity existence
verification remain responsibilities of
the future public listing operation.

### Projection

The existing WorkspaceResponse DTO is reused.

The current user's membership role is mapped
to the API contract:

- Owner -> owner
- Admin -> admin
- Member -> member

Role mapping uses conditional expressions
compatible with relational query translation.

The query does not require Include when
projecting directly into WorkspaceResponse.

### Deferred Execution

The query-building methods do not materialize
database results.

The filtered IQueryable can be composed with
counting, ordering and pagination before
asynchronous materialization.

### Dependency Boundaries

The Application layer does not reference
Infrastructure or EF Core query builders.

InternalsVisibleTo grants SocialFlow.Tests
access to internal Infrastructure members
for integration testing.

No additional dependencies or database
migrations are introduced.

### Deferred Features

Task 25.02.03 will introduce:

- Paginated application service operation.
- Filtered total count.
- Deterministic ordering.
- Skip and Take.
- PagedResponse construction.

Task 25.02.04 will introduce the HTTP endpoint
and authentication enforcement.

## Workspace Pagination Service — Task 25.02.03

### Application Contract

IWorkspaceService introduces ListAsync.

The operation accepts:

- Server-verified user identifier.
- WorkspaceListRequest.
- CancellationToken.

WorkspaceListResult represents either a
successful paginated response or an expected
application failure.

The result wrapper is internal to the
application service contract and is not the
public HTTP response body.

### Query Pipeline

```mermaid
flowchart TD
    A[ListAsync] --> B[Validate request]
    B --> C[Verify user existence]
    C --> D[QueryActiveMemberships]
    D --> E[CountAsync]
    E --> F{Offset outside results?}
    F -->|Yes| G[Empty PagedResponse]
    F -->|No| H[Deterministic sorting]
    H --> I[Skip and Take]
    I --> J[WorkspaceResponse projection]
    J --> K[ToListAsync]
    K --> L[PagedResponse]
    G --> M[WorkspaceListResult]
    L --> M
```

### Pagination Strategy

Offset-based pagination is implemented
inside the Infrastructure layer.

The offset is calculated as:

(page - 1) \* pageSize

The request is validated before offset
calculation.

Checked integer arithmetic provides
additional overflow protection.

The total count is calculated from the
membership-scoped query before pagination.

### Ordering

Workspace results are ordered by:

1. Workspace.CreatedAtUtc DESC.
2. WorkspaceMember.WorkspaceId DESC.

The unique workspace identifier provides
a deterministic tie-breaker for equal
creation timestamps.

### Empty Results

Existing users without eligible memberships
receive a successful empty paginated response.

Valid out-of-range pages preserve the
requested pagination parameters.

When the offset is greater than or equal
to the filtered total count, the service
returns immediately without executing
the page materialization query.

### Expected Failures

- UNAUTHORIZED: empty or nonexistent user.
- VALIDATION_FAILED: invalid pagination.

Validation errors use camelCase field names.

Workspace creation and listing share the
validation error mapping implementation.

### Consistency and Performance

The count and page queries execute as
separate database operations.

No snapshot transaction is introduced.

Concurrent membership changes may cause
pagination metadata and returned items
to differ temporarily.

Deterministic ordering does not guarantee
stable pagination across concurrent changes.

Existing database indexes are retained.
No additional migration is introduced.

### Cancellation

CancellationToken is propagated to all
asynchronous database operations.

### Deferred Features

HTTP endpoint registration, query string
binding, authentication enforcement and
HTTP response mapping remain deferred
to Task 25.02.04.

## Workspace Listing HTTP Integration — Task 25.02.04

### Controller

WorkspacesController introduces a GET action
for /api/v1/workspaces.

The controller binds WorkspaceListRequest
from query string parameters using FromQuery.

ApiController provides automatic model
binding and validation error handling.

### Request Pipeline

```mermaid
flowchart TD
    A[HTTP GET Workspaces] --> B[Identity Authentication]
    B --> C[Authorization]
    C --> D[Query Model Binding]
    D --> E[WorkspacesController.List]
    E --> F[IWorkspaceService.ListAsync]
    F --> G[WorkspaceService]
    G --> H[PostgreSQL]
    H --> I[WorkspaceListResult]
    I --> J[HTTP Response Mapping]
```

### Identity and Authorization

The controller obtains the user identifier
from ClaimTypes.NameIdentifier.

Empty and invalid identifiers are rejected.

The application service verifies user existence
and scopes the database query to eligible memberships.

No caller-provided tenant context is trusted
to determine listing visibility.

### Response Mapping

- Successful WorkspaceListResult -> HTTP 200.
- VALIDATION_FAILED -> HTTP 400.
- UNAUTHORIZED -> HTTP 401.
- Unexpected failures -> global exception handler.

Successful responses expose PagedResponse
without the application-level result wrapper.

### Security Infrastructure

Existing Identity authentication, authorization,
antiforgery configuration, ProblemDetails
and no-store middleware are reused.

GET listing does not require antiforgery tokens.

POST workspace creation retains its existing
antiforgery protection.

### Testing

Controller unit tests validate result mapping
and identity handling.

HTTP integration tests use WebApplicationFactory,
Identity authentication and PostgreSQL Testcontainers.

An isolated failure injection test verifies
sanitized HTTP 500 handling.

No changes to dependency injection registration,
database schema or frontend architecture are introduced.

## Workspace Context Architecture — Task 25.03

Status: Planned.

### Architecture Decision

Workspace context shall be persisted on the server and scoped
to an individual authentication session.

The authenticated user may maintain multiple independent
sessions with different active workspaces.

### Request Flow

Next.js Frontend
-> WorkspacesController
-> IWorkspaceContextService
-> WorkspaceContextService
-> ApplicationDbContext
-> PostgreSQL

### Responsibilities

#### API Layer

- Authenticate incoming requests.
- Validate request DTOs and headers.
- Enforce antiforgery requirements.
- Map service outcomes to HTTP responses.

#### Application Layer

- Define workspace context contracts.
- Define service interfaces and result models.
- Define business validation requirements.

#### Infrastructure Layer

- Resolve trusted session identity.
- Validate active session state.
- Validate workspace membership.
- Persist workspace context.
- Apply atomic concurrency control.

### Session Lifecycle

1. Generate a new session identifier after successful login.
2. Associate the identifier with the authenticated user.
3. Store authoritative session state on the server.
4. Initialize an empty workspace context.
5. Validate session state during authenticated requests.
6. Revoke session and context during logout.
7. Reject expired or revoked sessions.

Cookie renewal must preserve the existing session identifier.

A new login must create a new session identifier.

Session expiration must remain consistent with the existing
authentication policy. A new absolute lifetime is not
introduced by this design task.

### Context Consistency

Workspace selection does not grant authorization.

Every workspace-scoped resource operation must independently
validate current membership and required permissions.

Session revocation, membership changes and context mutations
must be coordinated to prevent unauthorized state changes.

### Active Membership Validation — Task 25.03.03

The Application layer defines IWorkspaceMembershipValidator to resolve a workspace available to an authenticated user.

The existing WorkspaceService implements this contract alongside IWorkspaceService.

Both interfaces resolve to the same scoped WorkspaceService instance.

The membership resolver reuses QueryActiveMemberships and additionally filters by the requested WorkspaceId.

The database query projects only the workspace identifier, name and membership role.

A successful lookup returns ActiveWorkspaceResponse. An unavailable workspace returns null.

Workspace creator identity alone does not grant access. Current active membership is required.

This resolver does not establish an authentication session, persist workspace context or guarantee atomic authorization for subsequent mutations.

No database schema or API contract changes are introduced by Task 25.03.03.

### Task 25.03.04 — Workspace Context Service

The Application layer defines IWorkspaceContextService and IAuthenticationSessionService.

The Infrastructure layer implements both contracts using ApplicationDbContext.

WorkspaceContextService supports:

- Reading the current session context.
- Selecting and switching workspaces.
- Clearing the selected workspace.
- Current-version no-op operations.
- Stale-version conflict detection.
- Context version exhaustion handling.

Transactions acquire locks in the following order:

1. Authentication session.
2. Workspace context.
3. Target workspace.
4. Target workspace membership.

The existing membership validator is reused within the same scoped DbContext.

GET operations hide unavailable workspaces without automatically changing the persisted selection or context version.

AuthenticationSessionService provides server-generated session identifiers and transactional revocation.

The existing authentication cookie issuance, renewal and logout pipeline has not yet been integrated with the new session service.

No context HTTP endpoint may be enabled until trusted session lifecycle integration is complete.

### Authentication Session Integration

AuthenticationService coordinates password validation, session creation and cookie issuance.

SessionClaims provides centralized extraction of trusted user and session identifiers.

AuthenticationSessionService manages session creation, validation, renewal and revocation.

SessionCookieEvents coordinates database-backed session validation with ASP.NET Core Identity cookie authentication.

Session and context renewal follow the existing database locking order.

No workspace context HTTP endpoints are introduced by this implementation.
