# Post Management

## Overview

The Post Management module provides workspace-scoped
management of multi-platform social media posts.

The implementation supports:

- Post persistence.
- Listing, filtering and pagination.
- Post details retrieval.
- Authenticated media previews.
- Draft creation.
- Draft updates and deletion.
- Multi-platform content.
- Optional media attachments.
- A shared five-step creation and editing wizard.
- Optimistic concurrency protection.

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

New posts are created as drafts with version 1.

Only draft posts can be updated or deleted through
the current post management endpoints.

Scheduling and publishing are outside this stage.

## Database Design

The module introduces two tables:

- Posts
- PostPlatformContents

A post may reference one existing media asset.

Each post can contain one content record per
supported platform.

Composite foreign keys enforce workspace consistency
between posts, media assets and platform content.

Post Version is configured as an optimistic
concurrency token.

## Deletion Rules

| Relationship             | Behavior |
| ------------------------ | -------- |
| Workspace to Posts       | Restrict |
| User to Posts            | Restrict |
| MediaAsset to Posts      | Restrict |
| Post to PlatformContents | Cascade  |

Deleting a post permanently removes its platform
content but preserves its attached media asset.

Deleting media referenced by a post returns
HTTP 409 Conflict.

## API Endpoints

Base path: /api/v1/posts

| Method | Endpoint                             | Description            |
| ------ | ------------------------------------ | ---------------------- |
| GET    | /api/v1/posts                        | List workspace posts.  |
| GET    | /api/v1/posts/{id}                   | Retrieve post details. |
| POST   | /api/v1/posts                        | Create a draft.        |
| PUT    | /api/v1/posts/{id}                   | Update a draft.        |
| DELETE | /api/v1/posts/{id}?version={version} | Delete a draft.        |

All endpoints require an authenticated session
and a valid X-Workspace-Id header matching
the active workspace context.

### Authorization

| Operation         | Owner | Admin | Member |
| ----------------- | ----- | ----- | ------ |
| List posts        | Yes   | Yes   | Yes    |
| Read post details | Yes   | Yes   | Yes    |
| Create draft      | Yes   | No    | No     |
| Update draft      | Yes   | No    | No     |
| Delete draft      | Yes   | No    | No     |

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

### Update Draft

PUT /api/v1/posts/{id}

Required headers:

- Content-Type: application/json
- X-Workspace-Id
- X-CSRF-TOKEN

The update request contains the draft fields
and the current post version.

Example request:

```json
{
  "title": "Updated announcement",
  "description": "Updated campaign",
  "mediaAssetId": null,
  "platformContents": [],
  "version": 1
}
```

The endpoint returns HTTP 200 OK with the
updated post details.

Successful updates increment Version by one.

Post identity, workspace identity, creator
identity and creation timestamp are preserved.

Platform content reflects the submitted
platform selection.

A null media identifier removes the post's
media association without deleting the media.

### Delete Draft

DELETE /api/v1/posts/{id}?version=2

Required headers:

- X-Workspace-Id
- X-CSRF-TOKEN

The endpoint returns HTTP 204 No Content
after successful deletion.

The current version must be supplied.

Deletion is permanent and requires explicit
confirmation in the frontend.

### Concurrency

Update and delete operations validate the
client-provided version against the current
persisted version.

Stale versions return HTTP 409 Conflict.

Non-draft mutation attempts also return
HTTP 409 Conflict.

The frontend does not automatically retry
conflicting mutations.

Users must reload the resource and review its
current state before attempting another mutation.

Creation, update and deletion use transactional
persistence.

### Response Status Codes

| Status | Description                                    |
| ------ | ---------------------------------------------- |
| 200    | Successful read or update.                     |
| 201    | Draft created.                                 |
| 204    | Draft deleted.                                 |
| 400    | Invalid input, workspace header or CSRF token. |
| 401    | Missing or invalid session.                    |
| 403    | Access forbidden.                              |
| 404    | Workspace, post or media unavailable.          |
| 409    | Version or workflow conflict.                  |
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

Create, update and delete operations:

frontend/src/lib/api/post-commands.ts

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

Duplicate platforms and duplicate normalized
tags are rejected.

Tags are trimmed and leading hash characters
are removed.

The frontend supports quoted tags containing
commas and escaped double quotes to preserve
existing tag values during editing.

Example:

    "AI, Security", Testing

Platform-specific publishing requirements
will be validated in subsequent stages.

## Frontend Integration

Routes:

- /posts
- /posts/{id}
- /posts/new
- /posts/{id}/edit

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
- Owner-only draft edit and delete actions.

The existing MediaDetails component is reused
in read-only mode.

Unsupported scheduling information and mock
statistics are not displayed.

### Post Wizard

The original five-step wizard design is reused
for both creation and editing.

1. Media selection.
2. Platform selection.
3. Content editing.
4. Review.
5. Save draft.

The wizard supports:

- Workspace-scoped media listing.
- Media search, filtering and pagination.
- Image and video previews.
- Optional media and platform selection.
- Independent platform content.
- General post title and description.
- Draft validation.
- Real review data.
- Existing draft initialization.
- Secure draft creation and update.
- Navigation to saved post details.

Publishing and scheduling remain disabled.

The wizard is reset when the active workspace
context changes.

Duplicate submissions are prevented while
a mutation request is in progress.

Uncertain mutation outcomes are not retried
automatically.

### Delete Confirmation

The post details page provides a native modal
confirmation dialog for draft deletion.

The dialog displays the selected post title
and explains the permanent deletion behavior.

Attached media remains in the media library.

Successful deletion redirects to /posts.

Version conflicts and uncertain outcomes
require a resource reload.

## Security

The module includes:

- Workspace-scoped database relationships.
- Composite foreign keys.
- Restricted deletion of referenced media.
- Session and membership validation.
- Active workspace context validation.
- Owner-only draft mutations.
- Workspace-scoped post queries.
- IDOR protection.
- Pagination and search validation.
- Runtime API response validation.
- Request cancellation on context changes.
- No-store response caching policy.
- Global CSRF protection.
- Request DTOs excluding server-controlled fields.
- Transactional persistence.
- Optimistic concurrency protection.

GET endpoints do not require CSRF tokens.

POST, PUT and DELETE requests require a
valid CSRF token.

Frontend permission checks are not a
replacement for backend authorization.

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

### Create API Integration

PostCommandApiTests verifies:

- Authentication and authorization.
- Workspace and CSRF validation.
- Draft input validation.
- Duplicate platform and tag rejection.
- Missing media rejection.
- Successful draft creation.
- Created response and Location header.
- Content normalization and persistence.
- Minimal draft support.
- Tenant isolation.
- No persistence from rejected requests.

### Update and Delete API Integration

PostMutationApiTests verifies:

- Anonymous request rejection.
- Missing CSRF and workspace rejection.
- Invalid deletion versions.
- Member and Admin mutation rejection.
- Cross-workspace mutation rejection.
- Successful draft updates.
- Preservation of server-controlled fields.
- Platform content replacement.
- Version increments.
- Stale version conflicts.
- Ready post mutation rejection.
- Successful draft deletion.
- Cascade deletion of platform content.
- Deleted resource handling.

Integration tests use isolated PostgreSQL 18
containers through Testcontainers.

### Frontend API and Validation Tests

| Suite                      | Tests |
| -------------------------- | ----- |
| Post queries               | 20    |
| Draft creation             | 12    |
| Draft validation           | 8     |
| Draft updates              | 8     |
| Draft deletion             | 7     |
| Edit round-trip validation | 3     |
| Total                      | 58    |

Run all frontend post tests:

    npm run test:posts

### Manual Verification

The post management workflow includes manual
verification of:

- Draft creation with and without media.
- Multi-platform content.
- Media search and filtering.
- Authorization and CSRF protection.
- Workspace switching.
- Edit wizard initialization.
- Draft content and media updates.
- Version conflict handling.
- Delete confirmation and cancellation.
- Media preservation after post deletion.
- Duplicate submission prevention.
- Persistence after page refresh.

Full cross-feature end-to-end verification
is scheduled for TASK 27.05.

## Implementation Status

| Stage | Scope                      | Status    |
| ----- | -------------------------- | --------- |
| 27.01 | Post Management Foundation | Completed |
| 27.02 | Post Listing and Details   | Completed |
| 27.03 | Draft Creation             | Completed |
| 27.04 | Post Update and Deletion   | Completed |
| 27.05 | Final Verification         | Pending   |

## Out of Scope

- Social account OAuth.
- Post scheduling.
- Automated publishing.
- Analytics.
- AI content generation.
- Final publishing wizard integration.
