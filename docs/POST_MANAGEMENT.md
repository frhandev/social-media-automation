# Post Management — Task 27

## 1. Overview

The Post Management module provides persistent,
workspace-scoped management of multi-platform
social media drafts.

It integrates the existing frontend post wizard
with ASP.NET Core, Entity Framework Core,
PostgreSQL and the Media Library.

### Implementation Scope

- Post persistence.
- Listing, filtering and pagination.
- Post details retrieval.
- Authenticated media previews.
- Draft creation.
- Draft updates.
- Draft deletion.
- Optional media attachments.
- Multi-platform content.
- Optimistic concurrency.
- Tenant isolation.
- Automated regression verification.

## 2. Architecture

```mermaid
flowchart TD
    UI[Posts UI and Shared Wizard] --> Client[Posts API Client]
    Client --> Controller[PostsController]
    Controller --> Query[PostQueryService]
    Controller --> Command[PostCommandService]
    Query --> Access[Workspace Access Validation]
    Command --> Access
    Query --> DB[(PostgreSQL)]
    Command --> DB
    Access --> DB
```

The API is authoritative for validation,
authorization and persistence.

Existing authentication, workspace context
and media services are reused.

No separate social account connection
is required to create a draft.

## 3. Domain Model

### Post

| Property        | Description                 |
| --------------- | --------------------------- |
| Id              | Unique post identifier      |
| WorkspaceId     | Owning workspace            |
| CreatedByUserId | Original creator            |
| MediaAssetId    | Optional media reference    |
| Title           | General post title          |
| Description     | Optional description        |
| WorkflowStatus  | Draft or Ready              |
| Version         | Concurrency token           |
| CreatedAtUtc    | Creation timestamp          |
| UpdatedAtUtc    | Last modification timestamp |

### PostPlatformContent

| Property     | Description                 |
| ------------ | --------------------------- |
| Id           | Unique content identifier   |
| WorkspaceId  | Owning workspace            |
| PostId       | Parent post                 |
| Platform     | Target platform             |
| Title        | Optional platform title     |
| Body         | Platform-specific content   |
| Tags         | Platform-specific tags      |
| CallToAction | Optional call to action     |
| CreatedAtUtc | Creation timestamp          |
| UpdatedAtUtc | Last modification timestamp |

### Supported Platforms

- YouTube.
- TikTok.
- Instagram.

These represent draft content targets,
not connected social platform accounts.

## 4. Database Design

```mermaid
erDiagram
    WORKSPACE ||--o{ POST : owns
    WORKSPACE ||--o{ MEDIA_ASSET : owns
    APPLICATION_USER ||--o{ POST : creates
    MEDIA_ASSET o|--o{ POST : attached_to
    POST ||--o{ POST_PLATFORM_CONTENT : contains
```

The module introduces:

- Posts.
- PostPlatformContents.

A post can reference zero or one media asset.

A post can contain zero to three platform
content records, with one record per platform.

Composite foreign keys enforce workspace
consistency between posts, media assets
and platform content.

The database enforces supported workflow
states, supported platforms, non-empty titles,
positive versions and unique platform content.

The Post Version property is configured
as an EF Core concurrency token.

### Migration

AddPostManagement

The migration must be applied before
using the post management endpoints.

### Deletion Rules

| Relationship             | Behavior |
| ------------------------ | -------- |
| Workspace to Posts       | Restrict |
| User to Posts            | Restrict |
| MediaAsset to Posts      | Restrict |
| Post to PlatformContents | Cascade  |

Deleting a post permanently deletes
its platform content.

The attached media asset remains available
in the Media Library.

Deleting media referenced by a post
returns HTTP 409 Conflict.

## 5. Workflow Rules

| Status | Description                                 |
| ------ | ------------------------------------------- |
| draft  | Editable or incomplete post                 |
| ready  | Reserved for subsequent workflow operations |

New posts are created as drafts with version 1.

Only draft posts can be updated or deleted
through the current post management endpoints.

The current API does not expose a workflow
transition from draft to ready.

Publishing and scheduling are outside
the scope of this module.

## 6. Authorization

| Operation         | Owner | Admin | Member |
| ----------------- | ----- | ----- | ------ |
| List posts        | Yes   | Yes   | Yes    |
| Read post details | Yes   | Yes   | Yes    |
| Create draft      | Yes   | No    | No     |
| Update draft      | Yes   | No    | No     |
| Delete draft      | Yes   | No    | No     |

Access requires:

- An authenticated session.
- A valid workspace identifier.
- A matching active workspace context.
- An active workspace.
- An active workspace membership.
- The required workspace role.

Frontend permission checks are not
a substitute for backend authorization.

## 7. API Endpoints

Base path: /api/v1/posts

| Method | Endpoint                             | Success |
| ------ | ------------------------------------ | ------- |
| GET    | /api/v1/posts                        | 200     |
| GET    | /api/v1/posts/{id}                   | 200     |
| POST   | /api/v1/posts                        | 201     |
| PUT    | /api/v1/posts/{id}                   | 200     |
| DELETE | /api/v1/posts/{id}?version={version} | 204     |

### Required Headers

All endpoints require:

- X-Workspace-Id.
- A valid authentication cookie.

Mutation endpoints additionally require:

- X-CSRF-TOKEN.

POST and PUT require:

- Content-Type: application/json.

GET requests do not require a CSRF token.

### Listing Parameters

| Parameter | Default | Description                  |
| --------- | ------- | ---------------------------- |
| page      | 1       | Page number                  |
| pageSize  | 20      | Maximum 100                  |
| status    | None    | draft or ready               |
| platform  | None    | youtube, tiktok or instagram |
| search    | None    | Title and description        |

Search is case-insensitive.

Wildcard characters are treated as literal
search input.

Search length is limited to 255 characters.

Results are ordered by creation time descending,
followed by identifier descending.

### Create Draft

POST /api/v1/posts

Example:

```json
{
  "title": "Product announcement",
  "description": "Campaign draft",
  "mediaAssetId": null,
  "platformContents": [
    {
      "platform": "youtube",
      "title": "Product introduction",
      "body": "Introducing our new product.",
      "tags": ["Product", "SocialFlow"],
      "callToAction": "Learn more"
    }
  ]
}
```

The endpoint returns HTTP 201 Created,
a Location header and the created post details.

Media and platform content are optional.

The server assigns:

- Post identifier.
- Workspace identifier.
- Creator identifier.
- Workflow status.
- Initial version.
- UTC timestamps.

### Update Draft

PUT /api/v1/posts/{id}

Example:

```json
{
  "title": "Updated announcement",
  "description": "Updated campaign",
  "mediaAssetId": null,
  "platformContents": [],
  "version": 1
}
```

The endpoint returns HTTP 200 OK
with the updated post details.

Successful updates increment the version by one.

The post identifier, workspace identifier,
creator identifier and creation timestamp
are preserved.

Platform content is synchronized with
the submitted platform selection.

A null media identifier removes the
association without deleting the media.

### Delete Draft

DELETE /api/v1/posts/{id}?version=2

The current post version must be supplied.

Successful deletion returns HTTP 204 No Content.

Deletion is permanent and requires explicit
confirmation in the frontend.

### Response Status Codes

| Status | Description                             |
| ------ | --------------------------------------- |
| 200    | Successful read or update               |
| 201    | Draft created                           |
| 204    | Draft deleted                           |
| 400    | Invalid input, workspace header or CSRF |
| 401    | Missing or invalid session              |
| 403    | Access forbidden                        |
| 404    | Workspace, post or media unavailable    |
| 409    | Version or workflow conflict            |
| 415    | Unsupported request content type        |
| 429    | Rate limit exceeded where applicable    |

Cross-workspace post and media identifiers
are rejected with HTTP 404 when accessed
through a valid workspace context.

Private post responses use:

    Cache-Control: no-store

## 8. Validation Rules

| Field             | Limit            |
| ----------------- | ---------------- |
| Post title        | 1–200 characters |
| Description       | 5000 characters  |
| Platform title    | 200 characters   |
| Platform body     | 5000 characters  |
| Call to action    | 500 characters   |
| Platform contents | 3 per post       |
| Tags              | 30 per platform  |
| Tag length        | 100 characters   |
| Search            | 255 characters   |
| Page size         | 100 items        |

Duplicate platforms are rejected.

Duplicate normalized tags are rejected.

Tags are trimmed and leading hash
characters are removed.

The frontend supports quoted tags
containing commas and escaped quotes.

Example:

    "AI, Security", Testing

Platform-specific publishing requirements
are deferred to subsequent implementation stages.

## 9. Optimistic Concurrency

Update and delete operations require
the current persisted post version.

A stale version returns HTTP 409 Conflict.

Mutation attempts against non-draft posts
also return HTTP 409 Conflict.

The frontend does not automatically retry
conflicting or uncertain mutations.

Users must reload the resource and review
its current state before attempting another
conflicting mutation.

Creation, update and deletion use
transactional persistence.

## 10. API Contracts

Backend contracts are located under:

    backend/SocialFlow.Application/Posts/Contracts/

The module defines:

- PostListRequest.
- PostListItemResponse.
- PostDetailsResponse.
- PostPlatformContentResponse.
- PostPlatformContentRequest.
- CreatePostRequest.
- UpdatePostRequest.

Matching TypeScript contracts:

    frontend/src/types/post/PostContracts.ts

Read operations:

    frontend/src/lib/api/posts.ts

Mutation operations:

    frontend/src/lib/api/post-commands.ts

The frontend validates API responses
before using returned resource data.

## 11. Frontend Integration

### Routes

| Route            | Purpose        |
| ---------------- | -------------- |
| /posts           | Post listing   |
| /posts/{id}      | Post details   |
| /posts/new       | Draft creation |
| /posts/{id}/edit | Draft editing  |

### Post Listing

- Server-side pagination.
- Search and filtering.
- Loading, empty and error states.
- Request cancellation.
- Workspace-scoped requests.
- Navigation to post details.

### Post Details

- General post metadata.
- Platform-specific content.
- Authenticated media previews.
- Unavailable post handling.
- Request cancellation and retry.
- Owner-only draft mutation actions.

The existing MediaDetails component
is reused in read-only mode.

Unsupported scheduling information
and mock statistics are not displayed.

### Shared Post Wizard

The original five-step wizard is reused
for draft creation and editing.

```mermaid
flowchart LR
    Media[Media] --> Platforms[Platforms]
    Platforms --> Content[Content]
    Content --> Review[Review]
    Review --> Save[Save Draft]
```

The wizard supports:

- Workspace-scoped media selection.
- Optional media and platform selection.
- Independent platform content.
- General title and description.
- Existing draft initialization.
- Input validation.
- Real review data.
- Secure creation and update.
- Navigation to saved post details.

Publishing and scheduling remain disabled.

Wizard state is reset when the verified
active workspace context changes.

Duplicate submissions are prevented
while a mutation is in progress.

### Delete Confirmation

The post details page provides a native
modal confirmation dialog.

The dialog explains permanent deletion
and preservation of attached media.

Successful deletion redirects to /posts.

Version conflicts and uncertain outcomes
require resource revalidation.

## 12. Security Controls

| Control                    | Implementation                     |
| -------------------------- | ---------------------------------- |
| Authentication             | ASP.NET Core cookie authentication |
| Authorization              | Workspace role validation          |
| Tenant isolation           | Workspace-scoped queries           |
| Session validation         | Existing session infrastructure    |
| Context validation         | Session-bound active workspace     |
| CSRF protection            | Global antiforgery validation      |
| IDOR protection            | Scoped resource lookups            |
| Data integrity             | Composite foreign keys             |
| Mass assignment protection | Explicit request DTOs              |
| Concurrency                | EF Core version token              |
| Private caching            | Cache-Control: no-store            |
| Frontend isolation         | Workspace-scoped state             |
| Persistence                | Database transactions              |

The module reuses existing authentication
rate-limiting policies.

The post E2E setup creates new accounts.
Repeated execution can reach the existing
registration rate limit.

A rate-limited setup is not a successful test.

Security controls must not be disabled
to make regression tests pass.

## 13. Automated Tests

### Backend Integration Tests

| Test class           | Tests |
| -------------------- | ----- |
| PostMigrationTests   | 2     |
| PostQueryApiTests    | 1     |
| PostCommandApiTests  | 1     |
| PostMutationApiTests | 1     |
| Total                | 5     |

The tests cover:

- Migration application and persistence.
- Database constraints.
- Cross-workspace relationship rejection.
- Authentication and authorization.
- Workspace context validation.
- CSRF rejection.
- Listing, filtering and pagination.
- Draft validation and creation.
- Draft updates and deletion.
- Version conflict handling.
- Ready post mutation rejection.
- Platform content synchronization.
- Cascade deletion.
- Media preservation.

Integration tests use isolated PostgreSQL 18
containers through Testcontainers.

### Frontend Tests

| Suite                      | Tests |
| -------------------------- | ----- |
| Post queries               | 20    |
| Draft creation             | 12    |
| Draft validation           | 8     |
| Draft updates              | 8     |
| Draft deletion             | 7     |
| Edit round-trip validation | 3     |
| Total                      | 58    |

Run from the frontend directory:

```powershell
npm run test:posts
```

### End-to-End Tests

File:

    frontend/tests/e2e/posts.spec.mjs

Two browser-based integration scenarios:

1. Owner creates, edits and deletes a draft
   without losing its attached media.
2. A draft from workspace A is hidden in
   workspace B and remains readable in A.

The tests verify real frontend/backend
integration, authenticated requests,
workspace headers and CSRF headers.

They also verify persisted content,
version changes, deletion cancellation,
successful deletion and media preservation.

Run only against disposable local
application services and database:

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

## 14. Final Verification Record

Milestone: TASK 27.05.03

Verification source: developer-reported
local execution.

| Verification                  | Result                |
| ----------------------------- | --------------------- |
| Acceptance criteria           | 12/12 passed          |
| Backend Release Build         | Passed                |
| Post integration tests        | 5/5 passed            |
| Full backend regression       | 448 tests passed      |
| Pending EF Core model changes | None                  |
| Frontend regression suites    | 8/8 passed            |
| Frontend post tests           | 58/58 passed          |
| Post E2E tests                | 2/2 passed            |
| TypeScript                    | Passed                |
| ESLint                        | Passed                |
| Frontend production build     | Passed                |
| Working tree                  | Clean at verification |

### Frontend Regression Suites

- test:auth.
- test:auth-forms.
- test:auth-recovery.
- test:auth-session.
- test:auth-routes.
- test:workspace-unit.
- test:media.
- test:posts.

### Test Counting

The five post integration tests are included
in the 448 backend regression tests.

The 58 frontend post tests are included
in the eight frontend regression suites.

The eight suites are test groups, not
eight individual test cases.

The total number of individual frontend
regression tests was not recorded here.

Independent CI execution and line or
branch coverage measurements are not claimed.

## 15. Known Limitations

- Only one optional media attachment per post.
- Only YouTube, TikTok and Instagram draft targets.
- No connected social accounts.
- No live platform publishing.
- No scheduling or background publishing.
- No AI-assisted content generation.
- No exposed transition to Ready.
- Permanent deletion without a trash or restore feature.
- No server-side mutation idempotency keys.
- Production deployment hardening is incomplete.

The automated stale-version tests verify
optimistic concurrency behavior but do
not constitute concurrent load testing.

Database constraints and manual checks
cover additional media isolation cases.

Dedicated API integration coverage for
cross-workspace media attachment can
be expanded in a future testing milestone.

The reported tests do not constitute
an independent penetration test or
production security certification.

## 16. Implementation Status

| Stage    | Scope                                 | Status              |
| -------- | ------------------------------------- | ------------------- |
| 27.01    | Post Management Foundation            | Completed           |
| 27.02    | Post Listing and Details              | Completed           |
| 27.03    | Draft Creation                        | Completed           |
| 27.04    | Post Update and Deletion              | Completed           |
| 27.05.01 | Code Review and Cleanup               | Completed           |
| 27.05.02 | End-to-End Testing                    | Completed           |
| 27.05.03 | Security and Regression               | Completed           |
| 27.05.04 | Documentation and Release Preparation | Prepared for review |
| 27.05.05 | GitHub Review and Merge               | Pending             |

## 17. Release Readiness

The Post Management module has passed
the reported local functional, security
and regression verification.

Final repository review and pull request
approval are required before merging.

This milestone does not approve a
production deployment.

## 18. Next Milestone

TASK 28 — YouTube OAuth Integration.

Social account authorization and token
management will be implemented separately
from the current draft management module.
