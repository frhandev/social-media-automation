import assert from "node:assert/strict";
import test from "node:test";
import auth from "../build/auth-tests/auth.js";
import client from "../build/auth-tests/client.js";
import errors from "../build/auth-tests/ApiError.js";
import csrf from "../build/auth-tests/csrf.js";

const { register, login, getCurrentUser, logout, forgotPassword, resetPassword, confirmEmail, resendConfirmation } = auth;
const { apiClient } = client;
const { ApiError } = errors;
const { getCsrfToken } = csrf;

const user = { id: "550e8400-e29b-41d4-a716-446655440000", fullName: "Alex Morgan", email: "alex@example.com", emailConfirmed: false };
const credentials = { email: user.email, password: "ExamplePass123!" };
const acknowledgment = { message: "If the account is eligible, instructions will be sent." };

function json(value, status = 200, headers = {}) {
  return new Response(JSON.stringify(value), { status, headers: { "Content-Type": "application/json", ...headers } });
}
function csrfResponse(token = "csrf-test-token") { return json({ csrfToken: token }); }
function noContent() { return new Response(null, { status: 204 }); }
function problem(status, code, extra = {}, headers = {}) {
  return json({ status, code, traceId: "trace-test", ...extra }, status, { "Content-Type": "application/problem+json", ...headers });
}
function mockFetch(t, ...responses) {
  const calls = [];
  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls.push({ url, options });
    assert.ok(responses.length > 0, "Unexpected extra fetch");
    const next = responses.shift();
    if (next instanceof Error) throw next;
    return next;
  });
  return calls;
}
function assertPost(calls, endpoint, body, token = "csrf-test-token") {
  assert.equal(calls.length, 2);
  assert.equal(calls[0].url, "/api/v1/auth/csrf");
  assert.equal(calls[0].options.method ?? "GET", "GET");
  assert.equal(calls[1].url, `/api/v1/auth/${endpoint}`);
  assert.equal(calls[1].options.method, "POST");
  const headers = new Headers(calls[1].options.headers);
  assert.equal(headers.get("X-CSRF-TOKEN"), token);
  for (const call of calls) {
    assert.equal(call.options.credentials, "same-origin");
    assert.equal(call.options.cache, "no-store");
    assert.equal(call.options.redirect, "error");
  }
  if (body === undefined) {
    assert.equal(calls[1].options.body, undefined);
    assert.equal(headers.has("Content-Type"), false);
  } else {
    assert.equal(headers.get("Content-Type"), "application/json");
    assert.deepEqual(JSON.parse(calls[1].options.body), body);
  }
}

test("register sends only contractual fields and returns user", async (t) => {
  const calls = mockFetch(t, csrfResponse(), json(user, 201));
  const request = { fullName: user.fullName, ...credentials };
  assert.deepEqual(await register({ ...request, confirmPassword: credentials.password }), user);
  assertPost(calls, "register", request);
});

test("login sends credentials and returns a safe user projection", async (t) => {
  const calls = mockFetch(t, csrfResponse(), json({ ...user, extra: "not part of DTO" }));
  assert.deepEqual(await login(credentials), user);
  assertPost(calls, "login", credentials);
});

test("current user uses GET without requesting CSRF", async (t) => {
  const calls = mockFetch(t, json(user));
  assert.deepEqual(await getCurrentUser(), user);
  assert.equal(calls.length, 1);
  assert.equal(calls[0].url, "/api/v1/auth/me");
  assert.equal(calls[0].options.method ?? "GET", "GET");
  assert.equal(calls[0].options.credentials, "same-origin");
  assert.equal(calls[0].options.cache, "no-store");
});

test("current user maps only HTTP 401 to null", async (t) => {
  mockFetch(t, problem(401, "UNAUTHORIZED"));
  assert.equal(await getCurrentUser(), null);
});

for (const [name, fn, path, body, response, expected] of [
  ["logout", () => logout(), "logout", undefined, noContent, undefined],
  ["forgot password", () => forgotPassword({ email: user.email }), "forgot-password", { email: user.email }, () => json(acknowledgment, 202), acknowledgment],
  ["reset password", () => resetPassword({ email: user.email, resetToken: "test-reset", newPassword: "NewPass123!" }), "reset-password", { email: user.email, resetToken: "test-reset", newPassword: "NewPass123!" }, noContent, undefined],
  ["confirm email", () => confirmEmail({ userId: user.id, confirmationToken: "test-confirm" }), "confirm-email", { userId: user.id, confirmationToken: "test-confirm" }, noContent, undefined],
  ["resend confirmation", () => resendConfirmation({ email: user.email }), "resend-confirmation", { email: user.email }, () => json(acknowledgment, 202), acknowledgment],
]) {
  test(`${name} follows the API contract`, async (t) => {
    const calls = mockFetch(t, csrfResponse(), response());
    assert.deepEqual(await fn(), expected);
    assertPost(calls, path, body);
  });
}

test("login and logout fetch independent fresh CSRF tokens", async (t) => {
  const calls = mockFetch(t, csrfResponse("anonymous"), json(user), csrfResponse("authenticated"), noContent());
  await login(credentials);
  await logout();
  assert.equal(calls.length, 4);
  assert.equal(new Headers(calls[1].options.headers).get("X-CSRF-TOKEN"), "anonymous");
  assert.equal(new Headers(calls[3].options.headers).get("X-CSRF-TOKEN"), "authenticated");
});

test("missing or malformed CSRF prevents the POST", async (t) => {
  const calls = mockFetch(t, json({ csrfToken: 42 }));
  await assert.rejects(login(credentials), { name: "ApiError", status: 200, message: "Invalid CSRF response." });
  assert.equal(calls.length, 1);
});

test("failed CSRF request prevents the POST", async (t) => {
  const calls = mockFetch(t, problem(503, "HTTP_ERROR"));
  await assert.rejects(login(credentials), { name: "ApiError", status: 503 });
  assert.equal(calls.length, 1);
});

test("direct CSRF helper validates a nonblank token", async (t) => {
  mockFetch(t, csrfResponse(" "));
  await assert.rejects(getCsrfToken(), { name: "ApiError", status: 200 });
});

test("400 preserves valid field errors and ignores malformed fields", async (t) => {
  mockFetch(t, csrfResponse(), problem(400, "VALIDATION_FAILED", { errors: { email: ["Invalid email"], password: "bad shape" } }));
  await assert.rejects(register({ fullName: user.fullName, ...credentials }), (error) => {
    assert.ok(error instanceof ApiError);
    assert.equal(error.status, 400);
    assert.equal(error.code, "VALIDATION_FAILED");
    assert.equal(error.traceId, "trace-test");
    assert.deepEqual(error.fieldErrors, { email: ["Invalid email"] });
    return true;
  });
});

for (const [status, code] of [[401, "INVALID_CREDENTIALS"], [403, "FORBIDDEN"], [409, "EMAIL_ALREADY_EXISTS"], [503, "EMAIL_DELIVERY_UNAVAILABLE"]]) {
  test(`${status} remains an ApiError without automatic retry`, async (t) => {
    const calls = mockFetch(t, csrfResponse(), problem(status, code));
    await assert.rejects(login(credentials), (error) => {
      assert.ok(error instanceof ApiError);
      assert.equal(error.status, status);
      assert.equal(error.code, code);
      assert.equal(error.isUnauthorized, status === 401);
      assert.equal(error.isForbidden, status === 403);
      return true;
    });
    assert.equal(calls.length, 2);
  });
}

test("429 exposes Retry-After seconds without resubmitting", async (t) => {
  const calls = mockFetch(t, csrfResponse(), problem(429, "RATE_LIMITED", {}, { "Retry-After": "43" }));
  await assert.rejects(login(credentials), { name: "ApiError", status: 429, code: "RATE_LIMITED", retryAfterSeconds: 43, isRateLimited: true });
  assert.equal(calls.length, 2);
});

test("503 parses standard HTTP-date Retry-After", async (t) => {
  t.mock.method(Date, "now", () => Date.UTC(2026, 11, 4, 9, 0, 0));
  mockFetch(t, problem(503, "EMAIL_DELIVERY_UNAVAILABLE", {}, { "Retry-After": "Fri, 04 Dec 2026 09:00:45 GMT" }));
  await assert.rejects(apiClient("/auth/me"), { status: 503, retryAfterSeconds: 45 });
});

for (const value of [null, "-1", "1.5", "invalid", "999999999999999999999"]) {
  test(`invalid or absent Retry-After (${value}) is undefined`, async (t) => {
    mockFetch(t, problem(429, "RATE_LIMITED", {}, value === null ? {} : { "Retry-After": value }));
    await assert.rejects(apiClient("/auth/me"), (error) => error instanceof ApiError && error.status === 429 && error.retryAfterSeconds === undefined);
  });
}

test("HTTP status overrides a contradictory problem body", async (t) => {
  mockFetch(t, problem(503, "HTTP_ERROR", { status: 401, detail: "internal diagnostic" }));
  await assert.rejects(getCurrentUser(), { status: 503, message: "The service is temporarily unavailable." });
});

test("HTML proxy failure does not expose the raw body", async (t) => {
  mockFetch(t, new Response("<html>internal error</html>", { status: 502, headers: { "Content-Type": "text/html" } }));
  await assert.rejects(getCurrentUser(), { status: 502, message: "The request could not be completed." });
});

test("malformed error JSON preserves the HTTP status", async (t) => {
  mockFetch(t, new Response("{invalid", { status: 400, headers: { "Content-Type": "application/problem+json" } }));
  await assert.rejects(apiClient("/auth/me"), { status: 400 });
});

test("malformed success JSON is rejected", async (t) => {
  mockFetch(t, new Response("{invalid", { status: 200, headers: { "Content-Type": "application/json" } }));
  await assert.rejects(getCurrentUser(), { status: 200, message: "Unable to read the server response." });
});

test("malformed user DTO is rejected", async (t) => {
  mockFetch(t, json({ ...user, emailConfirmed: "false" }));
  await assert.rejects(getCurrentUser(), { status: 200, message: "Unexpected user response." });
});

test("malformed acknowledgment DTO is rejected", async (t) => {
  mockFetch(t, csrfResponse(), json({ success: true }, 202));
  await assert.rejects(resendConfirmation({ email: user.email }), { status: 202, message: "Unexpected acknowledgment response." });
});

test("wrong success status is rejected", async (t) => {
  mockFetch(t, csrfResponse(), json(user, 200));
  await assert.rejects(register({ fullName: user.fullName, ...credentials }), { status: 200, message: "Unexpected response status." });
});

test("network failure does not become an anonymous user", async (t) => {
  mockFetch(t, new TypeError("fetch failed"));
  await assert.rejects(getCurrentUser(), { name: "ApiError", status: 0, isNetworkError: true });
});

test("abort is not converted into ApiError", async (t) => {
  const controller = new AbortController();
  const reason = new DOMException("Canceled", "AbortError");
  controller.abort(reason);
  const calls = mockFetch(t, reason);
  await assert.rejects(login(credentials, controller.signal), (error) => error === reason);
  assert.equal(calls.length, 1);
  assert.equal(calls[0].options.signal, controller.signal);
});

test("abort between CSRF and POST prevents mutation", async (t) => {
  const controller = new AbortController();
  const spy = t.mock.method(globalThis, "fetch", async () => {
    controller.abort();
    return csrfResponse();
  });
  await assert.rejects(login(credentials, controller.signal), { name: "AbortError" });
  assert.equal(spy.mock.callCount(), 1);
});

test("shared client still supports text/plain health responses", async (t) => {
  mockFetch(t, new Response("Healthy", { headers: { "Content-Type": "text/plain" } }));
  assert.equal(await apiClient("/health/live"), "Healthy");
});
