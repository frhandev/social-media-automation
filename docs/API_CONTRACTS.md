# SocialFlow AI — REST API Contracts v1

## Implemented Media API — Task 26

This section supersedes the earlier proposed media
endpoint catalog and MediaResponse schema.

| Method | Endpoint | Access | Success |
| --- | --- | --- | --- |
| GET | /api/v1/media | Active member | 200 |
| POST | /api/v1/media | Owner + CSRF | 201 |
| GET | /api/v1/media/{id} | Active member | 200 |
| GET | /api/v1/media/{id}/content | Active member | 200 / 206 |
| DELETE | /api/v1/media/{id} | Owner + CSRF | 204 |

Authentication and X-Workspace-Id are required.
Upload and deletion require X-CSRF-TOKEN.

Upload uses multipart/form-data with exactly one
nonempty file field named file.

MediaResponse fields:

- id
- workspaceId
- originalFileName
- mediaType: image or video
- mimeType
- sizeBytes
- createdAtUtc
- updatedAtUtc

Listing uses page and pageSize, optional type and search.
Default page: 1. Default page size: 20. Maximum: 100.

Ordering: createdAtUtc DESC, id DESC.

The list uses PagedResponse with items, page, pageSize,
totalItems and totalPages.

Applicable failure responses include 400, 401, 403,
404, 413, 415, 416 and 429.

The private content endpoint replaces download-url.
Storage paths and storage keys are not exposed.
Post attachment contracts remain outside this milestone.

See [Media Implementation](MEDIA_IMPLEMENTATION.md).

## Workspace Settings — Task 25.04.01

The workspace settings backend and typed frontend API
client support reading and updating basic settings for
the authenticated session's active workspace.

### Endpoints

| Method | Endpoint         | Authorization                 | Response              |
| ------ | ---------------- | ----------------------------- | --------------------- |
| GET    | /workspaces/{id} | Active Owner, Admin or Member | 200 WorkspaceResponse |
| PATCH  | /workspaces/{id} | Active Owner only             | 200 WorkspaceResponse |

Both endpoints require a valid authenticated session,
an active workspace context and a matching
X-Workspace-Id header.

PATCH also requires the existing antiforgery token
and a strong If-Match revision tag.

### UpdateWorkspaceRequest

- name: optional, nonblank, maximum 120 characters.
- timeZone: optional, supported IANA time zone or UTC,
  maximum 64 characters.
- At least one field must be provided.
- Explicit null values are invalid.
- Unknown JSON properties are rejected.
- Omitted fields retain their existing values.
- Values are normalized before persistence.

### Workspace Version

GET and successful PATCH return ETag: "rev-N".

A missing If-Match header returns HTTP 428.
An invalid revision format returns HTTP 400.
A stale revision returns HTTP 412.

A successful material change increments Workspace.Version
once and updates UpdatedAtUtc.

A current-version no-op does not increment the version.

Workspace.Version and WorkspaceContext.ContextVersion
remain independent.

### Authorization Errors

- 401: invalid authenticated session.
- 403: active Admin or Member attempts an update.
- 404: workspace unavailable, inactive, disabled,
  membership revoked or route/header mismatch.

The same unavailable response is used for inaccessible
and nonexistent workspaces.

The existing WorkspaceResponse contract is reused.
Responses use Cache-Control: no-store.

Settings UI integration and frontend context synchronization are implemented in Task 25.04.02. Explicit conflict recovery reloads settings and revalidates the active context. The API contract is unchanged.

## Current Workspace Context Contract Status

The workspace context API and frontend integration are implemented through Task 25.03.15.

The following endpoints remain unchanged:

- GET /api/v1/workspaces/context
- PUT /api/v1/workspaces/context
- DELETE /api/v1/workspaces/context

Unsafe context mutations require the existing CSRF token and X-Workspace-Context-Version header.

The backend remains authoritative for session validity, membership authorization and context version validation.

The frontend implements context restoration, workspace selection, switching, reconciliation and protected-route integration.

Earlier pending frontend integration statements are historical and are superseded by this implementation status.

No API contract changes are introduced by Tasks 25.03.16–25.03.20.

Business resource endpoints must independently enforce workspace ownership and operation-specific authorization.

## Current contract status — Task 25.02.13 (2026-12-18)

The implemented workspace API surface includes:

- POST /api/v1/workspaces
- GET /api/v1/workspaces/status
- GET /api/v1/workspaces

All three operations require Identity authentication.

Workspace creation requires a valid antiforgery
token. Workspace status and workspace listing are
read-only operations and do not require CSRF tokens.

None of these operations requires an active
X-Workspace-Id context.

Creation returns HTTP 201 with the six-field
WorkspaceResponse, ETag "rev-1" and
Cache-Control: no-store.

The Location header remains deferred until
the workspace details endpoint is implemented.

Workspace status returns HTTP 200 with a
boolean hasWorkspace property.

Workspace listing returns HTTP 200 with
items, page, pageSize, totalItems and totalPages.

Listing results and pagination totals are
restricted to active memberships in non-disabled
workspaces belonging to the authenticated user.

Invalid pagination returns HTTP 400.

Missing, invalid or nonexistent authenticated
identity returns HTTP 401 for otherwise valid requests.

Unexpected failures return sanitized HTTP 500
ProblemDetails responses.

All workspace responses are non-cacheable.

Workspace selection, workspace switching, details,
settings concurrency and reusable resource-level
tenant authorization remain pending.

Historical task records are retained below.

Workspace creation continues to reject invalid
DTO and antiforgery requests with HTTP 400.
Unknown JSON fields cannot override server-controlled
identity, roles or workspace versions.
Multiple workspace creations are allowed;
server-side creation idempotency is not implemented.

Workspace status checks for a non-revoked
membership in a non-disabled workspace.
It exposes no workspace identifiers.

The task-specific contract sections below
describe implementation snapshots. The
Task 25.02.04 endpoint contract represents
the current workspace listing behavior.

The HTTP contract has not changed since Task 25.02.04. The typed frontend client (25.02.05), real listing integration (25.02.07) and UI refinements (25.02.08) consume it; no new API or database migration was introduced by Tasks 25.02.09–25.02.13.

Pagination constraints and examples are in [Workspace Listing Endpoint](#workspace-listing-endpoint--task-250204). Counts and items are scoped to active memberships; an out-of-range valid page is an empty 200 response, not a validation error. See [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md) for developer-reported regression/security evidence and known limitations.

**Task:** #22 design baseline · Implementation and verification status through #25.02.12; documentation #25.02.13 · **Base path:** `/api/v1` · Original design baseline: `a89903237de5`

## Historical authentication verification - Task 24

The following records are retained as historical
verification snapshots. Their test totals and
approval states refer to the revisions reviewed
at the time, not the current workspace milestone.

**Historical status (2026-12-04):** Task #24.18 (Protected Routes & Final Testing) passed integrated static source review within the local development scope at `7df909bf495d4e59be64d793a5e5cd15ab93afb1` on 2026-12-04. The developer marked Task #24 complete. Earlier isolated frontend verification passed 220/220 cases (including 53/53 route-helper cases); the last detailed backend baseline was 82/82. The expected combined suite contains 302 cases. Fresh project-local regression, lint/type/build, live HTTP smoke, browser checks and dependency audit results for the reviewed revision have not been supplied. GitHub returned zero check runs. Merge approval remains conditional on recording successful final local verification; production deployment is not approved.

Task #24.17 (AuthContext & Session Management) passed corrective static review within scope at `956bda33332f19c5b819d21c1bc189f3175d7d46`. The supplied developer-local log records 167/167 frontend tests and successful TypeScript and Next.js production build on 2026-12-04. The initial lint run had two unused-import warnings, both corrected in source. The developer reports subsequent checks, backend and manual verification successful. Fresh detailed backend and clean-lint transcripts were not supplied; previous backend baseline is 82/82. Independent CI remains unconfirmed. Route protection remains #24.18.

Task #24.16 (Recovery & Confirmation UI Integration) passed static review within scope at `9c4518ecf512962ba056710190a2eed612a76565`. Developer-reported local verification on 2026-12-04: 36/36 auth API, 37/37 form-helper, 55/55 recovery and 82/82 backend regression cases passed (210/210 automated cases). Frontend lint, TypeScript and Next.js production build succeeded; the developer reported the entire manual browser/Mailpit checklist successful. Independent CI and per-case manual evidence remain unconfirmed. AuthContext and route protection remain #24.17–#24.18.

Task #24.15 (Login & Register Forms Integration) passed static code review within scope at `0f68d55d839bf3b01aca96b35089bf0496a11553`. Developer-reported local verification on 2026-12-04: 36/36 API tests, 37/37 form-helper tests and 82/82 backend regression tests passed (155/155 total). Frontend lint, TypeScript, Next.js production build and the manual browser checklist were reported successful. Independent CI and detailed manual evidence are not confirmed. Recovery/confirmation UI, AuthContext and route protection remain #24.16–#24.18.

Task #24.14 (Frontend Auth API Service) passed final static review within scope at `2e4db94ccb4455329e328a171898071147099c62`. Developer-reported project-local verification on 2026-12-04: 36/36 frontend auth tests, 82/82 backend regression tests, lint, TypeScript and Next.js production build succeeded. A supplied browser-console capture shows all six expected status codes through the same-origin proxy. Independent CI is not confirmed. Real forms, AuthContext and server-side route protection remain planned for #24.15–#24.18.

Task #24.13 passed final static code/security review within its scope at `05e5b98f248cb8f0bcfef1bd115995af234c95e7`. The developer reported 4/4 corrective cases, 21/21 confirmation cases, 20/20 recovery cases and 82/82 backend cases, plus frontend checks, manual verification and no vulnerable packages reported by NuGet against its configured sources. Independent CI was not confirmed.

Task #24.12 (Forgot Password & Reset Password APIs) passed final static code/security review within its scope at `ad29287146aaba88aac4a81ad72a8fb757468026`. The initial review at `3e5f27de83f922aeeb4f7c3feea23ad96903229f` identified the per-email Retry-After header and worker exception-handling issues. Corrective local verification recorded 3/3 new cases, 20/20 recovery cases, 61/61 full backend cases and no vulnerable packages reported by the configured NuGet sources. Independent CI was not confirmed.

Task #24.11 (Email Service & Mailpit Integration) passed final static review at `823dd7a1e4a88bde721fffb85a2f837b20a9ba0c`. The original implementation is at `bbdf14be79f180b2f851c4728437d97b4178fcaa`; linked caller cancellation and its regression test were reviewed at `1905296a25c70cfd8e56a03165cca75895266789`. Local evidence includes 7/7 email tests and two consecutive 41/41 regression runs. The readiness correction and its documentation were approved within the milestone scope.

Task #24.10 (Logout API) is complete. Static code and security reviews passed within the task scope for the implementation at `0190b9175e9c2a6e4febfbb21bf96e13623e40d0`, tests and documentation at `af03e6a4df9361cd5f3782f88745d651af608258`, and corrective commit `ba724a58a9d3e1e050f4aa65021579218040d296`. Local verification on 2026-12-02 recorded 7/7 logout tests and 34/34 full regression tests.

Task #24.09 (Current User API) is complete. The developer reported local verification on 2026-12-02 with 27/27 post-fix regression tests passing. GitHub static code review and security review within the task scope were approved for commit `ca1f55c091570d68c13b1e0820ab7466eb59ed21` on `feature/authentication`. CSRF, registration, login and request rate limiting were reviewed through #24.08 (`076427a`). Other authentication and business endpoints remain planned unless separately implemented.

**Related:** [Architecture](BACKEND_ARCHITECTURE.md) · [Database](DATABASE_DESIGN.md) · [Security](SECURITY_DESIGN.md) · [Frontend flow](FRONTEND_FLOW.md)

## 1. Wire protocol and invariants

- Browser API calls use the same-origin `/api/v1/*` proxy to ASP.NET Core (local HTTP, intended production HTTPS). Server-side session and onboarding checks use the validated backend origin and forward selected Identity cookies. JSON: `Content-Type: application/json`; future media upload uses streaming `multipart/form-data`.
- **Identity**: ASP.NET Core Identity cookie authentication with an opaque, Data Protection-protected authentication ticket (`HttpOnly`, Secure in production), sent automatically via same origin. No JWT in browser local storage. Login issues a non-persistent browser session cookie. `GET /auth/me` resolves the authenticated user ID from the protected identity and returns current database-backed profile data, not secrets. Server-side session tracking/revocation and an absolute session lifetime are not yet implemented.
- **CSRF**: obtain `GET /auth/csrf` and attach `X-CSRF-TOKEN` to unsafe methods (`POST`, `PATCH`, `PUT`, `DELETE`) including login/register/logout. Obtain a fresh request token after successful login or logout because antiforgery validation depends on the authenticated identity. OAuth callback uses one-time validated state.
- **Current user (#24.09):** `GET /auth/me` requires a valid authenticated principal and an existing user. No caller-supplied user ID, request body, workspace header or CSRF request token is required. Auth responses reaching the auth-path middleware are marked `Cache-Control: no-store`, including authorization failures. The reviewed cookie challenge and forbid handlers return `401` and `403`, respectively, without a `Location` header.
- **Authentication abuse controls (#24.08):** Identity account lockout and separate fixed-window request quotas for login and registration. A rejected request returns `429 RATE_LIMITED`, with `Retry-After` in seconds when available and `Cache-Control: no-store`. Limits are local to a single API instance and keyed by the observed connection address, not a verified end-user IP behind a proxy. See §5 and [Security](SECURITY_DESIGN.md).
- **Tenancy (planned resource-level policy)**: future workspace-scoped endpoints require `X-Workspace-Id: <uuid>` and server-verified active membership/role. Auth, `POST /workspaces`, `GET /workspaces/status` and `GET /workspaces` do not require this header. Future routes with a workspace ID in the URL must also validate the selected header workspace. The current status endpoint is an existence check, not tenant authorization.
- **IDs**: UUID strings; times are UTC RFC 3339 with `Z`, e.g. `2026-11-12T17:00:00Z`; Workspace listing cards render creation dates in UTC. Future workspace-local business views use the workspace IANA timezone (`Europe/Istanbul` default). Local day filters are `YYYY-MM-DD` with `timeZone` resolved by workspace.
- **Pagination**: `page` starts at 1, `pageSize` defaults to 20 and max 100; stable sort by `createdAtUtc DESC,id DESC`; return `{items,page,pageSize,totalItems,totalPages}`. Validate query enums, integer bounds, and date ordering.
- **Authorization roles**: Owner/Admin can manage workspace accounts and credentials, Member can create/update own or workspace content and schedule when granted **publisher** permission. For initial MVP, `owner` alone can connect/publish; advanced permission grants deferred. This avoids allowing every member to upload to the owner's channel by default.
- **Optimistic concurrency (planned update endpoints)**: future workspace/settings, post and scheduling mutations use `If-Match: "rev-N"` from `ETag`/DTO `version`; missing precondition → `428`, stale version → `412`. Workspace creation does not require `If-Match`; it returns the initial version and ETag.
- **Idempotency**: schedule, publish-now and retry require `Idempotency-Key: <random opaque value>`; same key/payload returns previous result, key reused with different payload → `409`. It does not guarantee exactly-once remote upload.
- For future tenant-resource endpoints, every response containing a protected resource must be filtered by authorized workspace and all secret/session/token fields must be **omitted**. The implemented workspace listing is membership-scoped; broader resource-level authorization is not yet implemented. Unauthenticated → `401`; not a member of requested workspace → `403`; a resource ID outside the authorized workspace → `404` to avoid revealing existence.
- **MVP column** in the catalog means the endpoint is planned for the first YouTube vertical slice; **later** means contract reserved, not offered until implemented.

## 2. Endpoint catalog

Legend: `Public` anonymous; `User` authenticated; `Owner` workspace owner (MVP); `Publisher` owner for MVP, potentially extended later; `WS` requires `X-Workspace-Id`; `{id}` UUID.

| HTTP   | Endpoint (prefix `/api/v1`)         | Auth                    | Request DTO / purpose                              | Success                                          | Scope                                                    |
| ------ | ----------------------------------- | ----------------------- | -------------------------------------------------- | ------------------------------------------------ | -------------------------------------------------------- | --- | ----- |
| GET    | `/auth/csrf`                        | Public                  | Issue antiforgery token                            | 200 `CsrfResponse`                               | MVP (implemented)                                        |
| POST   | `/auth/register`                    | Public + CSRF           | `RegisterRequest`                                  | 201 `UserResponse`; no automatic login           | MVP (implemented)                                        |
| POST   | `/auth/login`                       | Public + CSRF           | `LoginRequest`                                     | 200 `UserResponse` + authentication cookie       | MVP (implemented)                                        |
| POST   | `/auth/logout`                      | User + CSRF             | none                                               | 204 No Content                                   | MVP (implemented)                                        |
| GET    | `/auth/me`                          | User                    | none                                               | 200 `UserResponse`                               | MVP (implemented)                                        |
| POST   | `/auth/forgot-password`             | Public + CSRF           | `ForgotPasswordRequest`                            | 202 generic acknowledgment                       | MVP (developer-reported implemented; local tests passed) |
| POST   | `/auth/reset-password`              | Public + CSRF           | `ResetPasswordRequest`                             | 204 No Content                                   | MVP (developer-reported implemented; local tests passed) |
| POST   | `/auth/confirm-email`               | Public + CSRF           | `ConfirmEmailRequest`                              | 204 No Content                                   | MVP (implemented #24.13; static review approved)         |
| POST   | `/auth/resend-confirmation`         | Public + CSRF           | `ResendConfirmationRequest`                        | 202 generic acknowledgment                       | MVP (implemented #24.13; static review approved)         |
| GET    | `/workspaces`                       | User                    | page/pageSize                                      | 200 `PagedResponse<WorkspaceResponse>`           | Implemented (#25.02.04)                                  |
| POST   | `/workspaces`                       | User + CSRF             | `CreateWorkspaceRequest`                           | 201 `WorkspaceResponse` + ETag                   | Implemented (#25.01)                                     |
| GET    | `/workspaces/status`                | User                    | Active membership existence                        | 200 `WorkspaceStatusResponse`                    | Implemented (#25.01.12)                                  |
| GET    | `/workspaces/{id}`                  | User, active member, WS | workspace ID                                       | 200 `WorkspaceResponse`                          | Implemented (25.04.01)                                   |
| PATCH  | `/workspaces/{id}`                  | Owner + CSRF, WS        | `UpdateWorkspaceRequest`, If-Match                 | 200 `WorkspaceResponse`                          | Implemented (25.04.01)                                   |
| GET    | `/workspaces/{id}/members`          | Owner, WS               | page/pageSize                                      | 200 `Paged<MemberResponse>`                      | Later                                                    |
| POST   | `/workspaces/{id}/members`          | Owner + CSRF, WS        | invitation/role DTO                                | 202                                              | Later                                                    |
| PATCH  | `/workspaces/{id}/members/{userId}` | Owner + CSRF, WS        | `ChangeRoleRequest`, If-Match                      | 200 `MemberResponse`                             | Later                                                    |
| GET    | `/media`                            | User, WS                | page, status, type, search, sort                   | 200 `Paged<MediaResponse>`                       | MVP                                                      |
| POST   | `/media`                            | Publisher + CSRF, WS    | streamed multipart `file`                          | 201/202 `MediaResponse`                          | MVP                                                      |
| GET    | `/media/{id}`                       | User, WS                | ID                                                 | 200 `MediaResponse`                              | MVP                                                      |
| GET    | `/media/{id}/download-url`          | User, WS                | ID                                                 | 200 `{url,expiresAtUtc}` short-lived private URL | MVP                                                      |
| DELETE | `/media/{id}`                       | Owner + CSRF, WS        | ID, If-Match                                       | 204 (eligible only)                              | Later                                                    |
| GET    | `/posts`                            | User, WS                | page, search, status, platform, from/to            | 200 `Paged<PostSummaryResponse>`                 | MVP                                                      |
| POST   | `/posts`                            | Publisher + CSRF, WS    | `CreatePostRequest`                                | 201 `PostDetailResponse`                         | MVP                                                      |
| GET    | `/posts/{id}`                       | User, WS                | ID                                                 | 200 `PostDetailResponse`                         | MVP                                                      |
| PATCH  | `/posts/{id}`                       | Publisher + CSRF, WS    | `UpdatePostRequest`, If-Match                      | 200 `PostDetailResponse`                         | MVP                                                      |
| DELETE | `/posts/{id}`                       | Owner + CSRF, WS        | ID, If-Match                                       | 204 for eligible unsubmitted draft               | Later                                                    |
| GET    | `/social-accounts`                  | User, WS                | platform, status                                   | 200 `SocialAccountResponse[]`                    | MVP                                                      |
| POST   | `/social-accounts/youtube/connect`  | Owner + CSRF, WS        | `{returnPath}` allowlisted                         | 200 `AuthorizationUrlResponse`                   | MVP                                                      |
| GET    | `/integrations/youtube/callback`    | Signed OAuth state      | Google `code,state` or `error,state`               | 303 to allowlisted frontend route                | MVP                                                      |
| DELETE | `/social-accounts/{id}`             | Owner + CSRF, WS        | disconnect/revoke                                  | 204                                              | MVP                                                      |
| POST   | `/posts/{id}/schedule`              | Publisher + CSRF, WS    | `SchedulePostRequest` + If-Match + Idempotency-Key | 202 `ScheduleResponse`                           | MVP                                                      |
| POST   | `/posts/{id}/publish`               | Publisher + CSRF, WS    | `PublishPostRequest` + If-Match + Idempotency-Key  | 202 `ScheduleResponse`                           | MVP                                                      |
| GET    | `/publications`                     | User, WS                | page, postId, platform, status, dateFrom/dateTo    | 200 `Paged<PublicationResponse>`                 | MVP                                                      |
| GET    | `/publications/{id}`                | User, WS                | ID                                                 | 200 `PublicationDetailResponse` incl. attempts   | MVP                                                      |
| POST   | `/publications/{id}/retry`          | Publisher + CSRF, WS    | `RetryPublicationRequest` + Idempotency-Key        | 202 `PublicationResponse`                        | MVP                                                      |
| POST   | `/publications/{id}/cancel`         | Publisher + CSRF, WS    | `{reason?}` + If-Match                             | 202 `PublicationResponse`                        | MVP                                                      |
| PATCH  | `/publications/{id}/schedule`       | Publisher + CSRF, WS    | `{scheduledAtUtc}` + If-Match                      | 200 `PublicationResponse`                        | Later                                                    |
| GET    | `/analytics/overview`               | User, WS                | from, to, platform                                 | 200 `AnalyticsOverviewResponse`                  | Later                                                    |
| GET    | `/analytics/daily`                  | User, WS                | from, to, platform, postId                         | 200 `AnalyticsDailyResponse[]`                   | Later                                                    |
| GET    | `/analytics/top-posts`              | User, WS                | from, to, platform, limit<=20                      | 200 `TopPostResponse[]`                          | Later                                                    |
| GET    | `/health/live`                      | Infrastructure          | no private data                                    | 200                                              | MVP                                                      |
| GET    | `/health/ready`                     | Internal/ops only       | DB, queue and storage checks                       | 200/503                                          | MVP                                                      |

**No unimplemented endpoints should falsely return demo success.** `Later` endpoints should not be mapped until that functionality exists; the frontend continues to show mock/demo state. For `/auth/register`, the implemented contract chooses **no automatic login** and `201 UserResponse`, followed by explicit login via the implemented `/auth/login` endpoint. The new user has `emailConfirmed: false`. Email verification must be required before connecting/publishing in a public deployment; local test policy may use confirmed test users. #24.13 adds local registration confirmation and resend; production mail delivery remains deferred.

## 3. Core DTO shapes and validation

### Authentication & workspace

| DTO                                | Fields and validation                                                                                                                                                                                                                                                                                                                          |
| ---------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `CsrfResponse`                     | `csrfToken: string` opaque, non-secret session-bound anti-forgery token                                                                                                                                                                                                                                                                        |
| `RegisterRequest`                  | `fullName` required, 1–120 chars; `email` required, syntactically valid, max 254, normalized/unique; `password` required, 12–128 chars, at least one uppercase letter, lowercase letter, digit and non-alphanumeric character per Identity policy; `confirmPassword` checked client-side only, not part of the server DTO; never echo password |
| `LoginRequest`                     | `email` required, syntactically valid, max 254 chars; `password` required, max 128 chars; no registration minimum-length or complexity check at login; generic credential failure messages; `lockoutOnFailure: true`; Identity account lockout and a separate observed-connection-IP request quota (10/minute) in #24.08                       |
| `UserResponse`                     | `id`, `fullName`, `email`, `emailConfirmed`; **no hash, tokens, security stamps**                                                                                                                                                                                                                                                              |
| `ForgotPasswordRequest`            | `email` required, syntactically valid, max 254 chars; generic 202 for admitted addresses; 400/429/503 as specified                                                                                                                                                                                                                             |
| `ResetPasswordRequest`             | `email` required, valid, max 254; `resetToken` required, Base64URL, max 2048; `newPassword` required, 12–128 chars plus Identity complexity; 30-minute token bound to user/purpose/security stamp; never log secrets                                                                                                                           |
| `ConfirmEmailRequest`              | `userId` required non-empty UUID; `confirmationToken` required, Base64URL, max 2048 chars; 24-hour dedicated Identity token; never log token                                                                                                                                                                                                   |
| `ResendConfirmationRequest`        | `email` required, syntactically valid, max 254 chars; generic acknowledgment on admission                                                                                                                                                                                                                                                      |
| `CreateWorkspaceRequest`           | Required nonblank `name` (raw length 1–120; no NUL); optional `timeZone` (null/omitted defaults to Europe/Istanbul; raw length max 64; supported IANA ID or UTC). Validate before trimming.                                                                                                                                                    |
| `WorkspaceResponse`                | `id`, `name`, `timeZone`, `currentUserRole`, `version`, `createdAtUtc`; creation returns role `owner`, version `1`.                                                                                                                                                                                                                            |
| `WorkspaceStatusResponse`          | `hasWorkspace: boolean`; no identifiers or membership list.                                                                                                                                                                                                                                                                                    |
| `WorkspaceListRequest`             | `page`: integer >= 1 (default 1); `pageSize`: integer 1–100 (default 20); offset must fit Int32.                                                                                                                                                                                                                                               |
| `PagedResponse<WorkspaceResponse>` | `items`, `page`, `pageSize`, `totalItems`, `totalPages`; the six-field item shape above is reused.                                                                                                                                                                                                                                             |
| `UpdateWorkspaceRequest`           | optional `name`, `timeZone`; at least one field; If-Match required                                                                                                                                                                                                                                                                             |
| `MemberResponse`                   | `userId`, `displayName`, `role`, `joinedAtUtc`, `revokedAtUtc?`                                                                                                                                                                                                                                                                                |

### Media, post and content

| DTO                        | Fields and validation                                                                                                                                                                                                           |
| -------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `MediaResponse`            | `id`, `originalFilename`, `type`, `mimeType`, `sizeBytes`, `status`, `durationMs?`, `width?`, `height?`, `uploadedAtUtc`, `version`; **no storageKey**                                                                          |
| `CreatePostRequest`        | `title` 1–200; `description?` ≤5000; `mediaId?` UUID within workspace, `platformContents` array (can be empty for draft)                                                                                                        |
| `UpdatePostRequest`        | partial `title`,`description`,`mediaId`,`platformContents`; only draft/ready; `version` check; changing approved content requires explicit new approval in future                                                               |
| `PlatformContentDto`       | `platform` enum youtube/tiktok/instagram, `title?`, `body`, `tags: string[]`, `callToAction?`; uniquely one entry/platform; on YouTube publish title 1–100, description ≤5000, tags provider limits enforced by YouTube adapter |
| `PostSummaryResponse`      | `id`, `title`, `mediaId?`, `platforms`, `createdAtUtc`, `scheduledAtUtc?`, `displayStatus` derived, `version`                                                                                                                   |
| `PostDetailResponse`       | summary + `description`, `workflowStatus`, `platformContents`, `publications: PublicationResponse[]`, `updatedAtUtc`                                                                                                            |
| `SocialAccountResponse`    | `id`, `platform`, `displayName`, `providerAccountId` (public channel id only), `status`, `scopes` non-secret, `lastVerifiedAtUtc?`; never credentials                                                                           |
| `AuthorizationUrlResponse` | `authorizationUrl` limited to trusted Google origin and short-lived state; must not be persisted in logs                                                                                                                        |

### Schedule and publications

| DTO                         | Fields and validation                                                                                                                                                                                                                                                    |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `SchedulePostRequest`       | `scheduledAtUtc` future RFC3339 UTC, `targets: [{socialAccountId,platform}]` (MVP exactly one YouTube target), `privacyStatus: private/unlisted/public`, `approval: true`; server verifies media READY, account CONNECTED, YouTube content valid, membership and consent |
| `PublishPostRequest`        | same target/approval/visibility fields, without scheduledAtUtc; immediate queue, not synchronous network upload                                                                                                                                                          |
| `ScheduleResponse`          | `postId`, `publications: PublicationResponse[]`, `acceptedAtUtc`, `status: accepted`                                                                                                                                                                                     |
| `PublicationResponse`       | `id`, `postId`, `socialAccountId`, `platform`, `status`, `scheduledAtUtc?`, `publishedAtUtc?`, `providerPostId?`, `providerProcessingStatus?`, `attemptCount`, `version`, `lastErrorCode?`, `canRetry`, `canCancel`                                                      |
| `PublicationDetailResponse` | `PublicationResponse` plus `attempts: AttemptResponse[]` (sanitized) and approved content summary; `needs_review` is a visible status                                                                                                                                    |
| `AttemptResponse`           | `id`, `attemptNo`, `status`, `startedAtUtc`, `endedAtUtc?`, `errorCode?`, `sanitizedMessage?`, `retryable?`; **no session URI/token**                                                                                                                                    |
| `RetryPublicationRequest`   | `acknowledgePreviousFailure: true`; only definitive retryable `failed` state, never `published/needs_review` without reconciliation                                                                                                                                      |

### Analytics (deferred)

| DTO                         | Fields and validation                                                                                                                      |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| `AnalyticsOverviewResponse` | `period: {from,to,timeZone}`, `views`, `likes`, `comments`, `sharesAvailable`, `sharesMissingCount`, `engagementRate?` where no views→null |
| `AnalyticsDailyResponse`    | `date: YYYY-MM-DD`, `platform`, `publicationId`, `views`, `likes`, `comments`, `shares: number\|null`                                      |
| `TopPostResponse`           | `postId`, `title`, `platforms`, `views`, `engagements`, `engagementRate?`                                                                  |

**Frontend auth compatibility note:** registration forms must align with the implemented 12–128-character Identity password policy, and login forms with the email/password length limits. The reset API now enforces the same 12–128-character length and Identity complexity rules. Align the future reset form with these server rules; `/reset-password` and `/confirm-email` remain planned, as does real form integration.

**Important frontend migration:** current Next.js `PostRow.status` is a demo aggregate; future API uses `displayStatus` derived from Publications. `mediaId`, IDs, publication IDs and platform content must remain consistent across Dashboard/Posts/Calendar/Publishing/Analytics. Replace mocked persistence and mocked auth only when server-backed endpoints exist.

## 4. Concrete request/response examples

### 4.0 Register a user (#24.06)

First call `GET /api/v1/auth/csrf` and retain the antiforgery cookie through the same-origin browser session. Send the returned `csrfToken` in `X-CSRF-TOKEN`.

```http
POST /api/v1/auth/register
Content-Type: application/json
X-CSRF-TOKEN: <antiforgery-token>
Cookie: __Host-socialflow-csrf=<antiforgery-cookie>

{
  "fullName": "Alex Morgan",
  "email": "alex@example.com",
  "password": "ExamplePass123!"
}
```

The cookie name shown is for HTTPS production. Local development uses `socialflow-csrf-dev`. All values in these examples are illustrative.

Response `201 Created`:

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "fullName": "Alex Morgan",
  "email": "alex@example.com",
  "emailConfirmed": false
}
```

Registration stores a user through ASP.NET Core Identity `UserManager.CreateAsync(user, password)`. The server trims the name and email, generates an internal username from the user's UUID, and relies on Identity for password hashing and email normalization. PostgreSQL enforces a unique `EmailIndex` on `NormalizedEmail`. No authentication cookie or JWT is issued, and no workspace is created automatically. The response must not include a password, password hash, security stamp, or authentication token. Registration and CSRF token responses are not cacheable.

### 4.0.1 Sign in (#24.07)

First call `GET /api/v1/auth/csrf` and retain the antiforgery cookie in the same-origin browser session. Send the returned request token in `X-CSRF-TOKEN`.

```http
POST /api/v1/auth/login
Content-Type: application/json
X-CSRF-TOKEN: <antiforgery-token>
Cookie: __Host-socialflow-csrf=<antiforgery-cookie>

{
  "email": "alex@example.com",
  "password": "ExamplePass123!"
}
```

Response `200 OK` with `UserResponse`:

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "fullName": "Alex Morgan",
  "email": "alex@example.com",
  "emailConfirmed": false
}
```

Illustrative production response header (HTTPS):

```http
Set-Cookie: __Host-socialflow=<opaque-protected-ticket>; Path=/; Secure; HttpOnly; SameSite=Lax
```

In development the authentication cookie is named `socialflow-dev`, the antiforgery cookie is named `socialflow-csrf-dev`, and `CookieSecurePolicy.SameAsRequest` applies. Production uses `__Host-socialflow` and `__Host-socialflow-csrf`, `SecurePolicy.Always`, `Path=/`, and no Domain attribute. The antiforgery cookie uses `HttpOnly` and `SameSite=Strict`; the authentication cookie uses `HttpOnly` and `SameSite=Lax`.

**Implemented behavior:**

- The service trims the email and uses `UserManager.FindByEmailAsync` for normalized lookup, then `SignInManager.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: true)` for existing users.
- Login verifies the stored password hash through Identity. Passwords are not returned, stored in plaintext or trimmed. The response excludes password hashes, security stamps and authentication tokens.
- `isPersistent: false` produces a non-persistent browser session cookie (no Remember Me option). The authentication ticket has an eight-hour expiration with sliding renewal configured; a seven-day absolute session lifetime and server-side revocation are still planned.
- Identity locks lockout-enabled accounts for 15 minutes after five failed password attempts; a successful sign-in resets the failed-attempt counter under the current policy. #24.08 verifies these behaviors and adds a separate login request quota. This is not a rolling five-failures-per-15-minute counter.
- Unknown email, incorrect password and locked or otherwise unsuccessful Identity sign-in return the same `401 INVALID_CREDENTIALS` response for validly formed requests. This reduces response-based account enumeration but does not equalize timing differences. The registration-specific `409` disclosure remains a known residual risk.
- Unconfirmed accounts may sign in under the current policy; confirmed email is still required before connecting/publishing in a public deployment. Those business endpoints remain planned; local email confirmation is implemented in #24.13.
- Login success returns `UserResponse` and an authentication cookie, not a JWT or a redirect. Successful login responses use `NoStore` and `ResponseCacheLocation.None`.
- The browser retains the HttpOnly cookie automatically. Frontend code must obtain a fresh antiforgery request token after successful login. Keep authentication tickets out of localStorage and JavaScript state. `GET /auth/me` is available in #24.09; real form integration and protected Next.js routes remain planned.

### 4.0.2 Get the current user (#24.09)

```http
GET /api/v1/auth/me
Cookie: __Host-socialflow=<opaque-cookie>
```

No request body, caller-supplied user ID, workspace header or `X-CSRF-TOKEN` is required. The production cookie name above is illustrative; development uses `socialflow-dev`.

Response `200 OK`:

```http
Cache-Control: no-store
Content-Type: application/json
```

```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "fullName": "Alex Morgan",
  "email": "alex@example.com",
  "emailConfirmed": false
}
```

- `[Authorize]` requires a validated authenticated principal. `AuthController.Me` obtains `ClaimTypes.NameIdentifier` from `User`, validates it with `Guid.TryParse`, and passes the GUID to `IAuthenticationService.GetCurrentUserAsync`. The caller cannot choose another user's ID through a query parameter or body.
- `AuthenticationService.GetCurrentUserAsync` uses `UserManager.FindByIdAsync(userId.ToString())` to retrieve the current user from PostgreSQL. It returns the existing four-field `UserResponse` DTO or `null` when the account is absent. Profile fields, including `emailConfirmed`, reflect database values rather than potentially stale cookie claims. An unconfirmed account may access its own profile under the current policy.
- Missing/invalid authentication, missing/malformed user ID claim or a deleted user returns `401 UNAUTHORIZED` (generic ProblemDetails under the configured error pipeline). Unexpected errors remain server failures; do not convert backend outages into an anonymous session.
- The auth-path middleware in `Program.cs` registers `Response.OnStarting` before authentication and authorization to set `Cache-Control: no-store` for `/api/v1/auth` responses reaching that middleware, including early authentication/authorization rejection. The action also uses `ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)`.
- The reviewed #24.09 correction configures application-cookie `OnRedirectToLogin` and `OnRedirectToAccessDenied` to return `401` and `403`, respectively, and remove `Location`. It preserves existing Identity events, including security-stamp validation. These handlers apply to cookie challenges and forbids across the API.
- The client uses same-origin credentials and `cache: "no-store"`; it should fetch `/auth/me` again after reload to resolve authentication state. A `401` indicates unauthenticated access to this endpoint; network and server errors must be handled separately. `AuthContext` is integrated in #24.17; server-side protected routes are supplied in #24.18, pending project-local verification.
- A deleted user is rejected by this endpoint even if a previously issued ticket is still presented. This does not prove immediate revocation of that ticket at every other authorized endpoint. Task #24.10 implements browser cookie sign-out. Server-side session management, absolute lifetime and revocation remain pending. No new migration or DTO is needed.

### 4.0.3 Sign out (#24.10)

```http
POST /api/v1/auth/logout
Cookie: __Host-socialflow=<opaque-cookie>; __Host-socialflow-csrf=<antiforgery-cookie>
X-CSRF-TOKEN: <authenticated-request-token>
```

The endpoint requires a valid Identity authentication cookie and an antiforgery cookie paired with a request token from `GET /api/v1/auth/csrf` while signed in. The example uses production cookie names. The request has no body and requires no workspace header.

| HTTP status        | Result                                                                                                                                              |
| ------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| `204 No Content`   | Signs out the requesting browser and sends an expiring authentication `Set-Cookie` header. The response has an empty body and no `Location` header. |
| `400 Bad Request`  | Antiforgery validation rejects a missing, invalid, or identity-mismatched token for an authenticated request. The existing sign-in is preserved.    |
| `401 Unauthorized` | The request has no valid authenticated session, including a repeat request after sign-out. The cookie challenge sends no `Location` header.         |

`AuthController.Logout` requires `[Authorize]` and is covered by the global MVC antiforgery filter. `AuthenticationService.LogoutAsync` calls ASP.NET Core Identity's `SignInManager.SignOutAsync()`, which causes the cookie handler to expire the application authentication cookie in the response. The logout action uses `ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)`. The auth-path middleware sets `Cache-Control: no-store` on `204`, `400`, and `401` responses that reach it.

The frontend `logout(): Promise<void>` helper in `frontend/src/lib/api/auth.ts` fetches a fresh authenticated CSRF token and posts through the shared API client. The client sends same-origin credentials, uses `cache: "no-store"`, and handles `204` without parsing a body. The sidebar's demo exit link remains separate from this helper. After successful login or logout, fetch a new CSRF request token before the next unsafe call. After logout, the next token is anonymous and can be used to log in again.

This endpoint expires the cookie in the requesting browser. Previously issued tickets held elsewhere can remain valid. Server-side session revocation and logout across all devices are deferred.

### 4.0.4 Internal development email transport (#24.11)

No public API route or DTO was added by #24.11. Password recovery was subsequently implemented in #24.12; #24.13 adds local confirmation and resend. Successful registration now attempts to queue a confirmation message but still does not automatically sign in the user.

The application-layer `IEmailService.SendAsync(to, subject, body, cancellationToken)` is implemented by the infrastructure-layer `SmtpEmailService`. MailKit and MimeKit 5.0.0 submit plain-text messages to the local Mailpit SMTP server. The scoped service is registered via `AddSocialFlowEmail`; `EmailOptions` is bound and validated at startup. `EmailDeliveryException` represents disabled transport, SMTP/network failures handled by the implementation, timeout and unsuccessful recipient acceptance. It is not yet mapped to a recovery endpoint's HTTP response.

Development uses `127.0.0.1:1025`; Mailpit's own HTTP UI/API uses `127.0.0.1:8025`. Both Docker host ports are loopback-only. The base configuration disables sending, and the validator rejects enabled local SMTP outside Development. This is an internal dependency, not a browser API; Next.js changes and proxy testing are not required for this transport-only milestone.

The implemented recovery and confirmation workflows must preserve CSRF, generic response, throttling, token-validation and delivery-unavailability contracts. Do not expose an arbitrary mail-sending endpoint. Local SMTP acceptance does not prove real mailbox delivery.

Static review of `bbdf14be79f180b2f851c4728437d97b4178fcaa` found that the timeout token was independent of caller cancellation once sending started. The correction at `1905296a25c70cfd8e56a03165cca75895266789` links both tokens and applies the linked token to SMTP connect/send. The developer-reported test verifies caller cancellation during the SMTP handshake. The transport still does not expose any new public API or guarantee that cancellation can retract a message already accepted by SMTP.

### 4.0.5 Password recovery (#24.12)

The initial implementation of `IPasswordRecoveryService` / `PasswordRecoveryService`, `PasswordRecoveryController`, `PasswordRecoveryQueue`, `PasswordRecoveryWorker` and the dedicated `PasswordResetTokenProvider` was statically reviewed at `3e5f27de83f922aeeb4f7c3feea23ad96903229f`. Review identified the per-email response-header and worker exception-handling corrections recorded below; corrective local verification passed by developer report; final static review passed at `ad29287146aaba88aac4a81ad72a8fb757468026`.

Both endpoints are anonymous POST routes under `/api/v1/auth`, require the existing antiforgery cookie and `X-CSRF-TOKEN` request header, and return `Cache-Control: no-store`. Fetch a new request token after a change of authenticated identity. Do not bypass CSRF for anonymous recovery.

#### Request password recovery

```http
POST /api/v1/auth/forgot-password
Content-Type: application/json
X-CSRF-TOKEN: <csrf-token>
```

```json
{ "email": "alex@example.com" }
```

Successful admission returns `202 Accepted` with:

```json
{
  "message": "If the account is eligible, password recovery instructions will be sent."
}
```

| Status | Meaning                                                                                                  |
| ------ | -------------------------------------------------------------------------------------------------------- |
| 202    | Uniform acknowledgment for admitted known, unknown and unconfirmed addresses; not proof of mail delivery |
| 400    | Invalid DTO, malformed request or antiforgery rejection                                                  |
| 429    | `RATE_LIMITED`; IP or normalized-email quota exceeded; `Retry-After` when available                      |
| 503    | `EMAIL_DELIVERY_UNAVAILABLE`; email disabled or queue/quotas capacity unavailable                        |

The controller normalizes the email and admits it to a bounded in-process queue without looking up the account or awaiting SMTP. The worker looks up the account in a new dependency injection scope and sends only for an eligible confirmed email. Asynchronous delivery failures do not change the already-issued acknowledgment; they are handled internally. Do not claim successful delivery merely because admission succeeded. Existing, unknown and unconfirmed addresses use the same admission and quota rules.

#### Reset password

```http
POST /api/v1/auth/reset-password
Content-Type: application/json
X-CSRF-TOKEN: <csrf-token>
```

```json
{
  "email": "alex@example.com",
  "resetToken": "<base64url-token>",
  "newPassword": "NewSecurePass456!"
}
```

The reset token is an Identity Data Protection token encoded as Base64URL for transport, with a dedicated provider (`SocialFlowPasswordReset`) and 30-minute lifetime. The local email link uses the trusted fixed frontend URL `http://localhost:3000/reset-password` with `email` and `resetToken` in its fragment. The URL is not derived from the incoming Host header. Email confirmation uses a separate provider. The #24.16 frontend reset page reads and removes the fragment without application persistence or logging of the token; see the recovery UI section.

| Status | Meaning                                                                                                                                                                                                              |
| ------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 204    | Password changed successfully; no body and no automatic sign-in                                                                                                                                                      |
| 400    | `PASSWORD_RESET_FAILED` for invalid, expired, replayed, cross-account tokens, ineligible accounts or Identity password-policy failures; existing `VALIDATION_FAILED` / `BAD_REQUEST` conventions for DTO/CSRF errors |
| 429    | `RATE_LIMITED`; reset IP quota exceeded                                                                                                                                                                              |

`UserManager.ResetPasswordAsync` validates the token, enforces Identity password policy, updates the password hash and security stamp. A previously issued token becomes invalid after a successful change; local tests cover sequential replay and a two-request concurrent reset case. Successful reset does not confirm the address or automatically authenticate the caller. Security-stamp revalidation is not immediate global session revocation.

The frontend shared `auth.ts` exports typed `forgotPassword()` and `resetPassword()` helpers using `getCsrfToken()` and `apiClient`. The latter handles 204 with no JSON parsing. The real forms, browser/proxy verification, fragment parsing and `/reset-password` route are not completed by this task.

### 4.0.6 Email confirmation (#24.13)

Both endpoints are anonymous POST routes under `/api/v1/auth`, require the existing antiforgery cookie and `X-CSRF-TOKEN`, and return `Cache-Control: no-store`. Refresh the CSRF request token after a change of authenticated identity.

#### Confirm email

```http
POST /api/v1/auth/confirm-email
Content-Type: application/json
X-CSRF-TOKEN: <antiforgery-token>

{"userId":"550e8400-e29b-41d4-a716-446655440000","confirmationToken":"<encoded-token>"}
```

| Status | Meaning                                                                                                                                                                                             |
| ------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 204    | Confirmed successfully, no response body, no automatic authentication                                                                                                                               |
| 400    | `EMAIL_CONFIRMATION_FAILED` for invalid, expired, cross-account, wrong-purpose or replayed tokens, missing/ineligible users, or empty UUID; existing validation/CSRF failure conventions also apply |
| 429    | `RATE_LIMITED` for IP quota exhaustion                                                                                                                                                              |

The dedicated Identity Data Protection provider `SocialFlowEmailConfirmation` uses a 24-hour lifetime, independent of the 30-minute password-reset provider. Tokens are Base64URL-encoded for transport. The trusted development URL is `http://localhost:3000/confirm-email#userId=<uuid>&confirmationToken=<encoded-token>`; do not construct it from request Host headers. The client must read and remove the fragment, avoid persistent storage or logging and submit a JSON POST. The #24.16 confirmation page implements this flow with explicit user submission.

Successful confirmation sets `EmailConfirmed` to true. The service rejects already-confirmed users; resending does not automatically invalidate all older tokens before confirmation. Confirmation neither signs in the user nor links external accounts. Password recovery requires confirmed email. Unconfirmed users may still sign in under the development policy; sensitive future operations must enforce the appropriate confirmed-account authorization policy.

#### Resend confirmation

```http
POST /api/v1/auth/resend-confirmation
Content-Type: application/json
X-CSRF-TOKEN: <antiforgery-token>

{"email":"alex@example.com"}
```

```json
{
  "message": "If the account is eligible, email confirmation instructions will be sent."
}
```

| Status | Meaning                                                                                                    |
| ------ | ---------------------------------------------------------------------------------------------------------- |
| 202    | Generic acknowledgment for admitted known, unknown and already-confirmed addresses; not a delivery receipt |
| 400    | DTO or CSRF rejection                                                                                      |
| 429    | `RATE_LIMITED` for IP or normalized-email quota, with Retry-After when available                           |
| 503    | `EMAIL_DELIVERY_UNAVAILABLE` for disabled mail or unavailable bounded admission                            |

Lookup and SMTP occur asynchronously in a scoped worker. Only existing users with unconfirmed nonblank email are eligible. Registration still returns 201 and does not automatically sign in; after persistence it attempts to enqueue confirmation. If admission is rejected, the account remains created and unconfirmed and the user may request resend later. Delivery failure after acceptance does not change the HTTP response. No durable delivery guarantee is provided.

The shared frontend `auth.ts` adds typed `confirmEmail()` and `resendConfirmation()` functions using the existing API client and CSRF helper. Actual form wiring and fragment cleanup are implemented in #24.16; local browser verification was reported successful, with broader lifecycle tests still pending.

### 4.0.7 Frontend authentication API service (#24.14)

`frontend/src/lib/api/auth.ts` exposes the typed browser-side authentication service. `auth-types.ts` contains request and response types and runtime response guards; existing types remain re-exported from `auth.ts` for compatibility.

| Function                               | HTTP route                     | Expected success      | Return type            |
| -------------------------------------- | ------------------------------ | --------------------- | ---------------------- |
| `getCsrfToken(signal?)`                | GET /auth/csrf                 | 200                   | string                 |
| `register(request, signal?)`           | POST /auth/register            | 201                   | UserResponse           |
| `login(request, signal?)`              | POST /auth/login               | 200                   | UserResponse           |
| `getCurrentUser(signal?)`              | GET /auth/me                   | 200; 401 maps to null | UserResponse or null   |
| `logout(signal?)`                      | POST /auth/logout              | 204                   | void                   |
| `forgotPassword(request, signal?)`     | POST /auth/forgot-password     | 202                   | message acknowledgment |
| `resetPassword(request, signal?)`      | POST /auth/reset-password      | 204                   | void                   |
| `confirmEmail(request, signal?)`       | POST /auth/confirm-email       | 204                   | void                   |
| `resendConfirmation(request, signal?)` | POST /auth/resend-confirmation | 202                   | message acknowledgment |

All paths resolve under the existing same-origin `/api/v1` rewrite. The client uses same-origin credentials, no-store and redirect rejection. Every unsafe authentication call obtains a fresh CSRF request token before its POST, sending `X-CSRF-TOKEN`; JSON bodies contain only the contractual fields. Logout has no request body. The client does not read or store the HttpOnly authentication cookie. It does not persist credentials, recovery tokens or CSRF request tokens. There is no automatic retry, refresh-token mechanism or navigation side effect.

The authentication service requires the documented successful HTTP status and validates critical JSON response shapes at runtime. A successful user response is projected to id, fullName, email and emailConfirmed. Missing, malformed or unexpected success responses throw ApiError rather than create a fake success or anonymous session. Only an actual HTTP 401 from GET /auth/me maps to null; 403, 5xx, network failure and cancellation are not anonymous sessions. Login 401 remains an error. A 202 acknowledgment is not evidence of delivery.

`ApiError` preserves the actual HTTP status, validated ProblemDetails metadata (`code`, `traceId`, `fieldErrors`), and optional `retryAfterSeconds`. Status 0 is a client-side fetch failure classification (including blocked redirects), not an HTTP status. Unparseable error JSON and non-JSON errors preserve the HTTP status and use safe generic messages. Do not display arbitrary raw problem detail or HTML or log secret-bearing responses. Retry-After supports nonnegative safe integer seconds and standard IMF-fixdate HTTP dates, with missing or invalid values represented by undefined. UI cooldown and messages are wired in later tasks; no automatic POST retry is performed. The optional AbortSignal propagates to CSRF and subsequent fetch; aborting after submission cannot guarantee the server did not complete the operation.

Verification: the initial isolated 36/36 frontend result was followed by developer-reported 36/36 project-local frontend tests, 82/82 backend tests, successful frontend quality checks and the local browser/proxy smoke test recorded below. Real forms, AuthContext and server-route protection remain #24.15–#24.18.

### 4.0.8 Login and registration forms (#24.15)

The existing client components call `login()` and `register()` from the reviewed `auth.ts` service. The visual layout, input components, password visibility controls and primary button style are retained. Forms validate locally before any mutation. Trim the email and full name only; do not trim passwords. Login validates a nonblank password with maximum 128 characters without enforcing registration complexity. Registration enforces full name 1–120 characters, email up to 254 characters, password 12–128 UTF-16 code units and ASCII uppercase/lowercase/digit plus a non-alphanumeric character under Identity’s ASCII classification (outside A–Z, a–z and 0–9), and exact password confirmation. The UI uses the existing dotted-domain email pattern as an additional UX constraint; backend Identity remains authoritative. Only contractual request fields are sent, never `confirmPassword`.

| Form     | Successful response | UI result                                                                                                                        |
| -------- | ------------------- | -------------------------------------------------------------------------------------------------------------------------------- |
| Login    | 200 UserResponse    | Clear form state, replace route with fixed `/dashboard`, show fallback Continue link until navigation                            |
| Register | 201 UserResponse    | Clear form state, show account-created notice and link to `/login`; no automatic login and no claim of guaranteed email delivery |

For failures, map HTTP status and stable codes to safe messages and map recognized field keys case-insensitively; do not render arbitrary server diagnostic messages. For 429, use the supplied Retry-After seconds (including zero), or a local 30-second fallback if absent/invalid. The countdown is computed from an absolute deadline. This is a UX guard, not server-side enforcement. No automatic mutation retry occurs. 503/network failures allow explicit retry. Duplicate submission is blocked synchronously for the mounted form; completion is terminal, and unmount aborts pending work. Cancellation after dispatch does not prove the server did not commit. The existing demo links remain available until route protection is implemented; visiting the dashboard is not evidence of authentication.

Verification: 37 isolated helper tests passed using Node 22.16.0 and TypeScript 5.8.3. These test validation, error mapping, deadline calculation and submission-gate behavior, not mounted React components. Subsequent project-local verification passed 37/37 form-helper, 36/36 auth API and 82/82 backend cases; manual UI testing was reported successful. Static review passed at `0f68d55d839bf3b01aca96b35089bf0496a11553` within scope. See the final verification record.

### 4.0.9 Recovery and email confirmation forms (#24.16)

The four browser routes reuse the approved `auth.ts` API service, the existing AuthLayout and visual styles, and the shared `useAuthSubmission` hook. No backend endpoint, response contract, token lifetime or Identity policy is changed.

| Route                  | Request body                         | Success | UI behavior                                                        |
| ---------------------- | ------------------------------------ | ------- | ------------------------------------------------------------------ |
| `/forgot-password`     | `email`                              | 202     | Generic acknowledgment; no account existence or delivery guarantee |
| `/reset-password`      | `email`, `resetToken`, `newPassword` | 204     | Clear password and token state; offer sign-in link                 |
| `/confirm-email`       | `userId`, `confirmationToken`        | 204     | Clear token state; offer sign-in link                              |
| `/resend-confirmation` | `email`                              | 202     | Generic acknowledgment; no account existence or delivery guarantee |

Reset links contain `#email=...&resetToken=...`; confirmation links contain `#userId=...&confirmationToken=...`. Read after client hydration, accept only the two required parameter names with exactly one value each, reject query strings, malformed escapes, invalid shapes and excessive lengths. Reset email shape and length are checked; token format is bounded Base64URL and the confirmation user ID is a non-empty UUID. These checks do not verify the token cryptographically. The client replaces the current history entry with the pathname, and refuses submission if cleanup fails. Credentials live only in component memory, not web storage. A reload of the cleaned URL requires reopening the original email link. The new password uses the existing 12–128-character registration policy and exact confirmation; `confirmPassword` is never sent.

Confirmation requires a deliberate user action; loading the page performs no mutation. All POSTs use fresh CSRF through the reviewed API service. HTTP 400 `PASSWORD_RESET_FAILED` is generic and may indicate a rejected password or unusable link. HTTP 400 `EMAIL_CONFIRMATION_FAILED` is generic and does not distinguish invalid, expired, already-confirmed or replayed links. A 429 uses Retry-After or the existing 30-second local fallback; 503 and network errors allow explicit retry. No automatic retry or sign-in is added. Login and registration expose a link to `/resend-confirmation`.

Verification: the supplied isolated recovery suite passed 55/55 cases, with 37/37 helper and 36/36 API cases. Subsequent developer-reported project-local results were 55/55, 37/37, 36/36 and 82/82 backend cases; lint, TypeScript, production build and manual browser/Mailpit checks succeeded. Mounted React lifecycle tests remain unverified. See final verification below.

### 4.0.10 AuthContext and session management (#24.17)

The root layout mounts one client AuthProvider. A per-provider AuthSessionStore subscribes via `useSyncExternalStore` and exposes `session`, `action`, `signIn`, `signOut`, `refresh` and `notifySessionChanged` through `useAuth()`. No authentication contract or backend code changes are introduced.

| Operation                 | API contract              | Session behavior                                                                      |
| ------------------------- | ------------------------- | ------------------------------------------------------------------------------------- |
| Initial restore / refresh | GET `/auth/me` 200 or 401 | 200 -> authenticated; 401 -> anonymous; other errors -> error                         |
| Sign in                   | POST `/auth/login` 200    | Use validated UserResponse; notify other tabs; recheck if invalidated during mutation |
| Sign out                  | POST `/auth/logout` 204   | Clear identity; notify other tabs; navigate to fixed `/login` after success           |
| Failed login / logout     | Original API error        | Preserve the failure for UI; revalidate `/auth/me`; never automatically retry POST    |
| Confirm / reset success   | Existing 204 contract     | Notify other tabs and recheck current session; no automatic login                     |

The four session states are loading, authenticated, anonymous and error. Only authenticated exposes a UserResponse. During a check/mutation, do not show an old identity as current. Ordinary concurrent refreshes share one in-flight promise. An explicit invalidation supersedes a pending check; stale completions cannot publish. Login/logout are mutually exclusive per provider. A check has a 10-second timeout; login/logout use a 20-second abort deadline for responsive browser Fetch. Aborted operations may already have reached the backend.

Session refresh is triggered on provider mount, pathname changes, visible focus/visibility, reconnect, persisted pageshow and explicit retry. Same-origin BroadcastChannel `socialflow-auth-v1` carries only the literal `session-changed`; receiving it triggers authoritative `/auth/me` verification, never direct authentication from a message. No continuous polling or browser persistence is used. Without BroadcastChannel, navigation/focus/reconnect provide eventual revalidation. A continuously visible idle screen may remain stale until a recheck; frequent polling could renew sliding cookies and is deliberately avoided.

The dashboard greeting, sidebar identity and topbar initials use the verified account. Settings profile is read-only with real name/email/verification status. Demo business data, demo workspace and illustrative members remain unchanged and are not authorization evidence. The existing app routes were unprotected in #24.17; #24.18 supplies server and client checks. The session context is a client-side UX mechanism, not a security boundary.

### 4.0.11 Protected routes (#24.18)

The ten existing `(app)` pages (dashboard, media, posts, posts/new, posts/[id], calendar, social-accounts, publishing, analytics, settings) and their layout call `requireSession()` before constructing protected content. The posts list becomes an explicit async Server Component wrapper. The protected group is dynamically rendered. The public landing, login, register, forgot/reset password, confirm/resend confirmation and session-unavailable pages remain public. Public landing sample content remains illustrative; workspace access requires authentication.

The server reads cookies via Next.js `cookies()` and forwards only the known ASP.NET Core Identity ticket names (`socialflow-dev`, `__Host-socialflow`) and their `C1`, `C2`, ... chunk names to `GET /api/v1/auth/me` at the trusted server-configured `BACKEND_ORIGIN` (development default `http://127.0.0.1:5233`). It never derives the upstream from request Host, user query, return URL or forwarded headers. Only a validated 200 JSON user DTO yields a verified user ID. Missing/invalid cookie structure or backend 401 redirects to fixed `/login`; all other upstream errors, unexpected DTOs/statuses/redirects and the 8-second verification deadline fail closed to `/session-unavailable`. The error page retries via a fresh request to `/dashboard`. No caller-supplied `next`, `returnUrl` or external destination is consumed. Successful login and logout use full navigation to fixed `/dashboard` and `/login`, respectively.

React `cache` coalesces server verification during one render request; there is no application-wide identity cache, and upstream Fetch uses `cache: "no-store"`, `redirect: "error"`. Development Server Components HMR Fetch caching is disabled. A Server Component cannot propagate upstream Set-Cookie; existing browser `/auth/me` calls through the proxy remain the mechanism that can receive sliding-cookie renewal. The browser guard compares the revalidated client identity with the server-verified layout ID; it hides content during checks, rejects anonymous state, shows a recoverable error on network failure and requires a fresh server render for a changed identity. Ordinary loading retains an already admitted subtree hidden to preserve drafts; denial/error unmounts it. Hidden DOM or a client guard alone is not authorization. Current business records are still mock data; future protected API/data reads and mutations must authorize per resource and workspace independently.

Reference: [Next.js Authentication](https://nextjs.org/docs/app/guides/authentication), [Next.js cookies](https://nextjs.org/docs/app/api-reference/functions/cookies), [ASP.NET Core ChunkingCookieManager](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.cookies.chunkingcookiemanager?view=aspnetcore-10.0).

### 4.1 Create workspace

```http
POST /api/v1/workspaces
Content-Type: application/json
X-CSRF-TOKEN: <antiforgery-token>
Cookie: __Host-socialflow=<opaque-cookie>

{"name":"Creator Studio","timeZone":"Europe/Istanbul"}
```

```json
{
  "id": "f1b10111-98af-4a30-8629-9ed99c2ea111",
  "name": "Creator Studio",
  "timeZone": "Europe/Istanbul",
  "currentUserRole": "owner",
  "version": 1,
  "createdAtUtc": "2026-11-12T09:00:00Z"
}
```

Current response: `201 Created`, `ETag: "rev-1"`, `Cache-Control: no-store`; no `Location` header. No `X-Workspace-Id` or `If-Match` is needed to create a workspace. Future tenant-scoped endpoints will use the selected workspace header after authorization is implemented.

### 4.2 Media upload

```http
POST /api/v1/media
X-Workspace-Id: f1b10111-98af-4a30-8629-9ed99c2ea111
X-CSRF-TOKEN: <antiforgery-token>
Content-Type: multipart/form-data; boundary=...

file=<streamed binary video>
```

Response `201 Created` if metadata is ready; otherwise `202 Accepted` if processing is asynchronous. Example:

```json
{
  "id": "aa380989-30b3-44f1-b0bc-747350fa0001",
  "originalFilename": "tutorial.mp4",
  "type": "video",
  "mimeType": "video/mp4",
  "sizeBytes": 104857600,
  "status": "ready",
  "durationMs": 92000,
  "width": 1920,
  "height": 1080,
  "uploadedAtUtc": "2026-11-12T09:01:00Z",
  "version": 1
}
```

Uploaded bytes are never returned inline. `413` if size limit exceeded, `415` unsupported MIME, `422` corrupt/failed inspection, `507/503` storage unavailable (appropriate operation-specific error mapping).

### 4.3 Create a draft (Step 1–3 frontend Wizard)

```http
POST /api/v1/posts
X-Workspace-Id: f1b10111-98af-4a30-8629-9ed99c2ea111
X-CSRF-TOKEN: <antiforgery-token>
Content-Type: application/json

{
  "title":"Dependency Injection Explained",
  "description":"Creator's internal draft note",
  "mediaId":"aa380989-30b3-44f1-b0bc-747350fa0001",
  "platformContents":[{
    "platform":"youtube",
    "title":"Dependency Injection Explained",
    "body":"A practical ASP.NET Core walkthrough",
    "tags":["dotnet","dependency injection"],
    "callToAction":null
  }]
}
```

Response `201 Created` `PostDetailResponse`: `id`, `version`, `workflowStatus: draft`, `platformContents`, `publications: []`. The draft may be incomplete; **scheduling** must enforce strict validation.

### 4.4 User-approved YouTube schedule (Wizard Step 4–5)

```http
POST /api/v1/posts/35f073ad-53f6-4f64-bbeb-1e10f9012001/schedule
Cookie: __Host-socialflow=<opaque-cookie>
X-Workspace-Id: f1b10111-98af-4a30-8629-9ed99c2ea111
X-CSRF-TOKEN: <antiforgery-token>
Idempotency-Key: 5a9c46ad-50a1-458d-af2a-531b35e71823
If-Match: "rev-1"
Content-Type: application/json

{
  "scheduledAtUtc":"2026-11-13T17:00:00Z",
  "targets":[{"socialAccountId":"feae0133-0b18-4227-91ec-133d23162004","platform":"youtube"}],
  "privacyStatus":"private",
  "approval":true
}
```

```json
{
  "postId": "35f073ad-53f6-4f64-bbeb-1e10f9012001",
  "status": "accepted",
  "acceptedAtUtc": "2026-11-12T09:10:00Z",
  "publications": [
    {
      "id": "93f83e45-ff84-4e9d-9bf7-59f1f0982002",
      "postId": "35f073ad-53f6-4f64-bbeb-1e10f9012001",
      "socialAccountId": "feae0133-0b18-4227-91ec-133d23162004",
      "platform": "youtube",
      "status": "scheduled",
      "scheduledAtUtc": "2026-11-13T17:00:00Z",
      "publishedAtUtc": null,
      "providerPostId": null,
      "attemptCount": 0,
      "version": 1,
      "canRetry": false,
      "canCancel": true
    }
  ]
}
```

Response `202 Accepted`. This is **not** a claim that a video was published. Scheduling occurs only after user approval; no automatic publication from AI suggestions. When mode is publish-now, use `POST /posts/{id}/publish` with the same approved target/visibility and omit `scheduledAtUtc`.

### 4.5 Publication status and attempts

`GET /api/v1/publications/{id}` returns `PublicationDetailResponse`:

```json
{
  "id": "93f83e45-ff84-4e9d-9bf7-59f1f0982002",
  "postId": "35f073ad-53f6-4f64-bbeb-1e10f9012001",
  "socialAccountId": "feae0133-0b18-4227-91ec-133d23162004",
  "platform": "youtube",
  "status": "failed",
  "scheduledAtUtc": "2026-11-13T17:00:00Z",
  "publishedAtUtc": null,
  "providerPostId": null,
  "providerProcessingStatus": null,
  "attemptCount": 1,
  "version": 3,
  "lastErrorCode": "YOUTUBE_TEMPORARY_UNAVAILABLE",
  "canRetry": true,
  "canCancel": false,
  "attempts": [
    {
      "id": "d8350e5b-2d98-4763-951e-b8161b2a3303",
      "attemptNo": 1,
      "status": "failed",
      "startedAtUtc": "2026-11-13T17:00:03Z",
      "endedAtUtc": "2026-11-13T17:00:08Z",
      "errorCode": "YOUTUBE_TEMPORARY_UNAVAILABLE",
      "sanitizedMessage": "Provider temporarily unavailable",
      "retryable": true
    }
  ]
}
```

For a `needs_review` status, `canRetry` MUST be false until provider reconciliation resolves the uncertain outcome.

## 5. Failure contract: RFC 9457-style ProblemDetails

All client-visible failures return `application/problem+json` with `type`, `title`, `status`, `detail` (sanitized), `instance`, plus extensions `code`, `traceId` and `errors` for field validation. Do not expose stack traces, provider access tokens, internal SQL or Google session URLs. Framework support: [ASP.NET Core error handling](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0).

Example `422 Unprocessable Content`:

```json
{
  "type": "https://socialflow.example/problems/validation",
  "title": "Validation failed",
  "status": 422,
  "detail": "The request contains invalid fields.",
  "instance": "/api/v1/posts/35f073ad-53f6-4f64-bbeb-1e10f9012001/schedule",
  "code": "VALIDATION_FAILED",
  "traceId": "00-77be72aa3fae4d7b-14ed1f949e220a77-01",
  "errors": { "scheduledAtUtc": ["Must be in the future."] }
}
```

`socialflow.example` is an **illustrative placeholder**, not a deployed domain; replace it when implementation has a stable documentation URL.

### Registration-specific errors (#24.06)

| HTTP status               | Error code             | Condition                                                                                             |
| ------------------------- | ---------------------- | ----------------------------------------------------------------------------------------------------- |
| 400 Bad Request           | `VALIDATION_FAILED`    | Invalid registration DTO fields or Identity validation failures, including password policy violations |
| 400 Bad Request           | `BAD_REQUEST`          | Missing or invalid CSRF token; generic bad request when no field-validation details are available     |
| 409 Conflict              | `EMAIL_ALREADY_EXISTS` | Duplicate normalized email detected by Identity or the PostgreSQL `EmailIndex` unique constraint      |
| 429 Too Many Requests     | `RATE_LIMITED`         | Request quota exhausted; `Retry-After` when available                                                 |
| 500 Internal Server Error | `INTERNAL_ERROR`       | Unexpected server failure; sanitized response                                                         |

Example field-validation response (illustrative subset of ProblemDetails):

```json
{
  "status": 400,
  "code": "VALIDATION_FAILED",
  "errors": {
    "password": ["Passwords must have at least one digit."]
  }
}
```

Example duplicate-email response (illustrative subset of ProblemDetails):

```json
{
  "title": "Unable to register with this email.",
  "status": 409,
  "code": "EMAIL_ALREADY_EXISTS"
}
```

The duplicate-email policy is case-insensitive through normalized email comparison. The explicit `409` response allows account enumeration and is a known residual risk; review the disclosure policy and implement registration abuse controls before public deployment. Registration now has a separate request quota in #24.08; concurrent registration tests and production abuse controls remain pending. The `errors` property maps field names to arrays of error messages, not single strings. The frontend must use the stable `code` and field errors rather than depend on exact message wording.

### Login-specific errors (#24.07)

| HTTP status               | Error code            | Condition                                                                                |
| ------------------------- | --------------------- | ---------------------------------------------------------------------------------------- |
| 400 Bad Request           | `VALIDATION_FAILED`   | Invalid or missing login DTO fields                                                      |
| 400 Bad Request           | `BAD_REQUEST`         | Missing or invalid CSRF token; generic bad request without field-validation details      |
| 401 Unauthorized          | `INVALID_CREDENTIALS` | Unknown email, incorrect password, locked account or other unsuccessful Identity sign-in |
| 429 Too Many Requests     | `RATE_LIMITED`        | Request quota exhausted; `Retry-After` when available                                    |
| 500 Internal Server Error | `INTERNAL_ERROR`      | Unexpected server failure; sanitized response                                            |

Example invalid-credentials response (illustrative subset of ProblemDetails):

```json
{
  "title": "Invalid email or password.",
  "status": 401,
  "code": "INVALID_CREDENTIALS"
}
```

The controller creates ProblemDetails through `ProblemDetailsFactory` and assigns the stable `code` extension by dictionary indexer to avoid duplicate-key exceptions. Login failures must not expose which credential or account condition caused the failure. `429 Too Many Requests` and `Retry-After` handling are specified below for #24.08.

### Current user-specific errors (#24.09)

| HTTP status               | Error code       | Condition                                                                                     |
| ------------------------- | ---------------- | --------------------------------------------------------------------------------------------- |
| 401 Unauthorized          | `UNAUTHORIZED`   | Missing/invalid authentication cookie, missing/malformed user ID claim or missing user record |
| 500 Internal Server Error | `INTERNAL_ERROR` | Unexpected server failure; sanitized response                                                 |

A valid authenticated user receives `200 UserResponse`, including when email is not confirmed. Cookie challenges must not emit a login redirect or `Location` header; cookie access-denied responses use `403` without `Location`. The general auth-path no-store policy also applies to these errors. Do not confuse `UNAUTHORIZED` with the login-specific `INVALID_CREDENTIALS` code.

### Authentication request quotas (#24.08)

| Endpoint / control                      | Partition                                             | Limit                                         | Response when blocked                                                  |
| --------------------------------------- | ----------------------------------------------------- | --------------------------------------------- | ---------------------------------------------------------------------- |
| `POST /auth/login` (`auth-login`)       | Observed connection IP (or shared `unknown` fallback) | 10 requests per fixed 1-minute window         | `429 RATE_LIMITED`                                                     |
| `POST /auth/register` (`auth-register`) | Observed connection IP (or shared `unknown` fallback) | 5 requests per fixed 1-hour window            | `429 RATE_LIMITED`                                                     |
| Identity account lockout                | Existing lockout-enabled account                      | 5 failed password attempts; 15-minute lockout | `401 INVALID_CREDENTIALS` for a well-formed request that reaches login |

The two request policies are independent. `RateLimitingConfiguration` registers ASP.NET Core fixed-window policies with automatic replenishment and `QueueLimit = 0`. The middleware is placed after routing and authentication, before authorization and MVC antiforgery/action execution. Endpoint attributes select the corresponding policies. Admitted requests consume permits even if validation, CSRF or credentials fail, or registration/login succeeds. A rejected request does not reach the action. Account lockout is backed by Identity/PostgreSQL (`AccessFailedCount`, `LockoutEnabled`, `LockoutEnd`); request quotas are in memory and reset on API restart. Fixed windows can allow bursts across a window boundary. No new database migration is required.

Example rejection (illustrative; duration depends on the current window):

```http
HTTP/1.1 429 Too Many Requests
Content-Type: application/problem+json
Cache-Control: no-store
Retry-After: 43
```

```json
{
  "type": "about:blank",
  "title": "Too many requests.",
  "status": 429,
  "detail": "Please try again later.",
  "instance": "/api/v1/auth/login",
  "code": "RATE_LIMITED",
  "traceId": "<trace-id>"
}
```

`Retry-After` is a positive integer number of seconds when the lease supplies retry metadata; the client must handle an absent header safely. Do not automatically resubmit credentials or registration requests. The frontend should show a generic retry message, disable repeat submission while waiting, and retain the existing CSRF flow. Centralized header handling was introduced in #24.14; #24.15 adds login/register cooldowns; #24.16 reuses them for recovery and confirmation forms.

**Proxy limitation:** the implementation uses `HttpContext.Connection.RemoteIpAddress`, maps IPv4-mapped IPv6 to IPv4, and does not directly trust `X-Forwarded-For`. With Next.js rewrites, several clients may share the proxy address and therefore a quota. Trusted forwarding configuration, backend isolation, deployment-topology verification, distributed limits for multiple instances, and abuse monitoring remain production prerequisites. The chosen limits are initial development/MVP values, not a demonstrated production policy. Generic credential errors reduce response-based enumeration but do not eliminate timing differences or the registration `409` disclosure.

### Password recovery request quotas (#24.12)

| Control                | Partition                                     | Limit                                             |
| ---------------------- | --------------------------------------------- | ------------------------------------------------- |
| `auth-forgot-password` | Observed connection IP                        | 3 requests per fixed hour                         |
| Forgot queue admission | Normalized email, keyed by process-local HMAC | 3 admitted requests per hour from first admission |
| `auth-reset-password`  | Observed connection IP                        | 10 requests per fixed 5 minutes                   |

The middleware IP quotas count admitted requests even if later validation fails. Email-specific quota is checked only after DTO/CSRF validation and before admission; unknown and unconfirmed email addresses count as well. `PasswordRecoveryQueue` bounds waiting work to 100 entries and tracked email counters to 4096. Disabled mail or exhausted queue/counter capacity returns generic 503; exceeded quota returns 429. No account lookup is needed for admission. All quotas are process-local and reset with restart; observed IP may be a shared proxy address. These are initial MVP limits, not proven production-safe thresholds. No recovery request increments the Identity failed-login counter merely by requesting a reset.

### Email confirmation request quotas (#24.13)

| Control                                          | Partition                            | Limit                                         |
| ------------------------------------------------ | ------------------------------------ | --------------------------------------------- |
| `auth-confirm-email`                             | Observed connection IP               | 10 requests per fixed 5 minutes               |
| `auth-resend-confirmation`                       | Observed connection IP               | 3 requests per fixed hour                     |
| Confirmation queue admission (register + resend) | Normalized email, process-local HMAC | 3 admitted jobs per hour from first admission |

Each queue instance has capacity for 100 waiting jobs and 4096 tracked addresses. The two workflows have independent channels, HMAC keys and counters. Middleware IP admission precedes MVC DTO/CSRF validation; the email quota counts admitted queue jobs, including registration's initial message and unknown or confirmed addresses. A pre-registration request can exhaust the confirmation quota temporarily. The standard `429 RATE_LIMITED` response uses `Retry-After` in positive seconds when available; unavailable admission returns `503 EMAIL_DELIVERY_UNAVAILABLE`. The original registration contract remains 201 even if its initial email cannot be queued. All quotas are process-local and observed IP can be a shared proxy address; production limits and abuse monitoring require validation.

### Standard endpoint-specific errors

| Group            | Validation / expected failure codes                                                                                                                                                                                                                                                                                                                                                |
| ---------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Auth             | 400 malformed/CSRF (`BAD_REQUEST`), invalid DTO (`VALIDATION_FAILED`), invalid/ineligible reset (`PASSWORD_RESET_FAILED`) or confirmation (`EMAIL_CONFIRMATION_FAILED`); 401 `INVALID_CREDENTIALS`/`UNAUTHORIZED`; 403 when authorization requires; 409 `EMAIL_ALREADY_EXISTS`; 429 `RATE_LIMITED`; 503 recovery/confirmation admission unavailable (`EMAIL_DELIVERY_UNAVAILABLE`) |
| Workspace        | 400/422 invalid name/timezone, 401/403 unauthorized, 404 nonexistent, 409 policy conflict, 412 version conflict, 428 missing If-Match                                                                                                                                                                                                                                              |
| Media            | 400/422 malformed, 403 tenant denial, 404 unseen ID, 413 too large, 415 unsupported media, 409 referenced asset, 503 storage unavailable                                                                                                                                                                                                                                           |
| Posts            | 422 invalid fields/provider content, 404 foreign/missing ID, 409 invalid workflow transition, 412 stale version, 428 missing If-Match                                                                                                                                                                                                                                              |
| YouTube OAuth    | 400 invalid/consumed state, 401 absent/expired user session, 403 wrong workspace/actor, 409 duplicate connected account, 422 insufficient scope, 502 provider exchange error; callback redirects to safe UI with opaque error code                                                                                                                                                 |
| Schedule/publish | 422 unready media/unconnected channel/missing content/past time; 403 missing publisher role; 409 already scheduled or idempotency mismatch; 412/428 revision; 429 quota/rate policy; 503 queue unavailable                                                                                                                                                                         |
| Retry/cancel     | 409 wrong state, `needs_review` unresolved, or in-flight cancellation; 404 tenant isolation; 412/428 revision where specified                                                                                                                                                                                                                                                      |
| Analytics        | 400 invalid dates, 404 foreign ID, 422 period too broad, 503 integration unavailable; unsupported/not-implemented endpoints are _not mapped_ yet                                                                                                                                                                                                                                   |

**Status conventions:** `400` malformed JSON/format, invalid registration/login fields or missing/invalid CSRF; `401` invalid credentials or missing/invalid auth; `403` denied workspace/role; `404` missing/foreign resource; `409` business/state/idempotency conflict; `412` stale ETag; `413` file too large; `415` unsupported media; `422` valid JSON but invalid business fields; `428` precondition required; `429` rate limited; `500` unexpected internal error; `502/503/504` upstream/service unavailable. `Retry-After` accompanies applicable 429/503 responses.

## 6. Filtering and Next.js screen mapping

| Current UI screen                            | Planned API resource                                                               | Notes                                                                                                                                                                                                                                                                                                                                     |
| -------------------------------------------- | ---------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Landing / Register / Login / Forgot password | `/auth/*`                                                                          | CSRF, Register, Login, Current User, Logout, recovery and confirmation APIs implemented locally; typed API helpers available; #24.15 adds login/register form wiring; #24.16 integrates recovery and confirmation forms; #24.17 adds shared session state and real account display; #24.18 supplies protected routes pending verification |
| Dashboard                                    | `/posts` aggregate by **post**, `/publications` by publication, `/social-accounts` | Never display 13 publications as 13 posts; upcoming only scheduled future instants                                                                                                                                                                                                                                                        |
| Media                                        | `/media` and `/media/{id}`                                                         | Wait for `ready`, disable selection otherwise                                                                                                                                                                                                                                                                                             |
| Posts & post details                         | `/posts`, `/posts/{id}`                                                            | Use derived display status, show nested publication history                                                                                                                                                                                                                                                                               |
| Create Post wizard                           | `POST /posts`, `PATCH /posts/{id}`, `/schedule` or `/publish`                      | One final approval; idempotency required; no fake save success                                                                                                                                                                                                                                                                            |
| Calendar                                     | `/publications?dateFrom=...&dateTo=...&status=scheduled` or posts projection       | Show past history accurately; timezone resolved server-side                                                                                                                                                                                                                                                                               |
| Social Accounts                              | `/social-accounts`, YouTube connect/callback/disconnect                            | MVP only real YouTube, other platforms stay explicitly preview-only                                                                                                                                                                                                                                                                       |
| Publishing                                   | `/publications`, `/publications/{id}`, retry/cancel                                | Per-account publication and attempt states                                                                                                                                                                                                                                                                                                |
| Analytics                                    | `/analytics/*`                                                                     | Deferred; mock stays visibly illustrative until actual source data exists                                                                                                                                                                                                                                                                 |
| Workspaces                                   | `GET /workspaces`, `POST /workspaces`                                              | Live listing with server pagination and creation. Session required; active workspace not required.                                                                                                                                                                                                                                        |
| Settings                                     | `/auth/me`; planned `/workspaces/{id}`                                             | Read-only identity UI is integrated; workspace settings and member management remain deferred.                                                                                                                                                                                                                                            |

**API contract integration tests (future):** schema validation, tenant ID swap, no-cookie/invalid-CSRF, two duplicate `Idempotency-Key` calls, If-Match conflicts, valid and invalid workspace timezone, upload size/type, approved vs unapproved schedule, provider revoked, failed/partial/needs_review status, and `Europe/Istanbul` midnight boundary (`2026-10-22T22:30:00Z` → `2026-10-23`).

**Registration integration tests (#24.06):** valid registration and password hash verification, duplicate normalized email and `EMAIL_ALREADY_EXISTS`, invalid email, short password, weak password, and missing CSRF. The duplicate-email ProblemDetails fix is present in commit `3a2bef9`. The full local suite reported after #24.07 passed all 18 tests, including these six registration cases. Additional tests for concurrent registration, authenticated CSRF, and full browser integration remain pending; registration quota coverage is added in #24.08.

**Login integration tests (#24.07):** four cases in `LoginTests.cs`: valid credentials (including normalized email lookup, unconfirmed account login, HttpOnly/SameSite cookie and protected endpoint access before/after login), wrong password, unknown email, and missing CSRF. Failed sign-in cases verify `401 INVALID_CREDENTIALS` and lack of authenticated access; the missing-CSRF case verifies `400` and lack of authenticated access. The protected `TestSessionController` is registered in the test host only; it is not a public application endpoint. Tests use PostgreSQL Testcontainers and `WebApplicationFactory` with automatic cookie handling and redirects disabled.

**Rate limiting and account-lockout tests (#24.08):** four additional cases specified in the lesson: `Login_FiveFailures_LocksAccount` (five failures, stored lockout end, correct password denied during lockout, successful login after simulated expiry); `Login_Success_ResetsFailedAttemptCount`; `Login_ExceedingLimit_ReturnsTooManyRequests` (10 permitted unknown-account attempts, rejected 11th request with `RATE_LIMITED` and `Retry-After`, spoofed forwarding header does not change quota, no session); `Register_ExceedingLimit_ReturnsTooManyRequests` (5 admitted invalid requests, sixth rejected, separate login quota and no user created). The developer reports the complete suite passed; all four new test bodies were reviewed at `076427a`.

**Current user integration tests (#24.09):** five cases in `LoginTests.cs`: `Me_WithoutCookie_ReturnsUnauthorized` (401, no Location, no-store and UNAUTHORIZED), `Me_Authenticated_ReturnsCurrentUser` (200, no-store and exactly four safe DTO fields, without CSRF header), `Me_InvalidCookie_ReturnsUnauthorized` (401 without Location), `Me_ReturnsUpdatedUserData` (fresh name and email-confirmation status from PostgreSQL), and `Me_DeletedUser_ReturnsUnauthorized` (401 after deleting the fixture account). The initial implementations are present at `bdcbb83`. The initial full-suite run failed three of these tests: two unexpected Location headers and one closed-stream exception from reading JSON twice. The reviewed correction configures explicit cookie challenge and forbid handling while preserving other Identity events. The corrected test reads the response body once for both JSON deserialization and field inspection.

**Developer-reported local verification on 2026-12-02 (through #24.09):**

| Run                                      | Total | Passed | Failed | Skipped | Test duration |
| ---------------------------------------- | ----: | -----: | -----: | ------: | ------------: |
| Initial full suite, before fixes         |    27 |     24 |      3 |       0 |         38.2s |
| Targeted current-user suite, after fixes |     5 |      5 |      0 |       0 |         15.9s |
| Final regression suite, after fixes      |    27 |     27 |      0 |       0 |         40.5s |

```text
Test summary: total: 5, failed: 0, succeeded: 5, skipped: 0, duration: 15.9s
Build succeeded with 1 warning(s) in 18.9s
```

```text
Test summary: total: 27, failed: 0, succeeded: 27, skipped: 0, duration: 40.5s
Build succeeded in 42.5s
```

CI verification is unconfirmed. The targeted build reported one warning. Its text was unavailable, and its resolution remains unverified. The five current-user cases leave browser refresh and session persistence through the actual Next.js proxy, ticket expiry, `403` forbid behavior, missing or malformed ID claims, and global session revocation unverified.

**Logout integration tests (#24.10):** Seven cases in `LoginTests.cs` cover authenticated sign-out (empty `204`, no redirect, no-store, expiring authentication cookie and subsequent `/auth/me` rejection), no authentication cookie, missing CSRF token, invalid CSRF token, reuse of an anonymous token after login, a repeat logout after sign-out, and successful login again with a fresh anonymous token.

**Earlier developer-reported local verification for #24.10 (2026-12-02)**

| Run                               | Passed / total | Failed | Skipped | Test duration | Build and test command duration |
| --------------------------------- | -------------: | -----: | ------: | ------------: | ------------------------------: |
| Targeted logout integration tests |            7/7 |      0 |       0 |         23.2s |                           25.2s |
| Full backend regression           |          34/34 |      0 |       0 |         55.2s |                           55.5s |

Frontend ESLint, TypeScript type checking, and the Next.js production build all passed. These results were reported by the developer from local runs. CI verification is unconfirmed.

**Final developer-reported local verification for #24.10 (2026-12-02)**

The developer reported a successful build server shutdown followed by sequential clean (1.2s), restore (0.8s), and non-incremental build (7.3s). The build reported zero errors and zero warnings.

| Run                               | Passed / total | Failed | Skipped | Test duration | Command duration |
| --------------------------------- | -------------: | -----: | ------: | ------------: | ---------------: |
| Targeted logout integration tests |            7/7 |      0 |       0 |         25.7s |            26.0s |
| Full backend regression           |          34/34 |      0 |       0 |         52.5s |            52.8s |

**xUnit2031 resolved locally.** In the reviewed test commit, the login cookie assertion in `Login_ValidCredentials_CreatesSession` passed a LINQ `Where` result to `Assert.Single`. Source inspection confirmed that the corrected `LoginTests.cs` passes the predicate directly to the `Assert.Single` overload. The final local non-incremental build reported zero warnings. [xUnit2031 rule](https://xunit.net/xunit.analyzers/rules/xUnit2031)

An earlier test run encountered a transient infrastructure failure because `SocialFlow.API.deps.json` was missing. The failure did not recur after running clean, restore, rebuild, and tests sequentially. The underlying cause of the missing file remains unconfirmed.

These are developer-reported local results. Independent CI verification remains unconfirmed.

**Email service verification (#24.11)**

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

**Password recovery verification (#24.12)**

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

**Email confirmation verification (#24.13)**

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

**Historical local verification reported through #24.08:**

| Test group                                     | Passed (expected group counts from lesson) |
| ---------------------------------------------- | -----------------------------------------: |
| Backend foundation / database / error handling |                                          5 |
| CSRF                                           |                                          3 |
| Registration, including request quota          |                                          7 |
| Login, including lockout and request quota     |                                          7 |
| **Total**                                      |                                     **22** |

```text
Test summary: total: 22, failed: 0, succeeded: 22, skipped: 0, duration: 28.0s
Build succeeded in 30.3s
```

These are developer-reported local results, not independently executed CI results. GitHub code review through #24.08 is complete at `076427a`. Browser/proxy behavior, production HTTPS and trusted forwarded-header setup, real form integration, authenticated CSRF refresh, distributed rate limiting, timing mitigation, session revocation, and sanitization of sensitive exception logging remain outstanding. Lockout expiry was simulated in the reviewed test; wall-clock rate-window renewal and independent real-client IP quotas have not been established by this summary.

**Historical local verification on 2026-12-01 (through #24.07):**

| Test group                                     | Passed |
| ---------------------------------------------- | -----: |
| Backend foundation / database / error handling |      5 |
| CSRF                                           |      3 |
| Registration                                   |      6 |
| Login                                          |      4 |
| **Total**                                      | **18** |

```text
Test summary: total: 18, failed: 0, succeeded: 18, skipped: 0, duration: 21.9s
Build succeeded in 24.0s
```

These historical results are from the developer's local test output supplied for review, not an independently executed CI run. GitHub code review at `f8655c7` found the Login implementation and test files consistent with #24.07; no combined commit statuses were returned. The newer #24.08 result supersedes this total.

**Historical baseline:** no controllers, OpenAPI generator, network requests or API runtime were created during TASK #22. Implementation started in subsequent tasks.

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

### Protected route integration — reviewed behavior

No new public authentication endpoints or authentication DTOs are introduced by #24.18. Existing `/api/v1/auth/me` remains authoritative for current-user resolution.

| Server verification result                                          | Navigation / handling                                           |
| ------------------------------------------------------------------- | --------------------------------------------------------------- |
| No valid ticket or upstream 401                                     | Fixed `/login` destination                                      |
| 200 application/json with validated user DTO and nonempty identity  | Permit protected route; bind server payload to verified user ID |
| Network error, unexpected status/DTO, redirect or deadline exceeded | Fixed `/session-unavailable` destination; fail closed           |
| Client session no longer authenticated                              | Withhold protected content and navigate to `/login`             |
| Client identity differs from verified server identity               | Withhold previous identity's content and reload                 |

The reviewed server helper forwards only allowlisted Identity ticket cookies (including chunked ticket cookies) to the configured `BACKEND_ORIGIN`, uses `cache: "no-store"`, rejects redirects, and applies an eight-second verification deadline. The protected App Router layout and protected pages use server-side verification. The client gate revalidates session state and does not replace backend authorization. Successful login/logout navigate to fixed internal routes; untrusted return URLs are not used.

The ten protected paths covered by the HTTP smoke script are `/dashboard`, `/media`, `/posts`, `/posts/new`, `/posts/p1`, `/calendar`, `/social-accounts`, `/publishing`, `/analytics`, and `/settings`. `/posts/p1` is a representative detail route, not a separate API resource. Business data remains demonstrative; membership, selected workspace authorization and resource isolation are Task #25 responsibilities. No claims of actual tenant isolation are made at this stage.

<!-- task-24.18-final-verification -->

## Workspace Creation DTOs — Task 25.01.04

The CreateWorkspaceRequest and WorkspaceResponse
DTOs are defined in SocialFlow.Application.

CreateWorkspaceRequest accepts only name and
optional timeZone.

Names are required and limited to 120 characters.
Time zones are limited to 64 characters and must
be supported IANA identifiers or UTC.

Missing or null timeZone defaults to Europe/Istanbul.
Explicit blank or invalid time zones are rejected.
Names and time zones are trimmed before persistence.

WorkspaceResponse exposes id, name, timeZone,
currentUserRole, version and createdAtUtc.

User identity, membership role, identifiers and
version must be assigned by the server.

DTO definitions are implemented. The POST
/api/v1/workspaces endpoint is not yet implemented.

## Workspace Creation Endpoint — Task 25.01.06

POST /api/v1/workspaces

### Authentication

- Valid Identity authentication cookie.
- Valid X-CSRF-TOKEN header.
- No X-Workspace-Id header required.

### Request

CreateWorkspaceRequest accepts name and
optional timeZone.

### Responses

- 201: WorkspaceResponse.
- 400: Invalid request or antiforgery token.
- 401: Missing or invalid authenticated identity.
- 500: Unexpected server error.

### Response Headers

- Cache-Control: no-store
- ETag: "rev-1" on successful creation.

The Location header is deferred until the
workspace details endpoint is implemented.

The endpoint implementation is complete.
Full HTTP integration verification is pending.

## Workspace Creation Security Verification — Task 25.01.07

The workspace creation authentication flow is:

1. GET /api/v1/auth/csrf
2. POST /api/v1/auth/login
3. GET /api/v1/auth/csrf
4. POST /api/v1/workspaces

The final request requires the authenticated
session cookie and the refreshed X-CSRF-TOKEN.

Missing or invalid authentication returns 401.
Authenticated requests with invalid antiforgery
tokens return 400.

Unknown request properties cannot override
server-controlled workspace values.

Successful creation returns 201, WorkspaceResponse
and ETag "rev-1".

HTTP security verification results are recorded
in WORKSPACE_IMPLEMENTATION.md.

## Workspace Creation Integration — Task 25.01.08

The workspace creation API is covered by
HTTP integration tests for:

- Request validation and malformed JSON.
- Default timezone behavior.
- Multiple workspace creation.
- Deleted user and post-logout rejection.
- Atomic persistence and failure recovery.
- ProblemDetails response contracts.
- Exact successful response fields.
- ETag and no-store response headers.

Unexpected persistence failures return
HTTP 500 with INTERNAL_ERROR and a generic
error description.

Database exception details must not be exposed
to the client.

Verification results are recorded in
WORKSPACE_IMPLEMENTATION.md.

The workspace creation endpoint does not
implement full multi-tenant authorization.

## Workspace Frontend Client — Task 25.01.09

The frontend workspace client is implemented in
src/lib/api/workspaces.ts.

The client obtains a fresh antiforgery token
before submitting workspace creation requests.

CreateWorkspaceRequest contains:

- name: string
- timeZone?: string | null

WorkspaceResponse contains:

- id
- name
- timeZone
- currentUserRole
- version
- createdAtUtc

Successful creation requires HTTP 201,
owner role and version 1.

Responses are validated at runtime before
being returned to frontend components.

The client reuses ApiError and ProblemDetails
handling without automatically retrying POST.

Response header extraction is not implemented.
The response body version is retained for
future concurrency handling.

At Task 25.01.09 the creation UI was not yet implemented. It was completed in #25.01.11 and integrated with onboarding in #25.01.12.

## Workspace Form Validation — Task 25.01.10

The workspace creation form prepares a typed
CreateWorkspaceRequest only after validation.

The form uses Europe/Istanbul by default
and offers a limited selection of IANA zones.

Backend validation remains authoritative.
The frontend does not implement the complete
server-supported time zone catalog.

Backend validation errors are mapped to
name and timeZone case-insensitively.

Raw diagnostic messages are not displayed.

Network failures, aborted requests and invalid
success responses may represent uncertain
workspace creation outcomes.

The frontend must not automatically retry
an uncertain creation request.

## Workspace Onboarding Status — Task 25.01.12

GET /api/v1/workspaces/status

Authentication: Required.

CSRF: Not required for this read-only request.

X-Workspace-Id: Not required.

Successful response: HTTP 200.

Response body:

{
"hasWorkspace": true
}

hasWorkspace is true when the authenticated user
has at least one non-revoked membership in a
non-disabled workspace.

Otherwise, hasWorkspace is false.

Anonymous or nonexistent users receive HTTP 401.

Responses use Cache-Control: no-store.

The endpoint returns no workspace identifiers,
membership lists or information about other users.

This endpoint is intended for onboarding only.
It does not replace the paginated workspace list
or tenant-scoped authorization.

## Workspace Listing Contract — Task 25.02.01

This section records the DTO-only implementation
snapshot from Task 25.02.01.

The current implemented HTTP contract is documented
in Workspace Listing Endpoint, Task 25.02.04.

### Status

Application-layer DTOs are introduced for the
planned paginated workspace listing endpoint.

The query service, database pagination and
HTTP endpoint are not implemented in this task.

### Endpoint

GET /api/v1/workspaces?page=1&pageSize=20

### Authentication and Security

- Identity authentication is required.
- CSRF is not required for this read-only request.
- X-Workspace-Id is not required.
- User identity must be obtained from the
  authenticated server-side principal.
- Revoked memberships must be excluded.
- Disabled workspaces must be excluded.
- Pagination totals must be scoped to the
  authenticated user's eligible memberships.
- Responses must use Cache-Control: no-store.

### Pagination Request

WorkspaceListRequest:

| Field    | Type | Default | Validation  |
| -------- | ---- | ------- | ----------- |
| page     | int  | 1       | Minimum 1   |
| pageSize | int  | 20      | Range 1-100 |

The pagination offset is calculated as:

(page - 1) \* pageSize

The request is invalid when the calculated
offset exceeds Int32.MaxValue.

Offset validation uses Int64 arithmetic to
prevent integer overflow during validation.

Malformed integer query parameters must be
rejected by ASP.NET Core model binding.

### Pagination Response

PagedResponse<WorkspaceResponse> exposes:

- items
- page
- pageSize
- totalItems
- totalPages

The existing six-field WorkspaceResponse
contract is reused without modification.

Example:

```json
{
  "items": [
    {
      "id": "f1b10111-98af-4a30-8629-9ed99c2ea111",
      "name": "Creator Studio",
      "timeZone": "Europe/Istanbul",
      "currentUserRole": "owner",
      "version": 1,
      "createdAtUtc": "2026-12-16T09:00:00Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 1,
  "totalPages": 1
}
```

### Sorting

Results must be ordered by:

1. createdAtUtc DESC
2. id DESC

The secondary ordering provides a deterministic
tie-breaker for equal creation timestamps.

### Empty Pages

Users without eligible workspaces receive:

```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalItems": 0,
  "totalPages": 0
}
```

A valid page beyond the available range
returns HTTP 200 with an empty items array.

The requested page and pageSize are preserved.

### Expected HTTP Responses

- 200: Paginated workspace response.
- 400: Invalid pagination parameters.
- 401: Missing or invalid authenticated identity.
- 500: Unexpected sanitized server error.

HTTP integration and enforcement are deferred
to Task 25.02.04.

## Workspace Listing Endpoint — Task 25.02.04

### Endpoint

GET /api/v1/workspaces

### Query Parameters

| Parameter | Type | Default | Validation  |
| --------- | ---- | ------- | ----------- |
| page      | int  | 1       | Minimum 1   |
| pageSize  | int  | 20      | Range 1-100 |

The calculated offset must not exceed
Int32.MaxValue.

Malformed integer parameters are rejected
by ASP.NET Core model binding.

### Authentication

- Valid Identity authentication is required.
- X-CSRF-TOKEN is not required.
- X-Workspace-Id is not required.

User identity is obtained exclusively from
the authenticated server-side principal.

Caller-supplied user identifiers, roles and
workspace context headers do not determine
workspace listing visibility.

### Successful Response

HTTP 200 OK

```json
{
  "items": [
    {
      "id": "f1b10111-98af-4a30-8629-9ed99c2ea111",
      "name": "Creator Studio",
      "timeZone": "Europe/Istanbul",
      "currentUserRole": "owner",
      "version": 1,
      "createdAtUtc": "2026-12-16T09:00:00Z"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalItems": 1,
  "totalPages": 1
}
```

The application-level WorkspaceListResult
wrapper is not exposed in the HTTP response.

### Visibility Rules

Only active memberships in non-disabled
workspaces are included.

The current user's role is obtained from
the matching WorkspaceMember record.

TotalItems is calculated from the same
membership-scoped query as the returned items.

### Ordering

- createdAtUtc DESC.
- id DESC.

### Empty Results

An existing user without eligible memberships
receives HTTP 200 with an empty items array,
totalItems = 0 and totalPages = 0.

Valid out-of-range pages preserve the requested
page and pageSize and return an empty items array.

### Errors

- 400: VALIDATION_FAILED.
- 401: UNAUTHORIZED.
- 500: INTERNAL_ERROR.

Errors use the existing ProblemDetails contract.

Authentication middleware rejects anonymous
requests before controller model validation.

### Headers

Cache-Control: no-store

No listing-specific ETag or Location header
is introduced.

### Consistency

Count and page queries are executed separately.
Concurrent changes may temporarily affect
pagination metadata consistency.

### Status

The HTTP listing endpoint is implemented.

Frontend API client and real listing UI integration are implemented (Tasks 25.02.05–25.02.08). Task 25.02.12 recorded successful local regression and security verification; see [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md). Workspace details, selection, switching, settings and resource-level authorization remain deferred.

## Workspace Context API — Task 25.03

### Implementation Status

- Task 25.03.01: Architecture and API contracts completed.
- Task 25.03.02: DTOs and version validation completed.
- Task 25.03.03: Membership validation completed.
- Task 25.03.04: Context persistence and authentication lifecycle completed.
- Task 25.03.05: HTTP endpoint implementation prepared; local verification pending.

Frontend context integration remains pending.

### Base Endpoint

`/api/v1/workspaces/context`

### Available Operations

| Method | Endpoint                   | Description                |
| ------ | -------------------------- | -------------------------- |
| GET    | /api/v1/workspaces/context | Read current context       |
| PUT    | /api/v1/workspaces/context | Select or switch workspace |
| DELETE | /api/v1/workspaces/context | Clear workspace selection  |

### Authentication

All workspace context endpoints require:

- Valid ASP.NET Core Identity authentication cookie.
- Trusted server-issued authentication session identifier.
- Active server-side authentication session.
- Valid authenticated user identity.

User and session identifiers are obtained exclusively
from trusted server-side claims.

Client-supplied user identifiers, session identifiers
and roles are not trusted.

### Required Headers

| Header                         | GET      | PUT      | DELETE   |
| ------------------------------ | -------- | -------- | -------- |
| Authentication cookie          | Required | Required | Required |
| Content-Type: application/json | No       | Required | No       |
| X-CSRF-TOKEN                   | No       | Required | Required |
| X-Workspace-Context-Version    | No       | Required | Required |

X-Workspace-Id is not required.

All context responses use:

Cache-Control: no-store

### Context Response

The WorkspaceContextResponse DTO contains:

| Property        | Type           | Description                     |
| --------------- | -------------- | ------------------------------- |
| contextVersion  | number         | Current session context version |
| activeWorkspace | object or null | Current authorized workspace    |

An empty context:

```json
{
  "contextVersion": 0,
  "activeWorkspace": null
}
```

A selected context:

```json
{
  "contextVersion": 1,
  "activeWorkspace": {
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "name": "Personal Workspace",
    "role": "owner"
  }
}
```

### Active Workspace Summary

| Property | Type   |
| -------- | ------ |
| id       | UUID   |
| name     | string |
| role     | string |

Supported role values:

- owner
- admin
- member

The role is resolved from current membership data.

The context response does not expose authentication
session identifiers, user identifiers or workspace
entity versions.

The context summary uses `role`, rather than the
listing response's `currentUserRole`.

### GET /api/v1/workspaces/context

Returns the current authentication session's
workspace context.

#### Request

No request body or context version header is required.

#### Successful Response

HTTP 200 OK.

```json
{
  "contextVersion": 0,
  "activeWorkspace": null
}
```

#### Behavior

- A new session starts with version zero.
- An existing selection is restored from PostgreSQL.
- Membership and workspace availability are checked.
- Unavailable workspaces are not exposed as active.
- Context reads do not increment the version.

If the stored workspace becomes unavailable,
activeWorkspace is returned as null without
automatically changing the stored workspace ID
or context version.

### PUT /api/v1/workspaces/context

Selects or switches the active workspace.

#### Required Headers

```http
Content-Type: application/json
X-CSRF-TOKEN: <csrf-token>
X-Workspace-Context-Version: 0
```

#### Request Body

```json
{
  "workspaceId": "550e8400-e29b-41d4-a716-446655440000"
}
```

The request uses SelectWorkspaceRequest.

Validation requirements:

- workspaceId is required.
- workspaceId must be a valid UUID.
- Guid.Empty is rejected.
- Null identifiers are rejected.
- Missing or null request bodies are rejected.
- Unknown JSON properties are rejected.
- Context version must be supplied in the header.
- User and session identifiers must not be supplied.

#### Successful Response

HTTP 200 OK.

```json
{
  "contextVersion": 1,
  "activeWorkspace": {
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "name": "Personal Workspace",
    "role": "owner"
  }
}
```

#### Authorization

The selected workspace must:

- Exist.
- Be enabled.
- Have an active membership for the authenticated user.
- Have a recognized membership role.

Unavailable workspaces return a uniform HTTP 404
response without disclosing their existence.

#### Version Behavior

A successful state-changing selection increments
the context version exactly once.

Selecting the already active workspace with the
current version is a successful no-op.

A stale version returns HTTP 409.

### DELETE /api/v1/workspaces/context

Clears the current workspace selection.

This operation does not delete the workspace,
its memberships or its resources.

#### Required Headers

```http
X-CSRF-TOKEN: <csrf-token>
X-Workspace-Context-Version: 1
```

No request body is required.

#### Successful Response

HTTP 200 OK.

```json
{
  "contextVersion": 2,
  "activeWorkspace": null
}
```

#### Behavior

- Clears the persisted workspace selection.
- Preserves the authentication session.
- Preserves context version history.
- Increments the version for a state-changing clear.
- Clearing an already empty context with the current
  version is a successful no-op.

### Context Version Validation

Header name:

`X-Workspace-Context-Version`

The existing WorkspaceContextVersion parser is reused.

Supported range:

0 through 9007199254740991 inclusive.

The upper boundary corresponds to JavaScript's
Number.MAX_SAFE_INTEGER.

Accepted values contain exactly one sequence
of ASCII decimal digits.

Leading zeroes are accepted.

The following are invalid:

- Negative values.
- Explicit positive signs.
- Non-numeric values.
- Decimal fractions.
- Exponent notation.
- Whitespace in the parsed value.
- Comma-separated values.
- Multiple header values.
- Values exceeding the maximum supported version.

A missing header returns HTTP 428.

A present but malformed header returns HTTP 400.

Header syntax validation does not authorize
workspace access or compare persisted versions.

### Optimistic Concurrency

The supplied context version must match the
persisted context version.

Version comparison and context updates are
performed atomically by WorkspaceContextService.

Concurrent state-changing mutations using the
same expected version cannot both succeed.

The context version must never be reset or wrapped.

When the maximum supported version is reached:

- A valid current-version no-op remains successful.
- An operation requiring another increment fails closed.
- Version exhaustion maps to HTTP 500.

ContextVersion is independent of Workspace.Version.

### HTTP Result Mapping

| Application Result   | HTTP Status               |
| -------------------- | ------------------------- |
| Success              | 200 OK                    |
| InvalidInput         | 400 Bad Request           |
| InvalidSession       | 401 Unauthorized          |
| WorkspaceUnavailable | 404 Not Found             |
| VersionConflict      | 409 Conflict              |
| VersionExhausted     | 500 Internal Server Error |

Additional request-level errors:

| Condition                      | HTTP Status |
| ------------------------------ | ----------- |
| Missing authentication         | 401         |
| Invalid CSRF token             | 400         |
| Missing CSRF token             | 400         |
| Invalid JSON request           | 400         |
| Invalid context version        | 400         |
| Missing context version        | 428         |
| Unsupported request media type | 415         |
| Unexpected server error        | 500         |

Authentication and request validation may reject
a request before controller execution.

### Error Response Convention

Errors follow the existing ProblemDetails
and ValidationProblemDetails conventions.

Existing application error codes are preserved.

The current global configuration maps:

| HTTP Status            | Error Code        |
| ---------------------- | ----------------- |
| 400 validation failure | VALIDATION_FAILED |
| 400 general failure    | BAD_REQUEST       |
| 401                    | UNAUTHORIZED      |
| 403                    | FORBIDDEN         |
| 404                    | NOT_FOUND         |
| 500                    | INTERNAL_ERROR    |

Statuses without a dedicated mapping use HTTP_ERROR.

The frontend must use the HTTP status to distinguish
context conflicts and missing preconditions.

Unexpected internal exceptions must not expose
database details or stack traces to clients.

### Session Isolation

Workspace context belongs to an authentication
session rather than a global user preference.

Independent sessions belonging to the same user
may select different workspaces.

Logging out of one session does not clear
another session's context.

Expired or revoked sessions cannot access
workspace context endpoints.

### Persistence Behavior

Workspace context is persisted in PostgreSQL.

The existing AuthenticationSessions and
WorkspaceContexts entities are reused.

Context mutations use transactional persistence,
ordered row locking and conditional version updates.

No additional database migration is required
for the HTTP endpoint implementation.

### Frontend Integration Contract

Status: Implemented and locally verified
in Tasks 25.03.06–25.03.10.

The frontend uses the existing authenticated
API client and workspace context endpoints.

#### Frontend Types

```typescript
type ActiveWorkspaceResponse = {
  id: string;
  name: string;
  role: "owner" | "admin" | "member";
};

type WorkspaceContextResponse = {
  contextVersion: number;
  activeWorkspace: ActiveWorkspaceResponse | null;
};

type SelectWorkspaceRequest = {
  workspaceId: string;
};
```

#### Frontend Operations

| Operation             | HTTP Method | Endpoint            |
| --------------------- | ----------- | ------------------- |
| getWorkspaceContext   | GET         | /workspaces/context |
| selectWorkspace       | PUT         | /workspaces/context |
| clearWorkspaceContext | DELETE      | /workspaces/context |

Paths are relative to the existing /api/v1
API base path.

All successful context operations return
HTTP 200 with WorkspaceContextResponse.

#### Request Requirements

The frontend:

- Includes same-origin authentication credentials.
- Uses the existing API client configuration.
- Obtains a fresh CSRF token before mutations.
- Sends the current context version.
- Validates mutation inputs.
- Validates successful response payloads.
- Supports request cancellation.
- Does not automatically retry failed mutations.

Required mutation headers:

```http
X-CSRF-TOKEN: <csrf-token>
X-Workspace-Context-Version: <expected-version>
```

PUT requests include a JSON body containing
only workspaceId.

DELETE requests do not require a request body.

#### Response Validation

The frontend validates:

- A non-negative safe integer context version.
- The supported maximum context version.
- A nullable active workspace.
- A valid nonempty workspace UUID.
- A valid workspace name.
- A recognized membership role.

Version zero requires an empty active context.

A successful PUT response must identify the
requested workspace.

Successful mutation responses must contain
either the expected version or its immediate
successor.

A successful DELETE response must contain
a null activeWorkspace.

#### Authoritative Context

The Workspace Context Provider consumes the
validated server response.

The frontend does not independently assign
a new context version.

Workspace cards and the Workspace Switcher
use the shared provider rather than issuing
independent context mutation requests.

Browser storage is not an authoritative
workspace selection mechanism.

#### Conflict Handling

HTTP 409 indicates a stale context version.

The frontend must retrieve the authoritative
context and allow a new explicit selection.

The original stale mutation must not be
automatically replayed.

#### Failure Handling

HTTP 401 requires authentication lifecycle
handling.

HTTP 404 indicates an unavailable workspace
without disclosing whether it exists.

Invalid or unexpected response payloads
must not become authoritative frontend state.

Failed workspace selection must not trigger
successful Dashboard navigation.

A cancelled or failed network response does
not prove that the server mutation was rolled back.

Authoritative context must be reconciled
before relying on an uncertain mutation result.

### Security Boundaries

Workspace context identifies the currently
selected workspace.

It does not independently authorize access
to workspace-owned resources.

Every future tenant-scoped resource operation
must enforce its own authorization requirements.

Context selection must not be treated as
proof of permanent membership or unrestricted
resource access.

Client-side navigation and disabled buttons
are usability controls, not authorization controls.

### Verification Status

Task 25.03.05:

- Backend context HTTP integration: 13/13 passed.
- Backend regression: Passed.
- Manual HTTP verification: Passed.
- GitHub repository review: Completed.

Verified backend implementation commit:

4cf2f661a74c2907466b5a1da481ac724cb0116d

Tasks 25.03.06–25.03.10:

- Frontend context API tests: 19/19 passed.
- Workspace unit regression: Passed.
- Workspace selection and switching E2E: Passed.
- Frontend production build: Passed.
- Manual integration verification: Passed.

Execution results are developer-reported.

The frontend integration package remains
pending commit, push and final repository review.

Independent CI and production deployment
approval are not claimed.

### Workspace Context Integration Clarification

The workspace context API contract remains unchanged in Tasks 25.03.11–25.03.15.

GET /api/v1/workspaces/context remains the authoritative source for the active workspace and context version.

PUT and DELETE context operations require the existing CSRF and context-version headers.

HTTP 404 indicates that the requested workspace is unavailable to the authenticated user.

HTTP 409 indicates a context version conflict.

After a failed or uncertain mutation, clients must reconcile through GET before allowing another mutation.

Clients must not automatically replay context mutations.

A successful context mutation does not authorize arbitrary workspace-owned resource operations. Resource endpoints must enforce their own authorization requirements.
