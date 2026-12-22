import assert from "node:assert/strict";
import test from "node:test";
import sessionModule from "../build/auth-session-tests/lib/auth-session.js";
import errors from "../build/auth-session-tests/lib/api/ApiError.js";
const {
  AuthSessionStore,
  INITIAL_SESSION,
  getInitials,
  sessionIdentity,
  isSessionSignal,
  SESSION_CHANGED,
} = sessionModule;
const { ApiError } = errors;
const alice = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  fullName: "Alice Morgan",
  email: "alice@example.test",
  emailConfirmed: false,
};
const bob = {
  ...alice,
  id: "550e8400-e29b-41d4-a716-446655440001",
  fullName: "Bob Lee",
  email: "bob@example.test",
};
const credentials = { email: alice.email, password: "ExamplePass123!" };
const deferred = () => {
  let resolve, reject;
  const promise = new Promise((a, b) => {
    resolve = a;
    reject = b;
  });
  return { promise, resolve, reject };
};
const tick = () => new Promise((resolve) => setImmediate(resolve));
function fixture(
  t,
  overrides = {},
  readTimeout = 10000,
  mutationTimeout = 20000,
) {
  const calls = { read: [], login: [], logout: [], broadcast: 0 };
  const store = new AuthSessionStore(
    {
      getCurrentUser: (s) => {
        calls.read.push(s);
        return overrides.getCurrentUser?.(s) ?? Promise.resolve(null);
      },
      login: (r, s) => {
        calls.login.push([r, s]);
        return overrides.login?.(r, s) ?? Promise.resolve(alice);
      },
      logout: (s) => {
        calls.logout.push(s);
        return overrides.logout?.(s) ?? Promise.resolve();
      },
    },
    () => {
      calls.broadcast++;
      overrides.announce?.();
    },
    readTimeout,
    mutationTimeout,
  );
  t.after(() => store.stop());
  return { store, calls };
}
const status = (store) => store.getSnapshot().session.status;
const user = (store) => store.getSnapshot().session.user;

test("initial server snapshot is stable and contains no identity", (t) => {
  const { store, calls } = fixture(t);
  assert.equal(store.getServerSnapshot(), INITIAL_SESSION);
  assert.equal(store.getSnapshot(), INITIAL_SESSION);
  assert.equal(calls.read.length, 0);
});
test("initial 200 restores real identity", async (t) => {
  const { store } = fixture(t, { getCurrentUser: async () => alice });
  await store.start();
  assert.equal(status(store), "authenticated");
  assert.deepEqual(user(store), alice);
});
test("initial null represents backend 401", async (t) => {
  const { store } = fixture(t);
  await store.start();
  assert.equal(status(store), "anonymous");
  assert.equal(user(store), null);
});
for (const code of [0, 403, 503])
  test(`failed session check ${code} stays error, not anonymous`, async (t) => {
    const { store } = fixture(t, {
      getCurrentUser: async () => {
        throw new ApiError("internal", code);
      },
    });
    await store.start();
    assert.equal(status(store), "error");
    assert.equal(user(store), null);
  });
test("subscribe publishes changes and unsubscribes", async (t) => {
  const { store } = fixture(t);
  const snapshots = [];
  const off = store.subscribe(() => snapshots.push(store.getSnapshot()));
  await store.start();
  assert.deepEqual(
    snapshots.map((x) => x.session.status),
    ["loading", "anonymous"],
  );
  off();
  await store.refresh();
  assert.equal(snapshots.length, 2);
});
test("ordinary reads are single-flight", async (t) => {
  const d = deferred();
  const { store, calls } = fixture(t, { getCurrentUser: () => d.promise });
  const a = store.start(),
    b = store.refresh();
  assert.equal(a, b);
  await tick();
  assert.equal(calls.read.length, 1);
  d.resolve(alice);
  await a;
  assert.deepEqual(user(store), alice);
});
test("invalidation supersedes pending read and discards stale success", async (t) => {
  const first = deferred(),
    second = deferred();
  let n = 0;
  const { store, calls } = fixture(t, {
    getCurrentUser: () => (++n === 1 ? first.promise : second.promise),
  });
  const a = store.start();
  await tick();
  const b = store.invalidate();
  await tick();
  assert.equal(calls.read[0].aborted, true);
  second.resolve(bob);
  await b;
  first.resolve(alice);
  await a;
  assert.deepEqual(user(store), bob);
});
test("stale read failure cannot overwrite newer identity", async (t) => {
  const first = deferred();
  let n = 0;
  const { store } = fixture(t, {
    getCurrentUser: () => (++n === 1 ? first.promise : Promise.resolve(bob)),
  });
  const a = store.start();
  await tick();
  await store.invalidate();
  first.reject(new Error("old"));
  await a;
  assert.deepEqual(user(store), bob);
});
test("revalidation removes identity when the server reports no session", async (t) => {
  let current = alice;
  const { store } = fixture(t, { getCurrentUser: async () => current });
  await store.start();
  current = null;
  await store.refresh();
  assert.equal(status(store), "anonymous");
  assert.equal(user(store), null);
});
test("network failure removes stale identity; explicit retry recovers", async (t) => {
  let fail = false;
  const { store } = fixture(t, {
    getCurrentUser: async () => {
      if (fail) throw new Error("offline");
      return alice;
    },
  });
  await store.start();
  fail = true;
  await store.refresh();
  assert.equal(status(store), "error");
  assert.equal(user(store), null);
  fail = false;
  await store.refresh();
  assert.deepEqual(user(store), alice);
});
test("login publishes validated response and broadcasts once", async (t) => {
  const { store, calls } = fixture(t);
  await store.start();
  const result = await store.signIn(credentials);
  assert.deepEqual(result, alice);
  assert.deepEqual(user(store), alice);
  assert.equal(store.getSnapshot().action, null);
  assert.equal(calls.broadcast, 1);
  assert.deepEqual(calls.login[0][0], credentials);
});
test("in-flight restoration cannot overwrite successful login", async (t) => {
  const d = deferred();
  const { store, calls } = fixture(t, { getCurrentUser: () => d.promise });
  const p = store.start();
  await tick();
  await store.signIn(credentials);
  assert.ok(calls.read[0].aborted);
  d.resolve(null);
  await p;
  assert.deepEqual(user(store), alice);
});
test("login and logout mutations cannot overlap", async (t) => {
  const d = deferred();
  const { store, calls } = fixture(t, { login: () => d.promise });
  await store.start();
  const p = store.signIn(credentials);
  assert.equal(store.getSnapshot().action, "login");
  await assert.rejects(store.signOut());
  await assert.rejects(store.signIn(credentials));
  assert.equal(calls.login.length, 1);
  assert.equal(calls.logout.length, 0);
  d.resolve(alice);
  await p;
});
test("successful logout clears identity and announces change", async (t) => {
  const { store, calls } = fixture(t, { getCurrentUser: async () => alice });
  await store.start();
  await store.signOut();
  assert.equal(status(store), "anonymous");
  assert.equal(user(store), null);
  assert.equal(calls.broadcast, 1);
  assert.equal(calls.logout.length, 1);
});
test("logout cancels and supersedes stale authenticated read", async (t) => {
  const d = deferred();
  let n = 0;
  const { store, calls } = fixture(t, {
    getCurrentUser: () => (++n === 1 ? Promise.resolve(alice) : d.promise),
  });
  await store.start();
  const p = store.refresh();
  await tick();
  await store.signOut();
  assert.equal(calls.read[1].aborted, true);
  d.resolve(alice);
  await p;
  assert.equal(status(store), "anonymous");
});
for (const code of [401, 429, 503, 0])
  test(`failed login ${code} propagates original error and rechecks existing session`, async (t) => {
    const err = new ApiError("failure", code);
    const { store, calls } = fixture(t, {
      getCurrentUser: async () => bob,
      login: async () => {
        throw err;
      },
    });
    await store.start();
    await assert.rejects(store.signIn(credentials), (e) => e === err);
    await tick();
    assert.deepEqual(user(store), bob);
    assert.equal(calls.login.length, 1);
    assert.equal(calls.read.length, 2);
  });
test("failed logout is not falsely reported as successful", async (t) => {
  const err = new ApiError("failure", 503);
  const { store, calls } = fixture(t, {
    getCurrentUser: async () => alice,
    logout: async () => {
      throw err;
    },
  });
  await store.start();
  await assert.rejects(store.signOut(), (e) => e === err);
  await store.refresh();
  assert.deepEqual(user(store), alice);
  assert.equal(calls.logout.length, 1);
});
test("failed logout with subsequent 401 is reconciled to anonymous", async (t) => {
  let n = 0;
  const { store } = fixture(t, {
    getCurrentUser: async () => (++n === 1 ? alice : null),
    logout: async () => {
      throw new ApiError("unauthorized", 401);
    },
  });
  await store.start();
  await assert.rejects(store.signOut());
  await store.refresh();
  assert.equal(status(store), "anonymous");
});
test("invalidation during mutation schedules post-mutation check", async (t) => {
  const d = deferred();
  let n = 0;
  const { store, calls } = fixture(t, {
    getCurrentUser: async () => (++n === 1 ? null : bob),
    login: () => d.promise,
  });
  await store.start();
  const p = store.signIn(credentials);
  await store.invalidate();
  assert.equal(calls.read.length, 1);
  d.resolve(alice);
  await p;
  await store.refresh();
  assert.deepEqual(user(store), bob);
  assert.equal(calls.read.length, 2);
});
test("local recovery notification broadcasts and revalidates without sending identity", async (t) => {
  let current = alice;
  const { store, calls } = fixture(t, { getCurrentUser: async () => current });
  await store.start();
  current = { ...alice, emailConfirmed: true };
  store.notifySessionChanged();
  await store.refresh();
  assert.equal(user(store).emailConfirmed, true);
  assert.equal(calls.broadcast, 1);
});
test("remote invalidation does not rebroadcast", async (t) => {
  const { store, calls } = fixture(t);
  await store.start();
  await store.invalidate();
  assert.equal(calls.broadcast, 0);
});
test("channel failure does not break successful login", async (t) => {
  const { store } = fixture(t, {
    announce: () => {
      throw new Error("closed");
    },
  });
  await store.start();
  await store.signIn(credentials);
  assert.equal(status(store), "authenticated");
});
test("only exact non-sensitive channel message is accepted", () => {
  assert.equal(isSessionSignal(SESSION_CHANGED), true);
  for (const value of [
    null,
    {},
    alice,
    "login",
    "logout",
    { type: SESSION_CHANGED },
  ])
    assert.equal(isSessionSignal(value), false);
});
test("pre-aborted form signal sends no mutation", async (t) => {
  const { store, calls } = fixture(t);
  await store.start();
  const controller = new AbortController();
  controller.abort();
  await assert.rejects(store.signIn(credentials, controller.signal));
  assert.equal(calls.login.length, 0);
});
test("caller cancellation aborts login and triggers revalidation", async (t) => {
  const { store, calls } = fixture(t, {
    login: (_, s) =>
      new Promise((_, reject) =>
        s.addEventListener("abort", () => reject(s.reason), { once: true }),
      ),
  });
  await store.start();
  const c = new AbortController();
  const p = store.signIn(credentials, c.signal);
  c.abort();
  await assert.rejects(p);
  await tick();
  assert.equal(calls.login[0][1].aborted, true);
  assert.equal(calls.read.length, 2);
});
test("abandoned login success is reconciled without assuming rollback", async (t) => {
  const d = deferred();
  let n = 0;
  const { store } = fixture(t, {
    getCurrentUser: async () => (++n === 1 ? null : alice),
    login: () => d.promise,
  });
  await store.start();
  const c = new AbortController();
  const p = store.signIn(credentials, c.signal);
  c.abort();
  d.resolve(alice);
  await assert.rejects(p);
  await store.refresh();
  assert.deepEqual(user(store), alice);
});
test("stop invalidates old reads, restart works like Strict Mode", async (t) => {
  const d = deferred();
  let n = 0;
  const { store, calls } = fixture(t, {
    getCurrentUser: () => (++n === 1 ? d.promise : Promise.resolve(bob)),
  });
  const first = store.start();
  await tick();
  store.stop();
  assert.ok(calls.read[0].aborted);
  await store.start();
  d.resolve(alice);
  await first;
  assert.deepEqual(user(store), bob);
});
test("stop aborts active mutation and suppresses stale completion", async (t) => {
  const d = deferred();
  const { store, calls } = fixture(t, { login: () => d.promise });
  await store.start();
  const p = store.signIn(credentials);
  store.stop();
  assert.equal(calls.login[0][1].aborted, true);
  await store.start();
  d.resolve(alice);
  await assert.rejects(p);
  assert.equal(status(store), "anonymous");
  assert.equal(calls.broadcast, 0);
});
test("read timeout hides identity even when transport ignores abort", async (t) => {
  const d = deferred();
  const { store, calls } = fixture(t, { getCurrentUser: () => d.promise }, 15);
  const p = store.start();
  await new Promise((r) => setTimeout(r, 40));
  assert.equal(status(store), "error");
  assert.ok(calls.read[0].aborted);
  d.resolve(alice);
  await p;
  assert.equal(status(store), "error");
});
test("mutation timeout cancels a responsive transport and reconciles", async (t) => {
  const { store, calls } = fixture(
    t,
    {
      logout: (s) =>
        new Promise((_, reject) =>
          s.addEventListener("abort", () => reject(s.reason), { once: true }),
        ),
    },
    10000,
    15,
  );
  await store.start();
  await assert.rejects(store.signOut());
  await tick();
  assert.ok(calls.logout[0].aborted);
  assert.equal(calls.read.length, 2);
});
test("no reads or mutations while stopped", async (t) => {
  const { store, calls } = fixture(t);
  await store.refresh();
  await assert.rejects(store.signIn(credentials));
  await assert.rejects(store.signOut());
  assert.equal(calls.read.length + calls.login.length + calls.logout.length, 0);
});
test("initials handle spaces, one name and Unicode", () => {
  assert.equal(getInitials(" Alice  Morgan "), "AM");
  assert.equal(getInitials("Alex"), "A");
  assert.equal(getInitials("علي محمد"), "عم");
  assert.equal(getInitials(" "), "?");
});
test("identity projection never invents a mock user", () => {
  for (const status of ["loading", "anonymous", "error"]) {
    const i = sessionIdentity({ status, user: null });
    assert.equal(i.initials, "?");
    assert.notEqual(i.name, "Alex Morgan");
    assert.notEqual(i.email, alice.email);
  }
  assert.deepEqual(sessionIdentity({ status: "authenticated", user: alice }), {
    name: alice.fullName,
    email: alice.email,
    initials: "AM",
  });
});

test("two stores share only an invalidation signal and recheck after logout", async (t) => {
  let current = alice;
  const first = fixture(t, {
    getCurrentUser: async () => current,
    logout: async () => {
      current = null;
    },
  });
  const second = fixture(t, { getCurrentUser: async () => current });
  first.store.setAnnouncer(() => {
    if (isSessionSignal(SESSION_CHANGED)) void second.store.invalidate();
  });
  await first.store.start();
  await second.store.start();
  assert.deepEqual(user(second.store), alice);
  await first.store.signOut();
  await tick();
  assert.equal(status(first.store), "anonymous");
  assert.equal(status(second.store), "anonymous");
  assert.equal(second.calls.broadcast, 0);
});

test("background refresh preserves authenticated snapshot while pending", async (t) => {
  const pending = deferred();

  let reads = 0;

  const { store } = fixture(t, {
    getCurrentUser: () =>
      ++reads === 1 ? Promise.resolve(alice) : pending.promise,
  });

  await store.start();

  const before = store.getSnapshot();

  const refresh = store.refresh();

  await tick();

  assert.equal(status(store), "authenticated");

  assert.strictEqual(store.getSnapshot(), before);

  pending.resolve({ ...alice });

  await refresh;

  assert.strictEqual(store.getSnapshot(), before);
});

test("unchanged user refresh does not notify subscribers", async (t) => {
  const { store, calls } = fixture(t, {
    getCurrentUser: async () => ({ ...alice }),
  });

  await store.start();

  const before = store.getSnapshot().session;

  let notifications = 0;

  const unsubscribe = store.subscribe(() => {
    notifications++;
  });

  t.after(unsubscribe);

  await store.refresh();

  assert.equal(calls.read.length, 2);

  assert.equal(notifications, 0);

  assert.strictEqual(store.getSnapshot().session, before);
});

test("background refresh publishes changed email confirmation", async (t) => {
  let current = { ...alice };

  const { store } = fixture(t, {
    getCurrentUser: async () => current,
  });

  await store.start();

  const before = store.getSnapshot().session;

  current = {
    ...alice,
    emailConfirmed: true,
  };

  await store.refresh();

  assert.equal(user(store).emailConfirmed, true);

  assert.notStrictEqual(store.getSnapshot().session, before);
});

test("background refresh replaces a different authenticated user", async (t) => {
  let current = alice;

  const { store } = fixture(t, {
    getCurrentUser: async () => current,
  });

  await store.start();

  const before = store.getSnapshot().session;

  current = bob;

  await store.refresh();

  assert.equal(status(store), "authenticated");

  assert.deepEqual(user(store), bob);

  assert.notStrictEqual(store.getSnapshot().session, before);
});

test("forced invalidation clears authenticated identity while pending", async (t) => {
  const pending = deferred();

  let reads = 0;

  const { store } = fixture(t, {
    getCurrentUser: () =>
      ++reads === 1 ? Promise.resolve(alice) : pending.promise,
  });

  await store.start();

  const before = store.getSnapshot().session;

  const refresh = store.invalidate();

  assert.equal(status(store), "loading");

  assert.equal(user(store), null);

  await tick();

  pending.resolve({ ...alice });

  await refresh;

  assert.equal(status(store), "authenticated");

  assert.deepEqual(user(store), alice);

  assert.notStrictEqual(store.getSnapshot().session, before);
});

test("unchanged authenticated session emits a revalidation notification", async (t) => {
  const { store } = fixture(t, {
    getCurrentUser: async () => ({ ...alice }),
  });

  await store.start();

  const before = store.getSnapshot();

  let revalidations = 0;

  const unsubscribe = store.subscribeRevalidated(() => {
    revalidations++;
  });

  t.after(unsubscribe);

  await store.refresh();

  assert.equal(revalidations, 1);

  assert.strictEqual(store.getSnapshot(), before);

  unsubscribe();

  await store.refresh();

  assert.equal(revalidations, 1);
});

test("failed authentication check does not emit revalidation notification", async (t) => {
  let current = alice;

  const { store } = fixture(t, {
    getCurrentUser: async () => current,
  });

  await store.start();

  let revalidations = 0;

  const unsubscribe = store.subscribeRevalidated(() => {
    revalidations++;
  });

  t.after(unsubscribe);

  current = null;

  await store.refresh();

  assert.equal(revalidations, 0);
  assert.equal(status(store), "anonymous");
});
