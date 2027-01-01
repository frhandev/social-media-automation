# Post Management

## Overview

The Post Management module provides the foundation
for creating and managing multi-platform social
media posts within a workspace.

## Technology

- ASP.NET Core
- Entity Framework Core
- PostgreSQL
- Next.js
- TypeScript
- xUnit
- Testcontainers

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

Scheduling and publishing are outside the scope
of the foundation stage.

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

## API Contracts

The application layer defines:

- PostListItemResponse
- PostDetailsResponse
- PostPlatformContentResponse
- PostPlatformContentRequest
- CreatePostRequest
- UpdatePostRequest

Matching TypeScript contracts are defined in:

frontend/src/types/post/PostContracts.ts

Post API endpoints are not implemented
during the foundation stage.

## Validation Limits

| Field             | Limit           |
| ----------------- | --------------- |
| Title             | 200 characters  |
| Description       | 5000 characters |
| Platform body     | 5000 characters |
| Call to action    | 500 characters  |
| Platform contents | 3 per post      |
| Tags              | 30 per platform |

Platform-specific publishing limits will be
validated in subsequent stages.

## Security

The foundation includes:

- Workspace-scoped database relationships.
- Composite foreign keys.
- Restricted deletion of referenced media.
- Existing media owner authorization.
- Existing media session validation.
- Existing CSRF protection.
- Request DTOs excluding server-controlled fields.
- Optimistic concurrency token configuration.

Post-specific API authorization and concurrency
handling will be implemented with the post endpoints.

## Testing

PostMigrationTests verifies:

- Migration application.
- Post persistence.
- Platform content persistence.
- Database validation constraints.
- Cross-workspace relationship rejection.
- Duplicate platform rejection.
- Linked media deletion protection.
- Cascade deletion of platform content.
- Preservation of original media.

Integration tests use isolated PostgreSQL 18
containers through Testcontainers.

## Implementation Status

| Stage | Scope                      | Status    |
| ----- | -------------------------- | --------- |
| 27.01 | Post Management Foundation | Completed |
| 27.02 | Post Listing and Details   | Pending   |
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
