import assert from "node:assert/strict";
import test from "node:test";

import postsApi from "../build/posts-tests/lib/api/posts.js";

const { listPosts, getPostDetails } = postsApi;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const postId = "550e8400-e29b-41d4-a716-446655440001";

const otherWorkspaceId = "550e8400-e29b-41d4-a716-446655440002";

const userId = "550e8400-e29b-41d4-a716-446655440003";

const post = {
  id: postId,
  title: "Launch campaign",
  workflowStatus: "draft",
  mediaAssetId: null,
  platforms: ["youtube"],
  version: 1,
  createdAtUtc: "2027-01-01T10:00:00Z",
  updatedAtUtc: "2027-01-01T10:00:00Z",
};

const details = {
  id: postId,
  workspaceId,
  createdByUserId: userId,
  title: post.title,
  description: "Test description.",
  mediaAssetId: null,
  workflowStatus: "draft",
  version: 1,
  createdAtUtc: post.createdAtUtc,
  updatedAtUtc: post.updatedAtUtc,
  platformContents: [
    {
      platform: "youtube",
      title: "YouTube title",
      body: "Integration test content.",
      tags: ["Testing"],
      callToAction: "Learn more",
    },
  ],
};

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

function page(items = [post]) {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalItems: items.length,
    totalPages: items.length ? 1 : 0,
  };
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

test("POSTS-API-01 loads workspace posts", async (t) => {
  const calls = mockFetch(t, json(page()));

  const result = await listPosts(workspaceId);

  assert.deepEqual(result.items, [post]);

  assert.equal(calls[0].url, "/api/v1/posts?page=1&pageSize=20");

  assert.equal(
    new Headers(calls[0].options.headers).get("X-Workspace-Id"),
    workspaceId,
  );

  assert.equal(calls[0].options.cache, "no-store");

  assert.equal(calls[0].options.credentials, "same-origin");
});

test("POSTS-API-02 sends search and filters", async (t) => {
  const calls = mockFetch(t, json(page()));

  await listPosts(workspaceId, {
    status: "draft",
    platform: "youtube",
    search: "launch & product",
  });

  const url = new URL(calls[0].url, "http://localhost");

  assert.equal(url.searchParams.get("status"), "draft");

  assert.equal(url.searchParams.get("platform"), "youtube");

  assert.equal(url.searchParams.get("search"), "launch & product");
});

test("POSTS-API-03 accepts empty results", async (t) => {
  mockFetch(t, json(page([])));

  const result = await listPosts(workspaceId);

  assert.deepEqual(result.items, []);
  assert.equal(result.totalItems, 0);
  assert.equal(result.totalPages, 0);
});

test("POSTS-API-04 rejects invalid pagination", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(
    listPosts(workspaceId, {
      pageSize: 101,
    }),
    RangeError,
  );

  await assert.rejects(
    listPosts(workspaceId, {
      page: 0,
    }),
    RangeError,
  );

  assert.equal(calls.length, 0);
});

test("POSTS-API-05 rejects invalid filters", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(
    listPosts(workspaceId, {
      status: "published",
    }),
    RangeError,
  );

  await assert.rejects(
    listPosts(workspaceId, {
      platform: "facebook",
    }),
    RangeError,
  );

  assert.equal(calls.length, 0);
});

test("POSTS-API-06 rejects invalid post status", async (t) => {
  mockFetch(
    t,
    json(
      page([
        {
          ...post,
          workflowStatus: "unknown",
        },
      ]),
    ),
  );

  await assert.rejects(listPosts(workspaceId), { name: "ApiError" });
});

test("POSTS-API-07 rejects duplicate post IDs", async (t) => {
  mockFetch(t, json(page([post, post])));

  await assert.rejects(listPosts(workspaceId), { name: "ApiError" });
});

test("POSTS-API-08 rejects inconsistent pagination", async (t) => {
  mockFetch(
    t,
    json({
      ...page(),
      totalPages: 99,
    }),
  );

  await assert.rejects(listPosts(workspaceId), { name: "ApiError" });
});

test("POSTS-API-09 rejects inconsistent filter results", async (t) => {
  mockFetch(t, json(page()));

  await assert.rejects(
    listPosts(workspaceId, {
      status: "ready",
    }),
    { name: "ApiError" },
  );
});

test("POSTS-API-10 loads post details", async (t) => {
  const calls = mockFetch(t, json(details));

  const result = await getPostDetails(workspaceId, postId);

  assert.deepEqual(result, details);

  assert.equal(calls[0].url, `/api/v1/posts/${postId}`);

  assert.equal(
    new Headers(calls[0].options.headers).get("X-Workspace-Id"),
    workspaceId,
  );
});

test("POSTS-API-11 rejects another workspace response", async (t) => {
  mockFetch(
    t,
    json({
      ...details,
      workspaceId: otherWorkspaceId,
    }),
  );

  await assert.rejects(getPostDetails(workspaceId, postId), {
    name: "ApiError",
  });
});

test("POSTS-API-12 rejects mismatched post identifiers", async (t) => {
  mockFetch(
    t,
    json({
      ...details,
      id: otherWorkspaceId,
    }),
  );

  await assert.rejects(getPostDetails(workspaceId, postId), {
    name: "ApiError",
  });
});

test("POSTS-API-13 rejects duplicate platform content", async (t) => {
  mockFetch(
    t,
    json({
      ...details,
      platformContents: [
        details.platformContents[0],
        details.platformContents[0],
      ],
    }),
  );

  await assert.rejects(getPostDetails(workspaceId, postId), {
    name: "ApiError",
  });
});

test("POSTS-API-14 rejects invalid platform tags", async (t) => {
  mockFetch(
    t,
    json({
      ...details,
      platformContents: [
        {
          ...details.platformContents[0],
          tags: [123],
        },
      ],
    }),
  );

  await assert.rejects(getPostDetails(workspaceId, postId), {
    name: "ApiError",
  });
});

test("POSTS-API-15 handles unavailable posts", async (t) => {
  mockFetch(t, json({ title: "Not found" }, 404));

  await assert.rejects(getPostDetails(workspaceId, postId), { status: 404 });
});

test("POSTS-API-16 handles unauthorized requests", async (t) => {
  mockFetch(t, json({ title: "Unauthorized" }, 401));

  await assert.rejects(listPosts(workspaceId), { status: 401 });
});

test("POSTS-API-17 handles network failures", async (t) => {
  mockFetch(t, new TypeError("Network failure"));

  await assert.rejects(listPosts(workspaceId), { status: 0 });
});

test("POSTS-API-18 prevents aborted requests", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(listPosts(workspaceId, {}, controller.signal), {
    name: "AbortError",
  });

  await assert.rejects(getPostDetails(workspaceId, postId, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

test("POSTS-API-19 rejects unsafe resource identifiers", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(getPostDetails(workspaceId, "../auth/me"), RangeError);

  assert.equal(calls.length, 0);
});

test("POSTS-API-20 accepts incomplete drafts", async (t) => {
  const incomplete = {
    ...details,
    description: null,
    mediaAssetId: null,
    platformContents: [],
  };

  mockFetch(t, json(incomplete));

  const result = await getPostDetails(workspaceId, postId);

  assert.deepEqual(result, incomplete);
});
