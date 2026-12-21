import { randomUUID } from "node:crypto";
import { test, expect } from "@playwright/test";

const origin = "http://localhost:3000";

async function csrf(api) {
  const response = await api.get("/api/v1/auth/csrf");

  expect(response.status()).toBe(200);

  return (await response.json()).csrfToken;
}

async function setupWorkspace(page) {
  const api = page.request;

  const email = `settings-${randomUUID()}@example.test`;
  const password = `E2e!${randomUUID()}Aa9`;

  const register = await api.post(`${origin}/api/v1/auth/register`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      fullName: "Settings E2E",
      email,
      password,
    },
  });

  expect(register.status()).toBe(201);

  const login = await api.post(`${origin}/api/v1/auth/login`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: { email, password },
  });

  expect(login.status()).toBe(200);

  const created = await api.post(`${origin}/api/v1/workspaces`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      name: `Settings ${randomUUID().slice(0, 8)}`,
      timeZone: "Europe/Istanbul",
    },
  });

  expect(created.status()).toBe(201);

  const workspace = await created.json();

  const selected = await api.put(`${origin}/api/v1/workspaces/context`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
      "X-Workspace-Context-Version": "0",
    },
    data: {
      workspaceId: workspace.id,
    },
  });

  expect(selected.status()).toBe(200);

  await page.goto(`${origin}/settings`);

  await page
    .getByRole("button", {
      name: "Workspace",
      exact: true,
    })
    .click();

  await expect(page.getByLabel("Workspace name")).toHaveValue(workspace.name);

  return workspace;
}

test("owner can update and persist workspace settings", async ({ page }) => {
  const workspace = await setupWorkspace(page);

  const updatedName = `Updated ${randomUUID().slice(0, 8)}`;

  await page.getByLabel("Workspace name").fill(updatedName);

  await page.getByLabel("Time zone").fill("Europe/London");

  await page.getByRole("button", { name: "Save changes" }).click();

  await expect(page.getByText("Workspace settings saved.")).toBeVisible();

  const response = await page.request.get(
    `${origin}/api/v1/workspaces/${workspace.id}`,
    {
      headers: {
        "X-Workspace-Id": workspace.id,
      },
    },
  );

  expect(response.status()).toBe(200);

  const persisted = await response.json();

  expect(persisted.name).toBe(updatedName);
  expect(persisted.timeZone).toBe("Europe/London");
  expect(persisted.version).toBe(2);

  await page.reload();

  await page
    .getByRole("button", {
      name: "Workspace",
      exact: true,
    })
    .click();

  await expect(page.getByLabel("Workspace name")).toHaveValue(updatedName);
});

test("invalid settings disable saving", async ({ page }) => {
  await setupWorkspace(page);

  await page.getByLabel("Workspace name").fill("   ");

  await expect(
    page.getByRole("button", { name: "Save changes" }),
  ).toBeDisabled();

  await expect(page.getByText("Workspace name is required.")).toBeVisible();
});

test("stale settings require explicit reload", async ({ page }) => {
  const workspace = await setupWorkspace(page);

  const externalUpdate = await page.request.patch(
    `${origin}/api/v1/workspaces/${workspace.id}`,
    {
      headers: {
        "X-CSRF-TOKEN": await csrf(page.request),
        "X-Workspace-Id": workspace.id,
        "If-Match": '"rev-1"',
      },
      data: {
        name: "External update",
      },
    },
  );

  expect(externalUpdate.status()).toBe(200);

  await page.getByLabel("Workspace name").fill("Stale local update");

  await page.getByRole("button", { name: "Save changes" }).click();

  await expect(
    page.getByRole("alert").filter({
      hasText: "Settings changed elsewhere",
    }),
  ).toBeVisible();

  await expect(
    page.getByRole("button", { name: "Save changes" }),
  ).toBeDisabled();

  await page.getByRole("button", { name: "Reload settings" }).click();

  await expect(page.getByLabel("Workspace name")).toHaveValue(
    "External update",
  );
});
