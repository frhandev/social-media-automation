import assert from "node:assert/strict";
import test from "node:test";

import commands from "../build/posts-tests/lib/api/post-commands.js";

import validation from "../build/posts-tests/components/Posts/create/draft-validation.js";

const { updatePost, deletePost } = commands;

const {
  buildDraftRequest,
  getDraftInitialValues,
  normalizeDraftTags,
  formatDraftTags,
} = validation;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const postId = "550e8400-e29b-41d4-a716-446655440001";

const otherWorkspaceId = "550e8400-e29b-41d4-a716-446655440002";

const userId = "550e8400-e29b-41d4-a716-446655440003";

const mediaId = "550e8400-e29b-41d4-a716-446655440004";

const request = {
  title: "Updated draft",
  description: null,
  mediaAssetId: null,
  platformContents: [],
  version: 1,
};

const details = {
  id: postId,
  workspaceId,
  createdByUserId: userId,
  ...request,
  workflowStatus: "draft",
  version: 2,
  createdAtUtc: "2027-01-01T10:00:00Z",
  updatedAtUtc: "2027-01-01T11:00:00Z",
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

    assert.ok(responses.length > 0);

    const response = responses.shift();

    if (response instanceof Error) {
      throw response;
    }

    return response;
  });

  return calls;
}

// Update API

test("UPDATE-01 sends version, workspace and CSRF headers", async (t) => {
  const calls = mockFetch(t, csrf(), json(details));

  const result = await updatePost(workspaceId, postId, request);

  assert.deepEqual(result, details);

  assert.equal(calls.length, 2);

  assert.equal(calls[1].url, `/api/v1/posts/${postId}`);

  assert.equal(calls[1].options.method, "PUT");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Id"), workspaceId);

  assert.equal(headers.get("Content-Type"), "application/json");

  assert.deepEqual(JSON.parse(calls[1].options.body), request);
});

test("UPDATE-02 excludes server-controlled fields", async (t) => {
  const calls = mockFetch(t, csrf(), json(details));

  await updatePost(workspaceId, postId, {
    ...request,
    workspaceId: otherWorkspaceId,
    createdByUserId: userId,
    workflowStatus: "ready",
  });

  assert.deepEqual(JSON.parse(calls[1].options.body), request);
});

test("UPDATE-03 rejects invalid versions", async (t) => {
  const calls = mockFetch(t);

  for (const version of [0, -1, 1.5, NaN, Number.MAX_SAFE_INTEGER]) {
    await assert.rejects(
      updatePost(workspaceId, postId, {
        ...request,
        version,
      }),
      RangeError,
    );
  }

  assert.equal(calls.length, 0);
});

test("UPDATE-04 rejects unexpected response versions", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...details,
      version: 3,
    }),
  );

  await assert.rejects(updatePost(workspaceId, postId, request), {
    name: "ApiError",
  });
});

test("UPDATE-05 rejects another workspace response", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...details,
      workspaceId: otherWorkspaceId,
    }),
  );

  await assert.rejects(updatePost(workspaceId, postId, request), {
    name: "ApiError",
  });
});

test("UPDATE-06 rejects another post identifier", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...details,
      id: otherWorkspaceId,
    }),
  );

  await assert.rejects(updatePost(workspaceId, postId, request), {
    name: "ApiError",
  });
});

test("UPDATE-07 does not retry conflicts", async (t) => {
  const calls = mockFetch(t, csrf(), json({ title: "Conflict" }, 409));

  await assert.rejects(updatePost(workspaceId, postId, request), {
    status: 409,
  });

  assert.equal(calls.length, 2);
});

test("UPDATE-08 rejects mismatched media", async (t) => {
  mockFetch(
    t,
    csrf(),
    json({
      ...details,
      mediaAssetId: mediaId,
    }),
  );

  await assert.rejects(updatePost(workspaceId, postId, request), {
    name: "ApiError",
  });
});

// Delete API

test("DELETE-01 sends secure versioned DELETE request", async (t) => {
  const calls = mockFetch(t, csrf(), new Response(null, { status: 204 }));

  const result = await deletePost(workspaceId, postId, 2);

  assert.equal(result, undefined);

  assert.equal(calls.length, 2);

  assert.equal(calls[1].url, `/api/v1/posts/${postId}?version=2`);

  assert.equal(calls[1].options.method, "DELETE");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Id"), workspaceId);

  assert.equal(calls[1].options.credentials, "same-origin");

  assert.equal(calls[1].options.body, undefined);
});

test("DELETE-02 rejects invalid versions", async (t) => {
  const calls = mockFetch(t);

  for (const version of [0, -1, 1.5, NaN, Number.MAX_SAFE_INTEGER + 1]) {
    await assert.rejects(deletePost(workspaceId, postId, version), RangeError);
  }

  assert.equal(calls.length, 0);
});

test("DELETE-03 rejects unsafe identifiers", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(deletePost(workspaceId, "../auth/me", 1), RangeError);

  assert.equal(calls.length, 0);
});

test("DELETE-04 handles authorization failures", async (t) => {
  const calls = mockFetch(t, csrf(), json({ title: "Forbidden" }, 403));

  await assert.rejects(deletePost(workspaceId, postId, 1), { status: 403 });

  assert.equal(calls.length, 2);
});

test("DELETE-05 does not retry stale versions", async (t) => {
  const calls = mockFetch(t, csrf(), json({ title: "Conflict" }, 409));

  await assert.rejects(deletePost(workspaceId, postId, 1), { status: 409 });

  assert.equal(calls.length, 2);
});

test("DELETE-06 does not retry network failures", async (t) => {
  const calls = mockFetch(t, csrf(), new TypeError("Network failure"));

  await assert.rejects(deletePost(workspaceId, postId, 1), { status: 0 });

  assert.equal(calls.length, 2);
});

test("DELETE-07 prevents aborted requests", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(deletePost(workspaceId, postId, 1, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

// Edit wizard validation

test("EDIT-01 preserves platform content during round-trip", () => {
  const post = {
    ...details,
    mediaAssetId: mediaId,
    platformContents: [
      {
        platform: "youtube",
        title: "Video title",
        body: "Video description",
        tags: ["AI, Security", 'He said "hello"', "Testing"],
        callToAction: "Learn more",
      },
    ],
  };

  const initial = getDraftInitialValues(post);

  const result = buildDraftRequest(
    initial.title,
    initial.description,
    post.mediaAssetId,
    initial.platforms,
    initial.contents,
  );

  assert.deepEqual(result.platformContents, post.platformContents);

  assert.equal(result.mediaAssetId, mediaId);
});

test("EDIT-02 preserves quoted and comma-containing tags", () => {
  const tags = ["AI, Security", 'A "quoted" tag', "Normal"];

  assert.deepEqual(normalizeDraftTags(formatDraftTags(tags)), tags);
});

test("EDIT-03 rejects malformed quoted tags", () => {
  assert.throws(() => normalizeDraftTags('"Unclosed tag'));

  assert.throws(() => normalizeDraftTags('"Valid"unexpected'));

  assert.throws(() => normalizeDraftTags('"AI", #ai'));
});
