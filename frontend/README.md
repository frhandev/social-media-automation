# SocialFlow AI — Frontend

<!-- task-25.02.07 -->
## Workspace listing - Task 25.02.08

The protected `/workspaces` route uses `getWorkspaces` with server-side pagination. Default page: 1; default size: 20. Available sizes: 6, 12, 20, 50, 100. Changing size resets the page. Preview fixtures are removed. Requests support cancellation, stale-result suppression, a 15-second timeout and explicit retry. HTTP 401 offers session revalidation.

Verification commands (from frontend):

    npm run test:workspace-listing-ui
    npm run test:workspace-unit
    npm run lint
    npx tsc --noEmit
    npm run build

Desktop and mobile navigation expose Workspaces. The listing offers Dashboard and Create workspace links. Loading uses responsive skeletons; empty states distinguish no memberships, unavailable pages and empty in-range pages. Recovery is explicit. Creation has safe back-to-listing links. Workspace selection and switching remain pending.
<!-- /task-25.02.07 -->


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
npm run build
```

The combined workspace logic command runs `test:workspaces`, `test:workspace-forms`, `test:workspace-onboarding` and `test:workspace-listing-ui`. For a local production frontend build, run `npm run start` after `npm run build`.

### Live browser tests

Run against the local stack at `http://localhost:3000` with an isolated, disposable database and local Mailpit. The E2E suite creates a new account and one real workspace during a full run; test data is not automatically deleted. Mocked failure cases still use real authentication.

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

## Workspace listing E2E - Task 25.02.11

The dedicated listing suite is located at:

    tests/e2e/workspace-listing.spec.mjs

Start the local frontend, backend, PostgreSQL and
required local development services.

Use a disposable database only.

PowerShell:

    $env:SOCIALFLOW_E2E_ALLOW_WRITE = "1"
    try {
        npm exec -- playwright test tests/e2e/workspace-listing.spec.mjs
    }
    finally {
        Remove-Item Env:SOCIALFLOW_E2E_ALLOW_WRITE -ErrorAction SilentlyContinue
    }

The listing suite expects 12 tests.

The complete workspace E2E suite expects 19 tests,
including the seven existing creation tests.

The new suite creates three accounts and eight
workspaces. Test data is not automatically removed.

Existing Playwright configuration is unchanged.
