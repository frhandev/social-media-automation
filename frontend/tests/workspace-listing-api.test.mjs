import assert from "node:assert/strict";
import test from "node:test";

import workspaces from "../build/workspace-tests/workspaces.js";
import workspaceTypes from "../build/workspace-tests/workspace-types.js";
import errors from "../build/workspace-tests/ApiError.js";

const { getWorkspaces } = workspaces;
const { parseWorkspaceListResponse } = workspaceTypes;
const { ApiError } = errors;

const workspace = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  name: "Test Workspace",
  timeZone: "Europe/Istanbul",
  currentUserRole: "admin",
  version: 3,
  createdAtUtc: "2026-12-15T14:00:00.1234567Z",
};

const otherWorkspace = {
  ...workspace,
  id: "550e8400-e29b-41d4-a716-446655440001",
  currentUserRole: "member",
};

function listing(overrides = {}) {
  return {
    items: [workspace],
    page: 1,
    pageSize: 20,
    totalItems: 1,
    totalPages: 1,
    ...overrides,
  };
}

function json(value, status = 200, headers = {}) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
      ...headers,
    },
  });
}

function problem(status, code, extra = {}, headers = {}) {
  return json(
    {
      status,
      code,
      traceId: "workspace-listing-trace",
      ...extra,
    },
    status,
    {
      "Content-Type": "application/problem+json",
      ...headers,
    },
  );
}

function mockFetch(t, ...responses) {
  const calls = [];

  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls.push({ url, options });
    assert.ok(responses.length > 0, "Unexpected extra fetch");

    const next = responses.shift();

    if (next instanceof Error) throw next;
    if (typeof next === "function") return next();
    return next;
  });

  return calls;
}

function assertListingGet(calls, page, pageSize, signal) {
  assert.equal(calls.length, 1);

  const { url, options } = calls[0];

  assert.equal(url, `/api/v1/workspaces?page=${page}&pageSize=${pageSize}`);

  assert.equal(options.method, "GET");
  assert.equal(options.credentials, "same-origin");
  assert.equal(options.cache, "no-store");
  assert.equal(options.redirect, "error");
  assert.equal(options.signal, signal);
  assert.equal(options.body, undefined);

  const headers = new Headers(options.headers);

  assert.equal(headers.has("X-CSRF-TOKEN"), false);
  assert.equal(headers.has("X-Workspace-Id"), false);
}

test("listing uses default pagination and allowlists response fields", async (t) => {
  const expected = listing();
  const calls = mockFetch(
    t,
    json({
      ...expected,
      internalField: "not public",
      items: [{ ...workspace, internalField: "not public" }],
    }),
  );

  assert.deepEqual(await getWorkspaces(), expected);
  assertListingGet(calls, 1, 20);
});

test("listing sends only explicit pagination parameters", async (t) => {
  const expected = listing({
    page: 2,
    pageSize: 2,
    totalItems: 3,
    totalPages: 2,
  });

  const controller = new AbortController();
  const calls = mockFetch(t, json(expected));

  const result = await getWorkspaces(
    {
      page: 2,
      pageSize: 2,
      userId: "forged",
      role: "owner",
      workspaceId: "forged",
    },
    controller.signal,
  );

  assert.deepEqual(result, expected);
  assertListingGet(calls, 2, 2, controller.signal);
});

for (const [label, request, page, pageSize] of [
  ["page only", { page: 2 }, 2, 20],
  ["page size only", { pageSize: 100 }, 1, 100],
]) {
  test(`listing supports ${label}`, async (t) => {
    const expected = listing({
      items: [],
      page,
      pageSize,
      totalItems: 0,
      totalPages: 0,
    });

    const calls = mockFetch(t, json(expected));

    assert.deepEqual(await getWorkspaces(request), expected);
    assertListingGet(calls, page, pageSize);
  });
}

test("listing accepts empty membership results", async (t) => {
  const expected = listing({
    items: [],
    totalItems: 0,
    totalPages: 0,
  });

  mockFetch(t, json(expected));

  assert.deepEqual(await getWorkspaces(), expected);
});

test("listing preserves a valid out-of-range page", async (t) => {
  const page = 2_147_483_647;

  const expected = listing({
    items: [],
    page,
    pageSize: 1,
  });

  const calls = mockFetch(t, json(expected));

  assert.deepEqual(await getWorkspaces({ page, pageSize: 1 }), expected);

  assertListingGet(calls, page, 1);
});

test("parser tolerates count and item differences caused by concurrent changes", () => {
  for (const value of [
    listing({
      items: [],
      totalItems: 3,
      totalPages: 1,
    }),

    listing({
      items: [workspace, otherWorkspace],
      totalItems: 1,
    }),
  ]) {
    assert.deepEqual(parseWorkspaceListResponse(value, 200), value);
  }
});

test("invalid local pagination is rejected before any fetch", async (t) => {
  const calls = mockFetch(t);

  for (const request of [
    { page: 0 },
    { page: -1 },
    { page: 1.5 },
    { page: "1" },
    { page: null },
    { page: NaN },
    { page: Infinity },
    { page: 2_147_483_648 },
    { pageSize: 0 },
    { pageSize: 101 },
    { pageSize: 1.5 },
    { pageSize: "20" },
    { page: 2_147_483_647, pageSize: 100 },
  ]) {
    await assert.rejects(getWorkspaces(request), {
      name: "RangeError",
      message: "Invalid workspace pagination parameters.",
    });
  }

  assert.equal(calls.length, 0);
});

test("pre-aborted listing makes no fetch calls", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(getWorkspaces({}, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

test("listing forwards AbortSignal and propagates fetch cancellation", async (t) => {
  const controller = new AbortController();

  const calls = mockFetch(t, () => {
    controller.abort();
    controller.signal.throwIfAborted();
  });

  await assert.rejects(getWorkspaces({}, controller.signal), {
    name: "AbortError",
  });

  assertListingGet(calls, 1, 20, controller.signal);
});

test("listing rejects a response received after cancellation", async (t) => {
  const controller = new AbortController();

  const calls = mockFetch(t, () => {
    controller.abort();

    return json(listing());
  });

  await assert.rejects(getWorkspaces({}, controller.signal), {
    name: "AbortError",
  });

  assertListingGet(calls, 1, 20, controller.signal);
});

test("HTTP 400 preserves backend validation details", async (t) => {
  const fieldErrors = {
    pageSize: ["Invalid page size."],
  };

  const calls = mockFetch(
    t,
    problem(400, "VALIDATION_FAILED", {
      errors: fieldErrors,
    }),
  );

  await assert.rejects(getWorkspaces(), (error) => {
    assert.ok(error instanceof ApiError);

    assert.equal(error.status, 400);
    assert.equal(error.code, "VALIDATION_FAILED");
    assert.equal(error.traceId, "workspace-listing-trace");
    assert.deepEqual(error.fieldErrors, fieldErrors);

    return true;
  });

  assert.equal(calls.length, 1);
});

for (const [status, code] of [
  [401, "UNAUTHORIZED"],
  [403, "FORBIDDEN"],
  [429, "RATE_LIMITED"],
  [500, "INTERNAL_ERROR"],
]) {
  test(`HTTP ${status} is propagated without automatic retry`, async (t) => {
    const headers = status === 429 ? { "Retry-After": "30" } : {};

    const calls = mockFetch(t, problem(status, code, {}, headers));

    await assert.rejects(getWorkspaces(), (error) => {
      assert.ok(error instanceof ApiError);

      assert.equal(error.status, status);
      assert.equal(error.code, code);

      if (status === 429) {
        assert.equal(error.retryAfterSeconds, 30);
      }

      return true;
    });

    assert.equal(calls.length, 1);
  });
}

test("network failures preserve the shared ApiError contract", async (t) => {
  const calls = mockFetch(t, new TypeError("Network failure"));

  await assert.rejects(getWorkspaces(), {
    name: "ApiError",
    status: 0,
    isNetworkError: true,
  });

  assert.equal(calls.length, 1);
});

test("listing requires HTTP 200", async (t) => {
  mockFetch(t, json(listing(), 201));

  await assert.rejects(getWorkspaces(), {
    name: "ApiError",
    status: 201,
    message: "Unexpected response status.",
  });
});

test("malformed JSON is rejected", async (t) => {
  mockFetch(
    t,
    new Response("{invalid", {
      status: 200,
      headers: {
        "Content-Type": "application/json",
      },
    }),
  );

  await assert.rejects(getWorkspaces(), {
    name: "ApiError",
    status: 200,
    message: "Unable to read the server response.",
  });
});

test("unexpected response format is rejected", async (t) => {
  mockFetch(
    t,
    new Response("<html>Error</html>", {
      status: 200,
      headers: {
        "Content-Type": "text/html",
      },
    }),
  );

  await assert.rejects(getWorkspaces(), {
    name: "ApiError",
    status: 200,
    message: "Unexpected response format.",
  });
});

for (const [label, response] of [
  [
    "page",
    listing({
      page: 2,
      items: [],
      totalItems: 0,
      totalPages: 0,
    }),
  ],
  ["page size", listing({ pageSize: 10 })],
]) {
  test(`listing rejects mismatched ${label}`, async (t) => {
    mockFetch(t, json(response));

    await assert.rejects(getWorkspaces(), {
      name: "ApiError",
      status: 200,
      message: "Unexpected workspace pagination response.",
    });
  });
}

test("parser rejects invalid pagination metadata", () => {
  for (const value of [
    null,
    [],
    {},
    listing({ items: null }),
    listing({ items: {} }),
    listing({ page: "1" }),
    listing({ page: 0 }),
    listing({ page: 2_147_483_648 }),
    listing({ pageSize: 0 }),
    listing({ pageSize: 101 }),
    listing({ totalItems: -1 }),
    listing({ totalItems: 2_147_483_648 }),
    listing({ totalItems: 1.5 }),
    listing({ totalPages: 0 }),
    listing({ totalPages: "1" }),

    listing({
      page: 2_147_483_647,
      pageSize: 100,
    }),

    listing({
      items: [workspace, otherWorkspace],
      pageSize: 1,
    }),

    listing({
      totalItems: 0,
      totalPages: 0,
    }),

    listing({ page: 2 }),
  ]) {
    assert.throws(() => parseWorkspaceListResponse(value, 200), {
      name: "ApiError",
      status: 200,
      message: "Unexpected workspace listing response.",
    });
  }
});

test("parser rejects the complete page if any workspace item is invalid", () => {
  for (const item of [
    null,
    { ...otherWorkspace, id: "invalid-id" },
    { ...otherWorkspace, currentUserRole: "superadmin" },
    { ...otherWorkspace, version: 0 },
    { ...otherWorkspace, createdAtUtc: "invalid-date" },
  ]) {
    assert.throws(
      () =>
        parseWorkspaceListResponse(
          listing({
            items: [workspace, item],
            totalItems: 2,
          }),
          200,
        ),
      {
        name: "ApiError",
        status: 200,
        message: "Unexpected workspace response.",
      },
    );
  }
});

test("parser rejects duplicate workspace identifiers", () => {
  const duplicate = {
    ...workspace,
    id: workspace.id.toUpperCase(),
  };

  assert.throws(
    () =>
      parseWorkspaceListResponse(
        listing({
          items: [workspace, duplicate],
          totalItems: 2,
        }),
        200,
      ),
    {
      name: "ApiError",
      status: 200,
      message: "Unexpected workspace listing response.",
    },
  );
});
