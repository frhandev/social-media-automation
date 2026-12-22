# SocialFlow AI — Authentication, Authorization & Security Design

## Implemented Media Security — Task 26

Media operations require authentication and a verified
active workspace context.

The backend independently validates session state,
workspace membership, role and resource ownership.

Active owners, admins and members may read media.
Only owners may upload or delete media.

Unsafe operations require antiforgery validation.
Foreign media identifiers are rejected.

Upload validation includes filenames, file size,
extension, MIME type and basic binary signatures.

Images are limited to 10 MiB and MP4 to 100 MiB.
Concurrent upload requests are limited per user.

Media files remain outside the public web root.
Private content uses no-store and nosniff protections.

Basic file signature validation is not full media
decoding or malware scanning.

Production quotas, orphan reconciliation and
deployment hardening remain operational limitations.

Future post attachments must enforce restrictive
reference handling before allowing deletion.

See [Media Implementation](MEDIA_IMPLEMENTATION.md).

## Current Workspace Security Status

Workspace context security is implemented through Task 25.03.15.

### Implemented Controls

- Authenticated session validation.
- Session-bound workspace context.
- Active workspace membership validation.
- Object-level authorization for workspace selection.
- CSRF protection for context mutations.
- Context version validation and conflict handling.
- Server-side protected-route verification.
- Client-side context recovery and state isolation.
- Stale-response and asynchronous navigation safeguards.

### Security Boundaries

Backend authorization is the authoritative security boundary.

Frontend route guards, hidden content, inert elements and React component keys are defense-in-depth mechanisms.

Retained components may continue executing effects during temporary verification. Future resource implementations must cancel or isolate workspace-scoped requests and external caches.

### Residual Risks

- Aborting a browser request does not roll back a committed backend mutation.
- Routine authentication revalidation can interrupt pending operations.
- Workspace membership authorization does not establish authorization for arbitrary business resources.
- Production cookie, proxy, key management and deployment configuration require separate verification.

### Mandatory Resource Authorization Requirements

Every future workspace-owned resource API must validate:

1. The authenticated session.
2. Active workspace membership.
3. Resource ownership within the authorized workspace.
4. Operation-specific permissions.

Cross-tenant access tests must accompany the corresponding resource implementation.

Historical security design statements remain available as development records. This section defines the current workspace context security status.

## Workspace listing security — current through Task 25.02.13

- Backend authorization derives the user ID from the authenticated Identity principal and verifies the existing user. Active membership and non-disabled workspace predicates scope both items and totals. Caller-supplied user IDs, role or tenant headers cannot change that scope; creator identity alone grants no listing access.
- GET listing and status are read-only: no CSRF token or selected workspace header is required. POST creation retains CSRF validation. Workspace responses use `Cache-Control: no-store`; invalid pagination is 400, invalid identity is 401 for otherwise valid requests, and unexpected errors are sanitized.
- Pagination validates positive page, size 1–100 and Int32 offset boundaries before querying. Ordering uses UTC creation timestamp and ID descending. Concurrent membership changes may temporarily alter results or totals because count and page are separate reads.
- Frontend cancellation, timeout and request/session identity checks prevent outdated results from being selected after observed session changes. HTTP 401 prompts explicit session revalidation; role badges display membership role only. Neither client state nor a listing card authorizes access to resources.
- Task 25.02.09 extends PostgreSQL-backed HTTP tests with dynamic membership changes, cross-user isolation and boundary validation. Task 25.02.12 reports passing local HTTP/security, database integrity and regression checks. See [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md) for counts, source and limitations. Advisory audits were reported passed without fresh numerical output; do not reuse the historical Security Fix V1 counts as current results.

Membership/role management, selected tenant context, reusable authorization for business resources and deployment hardening remain pending. Cross-tab E2E verifies shared-cookie logout and explicit focus revalidation, not independent BroadcastChannel notification delivery or global session revocation.

## Workspace foundation security scope — Task 25.01 (2026-12-15)

Implemented workspace controls:

- Identity cookie authentication and global antiforgery for unsafe HTTP methods. Create requires a valid authenticated identity and CSRF token; GET status is read-only and does not require CSRF.
- User identity is taken from authenticated claims and verified against the database. IDs, creator, initial owner role and version are assigned by the server, not accepted from request JSON.
- Status filters the current user's active memberships and excludes disabled workspaces. Listing uses the same eligibility policy for both items and pagination metadata. It returns one boolean and no other tenant information. Workspace responses use `Cache-Control: no-store`, including failures reaching the workspace-path middleware.
- Workspace creation validates the DTO, saves both rows atomically and returns sanitized error responses. Existing authentication protections and local rate-limit policies are retained; a dedicated workspace creation quota is not claimed.
- Server-side onboarding fails closed on verification errors; creation is outside the protected application layout. `ProtectedSessionGate` rechecks client identity and hides/unmounts protected content as appropriate. Cached layouts, browser state and client-side locks do not replace fresh backend resource authorization or server-side idempotency.

### Dependency remediation and verification

Security Fix V1 is recorded in commit `bacb06c`: Next.js and eslint-config-next were updated from 16.3.7 to 16.5.1, shadcn was updated and moved to development dependencies, and transitive dependencies were refreshed. Before/after advisory counts, regression evidence and local test limitations are recorded in [Workspace Implementation](WORKSPACE_IMPLEMENTATION.md). Do not duplicate those counts in older historical records.

### Remaining security gates

Workspace selection, reusable membership/role enforcement, selected tenant context and resource-level authorization remain future tasks. Listing navigation added in Task 25.02.08 does not grant tenant access or bypass server-side checks. No guarantee of cross-tenant isolation for posts/media/publishing is made. Owner membership after creation is implemented; role changes and revocation endpoints are not. Multiple creations are allowed and server-side idempotency is absent. Deployment key persistence, global revocation, distributed rate limiting, trusted proxy policy, real email and platform OAuth/token security require separate verification.

A zero advisory count is a point-in-time dependency check, not a penetration test, reachability analysis, image scan or security certification. Earlier task records and the authorization matrix below describe historical results and future policies unless marked implemented.

**Task:** #22 design baseline. **Baseline:** `main` `a89903237de5`.

**Historical status (2026-12-04):** Task #24.18 (Protected Routes & Final Testing) passed integrated static source review within the local development scope at `7df909bf495d4e59be64d793a5e5cd15ab93afb1` on 2026-12-04. The developer marked Task #24 complete. Earlier isolated frontend verification passed 220/220 cases (including 53/53 route-helper cases); the last detailed backend baseline was 82/82. The expected combined suite contains 302 cases. Fresh project-local regression, lint/type/build, live HTTP smoke, browser checks and dependency audit results for the reviewed revision have not been supplied. GitHub returned zero check runs. Merge approval remains conditional on recording successful final local verification; production deployment is not approved.

Task #24.17 (AuthContext & Session Management) passed corrective static review within scope at `956bda33332f19c5b819d21c1bc189f3175d7d46`. The supplied developer-local log records 167/167 frontend tests and successful TypeScript and Next.js production build on 2026-12-04. The initial lint run had two unused-import warnings, both corrected in source. The developer reports subsequent checks, backend and manual verification successful. Fresh detailed backend and clean-lint transcripts were not supplied; previous backend baseline is 82/82. Independent CI remains unconfirmed. Route protection remains #24.18.

Task #24.16 (Recovery & Confirmation UI Integration) passed static review within scope at `9c4518ecf512962ba056710190a2eed612a76565`. Developer-reported local verification on 2026-12-04: 36/36 auth API, 37/37 form-helper, 55/55 recovery and 82/82 backend regression cases passed (210/210 automated cases). Frontend lint, TypeScript and Next.js production build succeeded; the developer reported the entire manual browser/Mailpit checklist successful. Independent CI and per-case manual evidence remain unconfirmed. AuthContext and route protection remain #24.17–#24.18.

Task #24.15 (Login & Register Forms Integration) passed static code review within scope at `0f68d55d839bf3b01aca96b35089bf0496a11553`. Developer-reported local verification on 2026-12-04: 36/36 API tests, 37/37 form-helper tests and 82/82 backend regression tests passed (155/155 total). Frontend lint, TypeScript, Next.js production build and the manual browser checklist were reported successful. Independent CI and detailed manual evidence are not confirmed. Recovery/confirmation UI, AuthContext and route protection remain #24.16–#24.18.

Task #24.14 (Frontend Auth API Service) passed final static review within scope at `2e4db94ccb4455329e328a171898071147099c62`. Developer-reported project-local verification on 2026-12-04: 36/36 frontend auth tests, 82/82 backend regression tests, lint, TypeScript and Next.js production build succeeded. A supplied browser-console capture shows all six expected status codes through the same-origin proxy. Independent CI is not confirmed. Real forms, AuthContext and server-side route protection remain planned for #24.15–#24.18.

Task #24.13 passed final static code/security review within its scope at `05e5b98f248cb8f0bcfef1bd115995af234c95e7`. The developer reported 4/4 corrective cases, 21/21 confirmation cases, 20/20 recovery cases and 82/82 backend cases, plus frontend checks, manual verification and no vulnerable packages reported by NuGet against its configured sources. Independent CI was not confirmed.

Task #24.12 (Forgot Password & Reset Password APIs) passed final static code/security review within its scope at `ad29287146aaba88aac4a81ad72a8fb757468026`. The initial review at `3e5f27de83f922aeeb4f7c3feea23ad96903229f` identified the per-email Retry-After header and worker exception-handling issues. Corrective local verification recorded 3/3 new cases, 20/20 recovery cases, 61/61 full backend cases and no vulnerable packages reported by the configured NuGet sources. Independent CI was not confirmed.

Task #24.11 (Email Service & Mailpit Integration) passed final static review at `823dd7a1e4a88bde721fffb85a2f837b20a9ba0c`. The original implementation is at `bbdf14be79f180b2f851c4728437d97b4178fcaa`; linked caller cancellation and its regression test were reviewed at `1905296a25c70cfd8e56a03165cca75895266789`. Local evidence includes 7/7 email tests and two consecutive 41/41 regression runs. The readiness correction and its documentation were approved within the milestone scope.

Task #24.10 (Logout API) is complete. Static code and security reviews passed within the task scope for the implementation at `0190b9175e9c2a6e4febfbb21bf96e13623e40d0`, tests and documentation at `af03e6a4df9361cd5f3782f88745d651af608258`, and corrective commit `ba724a58a9d3e1e050f4aa65021579218040d296`. Local verification on 2026-12-02 recorded 7/7 logout tests and 34/34 full regression tests.

Task #24.09 (Current User API) is complete. The developer reported local verification on 2026-12-02 with 27/27 post-fix regression tests passing. GitHub static code review and security review within the task scope were approved for commit `ca1f55c091570d68c13b1e0820ab7466eb59ed21` on `feature/authentication`. The #24.08 milestone recorded 22/22 passing local tests and code review at `076427a`. Other controls remain design proposals unless explicitly marked implemented.

**Related:** [Architecture](BACKEND_ARCHITECTURE.md) · [Database](DATABASE_DESIGN.md) · [API](API_CONTRACTS.md)

## 1. Threat model and security objectives

**Assets:** Identity sessions, users and workspace membership, private videos, approved content, OAuth refresh/access tokens, YouTube channel permissions, publication schedules and statuses, API/worker credentials, logs, analytics.

**Attackers/failure modes:** anonymous bot (credential stuffing), authenticated member of wrong workspace (IDOR/BOLA), malicious website (CSRF), frontend XSS, stolen OAuth token, replayed OAuth callback, malicious media file, duplicate jobs, lost Google responses, overly verbose logs, compromised admin interface, inadvertent public video publication.

Security objectives: deny cross-workspace reads/writes; make credential theft harder; prevent unauthorized/premature publishing; distinguish transient, permanent and ambiguous external failures; never overstate what a job achieved; recover safely from process restarts.

| Priority | Threat                                  | Mitigation and test                                                                                                    |
| -------- | --------------------------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| Critical | Workspace ID swap exposes other tenants | Validate membership server-side on **every** route and nested resource; composite tenant FKs; two-workspace IDOR suite |
| Critical | OAuth token leakage                     | Encrypted at rest / KMS, no secrets in JSON/logs/queue args, least-privilege scopes, rotate keys                       |
| Critical | Unapproved or duplicate upload          | Explicit approval, owner role, idempotency key, DB unique/lease, resumable reconciliation; injected crash tests        |
| High     | Session hijack or CSRF                  | HttpOnly Secure cookie, anti-forgery header, SameSite, session invalidation, Origin/Fetch Metadata checks              |
| High     | OAuth login/link CSRF and replay        | High-entropy one-time state, PKCE where supported, bind to user+workspace+short expiry, atomic consume                 |
| High     | Malicious upload                        | Stream limits, MIME inspection, random object keys, isolated transcoding, antivirus if required                        |
| High     | Credential stuffing / brute force       | Rate limits, Identity lockout, generic auth error, email confirmation, alerting                                        |
| Medium   | User sees false success                 | Distinct scheduled/queued/publishing/published/needs_review; confirmed remote ID needed                                |

## 2. Authentication decision: cookies, not browser-stored JWTs

### Chosen production topology

```text
https://app.example.test/          -> Next.js
https://app.example.test/api/v1/*   -> trusted proxy -> ASP.NET Core
```

`app.example.test` is an **illustrative hostname**, not a deployed domain. Route `/api` through a trusted reverse proxy or verified Next.js rewrite that forwards cookies and anti-forgery headers safely. Browser fetches same-origin `/api/v1/...`; cross-origin credential configuration is unnecessary for production.

- **ASP.NET Core Identity** backed by EF Core/PostgreSQL. Configure `IdentityUser<Guid>` for UUID IDs; Identity's PasswordHasher, security stamp, failed-attempt lockout and reset-token providers. Do not implement raw SHA or manually store passwords.
- **Session cookie:** `__Host-socialflow=<opaque server-protected ticket>`, `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, **no Domain**. Login uses a non-persistent cookie and an eight-hour authentication-ticket expiration with sliding renewal configured. The proposed seven-day absolute lifetime, additional server-side session tracking/revocation and revalidation after password reset, role removal and sensitive actions remain pending. Production cookie and key-ring configuration must be verified before deployment.
- Avoid access/refresh JWT in `localStorage`, `sessionStorage` or Next.js public runtime config. Access to Identity session is via protected cookie only.
- Backend must have a durable ASP.NET Core **Data Protection key ring** shared across instances and survive restarts. Keys at rest protected. Invalidation/revocation policy must be proven, not assumed from deleting the browser cookie alone.
- Login and registration contracts are JSON; register does **not** implicitly login. Use `POST /auth/login`; unauthenticated browsing remains possible for landing/auth screens; `GET /auth/me` now resolves the current authenticated user; protected Next.js pages and frontend redirect behavior remain planned.
- **Public deployment email verification:** do not permit connection/publishing until verified email. This requires a real email sender and confirmation endpoints; no simulated successful verification. Local controlled tests may use explicitly confirmed fixture accounts.

### Current user identity and cookie challenge policy (#24.09)

- `GET /api/v1/auth/me` is a read-only `[Authorize]` endpoint. Identity authentication supplies the validated `ClaimsPrincipal`; the API reads `ClaimTypes.NameIdentifier`, validates the GUID, and uses `UserManager.FindByIdAsync` through the application service to resolve the existing account in PostgreSQL. No user ID supplied by the client, arbitrary header, browser state or query parameter is trusted as the identity.
- Only `UserResponse` (`id`, `fullName`, `email`, `emailConfirmed`) is returned, with current database values. Password hashes, security stamps and other internal Identity fields are excluded. No CSRF request token is required for this safe GET. Email-unconfirmed accounts can read their own profile; the later confirmed-email publishing restriction remains unchanged.
- An absent/invalid authentication ticket, missing/malformed identifier or absent user record must produce `401 UNAUTHORIZED` with no protected profile data. Backend errors must not be mistaken for unauthenticated sessions. Authorization is still required separately at every protected endpoint; `/auth/me` is not an authorization gateway for all other requests.
- The reviewed #24.09 fix configures application-cookie `OnRedirectToLogin` and `OnRedirectToAccessDenied` to remove `Location` and return `401` and `403`, respectively. It preserves the other Identity event handlers, including security-stamp validation. The challenge fix addresses the unexpected login `Location` header in the initial tests. The `403` forbid case remains unverified by the current-user tests.
- Rejecting a deleted account in `/auth/me` does not immediately revoke every previously issued authentication ticket on all endpoints. Durable key storage, session revocation, security-stamp revalidation, logout and absolute session expiry remain separate controls. Do not claim full session invalidation from this read endpoint alone.

### Browser cookie sign-out (#24.10)

- `POST /api/v1/auth/logout` requires `[Authorize]` and a valid `X-CSRF-TOKEN` for the current authenticated identity, paired with the antiforgery cookie. The global MVC antiforgery filter rejects missing, invalid or identity-mismatched tokens with `400 Bad Request` and leaves the browser signed in. Requests without a valid authenticated session receive `401 Unauthorized` without a login redirect.
- `AuthenticationService.LogoutAsync` calls Identity's `SignInManager.SignOutAsync()`. Its cookie handler sends an expiring application authentication cookie, and the action returns `204 No Content` with no body or redirect. The action and auth-path middleware apply `Cache-Control: no-store`, including auth-path errors that reach the middleware.
- The frontend `logout()` API helper fetches the authenticated CSRF token before posting with same-origin credentials. Fetch a new request token after a successful authentication-state change and before the next unsafe request. After logout, the fresh token is anonymous. A token issued before login fails validation when reused for an authenticated logout.
- Cookie expiration signs out the requesting browser when it processes the response. Tickets already copied or issued to other browsers or devices can remain valid. Server-side session revocation and logout across all devices remain deferred.

### Development-only email transport (#24.11)

- `IEmailService` is an internal application abstraction; `SmtpEmailService` uses MailKit/MimeKit 5.0.0 and plain-text MIME. #24.11 added no general mail-sending route; #24.12 connects this service to recovery processing; #24.13 adds confirmation processing.
- `EmailOptions` is bound and validated on startup. The base configuration disables transport. An enabled configuration is accepted only in Development, for `127.0.0.1` or `localhost`, a valid SMTP port, a nonblank sender name, a parseable sender mailbox and a timeout of 1–60 seconds. Disabled delivery fails explicitly with `EmailDeliveryException` if invoked.
- The optional `mail` Compose profile runs `axllent/mailpit:v1.34.1`. SMTP 1025 and UI/API 8025 are bound to `127.0.0.1` on the development host. Mailpit is a local capture tool and may contain sensitive account links in future tasks. Restrict access to the development machine; never publish these ports, enable forwarding to real mailboxes or use real user data for tests.
- The transport uses `SecureSocketOptions.None` and no SMTP authentication. This is acceptable only for the intended isolated local development topology. Production requires a separately reviewed authenticated TLS-enabled provider, safe secret storage and delivery configuration. Do not run production with the Development environment or weaken the existing guard.
- A new SMTP client is created per message. Subject line breaks are rejected; recipients are parsed as mailboxes. Transport exceptions handled by the implementation are converted to a generic `EmailDeliveryException`. No message body, password, authentication token, reset link or SMTP credential should be logged. Do not retry an ambiguous send automatically: the SMTP server might already have accepted it.
- **Resolved review finding at `1905296`:** the implementation checks pre-cancellation, links caller cancellation to its timeout source and supplies the linked token to SMTP connect/send. The seventh test verifies cancellation during the SMTP handshake and passed locally. Cancellation cannot retract an already accepted SMTP message; the test does not establish all post-acceptance behaviors.
- SMTP acceptance and capture by Mailpit do not prove real mailbox delivery or address ownership. #24.12 covers local password recovery; #24.13 adds confirmation/resend and initial controls. Confirmed-email enforcement for public connection/publishing remains a gate for those future endpoints.

### Password recovery security (#24.12)

The recovery implementation uses ASP.NET Core Identity and local mail transport. Final static code/security review within scope passed at `ad29287146aaba88aac4a81ad72a8fb757468026`; local execution is developer-reported.

- A dedicated `SocialFlowPasswordReset` Data Protection token provider has a 30-minute lifespan. Identity binds validation to user, purpose and security stamp; Base64URL encoding is transport encoding, not encryption. The email-confirmation provider is independently configured in #24.13.
- Recovery is restricted to accounts whose email is confirmed. The fixture explicitly confirms eligible test users. Neither reset nor a recovery request changes `EmailConfirmed`, implicitly authenticates the caller or increments the login failure counter merely for requesting recovery.
- Anonymous POST recovery routes retain global MVC antiforgery enforcement and no-store behavior. Use generic `202` for admitted addresses irrespective of account existence or confirmation state. The reset endpoint uses a generic failure for invalid/expired/reused/cross-account tokens or ineligible accounts and Identity password-policy failures.
- The HTTP forgot action normalizes email and performs bounded queue admission only. A separate `BackgroundService` creates a scope per request and performs database lookup and mail delivery. This reduces account-dependent timing differences but is not proof of constant-time processing. The queue is volatile, has at most 100 waiting jobs and does not promise delivery or durable job acceptance. Shutdown/restart may lose accepted work; failed SMTP sends are not automatically retried.
- Per-IP and per-normalized-email forgot quotas are independently limited to three per hour. Email counters use process-local HMAC keys and at most 4096 tracked entries. Raw addresses remain in memory in queued work; they and message contents must not be logged. Reset requests have a separate observed-IP limit of ten per five minutes. Disabled transport or exhausted admission capacity yields generic 503; quota exhaustion yields 429. Both apply independently of account existence.
- The fixed local reset URL uses the fragment for email and encoded token; the browser does not send fragments as part of the HTTP request. Future frontend code must remove the fragment after reading it, avoid persistent storage and third-party analytics/scripts on sensitive flows, and set an appropriate referrer policy. A trusted configurable HTTPS origin is required for production; never build links from untrusted Host headers.
- Identity changes the password hash and security stamp on successful reset, invalidating previously issued reset tokens. Local tests cover sequential reuse and a two-request concurrent case; broader race conditions and security-stamp revalidation of existing cookies need separate verification. Do not equate password reset with immediate global session revocation.
- Email delivery failure after queue acceptance must not disclose an account through HTTP status or response details. The worker's intended logs contain generic event descriptions, not the email, token, message, password or exception details. Audit actual application/framework/proxy logs before deployment.

**Residual risks:** durable and protected Data Protection key storage; persistent monitored jobs and safe failure/retry semantics; production SMTP authentication/TLS and real delivery; user notification after password change; distributed and trusted-proxy-aware quotas; broader concurrent reset testing; full session invalidation policy; measured timing resistance; browser/proxy security and secret redaction. The local recovery feature is not a production-readiness certification.

### Email confirmation security (#24.13)

- Use Identity token generation and validation with dedicated `SocialFlowEmailConfirmation` (24h) and `SocialFlowPasswordReset` (30min) providers and distinct purposes. Base64URL is transport encoding, not encryption. Malformed input must be rejected; strict UTF-8 decoding was confirmed by final static review in #24.13.
- Confirm against the target user UUID and current unconfirmed state. Repeated confirmation fails; resend does not implement latest-link-only invalidation. The two-request concurrency test provides limited evidence of optimistic concurrency, not a guarantee against every race.
- The fixed local frontend URL uses a fragment containing userId and confirmationToken. Never derive it from request Host; never persist, log or expose secrets in browser analytics, screenshots or docs. A configurable trusted HTTPS origin and safe fragment cleanup remain deployment requirements.
- Both endpoints retain global MVC CSRF protection and no-store. Generic resend responses and asynchronous lookup/SMTP reduce account-existence disclosure but do not prove constant-time behavior. Initial registration still returns duplicate-email 409 under the prior policy.
- Shared `EmailRequestQueue` extracts bounded admission; separate recovery and confirmation instances have independent channels, HMAC keys and counters. Each holds up to 100 waiting jobs and 4096 tracked addresses, with three admitted jobs per normalized email per hour. Registration shares the confirmation quota with resend. Raw addresses remain in process memory while queued. Admission is volatile and may fail or be lost during shutdown.
- Workers create a DI scope for each operation, distinguish normal cancellation, delivery warning and unexpected processing errors, and do not intentionally log raw email, password, token or message contents. Framework/proxy logs still require audit. There is no automatic delivery retry or durable outbox guarantee.
- Account creation and enqueue are not atomic; a 201 or 202 does not guarantee delivery. Existing confirmed users are not sent another confirmation email. Current login policy permits unconfirmed users and confirmation does not automatically authenticate.
- Production must address account pre-hijacking, unconfirmed-account access and existing sessions, future email-change invalidation, real mailbox verification, durable Data Protection keys and durable jobs, trusted proxy/distributed quotas, timing measurements, sensitive-operation authorization and browser integration. Local Mailpit capture is not real mailbox ownership evidence.

### Frontend authentication service security (#24.14)

- Use the existing same-origin proxy and browser-managed HttpOnly cookies. No bearer JWT, localStorage token, cookie-reading JavaScript or direct browser backend origin is introduced.
- Every authentication POST fetches a fresh CSRF request token; failed or malformed token responses stop submission. CSRF tokens are not cached or shared across identity transitions. Concurrent UI mutations should be serialized, especially first-cookie issuance and login/logout transitions; the service itself is not a mutation lock.
- The shared client forces same-origin credentials, no-store and rejection of redirects. A failed fetch, including a rejected redirect, is classified with client-side status 0. The backend remains authoritative for validation, authentication, authorization and rate limits.
- Only current-user HTTP 401 becomes null. Server outages, forbidden responses and malformed payloads are not treated as sign-out. Actual HTTP status determines handling, not the status claimed inside ProblemDetails.
- Stable codes, trace IDs and structurally valid field errors are exposed for later forms; safe status-based messages avoid displaying arbitrary server/proxy response text. Raw details remain diagnostic data, not display-ready content. Never log request bodies or error objects containing secrets.
- No automatic retry of authentication mutations. Parse Retry-After into optional seconds; missing/invalid values must be handled safely. AbortSignal preserves cancellation and prevents POST if canceled during CSRF retrieval; cancellation after dispatch does not establish that server state is unchanged.
- Runtime validation projects user DTOs onto allowed fields; it is not an authorization check. The service is intended for the browser, not a server-component cookie-forwarding implementation. Full cookie/session behavior, cross-tab coordination, form cooldowns, protected routes and real proxy testing remain later work.

Verification: 36 isolated frontend cases and subsequent developer-reported 36 project-local frontend cases and 82 backend cases passed. The supplied browser console capture supports the local proxy session lifecycle. Independent CI and broader browser/security verification remain unconfirmed; see final verification below.

### Login and registration form security (#24.15)

- The forms use the existing same-origin API service, fresh CSRF per mutation, no persistent credential/token storage and no automatic POST retry. No new authentication mechanism is introduced. Server validation and authorization remain authoritative.
- Validate against current DTO limits and registration Identity policy; confirmation is local only. Keep login validation separate from registration password complexity. Do not log passwords or full request bodies.
- Use fixed login navigation to `/dashboard` after a validated 200 response. Registration 201 does not authenticate; show a notice without promising email delivery. The existing unconfirmed-account policy is unchanged. The dashboard is still a demo route and no protection is claimed.
- Error mapping uses fixed UI messages, recognized field names, actual HTTP status and stable codes. The existing explicit duplicate-email response is an account-enumeration residual risk. No raw ProblemDetails diagnostic messages are displayed by these forms.
- The per-mounted-form synchronous gate prevents duplicate dispatch before React renders a disabled button. Disable inputs during pending work, clear password state after success, abort pending work on unmount and ignore stale completions. Aborting is not transactional rollback. Overlapping forms, tabs and initial concurrent CSRF calls remain outside this guard.
- A 429 cooldown honors the API service's parsed Retry-After or uses a 30-second fallback; it is not persistent across navigation/reload and is not a security boundary. Backend quotas remain authoritative. 503 may be retried explicitly; do not silently repeat credential submissions.
- The 37 isolated helper tests and subsequent 37 project-local helper cases passed. The developer reported successful manual browser testing. These results do not independently establish browser accessibility, React lifecycle coverage, complete session protection or CI. See the final verification record.

### Recovery and confirmation UI security (#24.16)

- The trusted development links use URL fragments, which are not part of the initial HTTP request. Never move secret tokens to query strings. Reject and clean unexpected queries, but a query-string secret may already have reached server/proxy logs before cleanup.
- `parseRecoveryFragment` rejects missing, duplicated or unexpected parameters; malformed percent escapes/UTF-8; invalid email/GUID/token shapes; and excessive lengths. `consumeRecoveryLink` checks actual cleanup after `history.replaceState`, and fails closed if cleanup throws or has no effect. Server-side Identity remains authoritative for validity, purpose, expiry and replay.
- The link hook reads after hydration, schedules the initial read with cleanup compatible with React development Strict Mode, and handles hash changes by starting a fresh form instance. A revision check prevents stale success callbacks from clearing a newer link. The developer reported successful manual browser verification; helper tests do not mount React and independent lifecycle coverage remains unconfirmed.
- The reset and confirmation routes declare a no-referrer metadata policy and noindex/nofollow. The token is not rendered, logged or persisted in application web storage. Clear active token state on success and clear new-password fields. Cleaning the current URL does not erase all browser history, extensions, copied links, network inspector data, browser restoration or memory; it is not protection from XSS.
- Require explicit confirmation, with a warning to confirm only accounts the user created. This mitigates accidental confirmation on opening links but does not solve pre-hijacking. Registration and unconfirmed-account login policy are unchanged.
- Existing CSRF, per-mounted-form duplicate guard, abort cleanup, safe error mapping and local 429 cooldown are reused. Reload/navigation/cross-tab bypass of the local timer is possible; server quotas remain authoritative. Request cancellation does not roll back committed mutations.
- Generic 202 is admission, not a delivery or existence signal. No automatic sign-in occurs on reset or confirmation; existing authenticated sessions are not guaranteed to be revoked immediately by a password reset. Production SMTP, protected Data Protection keys, session policy, distributed limits, trusted proxy handling, cross-tab coordination, and protected routes remain outside this milestone.

### Browser session state and cross-tab synchronization (#24.17)

- ASP.NET Core Identity and the browser-managed HttpOnly cookie remain authoritative. No JWT, cookie value, password, CSRF or recovery token, or user identity is persisted by the session store. UserResponse exists only in active application memory. The server snapshot is anonymous-identity-free loading state; no singleton user state is shared across server requests.
- A failed network request, 403 or 503 is not evidence of logout. Hide previous identity on checking/error, use `/auth/me` 401 for anonymous state, and do not redirect solely on a network failure. Successful login and logout use validated 200/204 responses. A failed mutation is surfaced and triggers revalidation instead of silent mutation retry.
- Coalesce ordinary reads, abort obsolete reads and check operation identity before committing. Block overlapping login/logout operations in a mounted provider; defer revalidation requested during an operation. Provider cleanup aborts work and ignores stale results. Abort does not rollback server mutations or guarantee old HTTP responses cannot affect browser cookies; cross-tab mutations and backend cookie sliding renewal are not globally serialized.
- Broadcast only an invalidation string, not credentials, identity or authorization assertions. Each tab revalidates through the same-origin backend. BroadcastChannel can be unavailable; focus/navigation/visibility/reconnect checks are the fallback. No periodic polling, to avoid unnecessary sliding-session renewal. Detection is eventual, not immediate global revocation.
- Successful reset or confirmation notifies the current tab and peers; cancellation after dispatch may mean success callbacks are not observed, so later revalidation remains necessary. Existing cookie invalidation policy is unchanged. Do not claim immediate global revocation after password reset.
- Sidebar sign-out invokes the real CSRF-protected API and routes to sign-in only after success. Failed logout is visible and can be reconciled by retry. Profile details are read-only. Demo routes and data remain accessible; authorization, server-side route enforcement, removal of demo access links and independent browser lifecycle tests are later work. No new dependency or migration is needed.

### Protected route enforcement and final security boundaries (#24.18)

- Server authorization is checked in each protected page and the layout, not merely a layout-only client gate or a cookie-presence test. ASP.NET Core Identity remains authoritative. No session secret is exposed in React props; only a verified user identifier binds the client guard to the server-rendered layout. Server rendering reads the cookie but does not forward upstream Set-Cookie. Browser `/auth/me` via the existing proxy receives any applicable renewal.
- Cookie selection recognizes development and production ticket names and ASP.NET chunk suffixes, excludes CSRF/tracking cookies and rejects ambiguous or invalid selected values. The fixed upstream is deployment configuration, not user input. No credential forwarding to arbitrary redirect locations. Require trusted deployment networking and TLS as appropriate; never expose secrets in logs. Authentication results are not persisted or shared across requests; no-store verification and disabled development HMR caching are used.
- Missing credentials and authoritative 401 lead to `/login`; backend failures, malformed 200 responses and timeouts lead to a non-protected error page, not granted access or false logout. Fixed destinations ignore open-redirect inputs. Public reset/confirm fragments and explicit confirmation remain unchanged.
- Client revalidation hides the workspace while checking, unmounts on anonymous/error and redirects on authoritative absence. A changed authenticated account requires a full reload. The retained hidden subtree during ordinary rechecks is only a UI feature; it is not a secure erase of DOM or RSC caches. Full navigation after login/logout reduces stale router payload reuse. Back/forward restoration, real BroadcastChannel behavior and browser lifecycle must be exercised on the actual stack. Idle tabs detect expiration only on revalidation; cross-tab mutations and cookie renewals are not globally serialized.
- Final scope is the graduation MVP authentication layer, not production hardening. Current development policy permits unconfirmed sign-in; recovery requires confirmed email. Registration duplicate-email signaling, account pre-hijacking, absolute session lifetime, immediate global revocation, production mail/TLS/key management, distributed rate limits, trusted proxies, per-workspace authorization and actual business-data access checks remain production or subsequent integration concerns. No client guard can replace backend resource authorization. Do not claim a fresh audit, genuine expiry, or complete CI/browser coverage from helper tests.

### Why not bearer JWT as the browser authentication primitive?

JWT in JavaScript-accessible storage increases token theft impact from XSS and complicates logout/revocation. Cookies are practical for a browser-only graduation MVP with a same-origin proxy; however, cookie authentication **requires actual CSRF protection** and careful reverse-proxy/domain configuration. The choice is not a universal security claim that cookies are safer in every architecture.

## 3. CSRF, CORS, HTTP and endpoint policies

- Antiforgery token bootstrapped via `GET /api/v1/auth/csrf`; bind it to an anti-forgery cookie/session; Next.js submits opaque token as `X-CSRF-TOKEN` on every unsafe request, including anonymous register/login (login CSRF matters). The built-in ASP.NET Core antiforgery implementation uses a global MVC `AutoValidateAntiforgeryTokenAttribute`, a separate HttpOnly/SameSite=Strict cookie (`socialflow-csrf-dev` in development; `__Host-socialflow-csrf` in production), and integration tests for missing, invalid and valid tokens. Obtain a fresh request token after changes in authentication state. Task #24.10 covers authenticated CSRF on logout. Broader authenticated CSRF coverage and production browser verification remain pending.
- Authenticate first as appropriate, then validate CSRF and authorization; unsafe GET endpoints are forbidden. Standard OAuth callback GET is a narrow exception: it must validate the one-time state and intended actor/workspace, and should redirect via `303` without exposing code/tokens in page content/logging.
- Enforce `Origin` / Fetch Metadata as defense in depth where feasible; `SameSite=Lax` is not a complete CSRF solution. Never rely on CORS to prevent CSRF.
- Production browser calls stay same-origin; if cross-origin is needed for local development, configure **specific** origin(s) and `AllowCredentials` deliberately; never `AllowAnyOrigin` + credentials. Prefer local `/api` proxy to match production.
- HTTPS and HSTS; secure forwarded headers only from known proxies; CORS and cookie settings must be tested behind actual deployment topology. Avoid broad shared-domain cookies.
- #24.09 adds auth-path middleware after routing and before authentication/authorization, registering `Response.OnStarting` to set `Cache-Control: no-store` on `/api/v1/auth` responses reaching it, including authentication failures. `/auth/me` and `/auth/logout` also have action-level `ResponseCache` attributes. Earlier pipeline short-circuits (for example HTTPS redirection) and other paths are outside this middleware policy. Set `Cache-Control: no-store` for session, user profile, connection status, token workflows and other sensitive responses; use security headers (CSP with tested Next.js compatibility, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, frame restrictions) and input/output encoding.
- Do not expose Hangfire dashboard publicly. Restrict it to internal ops or disable in MVP; audit privileged access.

References: [Microsoft CSRF guidance](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0), [Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-10.0), [ProblemDetails](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api?view=aspnetcore-10.0).

## 4. Workspace authorization and access matrix (target policy)

The following matrix describes planned tenant-resource authorization. Current implemented workspace endpoints are creation and status only.

**Server-resolved identity:** verify authenticated `user_id`, then lookup active `WorkspaceMembers(user_id, X-Workspace-Id)` before controller/service accesses data. There is **no** implicit trust in a workspace supplied by a client, a claim that has gone stale, or a post/media ID. Query and mutate with `(workspace_id,id)`; ensure child FKs preserve workspace consistency. On membership revocation, invalidate affected sessions/claims/caches or resolve membership fresh for sensitive operations.

| Action                                    | Anonymous | Member               | Admin | Owner                        |
| ----------------------------------------- | --------- | -------------------- | ----- | ---------------------------- |
| Register / login                          | Yes       | Yes                  | Yes   | Yes                          |
| List own workspaces                       | No        | Yes                  | Yes   | Yes                          |
| View workspace posts/media/status         | No        | Yes                  | Yes   | Yes                          |
| Create/edit drafts                        | No        | Later (permissioned) | Later | Yes (MVP)                    |
| Upload media                              | No        | Later (permissioned) | Later | Yes (MVP)                    |
| Connect/disconnect YouTube OAuth          | No        | No                   | Later | Yes (MVP)                    |
| Approve/schedule/retry/cancel publication | No        | No                   | Later | Yes (MVP)                    |
| Change workspace role/members             | No        | No                   | Later | Owner (later feature)        |
| Read token ciphertext / worker secrets    | No        | No                   | No    | **No** (backend worker only) |

Owners are not allowed to access another owner's workspace by guessing IDs. Forbidden workspace selection returns `403`; missing/foreign resource within authorized workspace returns `404`. Service-to-service worker contexts use explicit tenant and scoped service permissions; never impersonate a frontend user without traceability.

## 5. Google OAuth / YouTube security

### Authorization-code connection flow

1. Authenticated **owner** with confirmed email calls `POST /social-accounts/youtube/connect` (CSRF protected), with allowlisted `returnPath` such as `/social-accounts`.
2. Server generates >=128 bits of unpredictable `state`, stores **hash only** in `OAuthStates` plus actor user, workspace, provider, expiry (~10 min), redirect path, and an **encrypted** PKCE code verifier if supported. Bind OAuth request to the initiating Identity session; do not permit reuse from another user/session.
3. Server responds with Google authorization URL for exact registered HTTPS redirect URI. Request minimal YouTube upload scopes, offline access when scheduled jobs require unattended refresh; use PKCE when supported by selected Google client/flow.
4. Google redirects to `/api/v1/integrations/youtube/callback?code=...&state=...`; server verifies state hash, actor/session, workspace membership and expiry; marks consumed **atomically** before token use; rejects replay, wrong user or changed workspace.
5. Exchange code server-to-server; inspect granted scopes/account/channel identity (request an additional read scope only if the verified channel-lookup endpoint actually requires it); securely persist or rotate credentials. Create/update SocialAccount without exposing refresh tokens. Redirect `303` to the allowlisted app route with only a brief success/opaque failure indicator. Remove query code/state from logs and referrers.
6. Refresh before a background job as needed; serialize refresh per credential/account so parallel workers do not overwrite rotated refresh tokens. On `invalid_grant`, mark account `expired`, stop publishing and request reconnection. Revoke at Google where possible on disconnect, then delete/protect local secret material while preserving non-sensitive history.

Official Google references: [OAuth server app](https://developers.google.com/identity/protocols/oauth2/web-server), [OAuth best practices](https://developers.google.com/identity/protocols/oauth2/resources/best-practices), [YouTube videos.insert](https://developers.google.com/youtube/data/reference/rest/v3/videos/insert).

**Publishing visibility is sensitive:** require user approval of explicit `private/unlisted/public` setting; never trust YouTube defaults, which may be public. Store approval actor/time + immutable content snapshot. OAuth scopes authorize an API action but do **not** authorize an unrelated member of the workspace to invoke it.

## 6. Token, key, and secret storage

- TokenCredentials holds encrypted token bytes or a vault/KMS reference; encrypt at rest with authenticated encryption (e.g. managed envelope encryption AES-GCM through a vetted provider), use randomly generated nonce and recorded key version. Key material lives **outside** PostgreSQL and source control.
- Access/refresh tokens, OAuth codes, PKCE verifiers, resumable YouTube session URLs and private object presigned URLs are **secrets or capabilities**: avoid logging, exposing in analytics or storing in Hangfire job arguments. Preserve resumable upload state only in protected persistence.
- Limit who/what can decrypt: API authorization service to manage connection, background worker to refresh/upload, not normal query projections or administrators through HTTP API.
- Rotate keys with migration plan, revoke compromised credentials, establish backups and restore tests for encrypted data. Encrypted database backups alone do not replace key-management review.
- `.env`, connection strings, Google client secret, object-storage credentials and ASP.NET Data Protection keys must never enter Git history. Use user secrets locally and managed secrets in deployment; use secret scanning in CI before production.

## 7. Rate limiting, abuse controls and session policy

### Implemented design through #24.08 (code reviewed; local verification reported)

| Surface / control        | Policy                                                                                                         | Response and logging                                                                                                               |
| ------------------------ | -------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------- |
| Identity account lockout | 5 failed password attempts on an existing lockout-enabled account; 15-minute lockout; `lockoutOnFailure: true` | Generic `401 INVALID_CREDENTIALS` for wrong password, unknown account or locked account when login executes; never log credentials |
| `/auth/login`            | `auth-login`: 10 requests per fixed 1-minute window per observed connection IP                                 | `429 RATE_LIMITED`, `Retry-After` when available                                                                                   |
| `/auth/register`         | `auth-register`: 5 requests per fixed 1-hour window per observed connection IP                                 | `429 RATE_LIMITED`, `Retry-After` when available; no account creation for rejected request                                         |

Account lockout is distinct from request throttling. Identity persists `AccessFailedCount`, `LockoutEnabled`, and `LockoutEnd` in PostgreSQL. Successful sign-in resets the failed-attempt counter under the current policy; a locked account remains denied until expiry. Five failed attempts is a count threshold, not a rolling 15-minute observation window. No new migration is needed. Lockout protects an individual account but can be abused to deny access to a victim; it does not prevent password spraying across accounts.

The #24.08 `RateLimitingConfiguration` design uses ASP.NET Core `AddRateLimiter`, independent named fixed-window policies, automatic replenishment, and `QueueLimit = 0`. `UseRateLimiter` is placed after `UseRouting` and `UseAuthentication`, before `UseAuthorization` and MVC antiforgery/action execution. `[EnableRateLimiting]` selects the policy for login and registration. All admitted requests count, including invalid JSON/DTO, CSRF failures, invalid credentials and successful operations. Over-limit requests are rejected before the action. A generic `application/problem+json` response contains status `429`, code `RATE_LIMITED`, trace ID, request path, and `Cache-Control: no-store`; `Retry-After` is a positive integer number of seconds if retry metadata is available. This response must not reveal account existence. Frontend header handling is introduced in #24.14; user-facing cooldown remains planned.

### Proxy trust, storage and production limitations

- Partition by `HttpContext.Connection.RemoteIpAddress`, normalizing IPv4-mapped IPv6 addresses. Missing addresses use a shared `unknown` bucket. Do not directly accept arbitrary `X-Forwarded-For` headers as the key.
- Next.js rewrites may cause ASP.NET Core to see only the proxy address; different browsers can share the same quota. This is an observed-connection limit, not verified per-client IP protection in production. Configure trusted proxy/network addresses, forwarding limits and header sanitization at the edge, restrict direct backend access, and verify end-user address resolution in the actual deployment before relying on per-client quotas.
- Request counters are in-process, are reset on API restart, and are not shared across replicas. Fixed windows permit boundary bursts; NAT/shared IPs can cause false positives. Distributed storage/edge limits, monitoring, backoff and appropriate thresholds are future deployment decisions.
- Generic login failures reduce response-based enumeration but not timing-based enumeration (unknown users can skip password hashing); explicit duplicate-registration `409` also discloses registered emails. Review disclosure policy, password-hash timing behavior, abuse monitoring, intentional account lockout and distributed credential attacks before public deployment.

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

### Remaining proposed limits (not implemented by #24.13)

| Surface                        | Initial policy proposal                                                                     | Response and logging                                                  |
| ------------------------------ | ------------------------------------------------------------------------------------------- | --------------------------------------------------------------------- |
| YouTube OAuth connect/callback | 10 connects/hour per user/workspace; tight callback expiry and replay detection             | Denied/expired state logged as hashed identifier only                 |
| Media upload                   | Per-user concurrent upload limit, per-workspace byte quota; configurable 1 GiB max per file | `413`/`429`, clean abandoned bytes                                    |
| Schedule/publish/retry         | Per-workspace/user limits and YouTube quota-aware admission                                 | `429`/`409`, idempotent acceptance; no blind retries on quota failure |

All thresholds are initial policy values, not proven production-safe constants. The existing registration and login limits require no paid service. Additional controls need review when their endpoints are implemented.

Sessions and security stamps: log out by invalidating server-side session where supported; revoke on password reset/role removal; rotate session identifier after login/elevation; guard against session fixation. Report sign-in failures without echoing the submitted password/email in raw logs. Full session revocation and absolute lifetime are not implemented yet.

Reference: [ASP.NET Core rate limiting middleware](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0).

## 8. Publishing authorization, retry and uncertainty

**Trust boundary:** a Hangfire job is not authorized merely because it was enqueued. Worker loads Publication with `workspace_id`, confirms the approved immutable snapshot, SocialAccount state/required scope, media readiness and current cancellation policy; job arguments carry only IDs/lease tokens.

- `schedule` or `publish now` requires an explicit final user confirmation; selected YouTube privacy status is saved in the snapshot; post/user approval actor + timestamp are recorded.
- Use database uniqueness `(workspace_id,post_id,social_account_id)` and `Idempotency-Key` on user commands to prevent repeated scheduling; queue may still deliver at least once.
- Atomic claim/lease with token fencing prevents competing workers updating one Publication; **external calls cannot be rolled back**. Keep remote operation context and resumable upload session encrypted.
- Retry only confirmed transient failures, bounded with backoff and provider quota guidance; never retry permanent permission or content validation failures without correction.
- If response was lost after upload, recover by querying resumable session or known provider ID. When uncertain, `needs_review` and stop; **do not issue another upload** based on an assumption.
- An attempted cancellation while uploading is best-effort. The API must not claim that a completed public YouTube video was automatically removed.

## 9. Media and object-storage security

- Stream uploads; enforce real content-length/byte counters plus MIME signature checking, type allowlist and safe filenames; reject polyglots/untrusted files when validation fails. Do not trust the browser's `Content-Type` or file extension.
- Generate opaque random object keys scoped to workspace but not directly guessable; private bucket, least-privilege server role, no public listing and encryption at rest.
- Validate authorization before returning presigned download URLs; short expiration; never put permanent capability URLs in persisted analytics or logs. Cross-workspace object retrieval must be impossible through guessed keys.
- Run `ffprobe` / `FFmpeg` with low-privilege sandbox, resource/time limits, no arbitrary shell interpolation or remote URL protocols; document antivirus/content scanning policy before public file intake.
- Delete orphaned multipart or failed uploads via safe cleanup jobs; do not delete a media object still referenced by a Post/Publication. Scan file properties only in trusted worker environment.

## 10. Error responses, logging and operational safety

Use `ProblemDetails` for `400/401/403/404/409/412/413/415/422/428/429/5xx`, with stable `code` and `traceId`, but omit confidential internal `detail`. Avoid leaking whether a foreign tenant record exists (`404`). `500` errors expose only a generic description. Collect structured audit events for login success/failure, workspace membership changes, OAuth connection/revocation, approval/scheduling, attempt state transitions, manual retry and uncertain outcomes.

**Redaction checklist:** passwords, security stamps, session cookies, CSRF token, OAuth code/state/verifier, access/refresh token, Google client secret, YouTube resumable session URI, presigned object URLs, raw third-party authorization responses, private video bytes. Whitelist known-safe structured logging fields; do not rely on ad-hoc regex alone.

Hangfire dashboard and `/health/ready` must be protected or internal-only; public `/health/live` exposes no DB details. Use backups, encrypted storage, restricted DB credentials, key rotation and restore drills. Production readiness requires tests for privacy visibility and upload quotas on a permitted YouTube test account.

## 11. Security acceptance test matrix and verification status

| ID     | Test scenario                                                            | Expected result                                                                                                                                                                                                                                          |
| ------ | ------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| SEC-01 | User A sets `X-Workspace-Id` to B's workspace                            | `403` and no data, including nested resources                                                                                                                                                                                                            |
| SEC-02 | Authenticated user in W1 requests W2 post/media/publication ID           | `404`, no existence leak                                                                                                                                                                                                                                 |
| SEC-03 | Missing/invalid CSRF token on authenticated POST/PATCH/DELETE            | Rejected; no state change                                                                                                                                                                                                                                |
| SEC-04 | Cookie absent, invalid or expired Identity session; deleted account      | `401`; no protected data. #24.09 targeted local tests cover absent/invalid cookie and deleted user; expiry and global revocation remain pending                                                                                                          |
| SEC-05 | Repeated bad password attempts                                           | Lockout/rate limit, generic error; local #24.08 suite reported passing (code reviewed at `076427a`)                                                                                                                                                      |
| SEC-06 | OAuth callback without/expired/reused state                              | Rejected; no connection created                                                                                                                                                                                                                          |
| SEC-07 | OAuth callback from different user/session/workspace                     | Rejected; bind state to initiator                                                                                                                                                                                                                        |
| SEC-08 | Revoked refresh token at worker execution                                | Account `expired`; fail safely without posting                                                                                                                                                                                                           |
| SEC-09 | Try to publish unready video, disconnected account or unapproved content | `422`/`409`; no queue job                                                                                                                                                                                                                                |
| SEC-10 | Two simultaneous schedule requests with same idempotency key             | One Publication, same accepted response                                                                                                                                                                                                                  |
| SEC-11 | Reuse key with different payload                                         | `409`, original operation unchanged                                                                                                                                                                                                                      |
| SEC-12 | Worker dies after provider accepts upload but before DB update           | Reconcile / `needs_review`; no blind second upload                                                                                                                                                                                                       |
| SEC-13 | Upload malicious type, oversized file, cross-tenant media ID             | Rejected and private storage cleaned safely                                                                                                                                                                                                              |
| SEC-14 | Read public API, Hangfire args and structured logs                       | No password, OAuth token, presigned URL, upload session URI                                                                                                                                                                                              |
| SEC-15 | Logout, password reset, membership revocation                            | #24.10 covers browser cookie sign-out; #24.12 locally covers password change, sequential replay and the two-request concurrent reset case. Existing-session revocation after reset, broader race conditions and membership revocation remain unverified. |
| SEC-16 | Provider defaults to public, while user selected private                 | Explicit `privacyStatus=private` used; no unexpected public upload                                                                                                                                                                                       |

All acceptance tests were **Not run** at the #22 design baseline. By #24.09, local authentication tests cover partial SEC-03/SEC-04 and SEC-05. #24.10 adds authenticated logout CSRF and browser cookie sign-out (partial SEC-15). #24.12 adds reported local recovery CSRF, quota, eligibility, token validation/expiry/replay and password-change coverage (partial SEC-03/SEC-15). #24.13 adds reported local confirmation/resend CSRF, quota, token-purpose isolation, expiry, replay and eligibility coverage. Expired session tickets, global revocation, real browser/proxy behavior, production deployment and remaining acceptance tests are still pending. Documentation is not evidence of a fully hardened system.

### Developer-reported local verification through #24.09 (2026-12-02)

| Current user test scenario | Reported post-fix targeted result               |
| -------------------------- | ----------------------------------------------- |
| No authentication cookie   | Pass — 401, no Location, no-store, UNAUTHORIZED |
| Authenticated profile      | Pass — 200, no-store, exactly four DTO fields   |
| Invalid cookie             | Pass — 401 without Location                     |
| Updated profile data       | Pass — fresh name and confirmation status       |
| Deleted account            | Pass — 401                                      |

The initial full run reported 24/27 passing and 3 failing in 38.2s. Two tests failed on an unexpected login `Location` header and one on a closed response stream during repeated JSON deserialization. The initial implementation was reviewed at `bdcbb83`. The reviewed correction configures the cookie challenge and forbid events while preserving other Identity events. The corrected test reads the response body once for both DTO and field assertions. The targeted post-fix run passed 5/5 tests, and the final post-fix regression passed 27/27 tests.

```text
Test summary: total: 5, failed: 0, succeeded: 5, skipped: 0, duration: 15.9s
Build succeeded with 1 warning(s) in 18.9s
```

```text
Test summary: total: 27, failed: 0, succeeded: 27, skipped: 0, duration: 40.5s
Build succeeded in 42.5s
```

CI verification is unconfirmed. The targeted build reported one warning. Its text was unavailable, and its resolution remains unverified. The five current-user cases leave real browser reload persistence, production cookie and proxy behavior, expired-session handling, missing or malformed ID claims, `403` forbid behavior, and immediate global ticket revocation unverified.

### Earlier developer-reported local verification for #24.10 (2026-12-02)

The logout tests cover a successful `204` with no-store and cookie expiration, loss of access to `/auth/me` from the same client, unauthorized and repeat logout attempts, rejection of missing, invalid and anonymous CSRF tokens on authenticated requests, and login again with a fresh anonymous token.

| Run                               | Passed / total | Failed | Skipped | Test duration | Build and test command duration |
| --------------------------------- | -------------: | -----: | ------: | ------------: | ------------------------------: |
| Targeted logout integration tests |            7/7 |      0 |       0 |         23.2s |                           25.2s |
| Full backend regression           |          34/34 |      0 |       0 |         55.2s |                           55.5s |

Frontend ESLint, TypeScript type checking, and the Next.js production build all passed. These results were reported by the developer from local runs. CI verification is unconfirmed.

### Final developer-reported local verification for #24.10 (2026-12-02)

The developer reported a successful build server shutdown followed by sequential clean (1.2s), restore (0.8s), and non-incremental build (7.3s). The build reported zero errors and zero warnings.

| Run                               | Passed / total | Failed | Skipped | Test duration | Command duration |
| --------------------------------- | -------------: | -----: | ------: | ------------: | ---------------: |
| Targeted logout integration tests |            7/7 |      0 |       0 |         25.7s |            26.0s |
| Full backend regression           |          34/34 |      0 |       0 |         52.5s |            52.8s |

**xUnit2031 resolved locally.** In the reviewed test commit, the login cookie assertion in `Login_ValidCredentials_CreatesSession` passed a LINQ `Where` result to `Assert.Single`. Source inspection confirmed that the corrected `LoginTests.cs` passes the predicate directly to the `Assert.Single` overload. The final local non-incremental build reported zero warnings. [xUnit2031 rule](https://xunit.net/xunit.analyzers/rules/xUnit2031)

An earlier test run encountered a transient infrastructure failure because `SocialFlow.API.deps.json` was missing. The failure did not recur after running clean, restore, rebuild, and tests sequentially. The underlying cause of the missing file remains unconfirmed.

These are developer-reported local results. Independent CI verification remains unconfirmed.

### Email service verification (#24.11)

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

### Password recovery verification (#24.12)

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

### Email confirmation verification (#24.13)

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

### Historical local verification through #24.08

| Test group                        | Passed (expected group counts from lesson) |
| --------------------------------- | -----------------------------------------: |
| Backend foundation                |                                          5 |
| CSRF                              |                                          3 |
| Registration + registration quota |                                          7 |
| Login + lockout + login quota     |                                          7 |
| **Total**                         |                                     **22** |

```text
Test summary: total: 22, failed: 0, succeeded: 22, skipped: 0, duration: 28.0s
Build succeeded in 30.3s
```

The four #24.08 cases specified in the lesson cover account lockout and simulated expiry, reset of the failed-attempt counter after valid login, login request quota (including ignored untrusted forwarding header and no authenticated session), and registration quota (including independent login quota and no persisted user). The developer supplied the aggregate local result; the four test bodies were reviewed at `076427a`; CI results have not been independently verified. Real Next.js/browser traffic, window replenishment over elapsed time, multi-instance behavior, and real per-client IP separation are not established by this test summary.

## 12. Residual risks and decisions needing explicit sign-off

1. A same-origin proxy must be deployed correctly; separate-domain local development without same-origin routing changes cookie, CSRF and CORS assumptions.
2. A database lease does **not** give exactly-once guarantees across YouTube; `needs_review` and safe reconciliation are mandatory controls.
3. Workspace isolation must be checked in application queries and composite FKs; future RLS may add defense in depth but is not assumed.
4. #24.11 provides reviewed local SMTP capture; #24.12 recovery passed static review; #24.13 confirmation/resend passed final static review. Durable processing, real mail delivery, protected keys, production account-access policy, abuse controls and session revocation remain deployment gates.
5. YouTube requested scopes, quotas, privacy defaults and Google OAuth verification rules must be revalidated at implementation/deployment time. Current official docs (November 2026) differ from many older tutorials.
6. No browser test, penetration test, database migration or secret-scanning CI was executed during this documentation-only task.

7. Request limits are currently per process and may collapse to a shared proxy bucket. Trusted forwarding, direct-backend restrictions, production HTTPS and real-browser verification are deployment gates.
8. Login timing differences, duplicate-registration enumeration, intentional lockout abuse and potentially sensitive raw exception logging remain outstanding. Session revocation, durable Data Protection key storage and additional endpoint limits must be completed or explicitly risk-assessed before production.

9. `/auth/me` performs fresh user resolution but does not establish universal session revocation. Complete the server-side session policy, verify expired/tampered tickets and authorization failures, and verify no-store behavior through the deployed proxy.

**Historical #22 gate:** review all four planning documents together, including outstanding decisions. Authentication implementation has since started; the updated status above distinguishes local verification from production readiness.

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

### Security review and deployment gates

The source review confirms a server-side session check and a client-side identity gate, fixed navigation targets, no browser-managed authentication tokens, and fail-closed behavior when session verification is unavailable. Identity uses an HttpOnly authentication cookie, SameSite=Lax, Secure in production and an eight-hour sliding ticket lifetime. CSRF is validated for unsafe controller requests, with fresh request tokens acquired by the authentication API service. Account lockout and endpoint-specific process-local rate limits are configured. Normalized email has a unique database index. These observations describe implementation, not independently repeated runtime tests.

| Risk / outstanding control                                    | Required follow-up                                                                                                                                            |
| ------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Copied authentication tickets survive browser cookie sign-out | Implement and test server-side session revocation and the proposed absolute session lifetime; verify expired/tampered tickets and password-reset invalidation |
| Data Protection keys                                          | Persist, protect and share the key ring as required by the deployed topology; test restart/recovery                                                           |
| Local email transport                                         | Replace Mailpit and localhost recovery/confirmation links with configured trusted HTTPS URLs and an approved free production SMTP service; test real delivery |
| In-memory email queues                                        | Design durable admission/recovery and prevent lost requests on restart                                                                                        |
| Proxy and rate-limiting behavior                              | Restrict backend ingress, configure trusted forwarded headers and HTTPS, verify cookie/CSRF behavior and per-client limits behind the deployed proxy          |
| Account abuse and diagnostic exposure                         | Assess duplicate-registration enumeration, login timing, pre-hijacking and lockout abuse; review exception and secret redaction policies                      |
| Workspace and resource authorization                          | Enforce active membership and role server-side, composite tenant foreign keys and foreign-resource denial in #25 and later modules                            |
| CI and dependency assurance                                   | Record final test evidence, dependency advisory findings and deployment security tests                                                                        |

Unconfirmed users may currently sign in; recovery requires confirmed email. Before enabling real connection or public publishing, enforce the documented email-verification policy. Client-side route guards, BroadcastChannel revalidation and successful `/auth/me` calls do not prove authorization to access another workspace or immediately revoke all sessions. Production readiness remains a separate gate; no paid dependency is authorized by this record.

<!-- task-24.18-final-verification -->

## Workspace Creation Security — Task 25.01.07

Workspace creation requires an authenticated
ASP.NET Core Identity session and a valid
antiforgery cookie/request token pair.

The request token must be refreshed after
authentication.

The user identifier is obtained from the
authenticated NameIdentifier claim.

Workspace identifiers, creator identity,
membership roles and initial versions
are assigned by the server.

The request DTO does not expose these fields.
Unknown JSON fields are ignored under the
current serializer configuration.

Automated HTTP tests cover authentication,
CSRF rejection, session-token mismatch,
successful creation and overposting.

Workspace responses use Cache-Control: no-store.

These controls protect the workspace creation
endpoint. They do not establish full tenant
isolation for future workspace-scoped resources.

## Workspace listing security tests - Task 25.02.09

The existing HTTP integration suite is extended with
14 additional PostgreSQL-backed tests.

### Dynamic authorization

The tests verify that listing authorization reflects
current membership and workspace state during an existing
authenticated session.

Covered changes include membership revocation, restoration,
new membership grants, role changes and workspace disabling.

### Tenant isolation

Parallel authenticated requests use independent clients.

Returned items, totalItems and totalPages must remain
scoped to the authenticated user.

Workspace creator identity does not replace the active
membership requirement.

### Pagination boundaries

The additional tests cover minimum and maximum page sizes,
maximum valid page numbers and offset overflow boundaries.

### Security limitations

The tests cover the workspace listing endpoint only.

They do not establish global session revocation guarantees
or resource-level tenant isolation for other business modules.

Direct database mutations are restricted to isolated
test fixtures and do not represent public membership
management operations.

Execution results are recorded in WORKSPACE_IMPLEMENTATION.md.

## Workspace Context Security — Task 25.03

Status: Backend context security implemented.
Frontend context integration locally verified.

Resource-level tenant isolation and complete
selected-workspace route protection remain
outside the completed integration scope.

### Trust Boundary

The backend is the authoritative source
of workspace context.

Client-side state, route parameters,
request bodies and browser storage must
never independently grant workspace access.

### Authentication

Workspace context endpoints require
a valid authentication session.

The server validates:

- Authentication cookie validity.
- Server-issued session identifier.
- Session ownership.
- Session expiration.
- Session revocation.
- Context retirement.

A new server-side session identifier
is generated after successful login.

### Authentication Session Lifecycle

Successful authentication creates a
server-side authentication session and
an initial empty workspace context.

The protected authentication ticket contains
the socialflow:session_id claim.

Logout revokes the corresponding session
and retires its workspace context.

Independent authentication sessions remain
isolated.

Sliding expiration coordinates authentication
session and workspace context expiration.

Session renewal cannot reactivate expired
or revoked sessions.

ASP.NET Core Identity security-stamp
validation remains enabled.

The session claim is preserved when
Identity refreshes the principal.

Legacy authentication tickets without
a valid session claim require reauthentication.

The existing eight-hour sliding cookie
policy is retained.

### Workspace Authorization

Workspace selection requires:

- An authenticated user.
- A valid active session.
- An existing workspace.
- An enabled workspace.
- An active membership.
- A recognized membership role.

Unavailable and unauthorized workspaces
produce the same HTTP 404 response.

Workspace existence must not be disclosed
through authorization failure responses.

### CSRF Protection

PUT and DELETE use the existing ASP.NET Core
antiforgery validation mechanism.

Required header:

X-CSRF-TOKEN

The frontend obtains a fresh CSRF token
before each context mutation.

GET does not perform a user-requested
workspace selection mutation.

### Session Isolation

Workspace context is scoped to SessionId,
not UserId alone.

Separate authentication sessions belonging
to the same user may select different workspaces.

Browser tabs sharing a session share
the persisted server context.

Logging out of one session does not
revoke unrelated authentication sessions.

### Optimistic Concurrency

Context mutations require:

X-Workspace-Context-Version

The backend validates the expected version
against the persisted context version.

Stale versions return HTTP 409.

Successful state-changing mutations
increment the context version exactly once.

Successful current-version no-op operations
preserve the version.

Version overflow must fail closed.

The context version must never wrap
or reset within the authentication session.

### Workspace Context Transaction Security

Workspace context operations validate
session ownership, expiration, revocation
and context retirement.

Membership and workspace rows are locked
during selection transactions to coordinate
authorization with persistence.

Conditional updates enforce the expected
context version and supported maximum version.

Session revocation acquires the same
session lock used by context operations.

Context persistence services receive
session identifiers from trusted server-side
authentication infrastructure.

### Membership Revocation

A workspace with invalid membership
must not be returned as an active workspace.

The current context read operation can
return a null activeWorkspace while
preserving the stored context version.

A context read does not necessarily clear
the stored workspace identifier.

Selection of an unavailable workspace
is rejected.

Future resource operations must independently
validate current workspace membership.

### Frontend Context Security

The Workspace Context Provider consumes
validated server responses.

The frontend does not treat browser storage
as authorization evidence.

Workspace selection is not persisted
in localStorage.

Context mutations include the expected
context version and fresh CSRF token.

Invalid identifiers and invalid versions
are rejected before mutation requests.

Response validation prevents malformed
context data from becoming authoritative
frontend state.

### Frontend Request Lifecycle

Obsolete requests are cancelled when
their associated lifecycle ends.

Previous-session responses must not
replace the current session context.

The frontend uses mutation guards
to prevent overlapping selection operations.

Client-side mutation guards improve
consistency and usability.

They do not replace backend concurrency
or authorization enforcement.

### Conflict Recovery

HTTP 409 indicates stale context state.

The frontend must refresh authoritative
context and require a new explicit mutation.

Automatic replay of the original stale
mutation is prohibited.

A failed or cancelled network response
does not prove that the server mutation
was not committed.

Uncertain mutation outcomes require
authoritative context reconciliation.

### Navigation Security

Workspace cards navigate to Dashboard
only after successful selection.

The workspace listing Dashboard action
depends on the available active context.

These frontend controls do not establish
a security boundary.

Complete server-side selected-workspace
route protection remains pending.

### Workspace Switcher Security

The switcher retrieves accessible workspaces
through the existing authenticated listing API.

The frontend does not grant access based
on a workspace appearing in a previously
loaded list.

The backend revalidates membership
during context mutations.

Displaying a membership role does not
grant the corresponding permissions.

### Workspace Resource Authorization

Each workspace-scoped resource operation
must identify its intended workspace
and validate current permissions.

A context switch must not silently
redirect a pending resource mutation
to a different workspace.

Resource-level IDOR and BOLA prevention
requires authorization at the relevant
backend resource boundary.

router.refresh() is not a tenant isolation
or security mechanism.

### Caching and Logging

Workspace context responses use
Cache-Control: no-store.

Authentication cookies, CSRF tokens
and sensitive session identifiers must
not be exposed in application logs.

Internal exceptions and database diagnostics
must not be exposed to clients.

### Security Verification

Backend verification:

- Workspace context HTTP tests: 13/13 passed.
- Session lifecycle verification: Passed.
- Backend regression: Passed.

Frontend verification:

- Context API tests: 19/19 passed.
- New authentication session: Passed.
- Stale context version handling: Passed.
- Failed selection navigation: Passed.
- Account change isolation: Passed.
- No localStorage persistence: Passed.
- Authoritative context restoration: Passed.

Results are developer-reported.

Complete individual security test logs
and independent CI verification are
not available.

### Remaining Security Boundaries

The completed context implementation
does not establish production-wide
tenant isolation.

Remaining work includes:

- Selected-workspace server-side route guards.
- Workspace onboarding integration.
- Workspace-specific client state invalidation.
- Resource-level authorization.
- Additional targeted lifecycle race verification.

Advanced membership management and custom
permission systems remain outside the
approved MVP scope.

Production security approval is not claimed.

## Workspace Tenant Isolation and Concurrency — Tasks 25.03.14–25.03.15

### Authorization Boundary

Workspace access is enforced by backend authentication and active membership validation.

The authenticated user and session identifiers are derived from trusted server-side claims.

Client-provided workspace identifiers are treated as untrusted resource references.

### Object-Level Authorization

Workspace listing is restricted to active memberships belonging to the authenticated user.

Workspace selection requires an existing, enabled workspace and a valid, non-revoked membership.

Foreign and nonexistent workspace identifiers return HTTP 404.

Rejected selection requests must not modify the active workspace or context version.

### Session Isolation

Workspace context belongs to an authenticated session.

Separate sessions must not inherit each other's active workspace selections.

Frontend asynchronous navigation is guarded against session changes and component disposal.

### Concurrency

Context mutations require the expected context version.

Stale mutations return HTTP 409.

Failed or uncertain mutations are reconciled through an authoritative GET request.

Mutations are not automatically replayed.

### Client State Isolation

The protected application subtree is keyed by the verified workspace identifier.

Confirmed workspace changes and unavailable context states remove previously mounted workspace state.

Temporary verification states hide and disable interaction with retained content.

These client-side controls are defense-in-depth mechanisms and do not replace backend authorization.

### Future Resource Requirements

Every workspace-owned resource endpoint must enforce workspace membership, resource ownership and operation-specific authorization.

Resource queries must be scoped to the authorized workspace.

Resource-specific requests and caches must be invalidated or isolated when workspace context changes.

## Workspace Settings Authorization — Task 25.04.01

Read access is restricted to authenticated users with
an active Owner, Admin or Member membership in the
session's active workspace.

Update access is restricted to the workspace Owner.

The backend validates:

- Authenticated user and session identifiers.
- Session existence, revocation and expiration.
- Session-bound workspace context.
- Context retirement and expiration.
- Route and workspace header consistency.
- Active workspace status.
- Active workspace membership.
- Operation-specific workspace role.
- Workspace revision for updates.
- Antiforgery validation for PATCH requests.

Caller-provided user identities, roles and other
unexpected JSON properties are not accepted.

Unknown roles, revoked memberships, disabled workspaces
and unauthorized resource targets fail closed.

The existing database lock ordering is retained.
Authorization and updates occur within the same
database transaction.

Frontend authorization controls are not security
boundaries.

These controls apply to workspace settings only and
do not establish authorization for future media, posts
or publishing resources.

## Workspace Settings UI Security

Workspace settings are scoped to the active authenticated
workspace context.

The frontend exposes editing controls only to owners.
Backend authorization remains the authoritative security
boundary.

Settings mutations require CSRF protection, a matching
workspace identifier, and a valid If-Match revision.

Stale or unconfirmed mutations require explicit reload.
The frontend does not automatically retry mutations.

Workspace settings changes do not increment the workspace
selection context version.

## Workspace Settings — Final Review Security Clarification

Backend authorization, session and membership checks, CSRF, tenant scope and optimistic concurrency remain authoritative. No security policy is weakened for browser testing.

A background context refresh may temporarily retain previously verified client data; failure clears that context. This does not grant server permissions. Superseded requests must not overwrite newer context state. Aborting a browser request cannot guarantee rollback of a committed mutation.

Admin and Member browser tests simulate role responses to verify presentation behavior only. Actual authorization is covered separately by backend integration tests. Settings E2E account reuse reduces registration traffic without disabling rate limiting. Other E2E fixtures may still hit registration limits.

Client validation is advisory, including browser IANA time-zone support. Future business-resource APIs require their own tenant authorization and tests. Production hardening and independent security certification are outside this milestone.
