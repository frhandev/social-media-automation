import { randomUUID } from "node:crypto";
import { test, expect } from "@playwright/test";

const origin = "http://localhost:3000";

const validPng = Buffer.from(
  "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNgaPgPAAIDAYAkYfWXAAAAAElFTkSuQmCC",
  "base64",
);

async function csrf(api) {
  const response = await api.get(`${origin}/api/v1/auth/csrf`);

  expect(response.status()).toBe(200);

  return (await response.json()).csrfToken;
}

async function authenticate(api) {
  const email = `posts-${randomUUID()}@example.test`;
  const password = `E2e!${randomUUID()}Aa9`;

  const register = await api.post(`${origin}/api/v1/auth/register`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      fullName: "Posts E2E",
      email,
      password,
    },
  });

  expect(register.status()).toBe(201);

  const login = await api.post(`${origin}/api/v1/auth/login`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      email,
      password,
    },
  });

  expect(login.status()).toBe(200);
}

async function createWorkspace(api) {
  const response = await api.post(`${origin}/api/v1/workspaces`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      name: `Posts ${randomUUID().slice(0, 8)}`,
      timeZone: "Europe/Istanbul",
    },
  });

  expect(response.status()).toBe(201);

  return response.json();
}

async function selectWorkspace(api, workspaceId) {
  const current = await api.get(`${origin}/api/v1/workspaces/context`);

  expect(current.status()).toBe(200);

  const { contextVersion } = await current.json();

  const selected = await api.put(`${origin}/api/v1/workspaces/context`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
      "X-Workspace-Context-Version": String(contextVersion),
    },
    data: {
      workspaceId,
    },
  });

  expect(selected.status()).toBe(200);
}

function isApiResponse(response, path, method) {
  return (
    new URL(response.url()).pathname === path &&
    response.request().method() === method
  );
}

function normalizeUtcTimestamp(value) {
  expect(typeof value).toBe("string");

  expect(value).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?Z$/);

  const [dateTime, fraction = ""] = value.slice(0, -1).split(".");

  return `${dateTime}.${fraction.padEnd(6, "0").slice(0, 6)}Z`;
}

const posts = "/api/v1/posts";

const button = (page, name) => page.getByRole("button", { name, exact: true });

const headersFor = (id) => ({
  "X-Workspace-Id": id,
});

async function setup(page, baseURL) {
  if (baseURL !== origin || process.env.SOCIALFLOW_E2E_ALLOW_WRITE !== "1") {
    throw new Error("Use the local disposable E2E stack only.");
  }

  await authenticate(page.request);

  const workspace = await createWorkspace(page.request);

  await selectWorkspace(page.request, workspace.id);

  return workspace.id;
}

async function mutate(page, workspaceId, method, path, status, action) {
  const [response] = await Promise.all([
    page.waitForResponse((r) => isApiResponse(r, path, method)),
    action(),
  ]);

  expect(response.status()).toBe(status);

  const request = response.request();

  expect(await request.headerValue("x-workspace-id")).toBe(workspaceId);

  expect(Boolean(await request.headerValue("x-csrf-token"))).toBe(true);

  return response;
}

async function save(page, workspaceId, id) {
  await button(page, "Continue to review").click();

  await button(page, "Continue to publishing").click();

  const response = await mutate(
    page,
    workspaceId,
    id ? "PUT" : "POST",
    id ? posts + "/" + id : posts,
    id ? 200 : 201,
    () => button(page, id ? "Save changes" : "Save draft").click(),
  );

  const post = await response.json();

  expect(post.workspaceId).toBe(workspaceId);

  expect(post.workflowStatus).toBe("draft");

  if (id) {
    expect(post.id).toBe(id);
  }

  await expect(page).toHaveURL(origin + "/posts/" + post.id);

  await expect(button(page, "Delete post")).toBeVisible();

  return post;
}

test("owner creates, edits and deletes a draft without losing media", async ({
  page,
  baseURL,
}) => {
  test.setTimeout(120_000);

  const workspaceId = await setup(page, baseURL);
  const headers = headersFor(workspaceId);

  const fileName = "post-" + randomUUID() + ".png";
  const title = "Draft " + randomUUID().slice(0, 8);
  const updatedTitle = title + " edited";
  const tags = '"Konya, Turkey", SocialFlow';

  const titleField = page.getByLabel("Post title", {
    exact: true,
  });

  const tagsField = page.getByPlaceholder("#SocialFlow, #Content");

  const youtube = page.getByRole("button", {
    name: /youtube/i,
  });

  // 01 — Upload media.

  await page.goto("/media");

  await expect(
    page.getByText("No media available", { exact: true }),
  ).toBeVisible();

  await button(page, "Upload media").click();

  const uploaded = await mutate(
    page,
    workspaceId,
    "POST",
    "/api/v1/media",
    201,
    () =>
      page.getByLabel("Upload media files").setInputFiles({
        name: fileName,
        mimeType: "image/png",
        buffer: validPng,
      }),
  );

  const media = await uploaded.json();

  expect(media.workspaceId).toBe(workspaceId);

  await expect(
    page.getByRole("button").filter({
      hasText: fileName,
    }),
  ).toBeVisible();

  // 02 — Create a draft.

  await page.goto("/posts");

  await page.locator('a[href="/posts/new"]').first().click();

  const card = page
    .locator("button[aria-pressed]")
    .filter({ hasText: fileName });

  await card.click();

  await expect(card).toHaveAttribute("aria-pressed", "true");

  await button(page, "Continue to platforms").click();

  await youtube.click();

  await expect(youtube).toHaveAttribute("aria-pressed", "true");

  await button(page, "Continue to content").click();

  await titleField.fill(title);

  await page.getByPlaceholder("Write your content...").fill("E2E content");

  await tagsField.fill(tags);

  const created = await save(page, workspaceId);

  const content = [
    {
      platform: "youtube",
      body: "E2E content",
      tags: ["Konya, Turkey", "SocialFlow"],
    },
  ];

  expect(created).toMatchObject({
    title,
    version: 1,
    mediaAssetId: media.id,
    platformContents: content,
  });

  const path = posts + "/" + created.id;

  const read = () => page.request.get(path, { headers });

  // 03 — Open the created draft from the posts list.

  await page.goto("/posts");

  const postLink = page.getByRole("link", {
    name: `View ${title}`,
    exact: true,
  });

  await expect(postLink).toBeVisible();

  await expect(postLink).toHaveAttribute("href", `/posts/${created.id}`);

  await postLink.click();

  // 04 — Edit the draft.

  await page
    .getByRole("link", {
      name: "Edit post",
      exact: true,
    })
    .click();

  await button(page, "Continue to platforms").click();

  await expect(youtube).toHaveAttribute("aria-pressed", "true");

  await button(page, "Continue to content").click();

  await expect(titleField).toHaveValue(title);

  await expect(tagsField).toHaveValue(tags);

  await titleField.fill(updatedTitle);

  const updated = await save(page, workspaceId, created.id);

  expect(updated).toMatchObject({
    title: updatedTitle,
    version: 2,
    mediaAssetId: media.id,
    platformContents: content,
  });

  // 05 — Verify persistence after reload.

  await page.reload();

  await expect(
    page.getByText(updatedTitle, { exact: true }).first(),
  ).toBeVisible();

  // 06 — Cancel deletion and verify persistence.

  const dialog = page.getByRole("dialog", {
    name: "Delete draft?",
  });

  await button(page, "Delete post").click();

  await button(dialog, "Cancel").click();

  await expect(dialog).not.toBeVisible();

  const persisted = await read();

  expect(persisted.status()).toBe(200);

  const persistedPost = await persisted.json();

  // PostgreSQL stores timestamps with microsecond precision,
  // while .NET can return seven fractional digits.

  expect({
    ...persistedPost,
    updatedAtUtc: normalizeUtcTimestamp(persistedPost.updatedAtUtc),
  }).toMatchObject({
    ...updated,
    updatedAtUtc: normalizeUtcTimestamp(updated.updatedAtUtc),
  });

  // 07 — Delete the draft.

  await button(page, "Delete post").click();

  const deleted = await mutate(page, workspaceId, "DELETE", path, 204, () =>
    button(dialog, "Delete draft").click(),
  );

  expect(new URL(deleted.url()).searchParams.get("version")).toBe("2");

  await expect(page).toHaveURL(origin + "/posts");

  await expect(
    page.getByText("No posts found.", { exact: true }),
  ).toBeVisible();

  // 08 — Verify the deleted draft is no longer accessible.

  expect((await read()).status()).toBe(404);

  // 09 — Verify that deleting the draft preserves its media.

  const image = await page.request.get(
    "/api/media-content/" + workspaceId + "/" + media.id,
  );

  expect(image.status()).toBe(200);

  expect(await image.body()).toEqual(validPng);
});

test("a draft from workspace A is hidden in B and remains readable in A", async ({
  page,
  baseURL,
}) => {
  test.setTimeout(90_000);

  const a = await setup(page, baseURL);

  const title = "Private " + randomUUID().slice(0, 8);

  // 01 — Create a draft in workspace A.

  await page.goto("/posts/new");

  await button(page, "Continue to platforms").click();

  await button(page, "Continue to content").click();

  await page
    .getByLabel("Post title", {
      exact: true,
    })
    .fill(title);

  const post = await save(page, a);

  expect(post.mediaAssetId).toBeNull();

  expect(post.platformContents).toEqual([]);

  // 02 — Create and select workspace B.

  await page.goto("about:blank");

  const b = await createWorkspace(page.request);

  expect(b.id).not.toBe(a);

  await selectWorkspace(page.request, b.id);

  // 03 — Verify workspace B cannot list workspace A's draft.

  await page.goto("/posts");

  await expect(
    page.getByText("No posts found.", { exact: true }),
  ).toBeVisible();

  await expect(page.getByText(title, { exact: true })).toHaveCount(0);

  // 04 — Verify direct access is denied from workspace B.

  const path = "/posts/" + post.id;

  const [hidden] = await Promise.all([
    page.waitForResponse(
      (r) =>
        isApiResponse(r, posts + "/" + post.id, "GET") &&
        r.request().headers()["x-workspace-id"] === b.id,
    ),
    page.goto(path),
  ]);

  expect(hidden.status()).toBe(404);

  await expect(
    page.getByText("Post not found.", { exact: true }),
  ).toBeVisible();

  await expect(page.getByText(title, { exact: true })).toHaveCount(0);

  // 05 — Return to workspace A and verify access.

  await page.goto("about:blank");

  await selectWorkspace(page.request, a);

  await page.goto(path);

  await expect(page.getByText(title, { exact: true }).first()).toBeVisible();
});
