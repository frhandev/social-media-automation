import assert from "node:assert/strict";
import test from "node:test";

import workspaces from "../build/workspace-tests/workspaces.js";
import workspaceTypes from "../build/workspace-tests/workspace-types.js";
import errors from "../build/workspace-tests/ApiError.js";

const { createWorkspace } = workspaces;
const { parseWorkspaceResponse } = workspaceTypes;
const { ApiError } = errors;

const workspace = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  name: "Test Workspace",
  timeZone: "Europe/Istanbul",
  currentUserRole: "owner",
  version: 1,
  createdAtUtc: "2026-12-15T14:00:00.1234567Z",
};

const request = {
  name: "Test Workspace",
  timeZone: "Europe/Istanbul",
};

function json(value, status = 200, headers = {}) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
      ...headers,
    },
  });
}

function csrfResponse(token = "workspace-csrf-token") {
  return json({ csrfToken: token });
}

function problem(status, code, extra = {}) {
  return json(
    {
      status,
      code,
      traceId: "workspace-trace",
      ...extra,
    },
    status,
    {
      "Content-Type": "application/problem+json",
    },
  );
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

function assertWorkspacePost(calls, body, token = "workspace-csrf-token") {
  assert.equal(calls.length, 2);

  assert.equal(calls[0].url, "/api/v1/auth/csrf");

  assert.equal(calls[0].options.method ?? "GET", "GET");

  assert.equal(calls[1].url, "/api/v1/workspaces");

  assert.equal(calls[1].options.method, "POST");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), token);

  assert.equal(headers.get("Content-Type"), "application/json");

  assert.equal(headers.has("X-Workspace-Id"), false);

  assert.deepEqual(JSON.parse(calls[1].options.body), body);

  for (const call of calls) {
    assert.equal(call.options.credentials, "same-origin");

    assert.equal(call.options.cache, "no-store");

    assert.equal(call.options.redirect, "error");
  }
}

// 01 — Successful creation and field allowlisting.

test("createWorkspace follows the API contract", async (t) => {
  const calls = mockFetch(
    t,
    csrfResponse(),
    json(
      {
        ...workspace,
        internalField: "not public",
      },
      201,
    ),
  );

  const result = await createWorkspace({
    ...request,
    userId: "forged-user",
    role: "admin",
    version: 999,
  });

  assert.deepEqual(result, workspace);

  assertWorkspacePost(calls, request);
});

// 02–03 — Optional timezone.

for (const [label, payload] of [
  ["omitted", { name: "Test Workspace" }],
  ["null", { name: "Test Workspace", timeZone: null }],
]) {
  test(`timezone can be ${label}`, async (t) => {
    const calls = mockFetch(t, csrfResponse(), json(workspace, 201));

    const result = await createWorkspace(payload);

    assert.equal(result.timeZone, "Europe/Istanbul");

    assertWorkspacePost(calls, payload);
  });
}

// 04 — Fresh CSRF for every request.

test("each creation obtains a fresh CSRF token", async (t) => {
  const calls = mockFetch(
    t,
    csrfResponse("token-one"),
    json(workspace, 201),
    csrfResponse("token-two"),
    json(workspace, 201),
  );

  await createWorkspace(request);
  await createWorkspace(request);

  assertWorkspacePost(calls.slice(0, 2), request, "token-one");

  assertWorkspacePost(calls.slice(2, 4), request, "token-two");
});

// 05 — Malformed CSRF response.

test("invalid CSRF response prevents creation", async (t) => {
  const calls = mockFetch(t, json({ csrfToken: "" }));

  await assert.rejects(createWorkspace(request), {
    name: "ApiError",
    status: 200,
    message: "Invalid CSRF response.",
  });

  assert.equal(calls.length, 1);
});

// 06 — Failed CSRF request.

test("failed CSRF request prevents creation", async (t) => {
  const calls = mockFetch(t, problem(503, "HTTP_ERROR"));

  await assert.rejects(createWorkspace(request), {
    name: "ApiError",
    status: 503,
  });

  assert.equal(calls.length, 1);
});

// 07 — Unexpected success status.

test("creation requires HTTP 201", async (t) => {
  const calls = mockFetch(t, csrfResponse(), json(workspace, 200));

  await assert.rejects(createWorkspace(request), {
    name: "ApiError",
    status: 200,
    message: "Unexpected response status.",
  });

  assert.equal(calls.length, 2);
});

// 08 — Invalid response JSON.

test("malformed response JSON is rejected", async (t) => {
  mockFetch(
    t,
    csrfResponse(),
    new Response("{invalid", {
      status: 201,
      headers: {
        "Content-Type": "application/json",
      },
    }),
  );

  await assert.rejects(createWorkspace(request), {
    name: "ApiError",
    status: 201,
    message: "Unable to read the server response.",
  });
});

// 09 — Validation errors.

test("400 preserves backend field errors", async (t) => {
  const fieldErrors = {
    name: ["Workspace name is required."],
    TimeZone: ["Invalid timezone."],
  };

  const calls = mockFetch(
    t,
    csrfResponse(),
    problem(400, "VALIDATION_FAILED", {
      errors: fieldErrors,
    }),
  );

  await assert.rejects(createWorkspace(request), (error) => {
    assert.ok(error instanceof ApiError);
    assert.equal(error.status, 400);
    assert.equal(error.code, "VALIDATION_FAILED");
    assert.equal(error.traceId, "workspace-trace");
    assert.deepEqual(error.fieldErrors, fieldErrors);

    return true;
  });

  assert.equal(calls.length, 2);
});

// 10–12 — HTTP errors without automatic retry.

for (const [status, code] of [
  [401, "UNAUTHORIZED"],
  [403, "FORBIDDEN"],
  [500, "INTERNAL_ERROR"],
]) {
  test(`HTTP ${status} is not retried`, async (t) => {
    const calls = mockFetch(t, csrfResponse(), problem(status, code));

    await assert.rejects(createWorkspace(request), {
      name: "ApiError",
      status,
      code,
    });

    assert.equal(calls.length, 2);
  });
}

// 13 — Network failure.

test("network failure is not retried", async (t) => {
  const calls = mockFetch(t, csrfResponse(), new TypeError("Network failure"));

  await assert.rejects(createWorkspace(request), {
    name: "ApiError",
    status: 0,
    isNetworkError: true,
  });

  assert.equal(calls.length, 2);
});

// 14 — Cancelled before starting.

test("pre-aborted request makes no fetch calls", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(createWorkspace(request, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

// 15 — Cancelled after obtaining CSRF.

test("aborting after CSRF prevents POST", async (t) => {
  const controller = new AbortController();

  const calls = mockFetch(t, () => {
    controller.abort();

    return csrfResponse();
  });

  await assert.rejects(createWorkspace(request, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 1);

  assert.equal(calls[0].options.signal, controller.signal);
});

// 16 — Cancelled while sending POST.

test("POST forwards AbortSignal and propagates abort", async (t) => {
  const controller = new AbortController();

  const calls = mockFetch(t, csrfResponse(), () => {
    controller.abort();
    controller.signal.throwIfAborted();
  });

  await assert.rejects(createWorkspace(request, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 2);

  for (const call of calls) {
    assert.equal(call.options.signal, controller.signal);
  }
});

// 17–18 — Creation-specific invariants.

for (const invalidResponse of [
  { ...workspace, currentUserRole: "admin" },
  { ...workspace, version: 2 },
]) {
  test(`invalid creation invariant: ${invalidResponse.currentUserRole}/${invalidResponse.version}`, async (t) => {
    mockFetch(t, csrfResponse(), json(invalidResponse, 201));

    await assert.rejects(createWorkspace(request), {
      name: "ApiError",
      status: 201,
      message: "Unexpected workspace creation response.",
    });
  });
}

// 19 — Valid response roles.

test("response parser accepts supported roles", () => {
  for (const role of ["owner", "admin", "member"]) {
    const result = parseWorkspaceResponse(
      {
        ...workspace,
        currentUserRole: role,
      },
      200,
    );

    assert.equal(result.currentUserRole, role);
  }
});

// 20 — Invalid response shapes.

test("response parser rejects invalid data", () => {
  const invalidResponses = [
    null,
    [],
    {},
    { ...workspace, id: "invalid-id" },
    {
      ...workspace,
      id: "00000000-0000-0000-0000-000000000000",
    },
    { ...workspace, name: "" },
    { ...workspace, name: "   " },
    { ...workspace, name: new Array(122).join("A") },
    { ...workspace, timeZone: null },
    { ...workspace, timeZone: "" },
    { ...workspace, currentUserRole: "superadmin" },
    { ...workspace, version: "1" },
    { ...workspace, version: 0 },
    { ...workspace, version: 1.5 },
    {
      ...workspace,
      version: Number.MAX_SAFE_INTEGER + 1,
    },
    { ...workspace, createdAtUtc: "invalid-date" },
    {
      ...workspace,
      createdAtUtc: "2026-02-30T14:00:00Z",
    },
    {
      ...workspace,
      createdAtUtc: "2026-12-15T14:00:00+03:00",
    },
  ];

  for (const value of invalidResponses) {
    assert.throws(() => parseWorkspaceResponse(value, 201), {
      name: "ApiError",
      status: 201,
      message: "Unexpected workspace response.",
    });
  }
});
