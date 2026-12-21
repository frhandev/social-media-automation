import assert from "node:assert/strict";
import test from "node:test";

import workspaces from "../build/workspace-tests/workspaces.js";

const { getWorkspaceSettings, updateWorkspaceSettings } = workspaces;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const otherWorkspaceId = "550e8400-e29b-41d4-a716-446655440001";

const workspace = {
  id: workspaceId,
  name: "SocialFlow Studio",
  timeZone: "Europe/Istanbul",
  currentUserRole: "owner",
  version: 1,
  createdAtUtc: "2026-12-21T15:00:00Z",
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

    return typeof next === "function" ? next() : next;
  });

  return calls;
}

test("GET loads workspace settings", async (t) => {
  const calls = mockFetch(t, json(workspace));

  const result = await getWorkspaceSettings(workspaceId);

  assert.deepEqual(result, workspace);

  assert.equal(calls.length, 1);

  assert.equal(calls[0].url, `/api/v1/workspaces/${workspaceId}`);

  assert.equal(calls[0].options.method, "GET");

  assert.equal(calls[0].options.credentials, "same-origin");

  assert.equal(calls[0].options.cache, "no-store");

  const headers = new Headers(calls[0].options.headers);

  assert.equal(headers.get("X-Workspace-Id"), workspaceId);
});

test("PATCH sends CSRF, workspace ID and If-Match", async (t) => {
  const updated = {
    ...workspace,
    name: "Updated Workspace",
    version: 2,
  };

  const calls = mockFetch(t, csrf(), json(updated));

  const result = await updateWorkspaceSettings(
    workspaceId,
    {
      name: "Updated Workspace",
      role: "admin",
      version: 500,
    },
    1,
  );

  assert.deepEqual(result, updated);

  assert.equal(calls.length, 2);

  assert.equal(calls[1].options.method, "PATCH");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Id"), workspaceId);

  assert.equal(headers.get("If-Match"), '"rev-1"');

  assert.deepEqual(JSON.parse(calls[1].options.body), {
    name: "Updated Workspace",
  });
});

test("PATCH accepts a valid no-op response", async (t) => {
  mockFetch(t, csrf(), json(workspace));

  assert.deepEqual(
    await updateWorkspaceSettings(workspaceId, { name: workspace.name }, 1),
    workspace,
  );
});

test("GET rejects a different workspace response", async (t) => {
  mockFetch(
    t,
    json({
      ...workspace,
      id: otherWorkspaceId,
    }),
  );

  await assert.rejects(getWorkspaceSettings(workspaceId), {
    name: "ApiError",
    status: 200,
  });
});

test("PATCH rejects a different workspace response", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...workspace,
      id: otherWorkspaceId,
      version: 2,
    }),
  );

  await assert.rejects(
    updateWorkspaceSettings(workspaceId, { name: "Updated" }, 1),
    {
      name: "ApiError",
      status: 200,
    },
  );
});

test("PATCH rejects a non-owner response", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...workspace,
      currentUserRole: "admin",
      version: 2,
    }),
  );

  await assert.rejects(
    updateWorkspaceSettings(workspaceId, { name: "Updated" }, 1),
    {
      name: "ApiError",
      status: 200,
    },
  );
});

test("PATCH rejects unexpected version changes", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...workspace,
      version: 10,
    }),
  );

  await assert.rejects(
    updateWorkspaceSettings(workspaceId, { name: "Updated" }, 1),
    {
      name: "ApiError",
      status: 200,
    },
  );
});

test("Invalid IDs and versions prevent network requests", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(getWorkspaceSettings("invalid"), RangeError);

  for (const version of [
    0,
    -1,
    1.5,
    NaN,
    Infinity,
    Number.MAX_SAFE_INTEGER + 1,
  ]) {
    await assert.rejects(
      updateWorkspaceSettings(workspaceId, { name: "Updated" }, version),
      RangeError,
    );
  }

  await assert.rejects(updateWorkspaceSettings(workspaceId, {}, 1), RangeError);

  assert.equal(calls.length, 0);
});

for (const status of [400, 401, 403, 404, 412, 428]) {
  test(`PATCH HTTP ${status} does not retry`, async (t) => {
    const calls = mockFetch(t, csrf(), json({ status }, status));

    await assert.rejects(
      updateWorkspaceSettings(workspaceId, { name: "Updated" }, 1),
      {
        name: "ApiError",
        status,
      },
    );

    assert.equal(calls.length, 2);
  });
}

test("Aborted GET makes no network request", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(getWorkspaceSettings(workspaceId, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

test("Aborting after CSRF prevents PATCH", async (t) => {
  const controller = new AbortController();

  const calls = mockFetch(t, () => {
    controller.abort();

    return csrf();
  });

  await assert.rejects(
    updateWorkspaceSettings(
      workspaceId,
      { name: "Updated" },
      1,
      controller.signal,
    ),
    {
      name: "AbortError",
    },
  );

  assert.equal(calls.length, 1);
});

test("Aborting after GET prevents stale response delivery", async (t) => {
  const controller = new AbortController();

  mockFetch(t, () => {
    controller.abort();

    return json(workspace);
  });

  await assert.rejects(getWorkspaceSettings(workspaceId, controller.signal), {
    name: "AbortError",
  });
});

test("Failed CSRF prevents workspace mutation", async (t) => {
  const calls = mockFetch(t, json({ status: 503 }, 503));

  await assert.rejects(
    updateWorkspaceSettings(workspaceId, { name: "Updated" }, 1),
    {
      name: "ApiError",
      status: 503,
    },
  );

  assert.equal(calls.length, 1);
});
