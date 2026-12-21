import { randomUUID } from "node:crypto";
import { test, expect } from "@playwright/test";

const origin = "http://localhost:3000";

let storageState;

async function csrf(api) {
  const response = await api.get(`${origin}/api/v1/auth/csrf`);

  expect(response.status()).toBe(200);

  return (await response.json()).csrfToken;
}

test.beforeAll(async ({ playwright }) => {
  const api = await playwright.request.newContext({
    baseURL: origin,
  });

  try {
    const email = `settings-${randomUUID()}@example.test`;
    const password = `E2e!${randomUUID()}Aa9`;

    const register = await api.post("/api/v1/auth/register", {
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

    const login = await api.post("/api/v1/auth/login", {
      headers: {
        "X-CSRF-TOKEN": await csrf(api),
      },
      data: { email, password },
    });

    expect(login.status()).toBe(200);

    storageState = await api.storageState();
  } finally {
    await api.dispose();
  }
});

test.describe.configure({ mode: "default" });

test.beforeEach(async ({ context }) => {
  await context.addCookies(storageState.cookies);
});

async function createWorkspace(api) {
  const response = await api.post(`${origin}/api/v1/workspaces`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      name: `Settings ${randomUUID().slice(0, 8)}`,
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
    data: { workspaceId },
  });

  expect(selected.status()).toBe(200);

  return selected.json();
}

async function openSettings(page) {
  await page.goto(`${origin}/settings`);

  await page
    .getByRole("button", {
      name: "Workspace",
      exact: true,
    })
    .click();
}

async function setupWorkspace(page) {
  const workspace = await createWorkspace(page.request);

  await selectWorkspace(page.request, workspace.id);

  await openSettings(page);

  await expect(page.getByLabel("Workspace name")).toHaveValue(workspace.name);

  return workspace;
}

async function assertContextName(api, name) {
  const response = await api.get(`${origin}/api/v1/workspaces/context`);

  expect(response.status()).toBe(200);

  const context = await response.json();

  expect(context.activeWorkspace.name).toBe(name);
}

test("owner can update and persist workspace settings", async ({ page }) => {
  const workspace = await setupWorkspace(page);

  const updatedName = `Updated ${randomUUID().slice(0, 8)}`;

  await page.getByLabel("Workspace name").fill(updatedName);
  await page.getByLabel("Time zone").fill("Europe/London");

  await page
    .getByRole("button", {
      name: "Save changes",
    })
    .click();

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

  await assertContextName(page.request, updatedName);

  await expect(
    page
      .getByRole("button")
      .filter({
        hasText: updatedName,
      })
      .first(),
  ).toBeVisible();

  await page.reload();

  await page
    .getByRole("button", {
      name: "Workspace",
      exact: true,
    })
    .click();

  await expect(page.getByLabel("Workspace name")).toHaveValue(updatedName);

  await expect(page.getByLabel("Time zone")).toHaveValue("Europe/London");
});

test("invalid settings disable saving", async ({ page }) => {
  await setupWorkspace(page);

  await page.getByLabel("Workspace name").fill("   ");

  await expect(
    page.getByRole("button", {
      name: "Save changes",
    }),
  ).toBeDisabled();

  await expect(page.getByText("Workspace name is required.")).toBeVisible();
});

test("stale settings require explicit reload and synchronize context", async ({
  page,
}) => {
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

  await page
    .getByRole("button", {
      name: "Save changes",
    })
    .click();

  await expect(
    page.getByRole("alert").filter({
      hasText: "Settings changed elsewhere",
    }),
  ).toBeVisible();

  await expect(
    page.getByRole("button", {
      name: "Save changes",
    }),
  ).toBeDisabled();

  await page
    .getByRole("button", {
      name: "Reload settings",
    })
    .click();

  await expect(page.getByLabel("Workspace name")).toHaveValue(
    "External update",
  );

  await expect(
    page
      .getByRole("button")
      .filter({
        hasText: "External update",
      })
      .first(),
  ).toBeVisible();
});

for (const role of ["admin", "member"]) {
  test(`${role} settings are read-only`, async ({ page }) => {
    const workspace = await setupWorkspace(page);

    let patchRequests = 0;

    await page.route(`**/api/v1/workspaces/${workspace.id}`, async (route) => {
      if (route.request().method() === "GET") {
        const response = await route.fetch();

        const body = await response.json();

        await route.fulfill({
          response,
          json: {
            ...body,
            currentUserRole: role,
          },
        });

        return;
      }

      if (route.request().method() === "PATCH") {
        patchRequests++;
      }

      await route.continue();
    });

    await openSettings(page);

    await expect(
      page.getByText("Only workspace owners can edit settings."),
    ).toBeVisible();

    await expect(page.getByLabel("Workspace name")).toBeDisabled();

    await expect(page.getByLabel("Time zone")).toBeDisabled();

    await expect(
      page.getByRole("button", {
        name: "Save changes",
      }),
    ).toBeDisabled();

    expect(patchRequests).toBe(0);
  });
}
