import assert from "node:assert/strict";
import test from "node:test";
import recovery from "../build/auth-recovery-tests/lib/auth-recovery.js";
import forms from "../build/auth-recovery-tests/lib/auth-form.js";
import errors from "../build/auth-recovery-tests/lib/api/ApiError.js";
import auth from "../build/auth-recovery-tests/lib/api/auth.js";

const { parseRecoveryFragment, consumeRecoveryLink, validateResetPassword } = recovery;
const { describeAuthFailure, AuthSubmissionGate } = forms;
const { ApiError } = errors;
const { forgotPassword, resendConfirmation, resetPassword, confirmEmail } = auth;
const email = "alex+test@example.com";
const userId = "550e8400-e29b-41d4-a716-446655440000";
const token = "Abc_123-"; // Synthetic value, never a real Identity token.
const password = "NewExamplePass123!";
const resetHash = `#email=${encodeURIComponent(email)}&resetToken=${token}`;
const confirmHash = `#userId=${userId}&confirmationToken=${token}`;

// Fragment parsing
for (const [name, kind, hash, expected] of [
  ["reset accepts encoded plus and at signs", "reset", resetHash, { kind: "reset", email, resetToken: token }],
  ["confirmation accepts the expected GUID and token", "confirm", confirmHash, { kind: "confirm", userId, confirmationToken: token }],
  ["parameter order is irrelevant", "reset", `#resetToken=${token}&email=${encodeURIComponent(email)}`, { kind: "reset", email, resetToken: token }],
  ["link supports Identity email without dotted domain", "reset", `#email=a%40b&resetToken=${token}`, { kind: "reset", email: "a@b", resetToken: token }],
  ["empty fragment", "reset", "", null],
  ["not a fragment", "reset", resetHash.slice(1), null],
  ["missing reset token", "reset", "#email=alex%40example.com", null],
  ["missing email", "reset", `#resetToken=${token}`, null],
  ["duplicate email", "reset", resetHash + "&email=other%40example.com", null],
  ["duplicate reset token", "reset", resetHash + `&resetToken=${token}`, null],
  ["duplicate confirmation token", "confirm", confirmHash + `&confirmationToken=${token}`, null],
  ["duplicate user ID", "confirm", confirmHash + `&userId=${userId}`, null],
  ["unknown parameter", "confirm", confirmHash + "&next=/dashboard", null],
  ["incorrect key casing", "confirm", confirmHash.replace("userId", "UserId"), null],
  ["reset data on confirmation page", "confirm", resetHash, null],
  ["confirmation data on reset page", "reset", confirmHash, null],
  ["malformed percent escape", "reset", "#email=a%ZZ%40b&resetToken=abc", null],
  ["invalid percent-encoded UTF-8", "reset", "#email=%FF%40b&resetToken=abc", null],
  ["invalid email", "reset", "#email=not-email&resetToken=abc", null],
  ["raw plus in email is not accepted as a space", "reset", "#email=a+b%40example.com&resetToken=abc", null],
  ["email exceeds DTO limit", "reset", `#email=${"a".repeat(251)}%40b.c&resetToken=abc`, null],
  ["email contains control character", "reset", "#email=a%00%40b&resetToken=abc", null],
  ["empty token", "confirm", `#userId=${userId}&confirmationToken=`, null],
  ["non-base64url token", "confirm", `#userId=${userId}&confirmationToken=abc%2B`, null],
  ["invalid base64url length", "confirm", `#userId=${userId}&confirmationToken=a`, null],
  ["oversized token", "confirm", `#userId=${userId}&confirmationToken=${"a".repeat(2049)}`, null],
  ["maximum token size", "confirm", `#userId=${userId}&confirmationToken=${"a".repeat(2048)}`, { kind: "confirm", userId, confirmationToken: "a".repeat(2048) }],
  ["invalid GUID", "confirm", `#userId=invalid&confirmationToken=${token}`, null],
  ["empty GUID", "confirm", `#userId=00000000-0000-0000-0000-000000000000&confirmationToken=${token}`, null],
  ["oversized fragment rejected before parsing", "reset", "#" + "a".repeat(12288), null],
]) {
  test(name, () => assert.deepEqual(parseRecoveryFragment(kind, hash), expected));
}

// Cleanup of the current history entry
function browser(hash, search = "", fail = false, pathname = "/reset-password") {
  const location = { pathname, hash, search };
  const state = { nextRouter: true };
  const calls = [];
  const history = { state, replaceState(data, title, url) {
    calls.push([data, title, url]);
    if (fail) throw new Error("synthetic failure");
    location.hash = "";
    location.search = "";
  } };
  return { location, history, calls, state };
}

test("valid link is returned only after address cleanup", () => {
  const b = browser(resetHash);
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "ready", link: { kind: "reset", email, resetToken: token } });
  assert.deepEqual(b.calls, [[b.state, "", "/reset-password"]]);
  assert.equal(b.location.hash, "");
});
test("confirmation cleanup uses confirmation pathname", () => {
  const b = browser(confirmHash, "", false, "/confirm-email");
  assert.equal(consumeRecoveryLink("confirm", b.location, b.history).status, "ready");
  assert.equal(b.calls[0][2], "/confirm-email");
});
test("malformed fragment is also removed", () => {
  const b = browser("#invalid");
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "invalid" });
  assert.equal(b.location.hash, "");
});
test("query-string credentials are rejected and cleaned", () => {
  const b = browser("", "?email=a%40b&resetToken=abc");
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "invalid" });
  assert.equal(b.location.search, "");
});
test("valid fragment combined with query is rejected and both are cleaned", () => {
  const b = browser(resetHash, "?next=anything");
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "invalid" });
  assert.equal(b.location.hash + b.location.search, "");
});
test("cleanup failure returns no token", () => {
  const b = browser(resetHash, "", true);
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "cleanup-failed" });
});
test("a no-op history implementation fails closed", () => {
  const b = browser(resetHash);
  b.history.replaceState = () => {};
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "cleanup-failed" });
});
test("clean address after reload has no recoverable token", () => {
  const b = browser(resetHash);
  assert.equal(consumeRecoveryLink("reset", b.location, b.history).status, "ready");
  assert.deepEqual(consumeRecoveryLink("reset", b.location, b.history), { status: "invalid" });
  assert.equal(b.calls.length, 1);
});

// Validation and safe errors
test("valid new password and exact confirmation", () => assert.deepEqual(validateResetPassword(password, password), { password: "", confirmPassword: "" }));
test("reset enforces existing password policy", () => assert.ok(validateResetPassword("short", "short").password));
test("reset rejects confirmation mismatch", () => assert.ok(validateResetPassword(password, password + " ").confirmPassword));
test("reset failure does not expose backend diagnostics or assume expiration", () => {
  const result = describeAuthFailure(new ApiError("secret", 400, { code: "PASSWORD_RESET_FAILED", detail: "secret" }), "reset");
  assert.match(result.message, /invalid, expired or used/);
  assert.match(result.message, /password may be rejected/);
  assert.doesNotMatch(JSON.stringify(result), /secret/);
});
test("confirmation failure has safe expired/replay message", () => {
  const result = describeAuthFailure(new ApiError("secret", 400, { code: "EMAIL_CONFIRMATION_FAILED" }), "confirm");
  assert.match(result.message, /invalid, expired or already used/);
  assert.doesNotMatch(JSON.stringify(result), /secret/);
});
test("newPassword DTO error maps to visible password field", () => {
  const result = describeAuthFailure(new ApiError("secret", 400, { errors: { newPassword: ["secret"], resetToken: ["secret"] } }), "reset");
  assert.deepEqual(Object.keys(result.fields), ["password"]);
  assert.doesNotMatch(JSON.stringify(result), /secret/);
});
for (const mode of ["forgot", "reset", "confirm", "resend"]) {
  test(`${mode} respects Retry-After and fallback`, () => {
    assert.equal(describeAuthFailure(new ApiError("raw", 429, undefined, 60), mode).retryAfterSeconds, 60);
    assert.equal(describeAuthFailure(new ApiError("raw", 429), mode).retryAfterSeconds, 30);
    assert.equal(describeAuthFailure(new ApiError("raw", 429, undefined, 0), mode).retryAfterSeconds, 0);
  });
}
test("recovery network and 503 errors remain generic", () => {
  for (const status of [0, 503]) {
    const result = describeAuthFailure(new ApiError("secret", status), "forgot");
    assert.doesNotMatch(result.message, /secret/);
    assert.equal(result.retryAfterSeconds, undefined);
  }
});

// Compose the parser, gate and real API helpers with mocked HTTP responses.
function json(value, status = 200, headers = {}) {
  return new Response(JSON.stringify(value), { status, headers: { "Content-Type": "application/json", ...headers } });
}
function mockFetch(t, ...responses) {
  const calls = [];
  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls.push({ url, options });
    assert.ok(responses.length, "Unexpected extra fetch");
    return responses.shift();
  });
  return calls;
}
function assertPost(calls, endpoint, body) {
  assert.equal(calls.length, 2);
  assert.equal(calls[0].url, "/api/v1/auth/csrf");
  assert.equal(calls[1].url, `/api/v1/auth/${endpoint}`);
  assert.equal(calls[1].options.method, "POST");
  assert.equal(new Headers(calls[1].options.headers).get("X-CSRF-TOKEN"), "synthetic-csrf");
  assert.deepEqual(JSON.parse(calls[1].options.body), body);
}
const csrf = () => json({ csrfToken: "synthetic-csrf" });
const noContent = () => new Response(null, { status: 204 });
const ack = { message: "If the account is eligible, instructions will be sent." };
for (const [endpoint, action] of [["forgot-password", forgotPassword], ["resend-confirmation", resendConfirmation]]) {
  test(`${endpoint} uses generic acknowledgment and CSRF`, async t => {
    const calls = mockFetch(t, csrf(), json(ack, 202));
    assert.deepEqual(await action({ email }), ack);
    assertPost(calls, endpoint, { email });
  });
}
test("parsed reset token is sent only in the contractual POST body", async t => {
  const calls = mockFetch(t, csrf(), noContent());
  const link = parseRecoveryFragment("reset", resetHash);
  assert.equal(calls.length, 0);
  await resetPassword({ email: link.email, resetToken: link.resetToken, newPassword: password, confirmPassword: password });
  assertPost(calls, "reset-password", { email, resetToken: token, newPassword: password });
});
test("parsed confirmation token is sent only on explicit helper invocation", async t => {
  const calls = mockFetch(t, csrf(), noContent());
  const link = parseRecoveryFragment("confirm", confirmHash);
  assert.equal(calls.length, 0);
  await confirmEmail({ userId: link.userId, confirmationToken: link.confirmationToken });
  assertPost(calls, "confirm-email", { userId, confirmationToken: token });
});
test("replayed confirmation error has no automatic POST retry", async t => {
  const calls = mockFetch(t, csrf(), json({ code: "EMAIL_CONFIRMATION_FAILED" }, 400));
  await assert.rejects(confirmEmail({ userId, confirmationToken: token }), { name: "ApiError", status: 400 });
  assert.equal(calls.length, 2);
});
test("recovery gate blocks duplicate request and stale completion", () => {
  const gate = new AuthSubmissionGate();
  const first = gate.start(1000);
  assert.ok(first);
  assert.equal(gate.start(1001), null);
  gate.cancel();
  assert.equal(first.signal.aborted, true);
  const next = gate.start(1002);
  assert.ok(next);
  assert.equal(gate.finish(first, true), false);
  assert.equal(gate.finish(next, true), true);
  assert.equal(gate.start(1003), null);
});
