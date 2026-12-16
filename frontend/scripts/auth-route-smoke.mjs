// Local end-to-end HTTP checks against Next.js + ASP.NET Core.
// Supports anonymous users and authenticated workspace onboarding.
// A disposable test account is optional.
// No credentials or authentication cookies are logged.

import assert from "node:assert/strict";

const origin = new URL(
  process.env.SOCIALFLOW_SMOKE_ORIGIN ?? "http://localhost:3000",
);

if (
  origin.protocol !== "http:" ||
  !["localhost", "127.0.0.1"].includes(origin.hostname) ||
  origin.username ||
  origin.password ||
  origin.pathname !== "/" ||
  origin.search ||
  origin.hash
) {
  throw new Error("Smoke checks require a local HTTP origin only.");
}

// Application routes requiring authentication and workspace membership.

const protectedPaths = [
  "/dashboard",
  "/media",
  "/posts",
  "/posts/new",
  "/posts/p1",
  "/calendar",
  "/social-accounts",
  "/publishing",
  "/analytics",
  "/settings",
];

// Requires authentication but not an existing workspace.

const creationPath = "/workspaces/new";

const publicPaths = [
  "/",
  "/login",
  "/register",
  "/forgot-password",
  "/reset-password",
  "/confirm-email",
  "/resend-confirmation",
  "/session-unavailable",
];

const jar = new Map();

let passed = 0;

// --------------------------------------------------
// Cookie management
// --------------------------------------------------

function saveCookies(response) {
  for (const header of response.headers.getSetCookie()) {
    const [pair, ...attributes] = header.split(";");

    const eq = pair.indexOf("=");

    if (eq < 1) continue;

    const name = pair.slice(0, eq).trim();

    const value = pair.slice(eq + 1).trim();

    const maxAge = attributes.find((a) => /^\s*max-age=/i.test(a));

    const expires = attributes.find((a) => /^\s*expires=/i.test(a));

    const deleted =
      !value ||
      (maxAge
        ? Number(maxAge.split("=")[1]) <= 0
        : expires &&
          Date.parse(expires.slice(expires.indexOf("=") + 1)) <= Date.now());

    if (deleted) {
      jar.delete(name);
    } else {
      jar.set(name, value);
    }
  }
}

// --------------------------------------------------
// HTTP client
// --------------------------------------------------

async function call(path, { useJar = false, fake = false, ...options } = {}) {
  const headers = new Headers(options.headers);

  if (fake) {
    headers.set(
      "Cookie",
      "socialflow-dev=invalid-ticket; __Host-socialflow=invalid-ticket",
    );
  } else if (useJar && jar.size) {
    headers.set(
      "Cookie",
      Array.from(jar, ([key, value]) => `${key}=${value}`).join("; "),
    );
  }

  const response = await fetch(new URL(path, origin), {
    ...options,
    headers,
    redirect: "manual",
    cache: "no-store",
    signal: AbortSignal.timeout(60_000),
  });

  if (useJar) {
    saveCookies(response);
  }

  return response;
}

// --------------------------------------------------
// Test reporting
// --------------------------------------------------

function ok(label) {
  passed++;

  console.log(`PASS ${label}`);
}

// --------------------------------------------------
// Redirect verification
// --------------------------------------------------

async function expectRedirect(path, destination, options = {}) {
  const response = await call(path, options);

  if ([301, 302, 303, 307, 308].includes(response.status)) {
    const location = response.headers.get("location");

    assert.ok(location, `${path}: redirect location missing`);

    const target = new URL(location, origin);

    assert.ok(
      target.origin === origin.origin &&
        target.pathname === destination &&
        !target.search &&
        !target.hash,
      `${path}: unexpected redirect destination`,
    );

    await response.text();
  } else {
    // Next.js may emit redirects inside streamed
    // Server Component responses.

    const body = await response.text();

    assert.ok(
      response.status === 200 &&
        (body.includes(`NEXT_REDIRECT;replace;${destination};307;`) ||
          body.includes(`NEXT_REDIRECT;push;${destination};307;`)),
      `${path}: expected redirect to ${destination}; got HTTP ${response.status}`,
    );
  }

  ok(`${path} -> ${destination}`);
}

// --------------------------------------------------
// Page accessibility verification
// --------------------------------------------------

async function expectPage(path, useJar = false) {
  const response = await call(path, { useJar });

  assert.equal(response.status, 200, `${path}: expected HTTP 200`);

  const body = await response.text();

  assert.ok(
    !body.includes("NEXT_REDIRECT;"),
    `${path}: unexpected streamed redirect`,
  );

  ok(`${path} accessible`);
}

// --------------------------------------------------
// CSRF token
// --------------------------------------------------

async function getCsrf() {
  const response = await call("/api/v1/auth/csrf", { useJar: true });

  assert.equal(response.status, 200, "CSRF request failed");

  const data = await response.json();

  assert.ok(
    typeof data.csrfToken === "string" && data.csrfToken.length > 0,
    "CSRF token missing",
  );

  return data.csrfToken;
}

// --------------------------------------------------
// Current user verification
// --------------------------------------------------

async function me(expected) {
  const response = await call("/api/v1/auth/me", { useJar: true });

  assert.equal(response.status, expected, "Unexpected current-user status");

  if (expected === 200) {
    const data = await response.json();

    assert.ok(
      typeof data.id === "string" && typeof data.emailConfirmed === "boolean",
      "Invalid current-user DTO",
    );
  } else {
    await response.text();
  }

  ok(`/auth/me -> ${expected}`);
}

// --------------------------------------------------
// Main smoke test
// --------------------------------------------------

async function main() {
  console.log("\n=== PUBLIC PAGE CHECKS ===\n");

  // 01 — Public pages.

  for (const path of publicPaths) {
    await expectPage(path);
  }

  console.log("\n=== ANONYMOUS ACCESS CHECKS ===\n");

  // 02 — Anonymous access to protected application routes.

  for (const path of protectedPaths) {
    await expectRedirect(path, "/login");
  }

  // Workspace creation also requires authentication.

  await expectRedirect(creationPath, "/login");

  // Open redirect protection.

  await expectRedirect(
    "/dashboard?next=https%3A%2F%2Fexample.invalid",
    "/login",
  );

  // Fake authentication cookie.

  await expectRedirect("/dashboard", "/login", { fake: true });

  // Workspace status must reject anonymous requests.

  const anonymousStatus = await call("/api/v1/workspaces/status");

  assert.equal(
    anonymousStatus.status,
    401,
    "Anonymous workspace status must return 401",
  );

  await anonymousStatus.text();

  ok("Anonymous workspace status -> 401");

  // 03 — Optional disposable test credentials.

  const email = process.env.SOCIALFLOW_SMOKE_EMAIL;

  const password = process.env.SOCIALFLOW_SMOKE_PASSWORD;

  if (Boolean(email) !== Boolean(password)) {
    throw new Error("Supply both disposable credential variables or neither.");
  }

  if (!email || !password) {
    console.log(`\nGuest-only smoke: ${passed} checks passed.`);

    console.log("Authenticated checks NOT RUN.");

    return;
  }

  console.log("\n=== AUTHENTICATION CHECKS ===\n");

  // 04 — Verify session before login.

  await me(401);

  // Obtain anonymous CSRF token.

  const token = await getCsrf();

  // Authenticate the disposable test account.

  const login = await call("/api/v1/auth/login", {
    useJar: true,
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "X-CSRF-TOKEN": token,
    },
    body: JSON.stringify({
      email,
      password,
    }),
  });

  assert.equal(login.status, 200, "Disposable account login failed");

  await login.text();

  ok("Login -> 200");

  // Verify authenticated session.

  await me(200);

  console.log("\n=== WORKSPACE STATUS CHECKS ===\n");

  // 05 — Workspace status AFTER authentication.

  const statusResponse = await call("/api/v1/workspaces/status", {
    useJar: true,
  });

  assert.equal(
    statusResponse.status,
    200,
    "Authenticated workspace status must return 200",
  );

  const workspaceStatus = await statusResponse.json();

  assert.equal(
    typeof workspaceStatus.hasWorkspace,
    "boolean",
    "Invalid workspace status DTO",
  );

  ok(`Workspace status -> ${workspaceStatus.hasWorkspace}`);

  console.log("\n=== ONBOARDING CHECKS ===\n");

  // 06 — Creation route is accessible to authenticated users.

  await expectPage(creationPath, true);

  if (workspaceStatus.hasWorkspace) {
    console.log("Testing existing workspace account.");
  } else {
    console.log("Testing new account without an active workspace.");
  }

  // Application access depends on active membership.

  for (const path of protectedPaths) {
    if (workspaceStatus.hasWorkspace) {
      await expectPage(path, true);
    } else {
      await expectRedirect(path, creationPath, { useJar: true });
    }
  }

  console.log("\n=== LOGOUT CHECKS ===\n");

  // 07 — Obtain authenticated CSRF token.

  const logoutToken = await getCsrf();

  // Log out.

  const logout = await call("/api/v1/auth/logout", {
    useJar: true,
    method: "POST",
    headers: {
      "X-CSRF-TOKEN": logoutToken,
    },
  });

  assert.equal(logout.status, 204, "Logout did not return 204");

  ok("Logout -> 204");

  // Verify that the session is no longer authenticated.

  await me(401);

  // 08 — Workspace status after logout.

  const loggedOutStatus = await call("/api/v1/workspaces/status", {
    useJar: true,
  });

  assert.equal(
    loggedOutStatus.status,
    401,
    "Workspace status after logout must return 401",
  );

  await loggedOutStatus.text();

  ok("Workspace status after logout -> 401");

  // All application routes must reject access after logout.

  for (const path of protectedPaths) {
    await expectRedirect(path, "/login", { useJar: true });
  }

  await expectRedirect(creationPath, "/login", { useJar: true });

  console.log(`\nFull HTTP smoke: ${passed} checks passed.`);
}

// --------------------------------------------------
// Execute
// --------------------------------------------------

main().catch((error) => {
  console.error(
    "Smoke check failed:",
    error instanceof Error ? error.message : "Unknown error",
  );

  process.exitCode = 1;
});
