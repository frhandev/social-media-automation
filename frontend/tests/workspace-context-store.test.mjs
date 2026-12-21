import assert from "node:assert/strict";
import test from "node:test";

import storeModule from "../build/workspace-context-tests/workspace-context-store.js";

const { WorkspaceContextStore } = storeModule;

const workspaceA = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  name: "Workspace A",
  role: "owner",
};

const workspaceB = {
  id: "550e8400-e29b-41d4-a716-446655440001",
  name: "Workspace B",
  role: "admin",
};

const emptyContext = {
  contextVersion: 0,
  activeWorkspace: null,
};

function context(version, workspace) {
  return {
    contextVersion: version,
    activeWorkspace: workspace,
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

function csrf() {
  return json({
    csrfToken: "test-csrf-token",
  });
}

function deferred() {
  let resolve;
  let reject;

  const promise = new Promise((res, rej) => {
    resolve = res;
    reject = rej;
  });

  return { promise, resolve, reject };
}

function mockFetch(t, ...responses) {
  const calls = [];

  t.mock.method(globalThis, "fetch", async (url, options) => {
    calls.push({ url, options });

    assert.ok(responses.length > 0, "Unexpected fetch request");

    const next = responses.shift();

    if (next instanceof Error) {
      throw next;
    }

    return typeof next === "function" ? next(url, options) : next;
  });

  return calls;
}

async function waitFor(store, predicate) {
  if (predicate(store.getSnapshot())) {
    return;
  }

  await new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      unsubscribe();

      reject(new Error("Timed out waiting for store state"));
    }, 2000);

    const unsubscribe = store.subscribe(() => {
      if (predicate(store.getSnapshot())) {
        clearTimeout(timer);
        unsubscribe();
        resolve();
      }
    });
  });
}

async function waitUntilReady(store) {
  await waitFor(
    store,
    (snapshot) => snapshot.state.status === "ready" && !snapshot.pending,
  );
}

async function flush() {
  await new Promise((resolve) => setImmediate(resolve));
}

function createStore(t, revalidate = async () => {}) {
  const store = new WorkspaceContextStore(revalidate);

  t.after(() => store.stop());

  return store;
}

// 01 — No authenticated session.

test("CTX-S01: no session prevents context requests", async (t) => {
  const calls = mockFetch(t);
  const store = createStore(t);

  await store.refresh();

  assert.equal(await store.select(workspaceA.id), false);

  assert.equal(await store.clear(), false);

  assert.equal(calls.length, 0);
});

// 02 — Restore persisted context.

test("CTX-S02: authenticated session restores context", async (t) => {
  const calls = mockFetch(t, json(context(3, workspaceA)));

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.deepEqual(store.getSnapshot().state.data, context(3, workspaceA));

  assert.equal(calls.length, 1);
});

// 03 — Empty context is valid.

test("CTX-S03: empty context becomes ready", async (t) => {
  mockFetch(t, json(emptyContext));

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.deepEqual(store.getSnapshot().state.data, emptyContext);
});

// 04 — Same session identity does not reload.

test("CTX-S04: identical session does not duplicate requests", async (t) => {
  const calls = mockFetch(t, json(emptyContext));

  const store = createStore(t);
  const session = {};

  store.setSession(session);

  await waitUntilReady(store);

  store.setSession(session);

  assert.equal(calls.length, 1);
  assert.equal(store.belongsTo(session), true);
});

// 05 — Logout clears previous context.

test("CTX-S05: logout removes active workspace", async (t) => {
  mockFetch(t, json(context(1, workspaceA)));

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  store.setSession(null);

  const snapshot = store.getSnapshot();

  assert.equal(snapshot.state.status, "loading");
  assert.equal(snapshot.state.data, null);
  assert.equal(snapshot.pending, false);
  assert.equal(snapshot.error, null);
});

// 06 — Old response after logout.

test("CTX-S06: late response after logout is ignored", async (t) => {
  const response = deferred();

  const calls = mockFetch(t, () => response.promise);

  const store = createStore(t);

  store.setSession({});

  assert.equal(calls.length, 1);

  store.setSession(null);

  assert.equal(calls[0].options.signal.aborted, true);

  response.resolve(json(context(1, workspaceA)));

  await flush();

  assert.equal(store.getSnapshot().state.data, null);
});

// 07 — Previous session cannot overwrite a new one.

test("CTX-S07: previous session response is ignored", async (t) => {
  const oldResponse = deferred();

  mockFetch(t, () => oldResponse.promise, json(context(2, workspaceB)));

  const store = createStore(t);

  store.setSession({});
  store.setSession({});

  await waitUntilReady(store);

  oldResponse.resolve(json(context(1, workspaceA)));

  await flush();

  assert.deepEqual(store.getSnapshot().state.data, context(2, workspaceB));
});

// 08 — Successful workspace selection.

test("CTX-S08: selection updates context and version", async (t) => {
  mockFetch(t, json(emptyContext), csrf(), json(context(1, workspaceA)));

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.equal(await store.select(workspaceA.id), true);

  assert.deepEqual(store.getSnapshot().state.data, context(1, workspaceA));
});

// 09 — Concurrent selection is rejected.

test("CTX-S09: overlapping mutations are blocked", async (t) => {
  const mutation = deferred();

  const calls = mockFetch(
    t,
    json(emptyContext),
    csrf(),
    () => mutation.promise,
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const first = store.select(workspaceA.id);

  assert.equal(store.getSnapshot().pending, true);

  assert.equal(await store.select(workspaceB.id), false);

  mutation.resolve(json(context(1, workspaceA)));

  assert.equal(await first, true);
  assert.equal(calls.length, 3);
});

// 10 — Consecutive mutations use latest version.

test("CTX-S10: next mutation uses latest version", async (t) => {
  const calls = mockFetch(
    t,
    json(emptyContext),
    csrf(),
    json(context(1, workspaceA)),
    csrf(),
    json(context(2, workspaceB)),
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.equal(await store.select(workspaceA.id), true);

  assert.equal(await store.select(workspaceB.id), true);

  const headers = new Headers(calls[4].options.headers);

  assert.equal(headers.get("X-Workspace-Context-Version"), "1");

  assert.deepEqual(store.getSnapshot().state.data, context(2, workspaceB));
});

// 11 — Conflict reconciliation.

test("CTX-S11: HTTP 409 reloads authoritative context", async (t) => {
  const calls = mockFetch(
    t,
    json(context(1, workspaceA)),
    csrf(),
    json({ status: 409 }, 409),
    json(context(2, workspaceB)),
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.equal(await store.select(workspaceB.id), false);

  const snapshot = store.getSnapshot();

  assert.deepEqual(snapshot.state.data, context(2, workspaceB));

  assert.equal(snapshot.pending, false);

  assert.match(snapshot.error, /context changed/i);

  const mutations = calls.filter((call) => call.options.method === "PUT");

  assert.equal(mutations.length, 1);
});

// 12 — Mutation lock during reconciliation.

test("CTX-S12: reconciliation blocks new mutations", async (t) => {
  const recovery = deferred();

  mockFetch(
    t,
    json(context(1, workspaceA)),
    csrf(),
    json({ status: 409 }, 409),
    () => recovery.promise,
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const first = store.select(workspaceB.id);

  await waitFor(
    store,
    (snapshot) => snapshot.pending && snapshot.state.status === "loading",
  );

  assert.equal(await store.select(workspaceA.id), false);

  assert.equal(await store.clear(), false);

  recovery.resolve(json(context(2, workspaceB)));

  assert.equal(await first, false);

  assert.equal(store.getSnapshot().pending, false);
});

// 13 — Failed reconciliation.

test("CTX-S13: failed reconciliation hides uncertain context", async (t) => {
  mockFetch(
    t,
    json(context(1, workspaceA)),
    csrf(),
    json({ status: 409 }, 409),
    new TypeError("Network failure"),
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.equal(await store.select(workspaceB.id), false);

  const snapshot = store.getSnapshot();

  assert.equal(snapshot.state.status, "error");
  assert.equal(snapshot.state.data, null);
  assert.equal(snapshot.pending, false);
});

// 14 — Unauthorized context.

test("CTX-S14: HTTP 401 requests session revalidation", async (t) => {
  let revalidations = 0;

  mockFetch(t, json({ status: 401 }, 401));

  const store = createStore(t, async () => {
    revalidations++;
  });

  store.setSession({});

  await waitFor(store, (snapshot) => snapshot.state.status === "error");

  await flush();

  assert.equal(revalidations, 1);

  assert.equal(store.getSnapshot().state.data, null);
});

// 15 — Clear active workspace.

test("CTX-S15: clearing removes the active workspace", async (t) => {
  mockFetch(t, json(context(1, workspaceA)), csrf(), json(context(2, null)));

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  assert.equal(await store.clear(), true);

  assert.deepEqual(store.getSnapshot().state.data, context(2, null));
});

// 16 — Logout during mutation.

test("CTX-S16: logout invalidates pending mutation", async (t) => {
  const mutation = deferred();
  const mutationStarted = deferred();

  const calls = mockFetch(t, json(emptyContext), csrf(), () => {
    mutationStarted.resolve();
    return mutation.promise;
  });

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const selection = store.select(workspaceA.id);

  await mutationStarted.promise;

  store.setSession(null);

  assert.equal(calls[2].options.signal.aborted, true);

  mutation.resolve(json(context(1, workspaceA)));

  assert.equal(await selection, false);

  assert.equal(store.getSnapshot().state.data, null);

  assert.equal(store.getSnapshot().pending, false);
});

// 17 — Explicit recovery after a failed read.

test("CTX-S17: refresh recovers failed context", async (t) => {
  mockFetch(t, new TypeError("Network failure"), json(context(3, workspaceB)));

  const store = createStore(t);

  store.setSession({});

  await waitFor(store, (snapshot) => snapshot.state.status === "error");

  await store.refresh();

  assert.deepEqual(store.getSnapshot().state.data, context(3, workspaceB));

  assert.equal(store.getSnapshot().error, null);
});

test("CTX-S18: refresh preserves verified context until response", async (t) => {
  const response = deferred();

  const updated = {
    ...workspaceA,
    name: "Updated Workspace",
  };

  mockFetch(t, json(context(1, workspaceA)), () => response.promise);

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const refresh = store.refresh();

  assert.deepEqual(store.getSnapshot().state.data, context(1, workspaceA));

  response.resolve(json(context(1, updated)));

  await refresh;

  assert.deepEqual(store.getSnapshot().state.data, context(1, updated));
});

test("CTX-S19: failed refresh hides stale context", async (t) => {
  mockFetch(t, json(context(1, workspaceA)), new TypeError("Network failure"));

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  await store.refresh();

  const snapshot = store.getSnapshot();

  assert.equal(snapshot.state.status, "error");
  assert.equal(snapshot.state.data, null);
  assert.equal(snapshot.pending, false);
});

test("CTX-S20: selection supersedes pending refresh", async (t) => {
  const response = deferred();

  const calls = mockFetch(
    t,
    json(context(1, workspaceA)),
    () => response.promise,
    csrf(),
    json(context(2, workspaceB)),
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const refresh = store.refresh();

  assert.equal(await store.select(workspaceB.id), true);

  assert.equal(calls[1].options.signal.aborted, true);

  response.resolve(json(context(1, workspaceA)));

  await refresh;

  assert.deepEqual(store.getSnapshot().state.data, context(2, workspaceB));
});

test("CTX-S21: logout during refresh ignores old data", async (t) => {
  const response = deferred();

  mockFetch(t, json(context(1, workspaceA)), () => response.promise);

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const refresh = store.refresh();

  store.setSession(null);

  response.resolve(json(context(1, workspaceA)));

  await refresh;

  assert.equal(store.getSnapshot().state.data, null);
  assert.equal(store.getSnapshot().state.status, "loading");
});

test("CTX-S22: newer refresh supersedes older refresh", async (t) => {
  const oldResponse = deferred();

  const updated = {
    ...workspaceA,
    name: "Latest name",
  };

  mockFetch(
    t,
    json(context(1, workspaceA)),
    () => oldResponse.promise,
    json(context(1, updated)),
  );

  const store = createStore(t);

  store.setSession({});

  await waitUntilReady(store);

  const first = store.refresh();

  await store.refresh();

  oldResponse.resolve(json(context(1, workspaceA)));

  await first;

  assert.deepEqual(store.getSnapshot().state.data, context(1, updated));
});
