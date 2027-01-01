# Post Management

## Overview

The Post Management module provides workspace-scoped
management of multi-platform social media posts.

The current implementation supports:

- Post persistence.
- Listing, filtering and pagination.
- Post details retrieval.
- Authenticated media previews.
- Draft creation.
- Multi-platform content.
- Optional media attachments.
- A five-step post creation wizard.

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

New posts are always created as drafts with version 1.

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

Deleting a post at the database level does not
delete its media asset.

Deleting media referenced by a post returns
HTTP 409 Conflict.

Post deletion through the API is not implemented yet.

## API Endpoints

Base path: /api/v1/posts

| Method | Endpoint           | Description            |
| ------ | ------------------ | ---------------------- |
| GET    | /api/v1/posts      | List workspace posts.  |
| GET    | /api/v1/posts/{id} | Retrieve post details. |
| POST   | /api/v1/posts      | Create a draft.        |

All endpoints require an authenticated session
and a valid X-Workspace-Id header matching
the active workspace context.

### Authorization

| Operation         | Owner | Admin | Member |
| ----------------- | ----- | ----- | ------ |
| List posts        | Yes   | Yes   | Yes    |
| Read post details | Yes   | Yes   | Yes    |
| Create draft      | Yes   | No    | No     |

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

### Create Draft

POST /api/v1/posts

Required headers:

- Content-Type: application/json
- X-Workspace-Id
- X-CSRF-TOKEN

The authenticated session is provided through
the existing cookie authentication mechanism.

Example request:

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

Connected social accounts are not required.

The server assigns:

- Post identifier.
- Workspace identifier.
- Creator identifier.
- Draft workflow status.
- Initial version.
- UTC timestamps.

Creation and platform content persistence occur
within a database transaction.

### Response Status Codes

| Status | Description                                    |
| ------ | ---------------------------------------------- |
| 200    | Successful read request.                       |
| 201    | Draft created.                                 |
| 400    | Invalid input, workspace header or CSRF token. |
| 401    | Missing or invalid session.                    |
| 403    | Access forbidden.                              |
| 404    | Workspace, post or media unavailable.          |
| 415    | Unsupported request content type.              |
| 429    | Rate limit exceeded.                           |

Cross-workspace post and media identifiers
return 404 when accessed through a valid
workspace context.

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

Matching TypeScript contracts are defined in:

frontend/src/types/post/PostContracts.ts

Read operations and response validation:

frontend/src/lib/api/posts.ts

Draft creation:

frontend/src/lib/api/post-commands.ts

UpdatePostRequest is reserved for the next stage.

## Validation Limits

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

Duplicate platforms and duplicate normalized tags
are rejected.

Tags are trimmed and leading hash characters
are removed.

Platform-specific publishing requirements
will be validated in subsequent stages.

## Frontend Integration

The following routes use real backend data:

- /posts
- /posts/{id}
- /posts/new

### Post Listing

- Server-side pagination.
- Search and status/platform filters.
- Loading, empty and error states.
- Retry operations.
- Workspace-scoped requests.
- Request cancellation.

### Post Details

- Post metadata.
- Platform-specific content.
- Authenticated image and video previews.
- Unavailable post handling.
- Request cancellation and retry.

The existing MediaDetails component is reused
in read-only mode.

Unsupported scheduling information and mock
statistics are not displayed.

### Post Creation Wizard

The original five-step wizard is integrated
with the real backend.

1. Media selection.
2. Platform selection.
3. Content editing.
4. Review.
5. Save draft.

The wizard supports:

- Workspace-scoped media listing.
- Media search, filtering and pagination.
- Image and video previews.
- Optional media selection.
- Optional platform selection.
- Independent platform content.
- General post title and description.
- Draft validation.
- Real review data.
- Secure draft creation.
- Navigation to the created post details.

Publishing and scheduling remain disabled.

The wizard is reset when the active workspace
context changes.

Duplicate submissions are prevented while a
creation request is in progress.

Uncertain creation outcomes are not retried
automatically.

## Security

The module includes:

- Workspace-scoped database relationships.
- Composite foreign keys.
- Restricted deletion of referenced media.
- Existing session and membership validation.
- Active workspace context validation.
- Owner-only draft creation.
- Workspace-scoped post queries.
- IDOR protection.
- Pagination and search validation.
- Runtime API response validation.
- Request cancellation on context changes.
- No-store response caching policy.
- Existing global CSRF protection.
- Request DTOs excluding server-controlled fields.
- Transactional draft creation.
- Optimistic concurrency token configuration.

GET endpoints do not require CSRF tokens.

POST requests require a valid CSRF token.

Concurrency conflict handling for updates
will be implemented in the next stage.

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

### Read API Integration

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

### Command API Integration

PostCommandApiTests verifies:

- Anonymous access rejection.
- Workspace header validation.
- Active workspace validation.
- CSRF enforcement.
- Draft input validation.
- Duplicate platform and tag rejection.
- Missing media rejection.
- Successful draft creation.
- Created response and Location header.
- Content normalization and persistence.
- Minimal draft support.
- Owner-only creation.
- Tenant isolation.
- No persistence from rejected requests.

Integration tests use isolated PostgreSQL 18
containers through Testcontainers.

### Frontend API and Validation Tests

The posts-api.test.mjs suite contains
20 post query tests.

The post-commands.test.mjs suite contains:

- 12 post creation API tests.
- 8 draft validation tests.

The tests cover:

- Request construction.
- Workspace and CSRF headers.
- Runtime response validation.
- Media attachment identifiers.
- Server-controlled field exclusion.
- Error and cancellation handling.
- Prevention of automatic POST retries.
- Draft validation and normalization.

Run all 40 frontend post tests:

    npm run test:posts

### Manual Verification

Draft creation has been manually verified through
the API and the five-step post wizard.

The verification includes:

- Drafts with and without media.
- Multiple platforms.
- Cross-workspace media rejection.
- Authorization and CSRF protection.
- Media search and filtering.
- Content editing and review.
- Workspace switching.
- Duplicate submission prevention.
- Persistence after page refresh.

## Implementation Status

| Stage | Scope                      | Status    |
| ----- | -------------------------- | --------- |
| 27.01 | Post Management Foundation | Completed |
| 27.02 | Post Listing and Details   | Completed |
| 27.03 | Draft Creation             | Completed |
| 27.04 | Post Update and Deletion   | Pending   |
| 27.05 | Final Verification         | Pending   |

## Out of Scope

- Social account OAuth.
- Post scheduling.
- Automated publishing.
- Analytics.
- AI content generation.
- Final publishing wizard integration.
