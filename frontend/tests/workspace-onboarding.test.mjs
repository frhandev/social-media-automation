import assert from "node:assert/strict";
import test from "node:test";

import onboarding from "../build/workspace-onboarding-tests/lib/server/workspace-status.js";

const { checkServerWorkspaceStatus, workspaceRedirect } = onboarding;

const origin = "http://127.0.0.1:5233";

const ticket = {
  name: "socialflow-dev",
  value: "sample-ticket",
};

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

// 01 — Existing workspace and request contract.

test("active workspace permits access with safe cookie forwarding", async () => {
  const result = await checkServerWorkspaceStatus(
    [
      ticket,
      {
        name: "tracking",
        value: "ignored",
      },
      {
        name: "socialflow-csrf-dev",
        value: "ignored-csrf",
      },
    ],
    origin,
    async (url, options) => {
      assert.equal(url, `${origin}/api/v1/workspaces/status`);

      assert.equal(options.method, "GET");

      assert.equal(options.cache, "no-store");

      assert.equal(options.redirect, "error");

      const headers = new Headers(options.headers);

      assert.equal(headers.get("Cookie"), "socialflow-dev=sample-ticket");

      assert.equal(headers.get("Accept"), "application/json");

      assert.equal(headers.has("X-Workspace-Id"), false);

      assert.equal(headers.has("X-CSRF-TOKEN"), false);

      return json({ hasWorkspace: true });
    },
  );

  assert.equal(result, "ready");
});

// 02 — New user.

test("false workspace status requires onboarding", async () => {
  const result = await checkServerWorkspaceStatus([ticket], origin, async () =>
    json({ hasWorkspace: false }),
  );

  assert.equal(result, "empty");
});

// 03 — Missing cookie.

test("missing identity cookie does not call backend", async () => {
  let calls = 0;

  const result = await checkServerWorkspaceStatus([], origin, async () => {
    calls++;

    return json({ hasWorkspace: true });
  });

  assert.equal(result, "anonymous");

  assert.equal(calls, 0);
});

// 04 — Invalid or expired session.

test("HTTP 401 requires authentication", async () => {
  const result = await checkServerWorkspaceStatus([ticket], origin, async () =>
    json({}, 401),
  );

  assert.equal(result, "anonymous");
});

// 05–07 — Unexpected status codes.

for (const status of [403, 500, 302]) {
  test(`HTTP ${status} fails closed`, async () => {
    const result = await checkServerWorkspaceStatus(
      [ticket],
      origin,
      async () => json({}, status),
    );

    assert.equal(result, "unavailable");
  });
}

// 08–10 — Invalid response contracts.

for (const [label, payload] of [
  ["missing property", {}],
  ["wrong property type", { hasWorkspace: "false" }],
  ["null response", null],
]) {
  test(`${label} never grants access`, async () => {
    const result = await checkServerWorkspaceStatus(
      [ticket],
      origin,
      async () => json(payload),
    );

    assert.equal(result, "unavailable");
  });
}

// 11 — Unexpected content type.

test("HTML response fails closed", async () => {
  const result = await checkServerWorkspaceStatus(
    [ticket],
    origin,
    async () =>
      new Response("<html>Unexpected response</html>", {
        status: 200,
        headers: {
          "Content-Type": "text/html",
        },
      }),
  );

  assert.equal(result, "unavailable");
});

// 12 — Network failure.

test("network failure is not treated as an empty workspace", async () => {
  const result = await checkServerWorkspaceStatus(
    [ticket],
    origin,
    async () => {
      throw new TypeError("Network failure");
    },
  );

  assert.equal(result, "unavailable");
});

// 13 — Timeout.

test("timeout aborts the request and fails closed", async () => {
  let receivedSignal;

  const result = await checkServerWorkspaceStatus(
    [ticket],
    origin,
    async (_, options) => {
      receivedSignal = options.signal;

      return new Promise(() => {});
    },
    10,
  );

  assert.equal(result, "unavailable");

  assert.equal(receivedSignal.aborted, true);
});

// 14 — Invalid backend origin.

test("invalid backend origin never receives identity cookies", async () => {
  let calls = 0;

  const result = await checkServerWorkspaceStatus(
    [ticket],
    "https://user:password@example.test/",
    async () => {
      calls++;

      return json({ hasWorkspace: true });
    },
  );

  assert.equal(result, "unavailable");

  assert.equal(calls, 0);
});

// 15 — Onboarding redirect decisions.

test("redirect destinations match workspace status", () => {
  assert.equal(workspaceRedirect("ready"), null);

  assert.equal(workspaceRedirect("empty"), "/workspaces/new");

  assert.equal(workspaceRedirect("anonymous"), "/login");

  assert.equal(workspaceRedirect("unavailable"), "/session-unavailable");
});
