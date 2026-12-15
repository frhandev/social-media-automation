import assert from "node:assert/strict";
import test from "node:test";

import submissionModule from "../build/workspace-form-tests/lib/workspace-submission.js";
import errors from "../build/workspace-form-tests/lib/api/ApiError.js";

const { WorkspaceSubmission } = submissionModule;

const { ApiError } = errors;

const request = {
  name: "Test Workspace",
  timeZone: "Europe/Istanbul",
};

const workspace = {
  id: "550e8400-e29b-41d4-a716-446655440000",
  name: "Test Workspace",
  timeZone: "Europe/Istanbul",
  currentUserRole: "owner",
  version: 1,
  createdAtUtc: "2026-12-15T14:00:00Z",
};

// 01 — Successful creation.

test("successful creation returns the response and locks submission", async () => {
  const submission = new WorkspaceSubmission();

  const result = await submission.start(request, async (payload, signal) => {
    assert.deepEqual(payload, request);
    assert.ok(signal instanceof AbortSignal);

    return workspace;
  });

  assert.deepEqual(result, {
    kind: "success",
    workspace,
  });

  assert.equal(submission.start(request), null);
});

// 02 — Concurrent submissions.

test("duplicate submission is blocked while request is pending", async () => {
  const submission = new WorkspaceSubmission();

  let resolve;

  let calls = 0;

  const first = submission.start(request, () => {
    calls++;

    return new Promise((done) => {
      resolve = done;
    });
  });

  const second = submission.start(request, async () => {
    calls++;
    return workspace;
  });

  assert.equal(second, null);
  assert.equal(calls, 1);

  resolve(workspace);

  assert.equal((await first).kind, "success");
});

// 03 — Definitive validation rejection.

test("400 rejection permits corrected submission", async () => {
  const submission = new WorkspaceSubmission();

  const rejected = await submission.start(request, async () => {
    throw new ApiError("raw", 400, {
      errors: {
        name: ["Invalid name"],
      },
    });
  });

  assert.equal(rejected.kind, "failure");

  assert.equal(rejected.failure.outcome, "rejected");

  const corrected = await submission.start(
    {
      ...request,
      name: "Corrected Workspace",
    },
    async () => ({
      ...workspace,
      name: "Corrected Workspace",
    }),
  );

  assert.equal(corrected.kind, "success");
});

// 04 — Retry-After cooldown.

test("429 blocks submission until retry deadline", async (t) => {
  let now = 100_000;

  t.mock.method(Date, "now", () => now);

  const submission = new WorkspaceSubmission();

  const result = await submission.start(request, async () => {
    throw new ApiError("raw", 429, undefined, 42);
  });

  assert.equal(result.kind, "failure");

  assert.equal(result.retryAt, 142_000);

  assert.equal(submission.start(request), null);

  now = 142_000;

  const recovered = await submission.start(request, async () => workspace);

  assert.equal(recovered.kind, "success");
});

// 05 — Fallback cooldown.

test("429 without Retry-After uses 30-second cooldown", async (t) => {
  t.mock.method(Date, "now", () => 100_000);

  const submission = new WorkspaceSubmission();

  const result = await submission.start(request, async () => {
    throw new ApiError("raw", 429);
  });

  assert.equal(result.retryAt, 130_000);

  assert.equal(submission.start(request), null);
});

// 06–09 — Unknown outcomes.

for (const [label, error] of [
  ["network error", new ApiError("raw", 0)],
  ["server error", new ApiError("raw", 500)],
  ["invalid success response", new ApiError("raw", 201)],
  ["abort", new DOMException("raw", "AbortError")],
]) {
  test(`${label} locks the uncertain submission`, async () => {
    const submission = new WorkspaceSubmission();

    const result = await submission.start(request, async () => {
      throw error;
    });

    assert.equal(result.kind, "failure");

    assert.equal(result.failure.outcome, "unknown");

    assert.equal(submission.start(request), null);
  });
}

// 10 — Cancellation and late responses.

test("cancellation aborts the signal and ignores late responses", async () => {
  const submission = new WorkspaceSubmission();

  let resolve;

  let receivedSignal;

  const task = submission.start(request, (_, signal) => {
    receivedSignal = signal;

    return new Promise((done) => {
      resolve = done;
    });
  });

  submission.cancel();

  assert.equal(receivedSignal.aborted, true);

  resolve(workspace);

  assert.deepEqual(await task, {
    kind: "cancelled",
  });
});
