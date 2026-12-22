# SocialFlow AI — Frontend

## Media Library — Task 26

The protected /media page consumes the actual Media API.

Run:

- npm run test:media
- npm run test:auth-session
- npm run test:workspace-unit
- npm run lint
- npx tsc --noEmit
- npm run build

The media browser regression is
tests/e2e/media-library.spec.mjs.

Run E2E tests only with a disposable local database
and SOCIALFLOW_E2E_ALLOW_WRITE=1.

The existing Next.js proxy and protected media-content
route are reused.

Workspace selection and switching are implemented.

See [Media Implementation](../docs/MEDIA_IMPLEMENTATION.md).

## Workspace listing — current through Task 25.02.13

The protected `/workspaces` route requires a session, not an existing membership. It uses `getWorkspaces` and server-side pagination, with default page 1 and size 20; available UI sizes are 6, 12, 20, 50 and 100. Changing size resets the page to 1. Preview fixtures were removed in 25.02.07. Requests support cancellation, latest-result selection, session-reference checks, a 15-second timeout and explicit retry. HTTP 401 offers session revalidation. These safeguards apply to observed session changes, not unobserved cookie changes.

Desktop and mobile navigation expose Workspaces. The listing offers Dashboard and Create workspace links. Responsive skeletons and separate empty/recovery states cover no memberships, unavailable pages and empty in-range pages. Creation offers safe back-to-listing links. Workspace selection and switching were subsequently implemented. See [Frontend Flow](../docs/FRONTEND_FLOW.md).

Next.js App Router application using React, TypeScript, Tailwind CSS v4 and source-based shadcn/ui components. The current dependency baseline is Next.js 16.5.1 and React 19.2.8.

## Local setup

Install Node.js 22 or 24 LTS and npm. Configure and run the ASP.NET Core API, PostgreSQL and local Mailpit according to [Backend Setup](../docs/BACKEND_SETUP.md).

From `frontend`:

```powershell
npm ci
```

On a fresh setup only, copy `.env.example` to `.env.local` and set:

```dotenv
BACKEND_ORIGIN=http://127.0.0.1:5233
```

Do not overwrite an existing local configuration or commit credentials.

```powershell
npm run dev
```

Open <http://localhost:3000>. The same-origin `/api/v1/*` rewrite forwards browser requests to the configured API. Server-side session and workspace checks use the validated backend origin and forward selected Identity cookies.

## Routes and data

- Public: `/`, `/login`, `/register`, `/forgot-password`, `/reset-password`, `/confirm-email`, `/resend-confirmation`, `/session-unavailable`.
- Authenticated listing: `/workspaces`, outside the main application layout.
- Authenticated creation: `/workspaces/new`, outside the main application layout.
- Protected application: `/dashboard`, `/media`, `/posts`, `/posts/new`, `/posts/[id]`, `/calendar`, `/social-accounts`, `/publishing`, `/analytics`, `/settings`.

The main layout requires a verified session and an active workspace membership. A verified user with no active membership is redirected to `/workspaces/new`. Failed verification redirects to `/session-unavailable`. After creation, fresh navigation to Dashboard rechecks membership. Workspace listing is integrated. Selection, active tenant authorization and real business-module data remain pending. See [Frontend Flow](../docs/FRONTEND_FLOW.md).

## Automated tests

From `frontend`, with no backend required for logic/API tests:

```powershell
npm run test:auth
npm run test:auth-forms
npm run test:auth-recovery
npm run test:auth-session
npm run test:auth-routes
npm run test:workspace-unit
npm run lint
npx tsc --noEmit
npm run build
```

The combined workspace logic command runs `test:workspaces`, `test:workspace-forms`, `test:workspace-onboarding` and `test:workspace-listing-ui`. The latter includes 16 presentation and 30 request/session lifecycle tests (46 of the 144 workspace frontend tests). Task 25.02.12 recorded 144/144 passing; the separate authentication regression also passed (current exact count not supplied). For a local production frontend build, run `npm run start` after `npm run build`.

### Live browser tests

Run against the local stack at `http://localhost:3000` with an isolated, disposable database and local Mailpit. The complete E2E suite creates four disposable accounts and nine real workspaces (creation suite: one account/one workspace; listing suite: three accounts/eight workspaces). Test data is not automatically deleted. Controlled network cases still use real authentication; recovery requests reach the real backend. Do not run against production or a shared database.

```powershell
npx playwright install chromium
$env:SOCIALFLOW_E2E_ALLOW_WRITE = "1"
try {
    npm run test:workspace-e2e
    if ($LASTEXITCODE -ne 0) { throw "Workspace browser tests failed" }
} finally {
    Remove-Item Env:SOCIALFLOW_E2E_ALLOW_WRITE -ErrorAction SilentlyContinue
}
```

Playwright uses one worker, Chromium, no automatic retries and no trace/video/screenshot artifacts. Results are stored under the ignored `build/` directory.

### Listing-only E2E (optional)

The complete command above includes the seven creation and twelve listing cases. To run only the listing suite from `frontend` with the same disposable local stack:

```powershell
$env:SOCIALFLOW_E2E_ALLOW_WRITE = "1"
try {
    npm exec -- playwright test tests/e2e/workspace-listing.spec.mjs
    if ($LASTEXITCODE -ne 0) { throw "Listing browser tests failed" }
} finally {
    Remove-Item Env:SOCIALFLOW_E2E_ALLOW_WRITE -ErrorAction SilentlyContinue
}
```

Task 25.02.11 reported 12/12 listing and 19/19 combined E2E passing; Task 25.02.12 reconfirmed 19/19 combined. Seven listing cases exercise real integrations and five use controlled network conditions. Cross-tab logout explicitly exercises focus revalidation, not independent BroadcastChannel notification delivery.

### Live HTTP smoke tests

```powershell
Remove-Item Env:SOCIALFLOW_SMOKE_EMAIL -ErrorAction SilentlyContinue
Remove-Item Env:SOCIALFLOW_SMOKE_PASSWORD -ErrorAction SilentlyContinue
npm run test:auth-smoke
```

Guest mode expects 22 checks. The authenticated sequence expects 51 checks for each account type (one with and one without active membership). Follow [Backend Setup](../docs/BACKEND_SETUP.md) to set disposable credentials interactively. HTTP smoke does not execute React; the Playwright suite is separate.

## Dependency checks

```powershell
npm audit
npm audit --omit=dev
```

Review changes to both `package.json` and `package-lock.json`. Do not blindly use `npm audit fix --force`. The shadcn CLI is a development dependency; generated UI components remain in source control.

See [Workspace Implementation](../docs/WORKSPACE_IMPLEMENTATION.md) for the latest reported test counts, audit results, limitations and reviewed commits.
