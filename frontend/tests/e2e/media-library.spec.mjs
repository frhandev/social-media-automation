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
  const email = `media-${randomUUID()}@example.test`;
  const password = `E2e!${randomUUID()}Aa9`;

  const register = await api.post(`${origin}/api/v1/auth/register`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      fullName: "Media E2E",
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
      name: `Media ${randomUUID().slice(0, 8)}`,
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

test("owner can recover from invalid upload, preview persisted media and delete it", async ({
  page,
}) => {
  test.setTimeout(90_000);

  const api = page.request;

  await authenticate(api);

  const workspace = await createWorkspace(api);

  await selectWorkspace(api, workspace.id);

  await page.goto(`${origin}/media`);

  await expect(
    page.getByText("No media available", { exact: true }),
  ).toBeVisible();

  await page
    .getByRole("button", {
      name: "Upload media",
      exact: true,
    })
    .click();

  const fileInput = page.getByLabel("Upload media files");

  await expect(fileInput).toBeAttached();
  await expect(fileInput).toBeEnabled();

  // Reproduce the background authentication refresh
  // triggered when the browser regains focus.

  const [sessionResponse] = await Promise.all([
    page.waitForResponse((response) =>
      isApiResponse(response, "/api/v1/auth/me", "GET"),
    ),
    page.evaluate(() => {
      window.dispatchEvent(new Event("focus"));
    }),
  ]);

  expect(sessionResponse.status()).toBe(200);

  await expect(fileInput).toBeAttached();
  await expect(fileInput).toBeEnabled();

  // A file claiming to be PNG but containing invalid bytes.
  // Browser-side metadata validation should pass;
  // backend signature validation must reject it.

  const [rejected] = await Promise.all([
    page.waitForResponse((response) =>
      isApiResponse(response, "/api/v1/media", "POST"),
    ),
    fileInput.setInputFiles({
      name: "invalid.png",
      mimeType: "image/png",
      buffer: Buffer.from([0xff, 0xd8, 0xff, 0xe0]),
    }),
  ]);

  expect(rejected.status()).toBe(415);

  await expect(
    page.getByRole("alert").filter({
      hasText: "Unsupported or invalid file format",
    }),
  ).toBeVisible();

  // The upload dialog must remain usable after rejection.

  await expect(fileInput).toBeEnabled();

  const afterRejection = await api.get(`${origin}/api/v1/media`, {
    headers: {
      "X-Workspace-Id": workspace.id,
    },
  });

  expect(afterRejection.status()).toBe(200);
  expect((await afterRejection.json()).totalItems).toBe(0);

  // Retry with a real, valid PNG.

  const fileName = `media-${randomUUID()}.png`;

  const [uploaded] = await Promise.all([
    page.waitForResponse((response) =>
      isApiResponse(response, "/api/v1/media", "POST"),
    ),
    fileInput.setInputFiles({
      name: fileName,
      mimeType: "image/png",
      buffer: validPng,
    }),
  ]);

  expect(uploaded.status()).toBe(201);

  const media = await uploaded.json();

  expect(media.workspaceId).toBe(workspace.id);
  expect(media.originalFileName).toBe(fileName);
  expect(media.mimeType).toBe("image/png");
  expect(media.sizeBytes).toBe(validPng.length);

  await expect(fileInput).not.toBeAttached();

  const card = page.getByRole("button").filter({
    hasText: fileName,
  });

  await expect(card).toBeVisible();

  // Verify real persistence after page reload.

  await page.reload();

  await expect(card).toBeVisible();

  await card.click();

  const preview = page.getByRole("img", {
    name: fileName,
    exact: true,
  });

  await expect(preview).toBeVisible();

  await expect
    .poll(() => preview.evaluate((image) => image.naturalWidth))
    .toBeGreaterThan(0);

  // Verify protected content delivery.

  const content = await api.get(
    `${origin}/api/media-content/${workspace.id}/${media.id}`,
  );

  expect(content.status()).toBe(200);
  expect(content.headers()["content-type"]).toContain("image/png");
  expect(content.headers()["cache-control"]).toContain("no-store");
  expect(await content.body()).toEqual(validPng);

  // Delete using the real UI.

  await page
    .getByRole("button", {
      name: "Delete media",
      exact: true,
    })
    .click();

  const [deleted] = await Promise.all([
    page.waitForResponse((response) =>
      isApiResponse(response, `/api/v1/media/${media.id}`, "DELETE"),
    ),
    page
      .getByRole("button", {
        name: "Confirm deletion",
        exact: true,
      })
      .click(),
  ]);

  expect(deleted.status()).toBe(204);

  await expect(page.getByText("Media deleted successfully.")).toBeVisible();

  await expect(card).not.toBeVisible();

  await page.reload();

  await expect(
    page.getByText("No media available", { exact: true }),
  ).toBeVisible();

  const deletedMedia = await api.get(`${origin}/api/v1/media/${media.id}`, {
    headers: {
      "X-Workspace-Id": workspace.id,
    },
  });

  expect(deletedMedia.status()).toBe(404);

  const deletedContent = await api.get(
    `${origin}/api/media-content/${workspace.id}/${media.id}`,
  );

  expect(deletedContent.status()).toBe(404);
});
