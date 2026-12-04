#!/usr/bin/env python3
"""Prepare #24.15 documentation; all source verification precedes writes."""
import argparse
from pathlib import Path

BASE = '<!-- task-24.14-final-verification -->'
MARKER = '<!-- task-24.15-login-register-forms -->'
OLD = '**Status:** Task #24.14 (Frontend Auth API Service) passed final static review within scope at `2e4db94ccb4455329e328a171898071147099c62`. Developer-reported project-local verification on 2026-12-04: 36/36 frontend auth tests, 82/82 backend regression tests, lint, TypeScript and Next.js production build succeeded. A supplied browser-console capture shows all six expected status codes through the same-origin proxy. Independent CI is not confirmed. Real forms, AuthContext and server-side route protection remain planned for #24.15–#24.18.'
NEW = '**Status:** Task #24.15 (Login & Register Forms Integration) is prepared against the approved #24.14 documentation baseline `738b818fd292cc9e53e8bf40eb462dca8457d018`. The supplied isolated TypeScript helper suite passed 37/37 cases. Project-local execution, React browser/form testing, regression, build and final review are pending. Recovery/confirmation forms, AuthContext and server-side route protection remain #24.16–#24.18.'
API = '''### 4.0.8 Login and registration forms (#24.15)

The existing client components call `login()` and `register()` from the reviewed `auth.ts` service. The visual layout, input components, password visibility controls and primary button style are retained. Forms validate locally before any mutation. Trim the email and full name only; do not trim passwords. Login validates a nonblank password with maximum 128 characters without enforcing registration complexity. Registration enforces full name 1–120 characters, email up to 254 characters, password 12–128 UTF-16 code units and ASCII uppercase/lowercase/digit plus a non-alphanumeric character under Identity’s ASCII classification (outside A–Z, a–z and 0–9), and exact password confirmation. The UI uses the existing dotted-domain email pattern as an additional UX constraint; backend Identity remains authoritative. Only contractual request fields are sent, never `confirmPassword`.

| Form | Successful response | UI result |
| --- | --- | --- |
| Login | 200 UserResponse | Clear form state, replace route with fixed `/dashboard`, show fallback Continue link until navigation |
| Register | 201 UserResponse | Clear form state, show account-created notice and link to `/login`; no automatic login and no claim of guaranteed email delivery |

For failures, map HTTP status and stable codes to safe messages and map recognized field keys case-insensitively; do not render arbitrary server diagnostic messages. For 429, use the supplied Retry-After seconds (including zero), or a local 30-second fallback if absent/invalid. The countdown is computed from an absolute deadline. This is a UX guard, not server-side enforcement. No automatic mutation retry occurs. 503/network failures allow explicit retry. Duplicate submission is blocked synchronously for the mounted form; completion is terminal, and unmount aborts pending work. Cancellation after dispatch does not prove the server did not commit. The existing demo links remain available until route protection is implemented; visiting the dashboard is not evidence of authentication.

Verification: 37 isolated helper tests passed using Node 22.16.0 and TypeScript 5.8.3. These test validation, error mapping, deadline calculation and submission-gate behavior, not mounted React components. Project-local tests, actual UI smoke test and final static review remain pending.
'''
SECURITY = '''### Login and registration form security (#24.15)

- The forms use the existing same-origin API service, fresh CSRF per mutation, no persistent credential/token storage and no automatic POST retry. No new authentication mechanism is introduced. Server validation and authorization remain authoritative.
- Validate against current DTO limits and registration Identity policy; confirmation is local only. Keep login validation separate from registration password complexity. Do not log passwords or full request bodies.
- Use fixed login navigation to `/dashboard` after a validated 200 response. Registration 201 does not authenticate; show a notice without promising email delivery. The existing unconfirmed-account policy is unchanged. The dashboard is still a demo route and no protection is claimed.
- Error mapping uses fixed UI messages, recognized field names, actual HTTP status and stable codes. The existing explicit duplicate-email response is an account-enumeration residual risk. No raw ProblemDetails diagnostic messages are displayed by these forms.
- The per-mounted-form synchronous gate prevents duplicate dispatch before React renders a disabled button. Disable inputs during pending work, clear password state after success, abort pending work on unmount and ignore stale completions. Aborting is not transactional rollback. Overlapping forms, tabs and initial concurrent CSRF calls remain outside this guard.
- A 429 cooldown honors the API service's parsed Retry-After or uses a 30-second fallback; it is not persistent across navigation/reload and is not a security boundary. Backend quotas remain authoritative. 503 may be retried explicitly; do not silently repeat credential submissions.
- The 37 passing isolated helper tests do not establish browser accessibility, real React lifecycle behavior, cookie-session protection, full form integration or CI. Validate these at the appropriate local and subsequent milestones.
'''
SETUP = '''### 15.2 Login and registration form tests (#24.15)

The existing Next.js pages use the existing AuthLayout, LoginForm, RegisterForm and PasswordInput. No new dependency or backend migration is required. Add the `test:auth-forms` npm script and compile the pure helpers with `tsconfig.auth-form-tests.json` into the ignored `build/auth-form-tests` directory.

```powershell
npm run test:auth
npm run test:auth-forms
npm run lint
npx tsc --noEmit
npm run build
```

The supplied isolated helper suite compiled and passed 37/37 cases with Node 22.16.0 and TypeScript 5.8.3. Expected repository-local totals: 36 existing API tests + 37 form-helper tests = 73 frontend cases, and 82 backend integration cases (155 total automated cases). Counts are targets until developer execution is supplied. From `backend`, run `dotnet build` then `dotnet test .\\SocialFlow.Tests\\SocialFlow.Tests.csproj --no-build`.

Manual browser verification: start PostgreSQL/Mailpit, backend and Next.js; use a fresh incognito session. Verify empty/invalid fields send no auth POST; password mismatch is rejected locally; real registration returns 201 and the account-created notice; `/auth/me` before sign-in returns 401; Mailpit may capture a confirmation email but 201 is not proof of delivery. Verify duplicate registration 409, generic wrong-credential 401, successful login 200 followed by `/dashboard` and `/auth/me` 200. Use Network throttling to observe pending state and confirm one mutation for repeated clicks/Enter; exercise 429 in an isolated local session with disposable test identities, verify the countdown and no automatic retry; stop the local API to verify a safe failure and explicit retry. Confirm desktop/mobile layout and keyboard navigation. The sidebar logout, recovery forms and route protection are subsequent work; use a fresh incognito session or the existing verified logout API to reset test state. Never record passwords, tokens or cookie values.

Final repository-local results, manual screenshots/statuses and static review remain pending. No fresh dependency advisory audit or CI result is claimed.
'''

FILES = ('API_CONTRACTS.md', 'SECURITY_DESIGN.md', 'BACKEND_SETUP.md')
def replace_once(s, old, new):
    if s.count(old) != 1:
        raise ValueError(f'Expected one match for {old[:100]!r}, found {s.count(old)}')
    return s.replace(old, new, 1)
def update(name, s):
    if s.count(BASE) != 1: raise ValueError('Missing or duplicate #24.14 approval marker')
    if MARKER in s:
        if s.count(MARKER) != 1: raise ValueError('Duplicate #24.15 marker')
        return s
    if name != 'BACKEND_SETUP.md':
        s = replace_once(s, OLD, NEW + '\n\n' + OLD.replace('**Status:** ', ''))
    if name == 'API_CONTRACTS.md':
        s = replace_once(s, 'Updated through #24.14 (Frontend Auth API Service)', 'Updated through #24.15 (Login & Register Forms Integration)')
        s = replace_once(s, '### 4.1 Create workspace', API + '\n### 4.1 Create workspace')
        s = replace_once(s, 'typed API helpers available; real forms and reset/confirmation routes remain deferred', 'typed API helpers available; #24.15 adds login/register form wiring, reset/confirmation routes and remaining recovery forms are deferred')
        s = replace_once(s, 'Centralized header handling is introduced in #24.14; real form integration is planned for #24.15–#24.16.', 'Centralized header handling was introduced in #24.14; #24.15 adds login/register cooldowns and #24.16 covers recovery forms.')
    elif name == 'SECURITY_DESIGN.md':
        s = replace_once(s, '### Why not bearer JWT as the browser authentication primitive?', SECURITY + '\n### Why not bearer JWT as the browser authentication primitive?')
    else:
        s = replace_once(s, '## 16. Frontend Integration Testing', SETUP + '\n## 16. Frontend Integration Testing')
        s = replace_once(s, 'The existing frontend business modules still use\nmock data until their backend integrations are implemented.', '#24.15 supplies real login/register form integration, pending project-local verification and final review. Recovery forms, AuthContext and route protection remain planned.\n\nThe existing frontend business modules still use\nmock data until their backend integrations are implemented.')
    return s.rstrip() + '\n\n' + MARKER + '\n'

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--check', action='store_true')
    p.add_argument('--root', type=Path, default=Path.cwd())
    args = p.parse_args()
    changes = []
    try:
        for name in FILES:
            path = args.root / 'docs' / name
            old = path.read_text(encoding='utf-8')
            changes.append((path, old, update(name, old)))
    except (OSError, ValueError) as exc:
        p.exit(1, f'Preflight failed; no files modified: {exc}\n')
    for path, old, new in changes:
        print(f'{path.name}: {"ready" if old != new else "already updated"}')
    if not args.check:
        for path, old, new in changes:
            if old != new: path.write_text(new, encoding='utf-8')
    print('Preflight passed; no files written.' if args.check else 'Documentation update complete.')

if __name__ == '__main__': main()
