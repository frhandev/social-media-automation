import assert from "node:assert/strict";
import test from "node:test";

import loaderModule from "../build/workspace-listing-ui-tests/workspace-listing-loader.js";
import errors from "../build/workspace-listing-ui-tests/api/ApiError.js";

const {
  WorkspaceListingLoader,
  canLoadWorkspaceListing,
  describeListingFailure,
  selectListingState,
} = loaderModule;

const { ApiError } = errors;

const first = {
  page: 1,
  pageSize: 20,
};

const second = {
  page: 2,
  pageSize: 20,
};

const resized = {
  page: 1,
  pageSize: 12,
};

const workspace = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  name: "API Workspace",
  timeZone: "Europe/Istanbul",
  currentUserRole: "member",
  version: 2,
  createdAtUtc: "2026-12-16T09:00:00Z",
};

function response(request = first, overrides = {}) {
  return {
    items: [workspace],
    ...request,
    totalItems: 21,
    totalPages: Math.ceil(21 / request.pageSize),
    ...overrides,
  };
}

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

function mockFetch(t, ...responses) {
  const calls = [];

  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls.push({ url, options });

    assert.ok(responses.length > 0, "Unexpected fetch");

    const next = responses.shift();

    if (next instanceof Error) {
      throw next;
    }

    return typeof next === "function" ? next() : next;
  });

  return calls;
}

function deferred() {
  let resolve;
  let reject;

  const promise = new Promise((res, rej) => {
    resolve = res;
    reject = rej;
  });

  return {
    promise,
    resolve,
    reject,
  };
}

function authenticated(id = "user-a") {
  return {
    status: "authenticated",
    user: {
      id,
      fullName: "Test User",
      email: "test@example.test",
    },
  };
}

// 01 — Real API client integration.

test("loader uses the real API client for first, next and resized pages", async (t) => {
  const calls = mockFetch(
    t,
    json(response(first)),
    json(response(second)),
    json(response(resized)),
  );

  const loader = new WorkspaceListingLoader();

  for (const request of [first, second, resized]) {
    assert.deepEqual(await loader.start(request), {
      kind: "success",
      response: response(request),
    });
  }

  assert.deepEqual(
    calls.map((call) => call.url),
    [
      "/api/v1/workspaces?page=1&pageSize=20",
      "/api/v1/workspaces?page=2&pageSize=20",
      "/api/v1/workspaces?page=1&pageSize=12",
    ],
  );

  for (const { options } of calls) {
    assert.equal(options.method, "GET");
    assert.equal(options.credentials, "same-origin");
    assert.equal(options.cache, "no-store");
    assert.equal(options.redirect, "error");
    assert.equal(options.body, undefined);

    assert.ok(options.signal instanceof AbortSignal);

    const headers = new Headers(options.headers);

    assert.equal(headers.has("X-CSRF-TOKEN"), false);

    assert.equal(headers.has("X-Workspace-Id"), false);
  }
});

// 02 — Empty membership result.

test("valid empty membership result remains a success", async (t) => {
  const empty = response(first, {
    items: [],
    totalItems: 0,
    totalPages: 0,
  });

  mockFetch(t, json(empty));

  assert.deepEqual(await new WorkspaceListingLoader().start(first), {
    kind: "success",
    response: empty,
  });
});

// 03 — Out-of-range server result.

test("valid out-of-range server response remains a success", async (t) => {
  const request = {
    page: 9,
    pageSize: 20,
  };

  const empty = response(request, {
    items: [],
  });

  mockFetch(t, json(empty));

  assert.deepEqual(await new WorkspaceListingLoader().start(request), {
    kind: "success",
    response: empty,
  });
});

// 04 — Malformed response.

test("malformed response is a failure, never an empty list", async (t) => {
  mockFetch(
    t,
    json(
      response(first, {
        items: null,
      }),
    ),
  );

  const result = await new WorkspaceListingLoader().start(first);

  assert.equal(result.kind, "failure");
});

// 05 — Unexpected pagination.

test("mismatched pagination metadata is rejected by the API client", async (t) => {
  mockFetch(t, json(response(second)));

  const result = await new WorkspaceListingLoader().start(first);

  assert.equal(result.kind, "failure");
});

// 06–09 — HTTP failures.

for (const [status, recheckSession] of [
  [401, true],
  [403, false],
  [429, false],
  [500, false],
]) {
  test(`HTTP ${status} yields a sanitized failure without retry`, async (t) => {
    const calls = mockFetch(
      t,
      json(
        {
          status,
          detail: "private server diagnostic",
        },
        status,
      ),
    );

    const result = await new WorkspaceListingLoader().start(first);

    assert.equal(result.kind, "failure");

    assert.equal(result.recheckSession, recheckSession);

    assert.ok(!result.message.includes("private server diagnostic"));

    assert.equal(calls.length, 1);
  });
}

// 10 — Network error.

test("network failure produces a connection error", async (t) => {
  const calls = mockFetch(t, new TypeError("network failed"));

  assert.deepEqual(await new WorkspaceListingLoader().start(first), {
    kind: "failure",
    message: "Unable to connect to the server. Check your connection.",
    recheckSession: false,
  });

  assert.equal(calls.length, 1);
});

// 11 — Cancellation before execution.

test("cancelling before sender starts prevents any fetch", async (t) => {
  const calls = mockFetch(t);

  const loader = new WorkspaceListingLoader();

  const pending = loader.start(first);

  loader.cancel();

  assert.deepEqual(await pending, {
    kind: "cancelled",
  });

  assert.equal(calls.length, 0);
});

// 12 — Latest request wins.

test("new request cancels old request even when fetch ignores abort", async (t) => {
  const old = deferred();

  const calls = mockFetch(t, () => old.promise, json(response(resized)));

  const loader = new WorkspaceListingLoader();

  const a = loader.start(first);

  await Promise.resolve();

  const b = loader.start(resized);

  assert.deepEqual(await a, {
    kind: "cancelled",
  });

  assert.equal(calls[0].options.signal.aborted, true);

  assert.deepEqual(await b, {
    kind: "success",
    response: response(resized),
  });

  old.resolve(json(response(first)));

  await new Promise((resolve) => setImmediate(resolve));

  assert.equal(calls.length, 2);
});

// 13 — Late rejected request.

test("late failure from superseded sender cannot replace the newer success", async () => {
  const old = deferred();

  const loader = new WorkspaceListingLoader();

  const a = loader.start(first, () => old.promise);

  await Promise.resolve();

  const b = loader.start(second, async () => response(second));

  assert.deepEqual(await a, {
    kind: "cancelled",
  });

  assert.deepEqual(await b, {
    kind: "success",
    response: response(second),
  });

  old.reject(new Error("old failure"));

  await new Promise((resolve) => setImmediate(resolve));
});

// 14 — Immediate cancellation.

test("cancel resolves immediately for a sender that never settles", async () => {
  const loader = new WorkspaceListingLoader();

  let signal;

  const pending = loader.start(first, (_request, s) => {
    signal = s;

    return new Promise(() => {});
  });

  await Promise.resolve();

  loader.cancel();
  loader.cancel();

  assert.deepEqual(await pending, {
    kind: "cancelled",
  });

  assert.equal(signal.aborted, true);
});

// 15 — Timeout and recovery.

test("timeout aborts an unresponsive sender and permits a new request", async () => {
  const loader = new WorkspaceListingLoader(10);

  let signal;

  const pending = loader.start(first, (_request, s) => {
    signal = s;

    return new Promise(() => {});
  });

  assert.deepEqual(await pending, {
    kind: "failure",
    message: "The workspace request timed out. Please try again.",
    recheckSession: false,
  });

  assert.equal(signal.aborted, true);

  assert.deepEqual(await loader.start(second, async () => response(second)), {
    kind: "success",
    response: response(second),
  });
});

// 16 — Manual retry.

test("explicit retry after a failure reuses the requested page", async (t) => {
  const calls = mockFetch(
    t,
    json({ status: 500 }, 500),
    json(response(second)),
  );

  const loader = new WorkspaceListingLoader();

  assert.equal((await loader.start(second)).kind, "failure");

  assert.deepEqual(await loader.start(second), {
    kind: "success",
    response: response(second),
  });

  assert.equal(calls.length, 2);

  assert.equal(calls[0].url, calls[1].url);
});

// 17 — Session-aware fetching.

test("listing requires the same authenticated user and no session mutation", () => {
  const session = authenticated();

  assert.equal(canLoadWorkspaceListing(session, null, "user-a"), true);

  assert.equal(canLoadWorkspaceListing(session, null, "user-b"), false);

  for (const action of ["login", "logout"]) {
    assert.equal(canLoadWorkspaceListing(session, action, "user-a"), false);
  }

  for (const status of ["loading", "anonymous", "error"]) {
    assert.equal(
      canLoadWorkspaceListing(
        {
          status,
          user: null,
        },
        null,
        "user-a",
      ),
      false,
    );
  }
});

// 18 — Stale response protection.

test("only matching request and session references expose a completed response", () => {
  const session = authenticated();

  const completed = {
    request: first,
    session,
    result: {
      kind: "success",
      response: response(first),
    },
  };

  assert.deepEqual(selectListingState(null, first, session), {
    kind: "loading",
  });

  assert.deepEqual(
    selectListingState(completed, first, session),
    completed.result,
  );

  assert.deepEqual(selectListingState(completed, second, session), {
    kind: "loading",
  });

  assert.deepEqual(selectListingState(completed, { ...first }, session), {
    kind: "loading",
  });

  assert.deepEqual(selectListingState(completed, first, authenticated()), {
    kind: "loading",
  });

  assert.deepEqual(
    selectListingState(completed, first, authenticated("user-b")),
    { kind: "loading" },
  );
});

// 19 — Stale failure protection.

test("old failure is not rendered after request or session changes", () => {
  const session = authenticated();

  const completed = {
    request: first,
    session,
    result: describeListingFailure(new ApiError("unauthorized", 401)),
  };

  assert.deepEqual(
    selectListingState(completed, first, session),
    completed.result,
  );

  assert.deepEqual(selectListingState(completed, { ...first }, session), {
    kind: "loading",
  });

  assert.deepEqual(selectListingState(completed, first, authenticated()), {
    kind: "loading",
  });
});

// 20 — Sanitized unexpected errors.

test("unexpected errors do not expose exception messages", () => {
  const result = describeListingFailure(new Error("private stack details"));

  assert.equal(result.kind, "failure");
  assert.equal(result.recheckSession, false);

  assert.ok(!result.message.includes("private stack details"));
});

// Task 25.02.10 - Additional frontend regression tests.

// FE-01 - Three overlapping requests.

test("three overlapping requests retain only the latest result", async () => {
  const loader = new WorkspaceListingLoader();

  const oldFirst = deferred();
  const oldSecond = deferred();
  const latest = deferred();

  const third = {
    page: 3,
    pageSize: 20,
  };

  const signals = [];

  const a = loader.start(first, (_request, signal) => {
    signals.push(signal);
    return oldFirst.promise;
  });

  await Promise.resolve();

  const b = loader.start(second, (_request, signal) => {
    signals.push(signal);
    return oldSecond.promise;
  });

  await Promise.resolve();

  const c = loader.start(third, (_request, signal) => {
    signals.push(signal);
    return latest.promise;
  });

  await Promise.resolve();

  assert.deepEqual(await a, {
    kind: "cancelled",
  });

  assert.deepEqual(await b, {
    kind: "cancelled",
  });

  assert.equal(signals.length, 3);
  assert.equal(signals[0].aborted, true);
  assert.equal(signals[1].aborted, true);
  assert.equal(signals[2].aborted, false);

  latest.resolve(response(third, {
    totalItems: 41,
    totalPages: 3,
  }));

  assert.deepEqual(await c, {
    kind: "success",
    response: response(third, {
      totalItems: 41,
      totalPages: 3,
    }),
  });

  oldSecond.resolve(response(second));
  oldFirst.resolve(response(first));

  await new Promise((resolve) => setImmediate(resolve));

  assert.equal(signals[2].aborted, false);
});

// FE-02 - Old success while latest request is pending.

test("superseded success cannot finish an active newer request", async () => {
  const loader = new WorkspaceListingLoader();

  const old = deferred();
  const latest = deferred();

  let latestSettled = false;

  const a = loader.start(first, () => old.promise);

  await Promise.resolve();

  const b = loader.start(second, () => latest.promise);

  void b.then(() => {
    latestSettled = true;
  });

  await Promise.resolve();

  assert.deepEqual(await a, {
    kind: "cancelled",
  });

  old.resolve(response(first));

  await new Promise((resolve) => setImmediate(resolve));

  assert.equal(latestSettled, false);

  latest.resolve(response(second));

  assert.deepEqual(await b, {
    kind: "success",
    response: response(second),
  });
});

// FE-03 - Old failure while latest request is pending.

test("superseded failure cannot finish an active newer request", async () => {
  const loader = new WorkspaceListingLoader();

  const old = deferred();
  const latest = deferred();

  let latestSettled = false;

  const a = loader.start(first, () => old.promise);

  await Promise.resolve();

  const b = loader.start(second, () => latest.promise);

  void b.then(() => {
    latestSettled = true;
  });

  await Promise.resolve();

  assert.deepEqual(await a, {
    kind: "cancelled",
  });

  old.reject(new ApiError("old unauthorized response", 401));

  await new Promise((resolve) => setImmediate(resolve));

  assert.equal(latestSettled, false);

  latest.resolve(response(second));

  assert.deepEqual(await b, {
    kind: "success",
    response: response(second),
  });
});

// FE-04 - Independent loader instances.

test("cancelling one loader does not cancel another loader", async () => {
  const loaderA = new WorkspaceListingLoader();
  const loaderB = new WorkspaceListingLoader();

  const pendingA = deferred();
  const pendingB = deferred();

  let signalA;
  let signalB;

  const a = loaderA.start(first, (_request, signal) => {
    signalA = signal;
    return pendingA.promise;
  });

  const b = loaderB.start(second, (_request, signal) => {
    signalB = signal;
    return pendingB.promise;
  });

  await Promise.resolve();

  loaderA.cancel();

  assert.deepEqual(await a, {
    kind: "cancelled",
  });

  assert.equal(signalA.aborted, true);
  assert.equal(signalB.aborted, false);

  pendingB.resolve(response(second));

  assert.deepEqual(await b, {
    kind: "success",
    response: response(second),
  });

  pendingA.resolve(response(first));

  await new Promise((resolve) => setImmediate(resolve));
});

// FE-05 - Cancellation after completion.

test("cancel after success does not abort the completed request", async () => {
  const loader = new WorkspaceListingLoader();

  let completedSignal;

  const result = await loader.start(first, async (_request, signal) => {
    completedSignal = signal;
    return response(first);
  });

  assert.deepEqual(result, {
    kind: "success",
    response: response(first),
  });

  loader.cancel();
  loader.cancel();

  assert.equal(completedSignal.aborted, false);

  assert.deepEqual(
    await loader.start(second, async () => response(second)),
    {
      kind: "success",
      response: response(second),
    },
  );
});

// FE-06 - Synchronous sender failure.

test("synchronous sender exception is sanitized and permits recovery", async () => {
  const loader = new WorkspaceListingLoader();

  const result = await loader.start(first, () => {
    throw new Error("private synchronous diagnostic");
  });

  assert.deepEqual(result, {
    kind: "failure",
    message: "Unable to load workspaces. Please try again.",
    recheckSession: false,
  });

  assert.deepEqual(
    await loader.start(first, async () => response(first)),
    {
      kind: "success",
      response: response(first),
    },
  );
});

// FE-07 - Late success after timeout.

test("late success after timeout cannot finish a replacement request", async () => {
  const loader = new WorkspaceListingLoader(100);

  const expired = deferred();
  const latest = deferred();

  let expiredSignal;
  let latestSettled = false;

  const a = loader.start(first, (_request, signal) => {
    expiredSignal = signal;
    return expired.promise;
  });

  assert.deepEqual(await a, {
    kind: "failure",
    message: "The workspace request timed out. Please try again.",
    recheckSession: false,
  });

  assert.equal(expiredSignal.aborted, true);

  const b = loader.start(second, () => latest.promise);

  void b.then(() => {
    latestSettled = true;
  });

  expired.resolve(response(first));

  await new Promise((resolve) => setImmediate(resolve));

  assert.equal(latestSettled, false);

  latest.resolve(response(second));

  assert.deepEqual(await b, {
    kind: "success",
    response: response(second),
  });
});

// FE-08 - Late failure after timeout.

test("late unauthorized failure after timeout cannot replace a new result", async () => {
  const loader = new WorkspaceListingLoader(100);

  const expired = deferred();

  const a = loader.start(first, () => expired.promise);

  assert.equal((await a).kind, "failure");

  const result = await loader.start(
    second,
    async () => response(second),
  );

  assert.deepEqual(result, {
    kind: "success",
    response: response(second),
  });

  expired.reject(new ApiError("expired unauthorized response", 401));

  await new Promise((resolve) => setImmediate(resolve));

  assert.deepEqual(
    await loader.start(resized, async () => response(resized)),
    {
      kind: "success",
      response: response(resized),
    },
  );
});

// FE-09 - Logout invalidates previously completed data.

test("completed listing data is hidden when session becomes anonymous", async () => {
  const loader = new WorkspaceListingLoader();

  const session = authenticated();

  const result = await loader.start(
    first,
    async () => response(first),
  );

  const completed = {
    request: first,
    session,
    result,
  };

  const anonymous = {
    status: "anonymous",
    user: null,
  };

  assert.equal(
    canLoadWorkspaceListing(anonymous, null, "user-a"),
    false,
  );

  assert.deepEqual(
    selectListingState(completed, first, anonymous),
    {
      kind: "loading",
    },
  );

  assert.equal(
    canLoadWorkspaceListing(session, "logout", "user-a"),
    false,
  );
});

// FE-10 - Account switching with late old response.

test("account switch hides a late response associated with the old session", async () => {
  const loader = new WorkspaceListingLoader();

  const oldSession = authenticated("user-a");
  const newSession = authenticated("user-b");

  const old = deferred();

  const pending = loader.start(first, () => old.promise);

  await Promise.resolve();

  assert.equal(
    canLoadWorkspaceListing(newSession, null, "user-a"),
    false,
  );

  assert.equal(
    canLoadWorkspaceListing(newSession, null, "user-b"),
    true,
  );

  old.resolve(response(first));

  const oldResult = await pending;

  assert.equal(oldResult.kind, "success");

  const oldCompleted = {
    request: first,
    session: oldSession,
    result: oldResult,
  };

  assert.deepEqual(
    selectListingState(oldCompleted, first, newSession),
    {
      kind: "loading",
    },
  );

  const newResponse = response(first, {
    items: [],
    totalItems: 0,
    totalPages: 0,
  });

  const newResult = await loader.start(
    first,
    async () => newResponse,
  );

  const newCompleted = {
    request: first,
    session: newSession,
    result: newResult,
  };

  assert.deepEqual(
    selectListingState(newCompleted, first, newSession),
    {
      kind: "success",
      response: newResponse,
    },
  );
});
