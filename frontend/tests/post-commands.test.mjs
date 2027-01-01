import assert from "node:assert/strict";
import test from "node:test";

import commands from "../build/posts-tests/lib/api/post-commands.js";

import validation from "../build/posts-tests/components/Posts/create/draft-validation.js";

const { createPost } = commands;

const { buildDraftRequest, normalizeDraftTags } = validation;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const postId = "550e8400-e29b-41d4-a716-446655440001";

const otherWorkspaceId = "550e8400-e29b-41d4-a716-446655440002";

const userId = "550e8400-e29b-41d4-a716-446655440003";

const mediaId = "550e8400-e29b-41d4-a716-446655440004";

const request = {
  title: "Test draft",
  description: null,
  mediaAssetId: null,
  platformContents: [],
};

const details = {
  id: postId,
  workspaceId,
  createdByUserId: userId,
  ...request,
  workflowStatus: "draft",
  version: 1,
  createdAtUtc: "2027-01-01T10:00:00Z",
  updatedAtUtc: "2027-01-01T10:00:00Z",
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

test("COMMAND-01 creates a draft with CSRF and workspace headers", async (t) => {
  const calls = mockFetch(t, csrf(), json(details, 201));

  const result = await createPost(workspaceId, request);

  assert.deepEqual(result, details);
  assert.equal(calls.length, 2);

  assert.equal(calls[0].url, "/api/v1/auth/csrf");

  assert.equal(calls[1].url, "/api/v1/posts");

  assert.equal(calls[1].options.method, "POST");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Id"), workspaceId);

  assert.equal(calls[1].options.credentials, "same-origin");

  assert.deepEqual(JSON.parse(calls[1].options.body), request);
});

test("COMMAND-02 creates a media-linked draft", async (t) => {
  const linkedRequest = {
    ...request,
    mediaAssetId: mediaId,
  };

  mockFetch(
    t,
    csrf(),
    json(
      {
        ...details,
        mediaAssetId: mediaId,
      },
      201,
    ),
  );

  const result = await createPost(workspaceId, linkedRequest);

  assert.equal(result.mediaAssetId, mediaId);
});

test("COMMAND-03 excludes server-controlled fields", async (t) => {
  const calls = mockFetch(t, csrf(), json(details, 201));

  await createPost(workspaceId, {
    ...request,
    workspaceId: otherWorkspaceId,
    version: 99,
    workflowStatus: "ready",
    createdByUserId: userId,
  });

  assert.deepEqual(JSON.parse(calls[1].options.body), request);
});

test("COMMAND-04 rejects another workspace response", async (t) => {
  mockFetch(
    t,
    csrf(),
    json(
      {
        ...details,
        workspaceId: otherWorkspaceId,
      },
      201,
    ),
  );

  await assert.rejects(createPost(workspaceId, request), { name: "ApiError" });
});

test("COMMAND-05 rejects invalid workflow state", async (t) => {
  mockFetch(
    t,
    csrf(),
    json(
      {
        ...details,
        workflowStatus: "ready",
      },
      201,
    ),
  );

  await assert.rejects(createPost(workspaceId, request), { name: "ApiError" });
});

test("COMMAND-06 rejects unexpected version", async (t) => {
  mockFetch(
    t,
    csrf(),
    json(
      {
        ...details,
        version: 2,
      },
      201,
    ),
  );

  await assert.rejects(createPost(workspaceId, request), { name: "ApiError" });
});

test("COMMAND-07 rejects mismatched media", async (t) => {
  mockFetch(
    t,
    csrf(),
    json(
      {
        ...details,
        mediaAssetId: mediaId,
      },
      201,
    ),
  );

  await assert.rejects(createPost(workspaceId, request), { name: "ApiError" });
});

test("COMMAND-08 handles forbidden requests", async (t) => {
  mockFetch(t, csrf(), json({ title: "Forbidden" }, 403));

  await assert.rejects(createPost(workspaceId, request), { status: 403 });
});

test("COMMAND-09 handles missing media", async (t) => {
  mockFetch(t, csrf(), json({ title: "Not found" }, 404));

  await assert.rejects(createPost(workspaceId, request), { status: 404 });
});

test("COMMAND-10 does not retry failed POST requests", async (t) => {
  const calls = mockFetch(t, csrf(), new TypeError("Network failure"));

  await assert.rejects(createPost(workspaceId, request));

  assert.equal(calls.length, 2);
});

test("COMMAND-11 prevents aborted requests", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(createPost(workspaceId, request, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

test("COMMAND-12 rejects unsafe media identifiers", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(
    createPost(workspaceId, {
      ...request,
      mediaAssetId: "../auth/me",
    }),
    RangeError,
  );

  assert.equal(calls.length, 0);
});

test("VALIDATION-01 supports minimal drafts", () => {
  const result = buildDraftRequest(" Test draft ", "", null, [], {});

  assert.deepEqual(result, request);
});

test("VALIDATION-02 normalizes platform content", () => {
  const result = buildDraftRequest("Test draft", "", mediaId, ["youtube"], {
    youtube: {
      title: " Video title ",
      body: " Description ",
      tags: "#SocialFlow, Testing",
      cta: " Learn more ",
    },
  });

  assert.equal(result.mediaAssetId, mediaId);

  assert.deepEqual(result.platformContents, [
    {
      platform: "youtube",
      title: "Video title",
      body: "Description",
      tags: ["SocialFlow", "Testing"],
      callToAction: "Learn more",
    },
  ]);
});

test("VALIDATION-03 rejects blank titles", () => {
  assert.throws(() => buildDraftRequest(" ", "", null, [], {}));
});

test("VALIDATION-04 rejects oversized titles", () => {
  assert.throws(() => buildDraftRequest("x".repeat(201), "", null, [], {}));
});

test("VALIDATION-05 rejects duplicate platforms", () => {
  assert.throws(() =>
    buildDraftRequest("Test", "", null, ["youtube", "youtube"], {}),
  );
});

test("VALIDATION-06 rejects duplicate normalized tags", () => {
  assert.throws(() => normalizeDraftTags("AI, #ai"));
});

test("VALIDATION-07 rejects oversized tags", () => {
  assert.throws(() => normalizeDraftTags("x".repeat(101)));
});

test("VALIDATION-08 rejects more than 30 tags", () => {
  const tags = Array.from({ length: 31 }, (_, index) => `tag${index}`).join(
    ",",
  );

  assert.throws(() => normalizeDraftTags(tags));
});
