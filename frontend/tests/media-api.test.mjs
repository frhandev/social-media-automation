import assert from "node:assert/strict";
import test from "node:test";
import { File } from "node:buffer";

import mediaApi from "../build/media-tests/api/media.js";

const {
  listMedia,
  getMediaDetails,
  uploadMedia,
  removeMedia,
  validateMediaFile,
  mediaContentUrl,
} = mediaApi;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const mediaId = "550e8400-e29b-41d4-a716-446655440001";

const otherWorkspaceId = "550e8400-e29b-41d4-a716-446655440002";

const asset = {
  id: mediaId,
  workspaceId,
  originalFileName: "photo.png",
  mediaType: "image",
  mimeType: "image/png",
  sizeBytes: 3,
  createdAtUtc: "2026-12-22T10:00:00Z",
  updatedAtUtc: "2026-12-22T10:00:00Z",
};

function json(value, status = 200) {
  return new Response(JSON.stringify(value), {
    status,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

function page(items = [asset]) {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalItems: items.length,
    totalPages: items.length ? 1 : 0,
  };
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

    const next = responses.shift();

    if (next instanceof Error) {
      throw next;
    }

    return next;
  });

  return calls;
}

test("MEDIA-API-01 loads workspace media", async (t) => {
  const calls = mockFetch(t, json(page()));

  const result = await listMedia(workspaceId);

  assert.deepEqual(result.items, [asset]);

  assert.equal(calls[0].url, "/api/v1/media?page=1&pageSize=20");

  assert.equal(
    new Headers(calls[0].options.headers).get("X-Workspace-Id"),
    workspaceId,
  );

  assert.equal(calls[0].options.cache, "no-store");

  assert.equal(calls[0].options.credentials, "same-origin");
});

test("MEDIA-API-02 sends filters and search", async (t) => {
  const calls = mockFetch(t, json(page()));

  await listMedia(workspaceId, {
    type: "image",
    search: "photo & cover",
  });

  const url = new URL(calls[0].url, "http://localhost");

  assert.equal(url.searchParams.get("type"), "image");

  assert.equal(url.searchParams.get("search"), "photo & cover");
});

test("MEDIA-API-03 rejects another workspace's media", async (t) => {
  mockFetch(
    t,
    json(
      page([
        {
          ...asset,
          workspaceId: otherWorkspaceId,
        },
      ]),
    ),
  );

  await assert.rejects(listMedia(workspaceId), { name: "ApiError" });
});

test("MEDIA-API-04 rejects invalid pagination", async (t) => {
  const calls = mockFetch(t);

  await assert.rejects(
    listMedia(workspaceId, {
      pageSize: 101,
    }),
    RangeError,
  );

  assert.equal(calls.length, 0);
});

test("MEDIA-API-05 loads media details", async (t) => {
  const calls = mockFetch(t, json(asset));

  const result = await getMediaDetails(workspaceId, mediaId);

  assert.deepEqual(result, asset);

  assert.equal(calls[0].url, `/api/v1/media/${mediaId}`);
});

test("MEDIA-API-06 rejects unexpected media identifiers", async (t) => {
  mockFetch(
    t,
    json({
      ...asset,
      id: otherWorkspaceId,
    }),
  );

  await assert.rejects(getMediaDetails(workspaceId, mediaId), {
    name: "ApiError",
  });
});

test("MEDIA-API-07 uploads with FormData and CSRF", async (t) => {
  const calls = mockFetch(t, csrf(), json(asset, 201));

  const file = new File(["abc"], "photo.png", {
    type: "image/png",
  });

  const result = await uploadMedia(workspaceId, file);

  assert.deepEqual(result, asset);

  assert.equal(calls.length, 2);

  assert.equal(calls[1].options.method, "POST");

  const headers = new Headers(calls[1].options.headers);

  assert.equal(headers.get("X-CSRF-TOKEN"), "test-csrf-token");

  assert.equal(headers.get("X-Workspace-Id"), workspaceId);

  assert.equal(headers.get("Content-Type"), null);

  assert.equal(calls[1].options.body.get("file").name, "photo.png");
});

test("MEDIA-API-08 rejects files before sending requests", async (t) => {
  const calls = mockFetch(t);

  const file = new File(["abc"], "document.pdf", {
    type: "application/pdf",
  });

  await assert.rejects(uploadMedia(workspaceId, file), RangeError);

  assert.equal(calls.length, 0);
});

test("MEDIA-API-09 enforces image size limit", () => {
  const file = new File([new Uint8Array(10 * 1024 * 1024 + 1)], "large.png", {
    type: "image/png",
  });

  assert.throws(() => validateMediaFile(file), RangeError);
});

test("MEDIA-API-10 deletes using CSRF", async (t) => {
  const calls = mockFetch(
    t,
    csrf(),
    new Response(null, {
      status: 204,
    }),
  );

  await removeMedia(workspaceId, mediaId);

  assert.equal(calls[1].options.method, "DELETE");

  assert.equal(
    new Headers(calls[1].options.headers).get("X-CSRF-TOKEN"),
    "test-csrf-token",
  );
});

test("MEDIA-API-11 handles forbidden deletion", async (t) => {
  mockFetch(t, csrf(), json({ title: "Forbidden" }, 403));

  await assert.rejects(removeMedia(workspaceId, mediaId), { status: 403 });
});

test("MEDIA-API-12 prevents already aborted requests", async (t) => {
  const calls = mockFetch(t);

  const controller = new AbortController();

  controller.abort();

  await assert.rejects(listMedia(workspaceId, {}, controller.signal), {
    name: "AbortError",
  });

  assert.equal(calls.length, 0);
});

test("MEDIA-API-13 builds protected content URL", () => {
  assert.equal(
    mediaContentUrl(workspaceId, mediaId),
    `/api/media-content/${workspaceId}/${mediaId}`,
  );

  assert.throws(() => mediaContentUrl(workspaceId, "../auth/me"), RangeError);
});

test("MEDIA-API-14 rejects unsafe MIME responses", async (t) => {
  mockFetch(
    t,
    json(
      page([
        {
          ...asset,
          mimeType: "text/html",
        },
      ]),
    ),
  );

  await assert.rejects(listMedia(workspaceId), { name: "ApiError" });
});
