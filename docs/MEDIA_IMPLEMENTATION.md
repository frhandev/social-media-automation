# SocialFlow AI — Media Implementation

## Task 26.01 — Media Foundation

Status: Implementation prepared; all tests passed.

### Scope

- MediaAsset domain entity.
- Image and Video media types.
- PostgreSQL mapping and AddMediaFoundation migration.
- Private local filesystem storage.
- Application storage interface.
- Backend DTOs and frontend TypeScript contracts.
- Storage and persistence tests.

### Architecture

PostgreSQL stores media metadata.

Physical files are stored outside the public web root.
The storage key is generated exclusively from the workspace
and media UUIDs.

The application uses IMediaStorage and LocalMediaStorage.

### Storage configuration

MediaStorage:RootPath may specify an absolute directory.

The default location is SocialFlowAI/media under the
operating system's LocalApplicationData directory.

The storage root must be controlled by the application
service account and must not be publicly served.

Production requires persistent storage and backup planning.

### MVP limits

- Images: JPEG, PNG and WebP; proposed limit 10 MiB.
- Videos: MP4; proposed limit 100 MiB.
- Storage enforces a maximum of 100 MiB per file.
- Format validation and type-specific limits belong to Task 26.02.

### Planned API

- GET /api/v1/media
- POST /api/v1/media
- GET /api/v1/media/{id}
- GET /api/v1/media/{id}/content
- DELETE /api/v1/media/{id}

All operations require authenticated workspace authorization.

Read access is available to active workspace members.
Upload and deletion are restricted to the workspace owner
in the initial MVP.

X-Workspace-Id is required. The backend must independently
validate the active session, workspace context, membership,
role and resource ownership.

Unsafe operations require the existing antiforgery token.

List responses reuse PagedResponse<MediaResponse>.
Pagination defaults to page 1 and page size 20.
Maximum page size is 100.
Ordering is createdAtUtc DESC, id DESC.

### Design simplifications

This milestone supersedes the earlier proposed media schema
and endpoint catalog for the local-storage MVP.

The MVP does not require signed cloud storage URLs,
asynchronous processing states, transcoding, thumbnails,
file versioning or a separate media-processing subsystem.

The private content endpoint replaces the earlier proposed
download-url endpoint.

Only completed, validated uploads will be registered as media
assets when upload orchestration is implemented.

Deletion consistency and reference protection must be enforced
before the delete endpoint becomes available.

### Security

- Server-generated storage paths.
- No original filename used for physical file paths.
- No overwrite of existing files.
- Empty and oversized content rejected.
- Temporary files removed after unsuccessful writes
  under normal process and filesystem operation.
- Storage keys and physical paths are not exposed in API DTOs.
- Database foreign keys and restrictive deletion behavior.

Storage foundation is not equivalent to HTTP authorization.

### Verification

- LocalMediaStorageTests: Passed.
- MediaPersistenceTests: Passed.
- EF migration verification: Passed.
- Backend regression: Passed.
- Frontend type-check, lint, regression and build: Passed.

### Remaining work

Upload validation, HTTP endpoints, tenant authorization,
filesystem/database failure reconciliation and frontend
integration are outside Task 26.01.

## Task 26.02 — Secure Media Upload

Status: Implementation prepared; all tests passed.

### Endpoint

POST /api/v1/media

Content-Type: multipart/form-data

Required headers:

- Authentication cookie
- X-Workspace-Id
- X-CSRF-TOKEN

Only active workspace owners may upload media.

The request contains exactly one nonempty file field
named file. Caller-supplied workspace ownership,
user identifiers and storage paths are not accepted.

### Validation

- Images: JPEG, PNG and WebP; maximum 10 MiB.
- Videos: MP4; maximum 100 MiB.
- Multipart request limit: 101 MiB.
- Filename, extension, declared MIME and binary
  signature checks.
- Server-controlled MIME and storage key.
- Basic signature validation is not full media decoding
  or malware scanning.

### Authorization

Authorization validates the authenticated session,
active workspace context, workspace state, membership,
and owner role using the existing database locking order.

Authorization and session expiration are checked again
before persistence.

### Persistence and failure handling

Files are saved through IMediaStorage.

Successful uploads create a MediaAsset record in PostgreSQL.

If database persistence fails before commit, the application
attempts to remove the new physical file.

If the commit outcome is uncertain, the physical file is
retained and reconciliation is required.

Cleanup failures are logged.

### HTTP responses

- 201 Created
- 400 Invalid input or antiforgery failure
- 401 Invalid authentication
- 403 Insufficient role
- 404 Workspace unavailable
- 413 File too large
- 415 Unsupported media format
- 429 Too many concurrent upload requests
- 500 Unexpected internal failure

### Verification

- MediaUploadValidatorTests: Passed (16 cases).
- MediaUploadApiTests: Passed (11 scenarios).
- Backend regression: Passed.
- Manual upload verification: Passed.
- EF model verification: Passed.

### Limitations

The current implementation uses bounded buffered uploads.

Concurrency is restricted per user, but workspace storage
quotas and automatic orphan-file reconciliation are not
implemented.

Full media decoding, malware scanning, production storage
hardening, large uploads through the frontend proxy,
media retrieval and deletion remain separate requirements.
