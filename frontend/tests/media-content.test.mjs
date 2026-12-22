import assert from "node:assert/strict";
import test from "node:test";

import mediaContent from "../build/media-tests/server/media-content.js";

const { proxyMediaContent } = mediaContent;

const workspaceId = "550e8400-e29b-41d4-a716-446655440000";

const mediaId = "550e8400-e29b-41d4-a716-446655440001";

function input(overrides = {}) {
  return {
    workspaceId,
    mediaId,
    origin: "http://127.0.0.1:5233",
    cookies: [
      {
        name: "socialflow-dev",
        value: "test-session",
      },
      {
        name: "unrelated-cookie",
        value: "private-value",
      },
    ],
    range: null,
    ...overrides,
  };
}

test("MEDIA-CONTENT-01 streams authorized image", async () => {
  const bytes = new Uint8Array([1, 2, 3]);

  const response = await proxyMediaContent(input(), async (url, options) => {
    assert.equal(
      url.href,
      `http://127.0.0.1:5233/api/v1/media/${mediaId}/content`,
    );

    const headers = new Headers(options.headers);

    assert.equal(headers.get("X-Workspace-Id"), workspaceId);

    assert.equal(headers.get("Cookie"), "socialflow-dev=test-session");

    assert.equal(options.redirect, "error");

    return new Response(bytes, {
      status: 200,
      headers: {
        "Content-Type": "image/png",
        "Content-Length": "3",
      },
    });
  });

  assert.equal(response.status, 200);

  assert.deepEqual(new Uint8Array(await response.arrayBuffer()), bytes);

  assert.match(response.headers.get("Cache-Control"), /no-store/);
});

test("MEDIA-CONTENT-02 preserves range responses", async () => {
  const response = await proxyMediaContent(
    input({
      range: "bytes=0-7",
    }),
    async (_, options) => {
      assert.equal(new Headers(options.headers).get("Range"), "bytes=0-7");

      return new Response(new Uint8Array(8), {
        status: 206,
        headers: {
          "Content-Type": "video/mp4",
          "Content-Range": "bytes 0-7/1024",
          "Content-Length": "8",
          "Accept-Ranges": "bytes",
        },
      });
    },
  );

  assert.equal(response.status, 206);

  assert.equal(response.headers.get("Content-Range"), "bytes 0-7/1024");

  assert.equal((await response.arrayBuffer()).byteLength, 8);
});

test("MEDIA-CONTENT-03 rejects missing sessions", async () => {
  const response = await proxyMediaContent(input({ cookies: [] }), async () => {
    assert.fail("Unexpected backend request.");
  });

  assert.equal(response.status, 401);
});

test("MEDIA-CONTENT-04 rejects invalid identifiers", async () => {
  const response = await proxyMediaContent(
    input({
      mediaId: "../auth/me",
    }),
    async () => {
      assert.fail("Unexpected backend request.");
    },
  );

  assert.equal(response.status, 400);
});

test("MEDIA-CONTENT-05 preserves resource isolation", async () => {
  const response = await proxyMediaContent(
    input(),
    async () =>
      new Response(null, {
        status: 404,
      }),
  );

  assert.equal(response.status, 404);
});

test("MEDIA-CONTENT-06 rejects unexpected content types", async () => {
  const response = await proxyMediaContent(
    input(),
    async () =>
      new Response("<html></html>", {
        headers: {
          "Content-Type": "text/html",
        },
      }),
  );

  assert.equal(response.status, 502);
});

test("MEDIA-CONTENT-07 handles unsatisfiable ranges", async () => {
  const response = await proxyMediaContent(
    input({
      range: "bytes=9999-",
    }),
    async () =>
      new Response(null, {
        status: 416,
        headers: {
          "Content-Range": "bytes */1024",
        },
      }),
  );

  assert.equal(response.status, 416);

  assert.equal(response.headers.get("Content-Range"), "bytes */1024");
});

test("MEDIA-CONTENT-08 hides backend transport errors", async () => {
  const response = await proxyMediaContent(input(), async () => {
    throw new Error("Internal connection details");
  });

  assert.equal(response.status, 502);

  assert.equal(await response.text(), "");
});

test("MEDIA-CONTENT-09 rejects invalid range syntax", async () => {
  const response = await proxyMediaContent(
    input({
      range: "invalid",
    }),
    async () => {
      assert.fail("Unexpected backend request.");
    },
  );

  assert.equal(response.status, 400);
});
