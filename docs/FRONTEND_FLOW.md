# Frontend Sitemap & User Flow

## Implemented Media Library — Task 26

The protected /media page uses actual workspace-scoped
API data instead of media library demo data.

Users can list, filter, search and preview media.

Workspace owners can upload and permanently delete media.
Other active members have read-only access.

Rejected uploads retain the dialog for supported user
input and rate-limit failures.

Ordinary authentication revalidation preserves an
unchanged authenticated session. Forced invalidation
continues to perform strict authentication checks.

Protected previews use the same-origin media-content
route. Actual preview content is loaded on demand.

Changing the workspace resets workspace-bound state.

Media cards show type indicators, not generated thumbnails.
Post Wizard media attachment integration is not implemented
by Task 26.

See [Media Implementation](MEDIA_IMPLEMENTATION.md).

## Current Workspace Context Flow

The authenticated application uses server-side session verification followed by active workspace context verification.

### Route Resolution

| Condition                         | Destination           |
| --------------------------------- | --------------------- |
| Unauthenticated session           | /login                |
| No active memberships             | /workspaces/new       |
| Membership without active context | /workspaces           |
| Verified active context           | Protected application |
| Unavailable server verification   | /session-unavailable  |

Workspace listing and creation remain accessible to authenticated users without requiring an active workspace.

### Client Lifecycle

ProtectedSessionGate verifies the authenticated account.

WorkspaceGuard verifies the client workspace context and scopes mounted application state to the admitted workspace identifier.

Temporary verification hides retained content and disables interaction.

A confirmed workspace change, cleared context or verification error removes previously admitted workspace state.

### Workspace Selection and Recovery

Workspace selection and clearing use versioned backend mutations.

Failed or uncertain mutations are reconciled through the authoritative context endpoint.

Creation recovery does not automatically repeat workspace creation.

Session-bound operation guards prevent stale asynchronous navigation.

Routine authentication revalidation may invalidate the workspace switcher list.

This flow supersedes earlier preview and pending descriptions of workspace context integration.

## Current routing and integration — Task 25.02.13 (2026-12-18)

The authenticated `/workspaces` route uses real server-side pagination. An existing active membership is not required to enter the listing.

Desktop and mobile application navigation share SidebarNav and expose a Workspaces link. Listing navigation links to Dashboard and Create workspace. Dashboard still uses its server session and membership checks. The creation form offers a link back to the listing when no submission is pending, no unknown outcome exists and the session is ready; successful creation also offers View workspaces alongside the existing Dashboard action.

The listing renders a responsive skeleton, sanitized failure with explicit retry or HTTP 401 session revalidation, and actual workspace cards. Valid empty results distinguish no memberships, an out-of-range page (recover to the last available page, or page one), and an empty in-range page (explicit same-page refresh). No automatic recovery loop is introduced.

The listing uses the existing typed API client, backend pagination metadata and a session-aware loader. Default page 1 and size 20; size options 6, 12, 20, 50 and 100; selecting a size resets page 1. Replaced and unmounted requests are cancelled, outdated results are ignored, and a 15-second timeout produces an explicit recovery action. The loader associates completed state with the observed session and request; it cannot detect unobserved cookie changes instantaneously. Workspace selection, switching and active tenant context remain unavailable. The demo workspace label is retained.

The application layout executes `requireSession()` then `requireWorkspace()`. The server fetches `/auth/me` and `/workspaces/status` with selected Identity cookies and `cache: no-store`. Verified membership allows the existing application layout. Verified absence routes to `/workspaces/new`; anonymous identity to `/login`; network, malformed response or unexpected status to `/session-unavailable`. A failed check must not be treated as empty membership. Client navigation may reuse an existing layout, so this is not continuous membership authorization.

`/workspaces/new` sits outside the `(app)` group and requires only a session. The form uses real CSRF-protected creation; success uses fresh Dashboard navigation to recheck membership. No local storage workspace ID or active workspace context is introduced. Unknown creation outcomes lock that form instance, with no automatic POST retry; access verification does not identify the last created workspace.

```mermaid
flowchart TD
    Guest[Guest] --> Login["/login"]
    Session[Verified session] --> Listing["/workspaces (session only)"]
    Session --> Check{Active membership?}
    Check -->|Yes| Dashboard["/dashboard and app routes"]
    Check -->|No| Creation["/workspaces/new (session only)"]
    Check -->|Verification failure| Unavailable["/session-unavailable"]
    Dashboard --> Listing
    Listing --> Creation
    Listing --> Dashboard
    Creation -->|Safe back or successful View workspaces| Listing
    Creation -->|Successful fresh navigation| Dashboard
```

Task 25.02.12 reported successful automated, live browser and manual verification, including cross-account isolation, responsive UI and focus-driven logout revalidation. See [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md) for counts and limitations. The original design below and earlier task snapshots are retained; this summary and the current route map supersede their preview/pending descriptions.

## 1. Purpose

This document defines the initial frontend structure, application routes, navigation model, and primary user flows for the AI-Assisted Multi-Platform Social Media Content Management and Automation System.

The original frontend-first plan used mock data and clearly defined data requirements. Authentication, workspace creation, onboarding and listing now use real APIs; remaining business-module data stays demonstrative.

The original goal was to validate the user experience and application structure before integrating the real ASP.NET Core API. The current workspace flow is integrated as described above.

---

## 2. Frontend Strategy

The project will follow a frontend-first development approach.

Initial development will use:

- Mock data
- Static JSON objects
- Local state where appropriate
- Simulated loading states
- Simulated success and failure states

The frontend should not depend on a working backend during the initial UI development phase.

However, frontend components and pages should be designed with future API integration in mind.

The general development flow will be:

Requirements  
→ User Flow  
→ Routes  
→ UI Components  
→ Mock Data  
→ API Contracts  
→ ASP.NET Core Backend  
→ Real API Integration

---

# 3. Application Areas

The frontend is divided into two main areas:

## 3.1 Public Area

Accessible without authentication.

Initial public routes:

- `/login`
- `/register`

A public landing page may be added later if needed, but it is not part of the initial application MVP.

---

## 3.2 Protected Application Area

Accessible only to authenticated users.

Initial protected routes:

- `/dashboard`
- `/media`
- `/posts`
- `/posts/new`
- `/posts/[id]`
- `/calendar`
- `/social-accounts`
- `/publishing`
- `/analytics`
- `/settings`

---

# 4. Route Definitions

## 4.1 `/login`

Purpose:

Allow existing users to authenticate.

Main interface elements:

- Email field
- Password field
- Login button
- Link to registration
- Validation messages
- Loading state
- Authentication error state

During initial frontend development, login behavior will be simulated.

---

## 4.2 `/register`

Purpose:

Allow a new user to create an account.

Main interface elements:

- Name
- Email
- Password
- Confirm password
- Register button
- Link to login
- Validation messages
- Loading state

Registration will initially use mock behavior.

---

# 5. `/dashboard`

Purpose:

Provide the user with a quick overview of the current workspace and publishing activity.

Possible dashboard information:

- Total posts
- Draft posts
- Scheduled posts
- Published posts
- Failed publications
- Connected social accounts
- Recent publishing activity
- Upcoming scheduled posts

Example dashboard structure:

```text
Dashboard

Overview
────────────────────────

Total Posts        25
Scheduled           5
Published          17
Failed              3


Connected Accounts
────────────────────────

YouTube      Connected
TikTok       Not Connected
Instagram    Connected


Upcoming Posts
────────────────────────

Post A       YouTube       Today 20:00
Post B       Instagram     Tomorrow 17:30


Recent Activity
────────────────────────

YouTube publication succeeded
Instagram publication failed
Post scheduled for tomorrow
```

The dashboard should provide summaries only.

Detailed management should remain in the appropriate pages.

---

# 6. `/media`

Purpose:

Provide a centralized Media Library.

Users should eventually be able to:

- Upload image files
- Upload video files
- Browse uploaded media
- Search media
- Filter media
- Select media when creating posts
- View media metadata
- View processing status

Possible media information:

- File name
- Thumbnail
- Media type
- File size
- Duration
- Resolution
- Upload date
- Processing status

Example statuses:

- UPLOADING
- PROCESSING
- READY
- FAILED

Initial frontend development will use mock media objects.

---

# 7. `/posts`

Purpose:

Display and manage the user's posts.

The page should support displaying posts with states such as:

- Draft
- Ready
- Scheduled
- Queued
- Publishing
- Processing
- Published
- Failed
- Cancelled

Users should eventually be able to:

- View posts
- Search posts
- Filter posts
- Open post details
- Create a new post

Possible filters:

- Status
- Platform
- Date
- Search term

Primary action:

**Create Post**

which navigates to:

`/posts/new`

---

# 8. `/posts/new`

Purpose:

Provide the primary workflow for creating content and preparing it for publication.

This is one of the most important pages in the application.

The frontend workflow should be approximately:

Select Media  
→ Select Platforms  
→ Configure Content  
→ Review  
→ Publish Now or Schedule

---

## 8.1 Step 1 — Select Media

Users select an existing Media Library item or upload new media.

Possible interface elements:

- Media grid
- Selected media preview
- Upload button
- Media information

---

## 8.2 Step 2 — Select Platforms

Users select one or multiple platforms:

- YouTube
- TikTok
- Instagram

Each platform must be visually independent.

For example:

```text
[x] YouTube
[x] TikTok
[ ] Instagram
```

The UI should also indicate whether an account is connected.

Example:

```text
YouTube       Connected
TikTok        Connected
Instagram     Not Connected
```

Platforms without a connected account should not be silently accepted.

---

## 8.3 Step 3 — Platform-Specific Content

Different platforms require different content.

### YouTube

Possible fields:

- Title
- Description
- Tags

### TikTok

Possible fields:

- Hook
- Caption
- Hashtags

### Instagram

Possible fields:

- Caption
- Call to Action
- Hashtags

The frontend should not assume that one caption is suitable for all platforms.

---

## 8.4 AI Assistance

Later, users will be able to request AI-generated suggestions.

The interface may include an action such as:

**Generate with AI**

AI-generated content must populate editable fields.

The user remains responsible for reviewing and approving the generated content before publication.

---

## 8.5 Step 4 — Review

Before publishing, the user should see a summary containing:

- Selected media
- Selected platforms
- Platform-specific content
- Publishing option
- Scheduled time if applicable

The user should be able to return and edit information before confirming.

---

## 8.6 Step 5 — Publishing Option

Users choose between:

### Publish Now

or

### Schedule

When scheduling, users select:

- Date
- Time

Timezone handling will be defined later as part of backend/API design.

---

# 9. `/posts/[id]`

Purpose:

Display detailed information about a specific post.

Possible sections:

## General Information

- Post ID
- Media
- Creation date
- Creator
- Current overall state
- Schedule information

## Platform Publications

Each platform should have independent publishing state.

Example:

```text
YouTube
Status: Published

TikTok
Status: Processing

Instagram
Status: Failed
```

One failed platform must not visually imply that all platform publications failed.

## Publish Attempts

For each platform, the interface may display:

- Attempt number
- Start time
- End time
- Result
- Error message when appropriate

Example:

```text
Instagram

Attempt #1
FAILED

Attempt #2
FAILED

Attempt #3
SUCCESS
```

This page will become particularly important when implementing retries and partial failures.

---

# 10. `/calendar`

Purpose:

Provide a calendar view of scheduled content.

The calendar should allow users to visualize upcoming publications.

Possible views:

- Month
- Week
- Day

Each calendar item may display:

- Post title
- Platform
- Scheduled time
- Status

Example:

```text
15 October

18:00
YouTube
C# Backend Tips

20:00
Instagram
C# Backend Tips
```

Selecting a calendar item should open its associated post.

---

# 11. `/social-accounts`

Purpose:

Allow users to view and manage connected social media accounts.

The initial platforms are:

- YouTube
- TikTok
- Instagram

Example:

```text
YouTube

Channel:
Ferhan Dev

Status:
Connected

[Disconnect]
```

```text
TikTok

Status:
Not Connected

[Connect TikTok]
```

```text
Instagram

Account:
Example Account

Status:
Token Expired

[Reconnect]
```

Possible connection states:

- CONNECTED
- NOT_CONNECTED
- EXPIRED
- ERROR

During frontend development these states will be simulated.

OAuth implementation belongs to the backend integration phase.

---

# 12. `/publishing`

Purpose:

Provide a centralized publishing history.

The page should help users understand what has been published, what is pending, and what failed.

Possible columns:

- Post
- Platform
- Scheduled At
- Published At
- Status
- Attempts

Example:

```text
Post                Platform     Status       Attempts

Backend Tips        YouTube      Published       1
Backend Tips        TikTok       Failed          3
Security Reel       Instagram    Scheduled       0
```

The page should support filters such as:

- Platform
- Status
- Date

A failed publication should link to additional details.

---

# 13. `/analytics`

Purpose:

Display basic performance information retrieved from supported social media platforms.

Possible metrics include:

- Views
- Likes
- Comments
- Shares
- Engagement rate
- Platform comparison

Example dashboard:

```text
Views
125,000

Likes
8,400

Comments
1,250

Engagement Rate
7.3%
```

Possible charts:

- Views over time
- Engagement over time
- Platform comparison
- Top-performing posts

During frontend development, analytics data will be mocked.

The backend will later be responsible for calculating and normalizing metrics.

AI may explain analytics but should not calculate the underlying metrics.

---

# 14. `/settings`

Purpose:

Provide basic account and workspace settings.

Initial sections may include:

## Profile

- Name
- Email

## Workspace

- Workspace name
- Basic workspace information

## Members

Possible future functionality:

- View members
- Invite members
- View role

## Preferences

Examples:

- Default timezone
- Basic application preferences

Settings should remain limited during the first version.

Complex enterprise administration is outside the current scope.

---

# 15. Main Application Navigation

The main authenticated application should use a persistent sidebar.

Initial navigation:

```text
Dashboard

Workspaces

Media

Posts

Calendar

Social Accounts

Publishing

Analytics

────────────

Settings
```

The active page should be visually identifiable.

The layout should also provide access to:

- Current workspace
- User profile
- Logout

---

# 16. Main User Flow

The complete intended user journey is:

```text
Register
   ↓
Login
   ↓
Create Workspace
   ↓
Dashboard
   ↓
Connect Social Account
   ↓
Upload Media
   ↓
Create Post
   ↓
Select Platform(s)
   ↓
Configure Platform-Specific Content
   ↓
Optional AI Assistance
   ↓
Review
   ↓
Publish Now
   OR
Schedule
   ↓
Publishing Process
   ↓
Platform-Specific Status
   ↓
Publishing History
   ↓
Analytics
```

---

# 17. First Frontend MVP Flow

The frontend must not attempt to implement every feature simultaneously.

The first usable frontend flow will focus on:

```text
Login
   ↓
Dashboard
   ↓
Media Library
   ↓
Upload / Select Video
   ↓
Create Post
   ↓
Select YouTube
   ↓
Configure YouTube Content
   ↓
Schedule Publication
   ↓
Publishing Status
```

TikTok, Instagram, AI, and Analytics interfaces can be added after this first vertical frontend workflow is stable.

---

# 18. Workspace Routing Strategy

The initial frontend will use the concept of a:

**Current Workspace**

The workspace identifier will not initially be included in every URL.

For example, prefer:

```text
/posts
/media
/calendar
```

instead of:

```text
/workspaces/{workspaceId}/posts
/workspaces/{workspaceId}/media
/workspaces/{workspaceId}/calendar
```

The current workspace will later be resolved through authenticated application state and backend authorization.

This keeps the initial routing structure simple.

This decision may be revisited before backend integration if multi-workspace navigation requirements indicate that workspace identifiers should become part of the URL.

---

# 19. Initial Mock Data Requirements

During frontend development, mock data should represent realistic backend objects.

Expected frontend mock entities include:

```text
User
Workspace
WorkspaceMember
SocialAccount
MediaAsset
Post
PlatformPublication
PublishAttempt
AnalyticsSummary
```

Mock objects should include realistic identifiers and states so they can later be replaced with API responses without rewriting the UI architecture.

---

# 20. Loading, Empty and Error States

Each major page must eventually account for at least:

### Loading State

Example:

```text
Loading posts...
```

### Empty State

Example:

```text
No posts yet.

Create your first post.
```

### Error State

Example:

```text
Unable to load posts.

Try Again
```

The UI should not be designed only for the successful data state.

This is particularly important for:

- Media uploads
- Social account connections
- Publishing
- Analytics
- Scheduled jobs

---

# 21. Responsive Design

The primary target is a desktop web dashboard.

However, the frontend should remain usable on:

- Desktop
- Laptop
- Tablet
- Mobile browser

This does not mean building a native mobile application.

The native mobile application remains outside the project scope.

---

# 22. Frontend Design Principles

The frontend should follow these principles:

1. Keep primary workflows simple.
2. Avoid unnecessary dashboard complexity.
3. Clearly distinguish platform-specific content.
4. Clearly show publishing status.
5. Display failures without hiding useful error information.
6. Require explicit user confirmation before publishing.
7. Keep AI-generated content editable.
8. Avoid designing UI features that have no planned backend capability.
9. Provide loading, empty, success, and error states.
10. Maintain visual consistency across the application.

---

# 23. Current Route Map

```text
/ (public landing)
├── login
├── register
├── forgot-password
├── reset-password
├── confirm-email
├── resend-confirmation
├── session-unavailable
├── workspaces              (session only; no membership required)
├── workspaces/new          (session only; independent layout)
└── (app)                   (session + active membership)
    ├── dashboard
    ├── media
    ├── posts
    │   ├── new
    │   └── [id]
    ├── calendar
    ├── social-accounts
    ├── publishing
    ├── analytics
    └── settings
```

Route groups do not add URL segments. Listing and creation are intentionally outside `(app)` to allow access without a membership and avoid an onboarding redirect loop.

---

# 24. Frontend-Backend Boundary

The frontend will be responsible for:

- User interface
- Form interactions
- Client-side interaction state
- Displaying backend data
- Displaying validation results
- Displaying publishing states
- Navigation
- User confirmation workflows

The frontend must not become responsible for critical business rules such as:

- Authorizing workspace access
- Validating resource ownership
- Storing OAuth secrets
- Refreshing social platform tokens securely
- Executing scheduled publications
- Publishing directly to social platforms
- Retry policies
- Duplicate publication prevention
- Calculating authoritative analytics

Those responsibilities belong to ASP.NET Core; authentication and workspace foundation are implemented, while the remaining business-module rules are planned.

---

# 25. Definition of the Frontend Foundation

The frontend foundation will be considered correctly designed when:

- Public and protected routes are clearly separated.
- The main navigation is defined.
- The main post creation flow is understandable.
- Platform-specific content is represented separately.
- Publishing statuses are represented independently per platform.
- Mock data can represent the future backend entities.
- Loading, empty, and error states are considered.
- The first frontend MVP is clearly smaller than the final application.
- The design does not require the backend to exist before UI development begins.
- The UI structure can later be connected to ASP.NET Core without redesigning the entire application.

## Workspace Creation Flow — Task 25.01.11

Protected route:

/workspaces/new

Flow:

1. Verify the server-side session.
2. Verify the client-side session.
3. Display the workspace creation form.
4. Validate and normalize submitted values.
5. Obtain a fresh CSRF token.
6. Submit POST /api/v1/workspaces.
7. Validate the creation response.
8. Display the created workspace.
9. Allow navigation to the dashboard.

The workspace creation page reuses AuthLayout
and the existing design system.

Uncertain mutation outcomes disable further
submission within the current form instance.

The application does not yet automatically
determine whether the authenticated user has
an existing workspace.

Onboarding and layout integration are deferred
to Task 25.01.12.

## Workspace Onboarding Flow — Task 25.01.12

After authentication, the application checks
workspace membership before rendering the
dashboard layout.

Authenticated user
-> Workspace status verification
-> Active membership: Dashboard
-> No active membership: Workspace creation
-> Verification failure: Access unavailable

The workspace creation page remains outside
the application layout and requires authentication
without requiring an existing workspace.

After successful creation, a fresh dashboard
navigation triggers server-side verification.

The gate is not a substitute for authorization
on individual backend endpoints.

Client navigation may reuse existing layouts.
Membership revocation and resource-level access
must be enforced independently by the backend.

## Workspace Browser Testing — Task 25.01.13

Workspace browser tests are implemented using
Playwright and Chromium.

The suite verifies actual form interaction,
error rendering, submission locking, cooldown,
request timeout and onboarding navigation.

The real onboarding test verifies workspace
creation through the backend and subsequent
dashboard access.

Failure scenarios use controlled network
interception without creating extra workspaces.

Run existing workspace tests:

npm run test:workspace-unit

Run browser tests against the local stack:

npm run test:workspace-e2e

Browser tests require explicit permission to
write disposable test data.

## Workspace Listing API Client — Task 25.02.05

### Objective

Introduce the frontend data-access layer for the
authenticated paginated workspace listing endpoint.

No page, component or layout integration is
introduced by this task.

### Types

The workspace API module exports:

- WorkspaceListRequest.
- WorkspaceListResponse.
- PagedResponse<T>.
- WorkspaceResponse.
- WorkspaceRole.

Existing workspace creation types are preserved.

### API Function

getWorkspaces accepts optional pagination parameters
and an optional AbortSignal.

```typescript
const result = await getWorkspaces(
  {
    page: 1,
    pageSize: 20,
  },
  signal,
);
```

### Request Pipeline

```mermaid
flowchart TD
    A[Future listing component] --> B[getWorkspaces]
    B --> C[Normalize pagination]
    C --> D[URLSearchParams]
    D --> E[Shared apiClient]
    E --> F[Same-origin API proxy]
    F --> G[ASP.NET Core API]
    G --> H[Runtime response validation]
    H --> I[Typed WorkspaceListResponse]
```

### Request Contract

GET /api/v1/workspaces?page=1&pageSize=20

- Default page: 1.
- Default page size: 20.
- Maximum page size: 100.
- Page and offset must remain within the backend
  Int32 pagination contract.

Invalid local pagination is rejected with
RangeError before issuing an HTTP request.

The backend remains responsible for authoritative
request validation and authorization.

Only page and pageSize are included in the query
string.

### Shared HTTP Infrastructure

The existing apiClient is reused.

It provides:

- Same-origin authentication cookies.
- No-store request caching.
- Redirect rejection.
- ProblemDetails parsing.
- ApiError mapping.
- Network error handling.
- AbortSignal forwarding.

The listing operation requires HTTP 200.

No CSRF token request, request body or
X-Workspace-Id header is introduced.

### Runtime Response Validation

Responses are received as unknown.

parseWorkspaceListResponse validates:

- Response object shape.
- Items array.
- Pagination metadata.
- Int32 numeric boundaries.
- TotalPages calculation.
- Maximum returned page size.
- Empty out-of-range responses.
- Duplicate workspace identifiers.

Each workspace item is validated using the
existing parseWorkspaceResponse function.

Unknown response properties are discarded.

Response page and pageSize must match the
original normalized request.

### Concurrent Changes

The backend count and page queries execute
separately.

The frontend parser therefore does not require
the returned item count to exactly match the
count-derived expected page length.

Backend ordering is preserved without
client-side reordering.

### Cancellation

The AbortSignal is checked before the request
and after the HTTP response is read.

Cancelled operations do not produce successful
listing results.

Abort errors are not converted into ordinary
network ApiError instances.

### Scope

The following remain deferred:

- Workspace listing page.
- Loading and empty UI states.
- Pagination controls.
- React state integration.
- Navigation.
- Workspace selection and switching.

### Testing

Run:

```powershell
npm run test:workspaces
npm run test:workspace-unit
```

The existing test:workspaces command includes
both creation and listing API tests.

## Workspace Listing UI — Task 25.02.06

> Historical snapshot; Task 25.02.07 replaced the preview and Task 25.02.08 refined navigation and presentation.

### Route

/workspaces

The route is located outside the main (app)
layout.

It uses requireSession and ProtectedSessionGate.

An existing workspace membership is not required
to access workspace management.

Existing application onboarding and membership
requirements remain unchanged.

### Component Architecture

```mermaid
flowchart TD
    A[WorkspacesPage] --> B[ProtectedSessionGate]
    B --> C[WorkspaceListingPreview]
    C --> D[Local workspace fixture]
    C --> E[WorkspaceListingView]
    E --> F[WorkspaceCard]
    E --> G[Pagination controls]
```

### Presentation Components

WorkspaceListingView is a controlled
presentation component.

It receives:

- WorkspaceListResponse.
- Page change callback.
- Page size change callback.
- Preview indicator.

WorkspaceCard displays:

- Workspace name.
- Current user role.
- Workspace time zone.
- Creation date in UTC.

Workspace roles reuse existing badge variants.

No role-based authorization decisions are
performed by presentation components.

### Design System

The existing SocialFlow AI design system is
preserved.

Shared components include:

- Page.
- PageHeader.
- Card.
- Badge.
- Button.
- Select.
- EmptyState.

Existing semantic color tokens, typography
and Lucide icons are reused.

No global stylesheet or dependency changes
are introduced.

### Responsive Layout

Workspace cards use:

- One column on mobile.
- Two columns at the small breakpoint.
- Three columns at the large breakpoint.

Pagination controls adapt to available width.

### Preview Data

The temporary fixture contains eight workspaces.

The preview page size is six, allowing
pagination interaction to be demonstrated.

The backend default page size remains twenty.

Preview records use the existing
WorkspaceResponse contract.

The page explicitly identifies records as
sample data rather than actual memberships.

### Pagination

Page and page size are controlled by the
preview container.

Changing page size resets the current page
to one.

Previous and Next availability are calculated
from pagination metadata.

The existing backend ordering convention is
preserved by the ordered preview fixture.

### Accessibility

The page uses semantic headings, a workspace
list, accessible pagination labels and native
disabled button behavior.

Changes to pagination metadata are announced
using polite live regions.

Creation dates use semantic time elements.

### Existing Navigation

Create workspace links to the existing
/workspaces/new route.

The sidebar and main navigation remain unchanged.

Workspace details, selection and switching
are not implemented by this task.

### Integration Boundary

getWorkspaces is not called by the listing page.

Listing data is derived from local fixtures.

Existing authentication verification remains real.

Live listing integration begins in Task 25.02.07.

### Verification

Run from frontend:

```powershell
npm run test:workspace-listing-ui
npm run test:workspace-unit
```

Logic tests cover fixture pagination, role
presentation, date formatting and pagination
control states.

Browser rendering and responsive behavior
require separate manual verification.

<!-- task-25.02.07 -->

## Historical integration - Task 25.02.07

This historical integration snapshot superseded Task 25.02.06 preview descriptions. `/workspaces` requires authentication but not an existing membership. WorkspacesPage uses ProtectedSessionGate and WorkspaceListing. WorkspaceListingContent uses WorkspaceListingLoader, getWorkspaces and the existing API client, then renders WorkspaceListingView and WorkspaceCard.

Pagination uses backend metadata, not local slicing. Changing size resets page to 1. Out-of-range pages permit backward recovery. Obsolete requests are cancelled on replacement or unmount. Results are associated with request and session references; stale results and errors are ignored. The timeout is 15 seconds. Observed session invalidation discards listing content. HTTP 401 offers explicit session rechecking; other failures offer manual retry. Valid empty responses remain distinct from failures. Full UI polish and navigation were added in 25.02.08; see current routing summary.

<!-- /task-25.02.07 -->

### Historical preview baseline — Task 25.02.06

> Preview data and the deferred integration notes below describe 25.02.06 only; real listing integration is now implemented.

Authentication, workspace creation and onboarding are integrated with the real ASP.NET Core API. Business module data and the workspace switcher remain demonstrative. The original sitemap/design sections below are retained for future implementation; the current protected route map in §23 and creation/onboarding sections supersede earlier diagrams where they differ.

As of Task 25.02.05, the authenticated workspace
listing endpoint has a typed frontend API client.

As of Task 25.02.06, the protected /workspaces
route and workspace listing presentation are
implemented using local preview data.

The page requires an authenticated session
without requiring an existing workspace.

Live workspace listing API integration remains
deferred to Task 25.02.07.

The workspace listing page and preview presentation
are implemented as of Task 25.02.06.

Live API integration and complete loading,
error and navigation states remain pending.

The existing workspace switcher remains
demonstrative.

Workspace selection and current workspace context
are not introduced by the API client task.

## Workspace listing automated regression - Task 25.02.10

The existing workspace listing frontend integration
suite includes ten additional regression scenarios.

### Request lifecycle

- Multiple overlapping requests.
- Superseded success and failure while a replacement
  request is still pending.
- Independent loader instances.
- Cancellation after successful completion.
- Synchronous sender failure and recovery.
- Late success and failure after request timeout.

### Session isolation

Previously completed listing data must not be selected
for an anonymous session or a different authenticated
session.

Late responses associated with an old session must not
be exposed through the current session state.

The tests exercise existing loader and state-selection
logic using controlled promises.

They do not independently verify React effect cleanup,
actual browser navigation or cross-tab cookie changes.

Those browser-level behaviors require separate Playwright E2E verification; Task 25.02.11 added the listing suite described below.

The existing npm test commands remain unchanged.

Execution results are recorded in WORKSPACE_IMPLEMENTATION.md.

## Workspace listing browser verification - Task 25.02.11

Playwright exercises the mounted Next.js application
in Chromium with the real ASP.NET Core backend
and PostgreSQL persistence.

Disposable users and workspaces are created through
the existing authenticated API with CSRF protection.

Real integration coverage includes workspace listing,
pagination, empty memberships, account isolation,
guest protection, navigation and logout revalidation.

Controlled browser network interception covers delayed
responses, HTTP 500, HTTP 401, network failures and
out-of-range recovery.

Recovery requests use the real backend.

The shared-cookie logout scenario explicitly triggers
focus revalidation in each tab. BroadcastChannel
notification delivery is not independently tested.

No application runtime code is modified.

Execution results are recorded in
WORKSPACE_IMPLEMENTATION.md.

## Workspace Selection and Context Flow — Task 25.03

Status: Frontend selection and switching implemented.

This section supersedes earlier workspace
switcher preview descriptions.

The complete selected-workspace route guard
and onboarding integration remain pending.

### Current Architecture

The root frontend layout integrates the
Workspace Context Provider with the existing
authentication provider.

Workspace context is shared between:

- Workspace management.
- Workspace cards.
- Application sidebar.
- Mobile sidebar navigation.

The provider retrieves authoritative context
from the authenticated workspace context API.

### Workspace Context Initialization

1. Resolve the authentication state.
2. Initialize the workspace context provider.
3. Retrieve the current backend context.
4. Validate the response.
5. Expose the active workspace and context version.
6. Render the appropriate loading, ready or error state.

A ready context may contain no active workspace.

Authentication and context loading are
distinct frontend concerns.

### Workspace Selection

1. Open /workspaces.
2. Retrieve the authenticated workspace listing.
3. Retrieve the current workspace context.
4. Display the active workspace indicator.
5. Select a workspace card.
6. Disable competing selection controls.
7. Send a versioned PUT request through the provider.
8. Wait for the authoritative backend response.
9. Update the shared workspace context.
10. Navigate to /dashboard after success.

If selection fails, the user remains on
the workspace management page.

### Opening the Active Workspace

An already selected workspace can be opened
from its workspace card.

The operation performs a server-validated
selection using the current context version.

A successful no-op preserves the context version.

The workspace management Dashboard action
uses the available active workspace.

### Workspace Switcher

The WorkspaceSwitcher replaces the previous
mock workspace display in SidebarNav.

The switcher displays:

- Active workspace name.
- Active membership role.
- Context loading state.
- Context error state.
- Accessible workspace choices.
- Current workspace indicator.
- Workspace management navigation.
- Workspace creation navigation.

### Workspace Switcher Loading

Workspace choices are loaded when the user
opens the switcher.

The first page contains up to 20 workspaces.

The full paginated listing remains available
through /workspaces.

Obsolete listing requests are cancelled
when the switcher closes or unmounts.

The switcher provides explicit recovery
after a listing request failure.

### Workspace Switching

1. Open the Workspace Switcher.
2. Load accessible workspaces.
3. Select another workspace.
4. Prevent overlapping selection operations.
5. Send a versioned context mutation.
6. Wait for the validated backend response.
7. Update the shared context.
8. Close the switcher.
9. Refresh the current Next.js route.

Selecting the already active switcher item
closes the menu without a redundant mutation.

### Context Restoration

Reloading the application retrieves the
current context from the backend.

The persisted selection belongs to the
authenticated server-side session.

The frontend does not restore selection
from localStorage.

A new authentication session starts with
an empty server-side context.

### Conflict and Error Handling

Stale context versions are rejected
by the backend with HTTP 409.

The frontend must refresh authoritative
context instead of replaying the mutation.

The user may initiate a new explicit
selection after reconciliation.

Failed selection requests must not be
treated as successful navigation.

### Session Changes

The frontend workspace context is associated
with the authentication lifecycle.

Obsolete requests must be cancelled and
previous-session responses must be ignored.

The context must not expose a previous
account's workspace after authentication changes.

### Responsive Integration

Desktop and mobile navigation reuse SidebarNav.

Both consume the shared workspace context
rather than maintaining independent selections.

The Workspace Switcher does not require
an additional dropdown library.

### Current Routing Limitations

The complete selected-workspace route guard
is not implemented by this package.

The existing membership-based application
entry behavior remains in place.

Workspace creation navigation must be
integrated with the context selection flow.

The following entry behavior remains the
target of the subsequent integration package:

1. Validate authentication.
2. Retrieve authoritative workspace context.
3. Allow protected application access when
   the selected workspace remains authorized.
4. Otherwise retrieve membership availability.
5. Show workspace selection when memberships exist.
6. Show onboarding when no memberships exist.

### Resource State Limitations

router.refresh() refreshes the current
Next.js route.

It does not guarantee that every client
component discards its previous workspace state.

Future workspace-owned resources must:

- Be keyed by the intended workspace identifier.
- Cancel or invalidate obsolete requests.
- Prevent previous-workspace data leakage.
- Preserve the intended workspace of mutations.
- Enforce backend resource authorization.

### Multi-Tab Context Synchronization

Browser tabs sharing an authentication
session share the persisted server context.

Context version validation prevents stale
state-changing mutations.

Proactive context change notifications
between tabs are not established by this package.

### Verification

Developer-reported verification:

- Provider manual tests: 5/5 passed.
- Workspace card manual tests: 8/8 passed.
- Workspace switcher manual tests: 10/10 passed.
- Workspace selection and switching E2E: Passed.
- Full frontend regression: Passed.

Detailed execution status is recorded in
WORKSPACE_IMPLEMENTATION.md.

## Workspace Lifecycle and Protected Application Flow

### Protected Route Entry

1. Verify the authenticated session on the server.
2. Verify the active workspace context.
3. Redirect unauthenticated users to sign-in.
4. Redirect users without memberships to workspace onboarding.
5. Redirect users with memberships but no active workspace to workspace selection.
6. Render the authenticated application through ProtectedSessionGate and WorkspaceGuard.

### Workspace Creation

1. Submit the workspace creation request.
2. Display the confirmed creation result.
3. Allow the user to select the created workspace explicitly.
4. Recover unavailable context before retrying selection.
5. Navigate to the dashboard only after confirmed selection and a valid operation lifecycle.

### Workspace Switching

1. Load workspaces available to the authenticated user.
2. Associate the list response with the current authenticated session.
3. Submit a versioned workspace selection request.
4. Reconcile failed or uncertain mutations.
5. Update the verified active workspace identifier.
6. Remount the workspace-scoped application subtree when the identifier changes.

### Temporary Revalidation

Retain previously admitted application state while verification is pending.

Hide retained content and disable interaction until context verification completes.

Preserve state when the same workspace remains authorized.

Remove retained state when context becomes unavailable or the active workspace is cleared.

### Recovery

Workspace listing, creation and protected application routes expose explicit context recovery controls.

Context recovery does not repeat workspace creation or selection automatically.

## Workspace Settings

The Workspace Settings section loads the active workspace
through the authenticated Workspace Settings API.

Owners can update the workspace name and IANA time zone.
Administrators and members have read-only access.

The form supports:

- Loading and error states.
- Client-side validation.
- Partial updates.
- Duplicate submission prevention.
- Explicit conflict recovery.
- Session-aware request cancellation.
- Workspace context synchronization.

The workspace switcher displays the authoritative active
workspace name from the shared workspace context.

## Workspace Settings — Final Review Clarification

An explicit reload after a conflict or uncertain mutation retrieves authoritative settings and refreshes the active workspace context. Mutations are not automatically replayed. The switcher uses the active context name.

A background context refresh retains the previously verified context until the response arrives. Unlike selection reconciliation, this refresh does not enter the blocking loading state when already ready. A failed refresh clears the context. Selection, session changes and newer refreshes supersede obsolete context requests.

Workspace settings validation shares the creation form's name validator and length limits. Settings accept supported IANA zones beyond the creation form's fixed options. The server remains authoritative.

Earlier task snapshots describing unavailable selection or demo workspace labels are historical, not current behavior.
