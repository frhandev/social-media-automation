import assert from "node:assert/strict";
import test from "node:test";
import contextStatus from "../build/workspace-onboarding-tests/lib/server/workspace-context-status.js";

const { checkServerWorkspaceContext } = contextStatus;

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

// --------------------------------------------------
// Workspace Context Route Guard — Task 25.03.13
// --------------------------------------------------

const activeContext = {
  contextVersion: 1,
  activeWorkspace: {
    id: "11111111-1111-4111-8111-111111111111",
    name: "Test Workspace",
    role: "owner",
  },
};

// RG-U01 — Valid active workspace.

test("RG-U01: valid active workspace permits access", async () => {
  const result = await checkServerWorkspaceContext(
    [
      ticket,
      {
        name: "tracking",
        value: "ignored",
      },
    ],
    origin,
    async (url, options) => {
      assert.equal(url, `${origin}/api/v1/workspaces/context`);

      assert.equal(options.method, "GET");
      assert.equal(options.cache, "no-store");
      assert.equal(options.redirect, "error");

      const headers = new Headers(options.headers);

      assert.equal(headers.get("Cookie"), "socialflow-dev=sample-ticket");

      assert.equal(headers.get("Accept"), "application/json");

      assert.equal(headers.has("X-Workspace-Id"), false);

      return json(activeContext);
    },
  );

  assert.equal(result, "ready");
});

// RG-U02 — No active workspace.

test("RG-U02: empty context requires selection", async () => {
  const result = await checkServerWorkspaceContext([ticket], origin, async () =>
    json({
      contextVersion: 0,
      activeWorkspace: null,
    }),
  );

  assert.equal(result, "unselected");
});

// RG-U03 — Missing session.

test("RG-U03: missing cookie prevents backend request", async () => {
  let calls = 0;

  const result = await checkServerWorkspaceContext([], origin, async () => {
    calls++;
    return json(activeContext);
  });

  assert.equal(result, "anonymous");
  assert.equal(calls, 0);
});

// RG-U04 — Expired or invalid session.

test("RG-U04: HTTP 401 requires authentication", async () => {
  const result = await checkServerWorkspaceContext([ticket], origin, async () =>
    json({}, 401),
  );

  assert.equal(result, "anonymous");
});

// RG-U05 — Unexpected HTTP status.

test("RG-U05: unexpected HTTP statuses fail closed", async () => {
  for (const status of [302, 403, 404, 500, 503]) {
    const result = await checkServerWorkspaceContext(
      [ticket],
      origin,
      async () => json({}, status),
    );

    assert.equal(result, "unavailable", `Unexpected result for HTTP ${status}`);
  }
});

// RG-U06 — Malformed response.

test("RG-U06: malformed context never grants access", async () => {
  const invalidPayloads = [
    null,
    {},
    {
      contextVersion: -1,
      activeWorkspace: null,
    },
    {
      ...activeContext,
      contextVersion: 0,
    },
    {
      ...activeContext,
      activeWorkspace: {
        ...activeContext.activeWorkspace,
        id: "invalid-id",
      },
    },
    {
      ...activeContext,
      activeWorkspace: {
        ...activeContext.activeWorkspace,
        role: "superadmin",
      },
    },
  ];

  for (const payload of invalidPayloads) {
    const result = await checkServerWorkspaceContext(
      [ticket],
      origin,
      async () => json(payload),
    );

    assert.equal(result, "unavailable");
  }
});

// RG-U07 — Invalid content type.

test("RG-U07: HTML response fails closed", async () => {
  const result = await checkServerWorkspaceContext(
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

// RG-U08 — Network failure.

test("RG-U08: network failure does not grant access", async () => {
  const result = await checkServerWorkspaceContext(
    [ticket],
    origin,
    async () => {
      throw new TypeError("Network failure");
    },
  );

  assert.equal(result, "unavailable");
});

// RG-U09 — Timeout.

test("RG-U09: timeout aborts context verification", async () => {
  let receivedSignal;

  const result = await checkServerWorkspaceContext(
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

// RG-U10 — Unsafe backend origin.

test("RG-U10: invalid origin never receives cookies", async () => {
  let calls = 0;

  const result = await checkServerWorkspaceContext(
    [ticket],
    "https://user:password@example.test/",
    async () => {
      calls++;
      return json(activeContext);
    },
  );

  assert.equal(result, "unavailable");
  assert.equal(calls, 0);
});
