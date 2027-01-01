# Post Management

## Overview

The Post Management module provides workspace-scoped
management of multi-platform social media posts.

The current implementation supports post persistence,
listing, filtering, pagination, details retrieval,
and authenticated media previews.

## Technology

- ASP.NET Core
- Entity Framework Core
- PostgreSQL
- Next.js
- TypeScript
- xUnit
- Testcontainers
- Node.js Test Runner

## Domain Model

### Post

- Id
- WorkspaceId
- CreatedByUserId
- MediaAssetId
- Title
- Description
- WorkflowStatus
- Version
- CreatedAtUtc
- UpdatedAtUtc

### PostPlatformContent

- Id
- WorkspaceId
- PostId
- Platform
- Title
- Body
- Tags
- CallToAction
- CreatedAtUtc
- UpdatedAtUtc

## Supported Platforms

- YouTube
- TikTok
- Instagram

## Workflow States

| State | Description                                         |
| ----- | --------------------------------------------------- |
| draft | An incomplete or editable post.                     |
| ready | A post prepared for subsequent workflow operations. |

Scheduling and publishing are implemented separately.

## Database Design

The module introduces two tables:

- Posts
- PostPlatformContents

A post may reference one existing media asset.

Each post can contain one content record per
supported platform.

Composite foreign keys enforce workspace consistency
between posts, media assets and platform content.

## Deletion Rules

| Relationship             | Behavior |
| ------------------------ | -------- |
| Workspace to Posts       | Restrict |
| User to Posts            | Restrict |
| MediaAsset to Posts      | Restrict |
| Post to PlatformContents | Cascade  |

Deleting a post does not delete its media asset.

Deleting media referenced by a post returns
HTTP 409 Conflict.

## API Endpoints

Base path: /api/v1/posts

| Method | Endpoint           | Description            |
| ------ | ------------------ | ---------------------- |
| GET    | /api/v1/posts      | List workspace posts.  |
| GET    | /api/v1/posts/{id} | Retrieve post details. |

Both endpoints require an authenticated session
and a valid X-Workspace-Id header matching
the active workspace context.

Owner, Admin and Member roles can read posts
within their active workspace.

### Listing Parameters

| Parameter | Default | Description                   |
| --------- | ------- | ----------------------------- |
| page      | 1       | Page number.                  |
| pageSize  | 20      | Page size, maximum 100.       |
| status    | None    | draft or ready.               |
| platform  | None    | youtube, tiktok or instagram. |
| search    | None    | Title and description search. |

Search is case-insensitive and treats wildcard
characters as literal search input.

Search length is limited to 255 characters.

Posts are sorted by creation time descending,
followed by identifier descending.

### Response Status Codes

| Status | Description                          |
| ------ | ------------------------------------ |
| 200    | Successful request.                  |
| 400    | Invalid request or workspace header. |
| 401    | Missing or invalid session.          |
| 403    | Access forbidden.                    |
| 404    | Workspace or post unavailable.       |

Cross-workspace post identifiers return 404.

Private post responses use Cache-Control: no-store.

## API Contracts

The application layer defines:

- PostListRequest
- PostListItemResponse
- PostDetailsResponse
- PostPlatformContentResponse
- PostPlatformContentRequest
- CreatePostRequest
- UpdatePostRequest

Matching TypeScript response and mutation contracts
are defined in:

frontend/src/types/post/PostContracts.ts

Listing requests and API response validation
are implemented in:

frontend/src/lib/api/posts.ts

Creation and update contracts are reserved for
subsequent implementation stages.

## Validation Limits

| Field             | Limit           |
| ----------------- | --------------- |
| Title             | 200 characters  |
| Description       | 5000 characters |
| Platform body     | 5000 characters |
| Call to action    | 500 characters  |
| Platform contents | 3 per post      |
| Tags              | 30 per platform |
| Search            | 255 characters  |
| Page size         | 100 items       |

Platform-specific publishing limits will be
validated in subsequent stages.

## Frontend Integration

The following routes use real backend data:

- /posts
- /posts/{id}

The post listing supports:

- Server-side pagination.
- Search and status/platform filters.
- Loading, empty and error states.
- Retry operations.
- Workspace-scoped requests.
- Request cancellation.

The post details page supports:

- Post metadata.
- Platform-specific content.
- Authenticated image and video previews.
- Unavailable post handling.
- Request cancellation and retry.

The existing MediaDetails component is reused
in read-only mode.

Unsupported scheduling information and mock
statistics are not displayed.

## Security

The module includes:

- Workspace-scoped database relationships.
- Composite foreign keys.
- Restricted deletion of referenced media.
- Existing session and membership validation.
- Active workspace context validation.
- Workspace-scoped post queries.
- IDOR protection.
- Pagination and search validation.
- Runtime API response validation.
- Request cancellation on context changes.
- No-store response caching policy.
- Existing global CSRF protection.
- Request DTOs excluding server-controlled fields.
- Optimistic concurrency token configuration.

GET endpoints do not require CSRF tokens.

Mutation authorization and concurrency conflict
handling will be implemented in subsequent stages.

## Testing

### Database Integration

PostMigrationTests verifies:

- Migration application.
- Post and platform content persistence.
- Database validation constraints.
- Cross-workspace relationship rejection.
- Duplicate platform rejection.
- Linked media deletion protection.
- Cascade deletion of platform content.
- Preservation of original media.

### API Integration

PostQueryApiTests verifies:

- Authentication and workspace context.
- Owner, Admin and Member read access.
- Tenant isolation and IDOR protection.
- Listing, pagination and sorting.
- Status and platform filtering.
- Case-insensitive and literal wildcard search.
- Query parameter validation.
- Post details and platform content.
- Workspace switching.
- Private response cache headers.

Integration tests use isolated PostgreSQL 18
containers through Testcontainers.

### Frontend API Tests

The posts-api.test.mjs suite verifies:

- Request construction and workspace headers.
- Pagination and filtering.
- Runtime response validation.
- Duplicate identifier rejection.
- Cross-workspace response rejection.
- Post details retrieval.
- Error and cancellation handling.
- Incomplete draft support.

Run the frontend post tests:

    npm run test:posts

## Implementation Status

| Stage | Scope                      | Status    |
| ----- | -------------------------- | --------- |
| 27.01 | Post Management Foundation | Completed |
| 27.02 | Post Listing and Details   | Completed |
| 27.03 | Draft Creation             | Pending   |
| 27.04 | Post Update and Deletion   | Pending   |
| 27.05 | Final Verification         | Pending   |

## Out of Scope

- Social account OAuth.
- Post scheduling.
- Automated publishing.
- Analytics.
- AI content generation.
- Final post wizard integration.
