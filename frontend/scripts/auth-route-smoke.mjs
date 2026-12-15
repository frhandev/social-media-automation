// Local end-to-end HTTP checks. Run against the actual Next.js + ASP.NET Core stack.
// A disposable test account is optional for guest-only checks; no secret is logged.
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
    if (deleted) jar.delete(name);
    else jar.set(name, value);
  }
}
async function call(path, { useJar = false, fake = false, ...options } = {}) {
  const headers = new Headers(options.headers);
  if (fake)
    headers.set(
      "Cookie",
      "socialflow-dev=invalid-ticket; __Host-socialflow=invalid-ticket",
    );
  else if (useJar && jar.size)
    headers.set("Cookie", Array.from(jar, ([k, v]) => `${k}=${v}`).join("; "));
  const response = await fetch(new URL(path, origin), {
    ...options,
    headers,
    redirect: "manual",
    cache: "no-store",
    signal: AbortSignal.timeout(60_000),
  });
  if (useJar) saveCookies(response);
  return response;
}
function ok(label) {
  passed++;
  console.log(`PASS ${label}`);
}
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
    // Next.js may emit a redirect in a streamed server-component response.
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
async function getCsrf() {
  const response = await call("/api/v1/auth/csrf", { useJar: true });
  assert.equal(response.status, 200, "CSRF request failed");
  const data = await response.json();
  // Match the existing /auth/csrf DTO.
  assert.ok(
    typeof data.csrfToken === "string" && data.csrfToken.length > 0,
    "CSRF token missing",
  );
  return data.csrfToken;
}
async function me(expected) {
  const response = await call("/api/v1/auth/me", { useJar: true });
  assert.equal(response.status, expected, "Unexpected current-user status");
  if (expected === 200) {
    const data = await response.json();
    assert.ok(
      typeof data.id === "string" && typeof data.emailConfirmed === "boolean",
      "Invalid current-user DTO",
    );
  } else await response.text();
  ok(`/auth/me -> ${expected}`);
}
async function main() {
  for (const path of publicPaths) await expectPage(path);
  const statusResponse = await call("/api/v1/workspaces/status", {
    useJar: true,
  });

  assert.equal(statusResponse.status, 200);

  const workspaceStatus = await statusResponse.json();

  assert.equal(typeof workspaceStatus.hasWorkspace, "boolean");

  await expectPage(creationPath, true);

  for (const path of protectedPaths) {
    if (workspaceStatus.hasWorkspace) {
      await expectPage(path, true);
    } else {
      await expectRedirect(path, creationPath, { useJar: true });
    }
  }
  await expectRedirect(
    "/dashboard?next=https%3A%2F%2Fexample.invalid",
    "/login",
  );
  await expectRedirect("/dashboard", "/login", { fake: true });
  const email = process.env.SOCIALFLOW_SMOKE_EMAIL;
  const password = process.env.SOCIALFLOW_SMOKE_PASSWORD;
  if (Boolean(email) !== Boolean(password))
    throw new Error("Supply both disposable credential variables or neither.");
  if (!email || !password) {
    console.log(
      `Guest-only smoke: ${passed} checks passed. Authenticated checks NOT RUN (disposable credentials required).`,
    );
    return;
  }
  await me(401);
  const token = await getCsrf();
  const login = await call("/api/v1/auth/login", {
    useJar: true,
    method: "POST",
    headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": token },
    body: JSON.stringify({ email, password }),
  });
  assert.equal(login.status, 200, "Disposable account login failed");
  await login.text();
  ok("Login -> 200");
  await me(200);
  for (const path of protectedPaths) await expectPage(path, true);
  const logoutToken = await getCsrf();
  const logout = await call("/api/v1/auth/logout", {
    useJar: true,
    method: "POST",
    headers: { "X-CSRF-TOKEN": logoutToken },
  });
  assert.equal(logout.status, 204, "Logout did not return 204");
  ok("Logout -> 204");
  await me(401);
  for (const path of protectedPaths)
    await expectRedirect(path, "/login", { useJar: true });
  console.log(`Full HTTP smoke: ${passed} checks passed.`);
  await expectRedirect(creationPath, "/login");

  await expectRedirect(creationPath, "/login", { useJar: true });
}
main().catch((error) => {
  console.error(
    "Smoke check failed:",
    error instanceof Error ? error.message : "Unknown error",
  );
  process.exitCode = 1;
});
