import assert from "node:assert/strict";
import test from "node:test";

import workspaces from "../build/workspace-tests/workspaces.js";
import workspaceTypes from "../build/workspace-tests/workspace-types.js";

const { getWorkspaceContext, selectWorkspace, clearWorkspaceContext } =
  workspaces;

const { parseWorkspaceContextResponse } = workspaceTypes;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const activeWorkspace = {
  id: workspaceId,
  name: "Test Workspace",
  role: "owner",
};

const emptyContext = {
  contextVersion: 0,
  activeWorkspace: null,
};

const selectedContext = {
  contextVersion: 1,
  activeWorkspace,
};

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

function csrf() {
  return json({
    csrfToken: "test-csrf-token",
  });
}

function mockFetch(t, ...responses) {
  const calls = [];

  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls.push({ url, options });

    assert.ok(responses.length > 0, "Unexpected extra fetch");

    const next = responses.shift();

    if (next instanceof Error) {
      throw next;
    }

    if (typeof next === "function") {
      return next();
    }

    return next;
  });

  return calls;
}

// 01 — Read an empty context.

test("GET returns the empty session context", async (t) => {
  const calls = mockFetch(t, json(emptyContext));

  assert.deepEqual(await getWorkspaceContext(), emptyContext);

  assert.equal(calls.length, 1);

  assert.equal(calls[0].url, "/api/v1/workspaces/context");

  assert.equal(calls[0].options.method, "GET");

  assert.equal(calls[0].options.credentials, "same-origin");

  assert.equal(calls[0].options.cache, "no-store");
});

// 02 — Restore the selected context.

test("GET restores the active workspace", async (t) => {
  mockFetch(t, json(selectedContext));

  assert.deepEqual(await getWorkspaceContext(), selectedContext);
});

// 03 — Select using the correct API contract.

test("PUT sends CSRF, version and workspace ID", async (t) => {
  const calls = mockFetch(t, csrf(), json(selectedContext));

  const result = await selectWorkspace(
    {
      workspaceId,
      userId: "forged-user",
      role: "admin",
    },
    0,
  );

  assert.deepEqual(result, selectedContext);

  assert.equal(calls.length, 2);

  assert.equal(calls[0].url, "/api/v1/auth/csrf");

  assert.equal(calls[1].url, "/api/v1/workspaces/context");

  assert.equal(calls[1].options.method, "PUT");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Context-Version"), "0");

  assert.equal(headers.get("Content-Type"), "application/json");

  assert.deepEqual(JSON.parse(calls[1].options.body), { workspaceId });
});

// 04 — Repeated selection is a valid no-op.

test("selecting the same workspace accepts unchanged version", async (t) => {
  mockFetch(t, csrf(), json(selectedContext));

  assert.deepEqual(await selectWorkspace({ workspaceId }, 1), selectedContext);
});

// 05 — Clear the context.

test("DELETE clears the active workspace", async (t) => {
  const cleared = {
    contextVersion: 2,
    activeWorkspace: null,
  };

  const calls = mockFetch(t, csrf(), json(cleared));

  assert.deepEqual(await clearWorkspaceContext(1), cleared);

  assert.equal(calls.length, 2);

  assert.equal(calls[1].url, "/api/v1/workspaces/context");

  assert.equal(calls[1].options.method, "DELETE");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Context-Version"), "1");

  assert.equal(calls[1].options.body, undefined);
});

// 06 — Invalid versions never reach the server.

test("invalid context versions prevent network requests", async (t) => {
  const calls = mockFetch(t);

  for (const version of [
    -1,
    1.5,
    NaN,
    Infinity,
    "1",
    Number.MAX_SAFE_INTEGER + 1,
  ]) {
    await assert.rejects(selectWorkspace({ workspaceId }, version), RangeError);

    await assert.rejects(clearWorkspaceContext(version), RangeError);
  }

  assert.equal(calls.length, 0);
});

// 07 — Invalid identifiers never reach the server.

test("invalid workspace IDs prevent network requests", async (t) => {
  const calls = mockFetch(t);

  for (const id of [
    "",
    "invalid-id",
    undefined,
    null,
    "00000000-0000-0000-0000-000000000000",
  ]) {
    await assert.rejects(selectWorkspace({ workspaceId: id }, 0), RangeError);
  }

  assert.equal(calls.length, 0);
});

// 08–11 — HTTP errors must not trigger retries.

for (const status of [400, 401, 404, 409]) {
  test(`HTTP ${status} does not retry selection`, async (t) => {
    const calls = mockFetch(t, csrf(), json({ status }, status));

    await assert.rejects(selectWorkspace({ workspaceId }, 0), {
      name: "ApiError",
      status,
    });

    assert.equal(calls.length, 2);
  });
}

// 12 — CSRF failure prevents mutation.

test("failed CSRF prevents workspace selection", async (t) => {
  const calls = mockFetch(t, json({ status: 503 }, 503));

  await assert.rejects(selectWorkspace({ workspaceId }, 0), {
    name: "ApiError",
    status: 503,
  });

  assert.equal(calls.length, 1);
});

// 13 — Cancellation before the request.

test("pre-aborted context request makes no fetch calls", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(getWorkspaceContext(controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

// 14 — Cancellation after CSRF.

test("aborting after CSRF prevents PUT", async (t) => {
  const controller = new AbortController();

  const calls = mockFetch(t, () => {
    controller.abort();

    return csrf();
  });

  await assert.rejects(selectWorkspace({ workspaceId }, 0, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 1);
});

// 15 — Malformed context responses.

test("invalid context response shapes are rejected", () => {
  const invalid = [
    null,
    {},
    { contextVersion: 0 },
    {
      contextVersion: -1,
      activeWorkspace: null,
    },
    {
      contextVersion: 0,
      activeWorkspace,
    },
    {
      contextVersion: 1,
      activeWorkspace: {
        ...activeWorkspace,
        role: "superadmin",
      },
    },
    {
      contextVersion: 1,
      activeWorkspace: {
        ...activeWorkspace,
        id: "invalid",
      },
    },
    {
      contextVersion: Number.MAX_SAFE_INTEGER + 1,
      activeWorkspace: null,
    },
  ];

  for (const value of invalid) {
    assert.throws(() => parseWorkspaceContextResponse(value, 200), {
      name: "ApiError",
      status: 200,
    });
  }
});

// 16 — Wrong workspace response.

test("PUT rejects an unexpected workspace ID", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      contextVersion: 1,
      activeWorkspace: {
        ...activeWorkspace,
        id: "550e8400-e29b-41d4-a716-446655440001",
      },
    }),
  );

  await assert.rejects(selectWorkspace({ workspaceId }, 0), {
    name: "ApiError",
    status: 200,
  });
});

// 17 — Unexpected version jump.

test("PUT rejects an unexpected context version", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      contextVersion: 5,
      activeWorkspace,
    }),
  );

  await assert.rejects(selectWorkspace({ workspaceId }, 0), {
    name: "ApiError",
    status: 200,
  });
});

// 18 — DELETE must return an empty selection.

test("DELETE rejects a nonempty context", async (t) => {
  mockFetch(t, csrf(), json(selectedContext));

  await assert.rejects(clearWorkspaceContext(1), {
    name: "ApiError",
    status: 200,
  });
});

// 19 — Network failure does not retry mutation.

test("network failure does not retry selection", async (t) => {
  const calls = mockFetch(t, csrf(), new TypeError("Network failure"));

  await assert.rejects(selectWorkspace({ workspaceId }, 0), {
    name: "ApiError",
    status: 0,
  });

  assert.equal(calls.length, 2);
});
