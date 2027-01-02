import test from "node:test";
import assert from "node:assert/strict";

import {
  getSocialAccounts,
  connectYouTube,
  validateYouTubeAuthorizationUrl,
} from "../build/social-accounts-tests/lib/api/social-accounts.js";

const workspaceId = "bcd2636c-85c6-4b29-a410-cdf9d8d2f9df";

const account = {
  id: "fb86a794-cbf6-4718-bd95-39efd2b2ac91",
  platform: "youtube",
  displayName: "Test Channel",
  providerAccountId: "UC1234567890abcdefghij12",
  status: "connected",
  scopes: [
    "https://www.googleapis.com/auth/youtube.readonly",
    "https://www.googleapis.com/auth/youtube.upload",
  ],
  lastVerifiedAtUtc: "2027-01-02T12:00:00Z",
};

function createAuthorizationUrl() {
  const url = new URL("https://accounts.google.com/o/oauth2/v2/auth");

  url.searchParams.set("response_type", "code");
  url.searchParams.set("state", "A".repeat(43));
  url.searchParams.set("code_challenge", "B".repeat(43));
  url.searchParams.set("code_challenge_method", "S256");

  return url.href;
}

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

test("loads real accounts with workspace header", async (t) => {
  t.mock.method(globalThis, "fetch", async (url, options) => {
    assert.equal(url, "/api/v1/social-accounts");

    assert.equal(
      new Headers(options.headers).get("X-Workspace-Id"),
      workspaceId,
    );

    assert.equal(options.credentials, "same-origin");
    assert.equal(options.cache, "no-store");

    return json([account]);
  });

  const result = await getSocialAccounts(workspaceId);

  assert.deepEqual(result, [account]);
});

test("accepts an empty account list", async (t) => {
  t.mock.method(globalThis, "fetch", async () => json([]));

  assert.deepEqual(await getSocialAccounts(workspaceId), []);
});

test("rejects invalid workspace identifiers", async () => {
  await assert.rejects(
    getSocialAccounts("invalid"),
    (error) => error.status === 400,
  );
});

test("rejects unsupported platforms", async (t) => {
  t.mock.method(globalThis, "fetch", async () =>
    json([{ ...account, platform: "instagram" }]),
  );

  await assert.rejects(
    getSocialAccounts(workspaceId),
    (error) => error.status === 502,
  );
});

test("rejects unknown account status", async (t) => {
  t.mock.method(globalThis, "fetch", async () =>
    json([{ ...account, status: "unknown" }]),
  );

  await assert.rejects(
    getSocialAccounts(workspaceId),
    (error) => error.status === 502,
  );
});

test("rejects duplicate account identifiers", async (t) => {
  t.mock.method(globalThis, "fetch", async () => json([account, account]));

  await assert.rejects(
    getSocialAccounts(workspaceId),
    (error) => error.status === 502,
  );
});

test("does not retain unexpected credential fields", async (t) => {
  t.mock.method(globalThis, "fetch", async () =>
    json([
      {
        ...account,
        accessToken: "synthetic-test-value",
        refreshToken: "synthetic-test-value",
      },
    ]),
  );

  const [result] = await getSocialAccounts(workspaceId);

  assert.equal("accessToken" in result, false);
  assert.equal("refreshToken" in result, false);
});

test("rejects non-Google authorization destinations", () => {
  assert.throws(() =>
    validateYouTubeAuthorizationUrl("https://example.org/o/oauth2/v2/auth"),
  );
});

test("rejects authorization URLs containing client secrets", () => {
  const url = new URL(createAuthorizationUrl());

  url.searchParams.set("client_secret", "synthetic");

  assert.throws(() => validateYouTubeAuthorizationUrl(url.href));
});

test("rejects authorization URL without PKCE", () => {
  const url = new URL(createAuthorizationUrl());

  url.searchParams.delete("code_challenge");

  assert.throws(() => validateYouTubeAuthorizationUrl(url.href));
});

test("starts YouTube authorization with CSRF", async (t) => {
  let calls = 0;

  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls += 1;

    if (calls === 1) {
      assert.equal(url, "/api/v1/auth/csrf");

      return json({
        csrfToken: "synthetic-test-csrf",
      });
    }

    assert.equal(url, "/api/v1/social-accounts/youtube/connect");

    assert.equal(options.method, "POST");

    const headers = new Headers(options.headers);

    assert.equal(headers.get("X-Workspace-Id"), workspaceId);

    assert.equal(headers.get("X-CSRF-TOKEN"), "synthetic-test-csrf");

    assert.deepEqual(JSON.parse(options.body), {
      returnPath: "/social-accounts",
    });

    return json({
      authorizationUrl: createAuthorizationUrl(),
    });
  });

  const result = await connectYouTube(workspaceId);

  assert.equal(result, createAuthorizationUrl());

  assert.equal(calls, 2);
});

test("propagates forbidden responses", async (t) => {
  t.mock.method(globalThis, "fetch", async () =>
    json({ title: "Forbidden", status: 403 }, 403),
  );

  await assert.rejects(
    getSocialAccounts(workspaceId),
    (error) => error.status === 403,
  );
});

test("aborted requests do not start network calls", async (t) => {
  const controller = new AbortController();

  controller.abort();

  const fetchMock = t.mock.method(globalThis, "fetch", async () => json([]));

  await assert.rejects(
    getSocialAccounts(workspaceId, controller.signal),
    (error) => error.name === "AbortError",
  );

  assert.equal(fetchMock.mock.callCount(), 0);
});
