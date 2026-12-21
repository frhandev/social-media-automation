import { randomUUID } from "node:crypto";

import { test, expect } from "@playwright/test";

const origin = "http://localhost:3000";

const workspaceEndpoint = "/api/v1/workspaces";

const workspaceRoute = "**/api/v1/workspaces";

const contextEndpoint = "/api/v1/workspaces/context";

const contextRoute = "**/api/v1/workspaces/context";

let cookies;

let workspaceName;

// --------------------------------------------------
// Helpers
// --------------------------------------------------

async function getCsrf(api) {
  const response = await api.get("/api/v1/auth/csrf");

  expect(response.status()).toBe(200);

  const data = await response.json();

  expect(typeof data.csrfToken).toBe("string");

  expect(data.csrfToken.length).toBeGreaterThan(0);

  return data.csrfToken;
}

function submitButton(page) {
  return page.getByRole("button", {
    name: "Create workspace",
    exact: true,
  });
}

function nameInput(page) {
  return page.getByRole("textbox", {
    name: "Workspace name",
  });
}

function timeZoneInput(page) {
  return page.getByLabel("Time zone", {
    exact: true,
  });
}

async function openCreationForm(page) {
  await page.goto("/workspaces/new");

  await expect(
    page.getByRole("heading", {
      name: "Create your workspace.",
      exact: true,
    }),
  ).toBeVisible();

  await expect(submitButton(page)).toBeEnabled();
}

async function fillForm(
  page,
  name = "Test Workspace",
  timeZone = "Europe/Istanbul",
) {
  await nameInput(page).fill(name);

  await timeZoneInput(page).selectOption(timeZone);
}

function mockWorkspace(name) {
  return {
    id: randomUUID(),
    name,
    timeZone: "Europe/Istanbul",
    currentUserRole: "owner",
    version: 1,
    createdAtUtc: new Date().toISOString(),
  };
}

async function mockProblem(route, status, code, extra = {}, headers = {}) {
  await route.fulfill({
    status,

    headers: {
      "Content-Type": "application/problem+json",
      "Cache-Control": "no-store",
      ...headers,
    },

    body: JSON.stringify({
      status,
      code,
      traceId: "workspace-e2e",
      ...extra,
    }),
  });
}

async function verifyUnknownOutcome(page) {
  await expect(
    page.getByText("We could not confirm workspace creation.", {
      exact: false,
    }),
  ).toBeVisible();

  await expect(
    page.getByRole("button", {
      name: "Verification required",
      exact: true,
    }),
  ).toBeDisabled();

  await expect(nameInput(page)).toBeDisabled();

  await expect(timeZoneInput(page)).toBeDisabled();

  const recoveryLink = page.getByRole("link", {
    name: "Check existing workspaces",
    exact: true,
  });

  await expect(recoveryLink).toBeVisible();

  await expect(recoveryLink).toHaveAttribute("href", "/workspaces");
}

// --------------------------------------------------
// Real authentication setup
// --------------------------------------------------

test.beforeAll(async ({ playwright }) => {
  const id = randomUUID();

  const email = `workspace-e2e-${id}@example.test`;

  const password = `E2e!${randomUUID()}Aa9`;

  workspaceName = `E2E Workspace ${id}`;

  const api = await playwright.request.newContext({
    baseURL: origin,
    maxRedirects: 0,
  });

  try {
    // Create a disposable account.

    const registerToken = await getCsrf(api);

    const register = await api.post("/api/v1/auth/register", {
      headers: {
        "X-CSRF-TOKEN": registerToken,
      },

      data: {
        fullName: "Workspace E2E User",
        email,
        password,
      },
    });

    expect(register.status(), "Disposable registration failed").toBe(201);

    // Authenticate using the real backend.

    const loginToken = await getCsrf(api);

    const login = await api.post("/api/v1/auth/login", {
      headers: {
        "X-CSRF-TOKEN": loginToken,
      },

      data: {
        email,
        password,
      },
    });

    expect(login.status(), "Disposable login failed").toBe(200);

    const me = await api.get("/api/v1/auth/me");

    expect(me.status()).toBe(200);

    // Confirm that the disposable user has no workspace.

    const status = await api.get("/api/v1/workspaces/status");

    expect(status.status()).toBe(200);

    expect(await status.json()).toEqual({
      hasWorkspace: false,
    });

    // Keep authentication cookies in memory.

    const state = await api.storageState();

    cookies = state.cookies;

    expect(cookies.length).toBeGreaterThan(0);
  } finally {
    await api.dispose();
  }
});

// Every test receives a fresh browser context.

test.beforeEach(async ({ context }) => {
  await context.addCookies(cookies);
});

// --------------------------------------------------
// E2E-01 — Real workspace onboarding
// --------------------------------------------------

test("E2E-01: real creation selects workspace and restores context", async ({
  page,
}) => {
  await page.goto("/dashboard");

  await expect(page).toHaveURL(`${origin}/workspaces/new`);

  await expect(
    page.getByRole("heading", {
      name: "Create your workspace.",
      exact: true,
    }),
  ).toBeVisible();

  await expect(submitButton(page)).toBeEnabled();

  await expect(timeZoneInput(page)).toHaveValue("Europe/Istanbul");

  // Read initial workspace context.

  const initialResponse = await page.request.get(contextEndpoint);

  expect(initialResponse.status()).toBe(200);

  const initialContext = await initialResponse.json();

  expect(initialContext.activeWorkspace).toBeNull();

  // Create a real workspace.

  await fillForm(page, workspaceName);

  const creationPromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === workspaceEndpoint &&
      response.request().method() === "POST",
  );

  await submitButton(page).click();

  const creationResponse = await creationPromise;

  expect(creationResponse.status()).toBe(201);

  const created = await creationResponse.json();

  expect(created).toMatchObject({
    name: workspaceName,
    timeZone: "Europe/Istanbul",
    currentUserRole: "owner",
    version: 1,
  });

  expect(typeof created.id).toBe("string");

  await expect(
    page.getByRole("heading", {
      name: "You're all set.",
      exact: true,
    }),
  ).toBeVisible();

  // Verify real backend membership.

  const status = await page.request.get("/api/v1/workspaces/status");

  expect(status.status()).toBe(200);

  expect(await status.json()).toEqual({
    hasWorkspace: true,
  });

  // Select the newly created workspace.

  const continueButton = page.getByRole("button", {
    name: "Continue to dashboard",
    exact: true,
  });

  await expect(continueButton).toBeEnabled();

  const selectionPromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === contextEndpoint &&
      response.request().method() === "PUT",
  );

  await continueButton.click();

  const selectionResponse = await selectionPromise;

  expect(selectionResponse.status()).toBe(200);

  expect(selectionResponse.request().postDataJSON()).toEqual({
    workspaceId: created.id,
  });

  const selectedContext = await selectionResponse.json();

  expect(selectedContext).toMatchObject({
    contextVersion: initialContext.contextVersion + 1,

    activeWorkspace: {
      id: created.id,
      name: workspaceName,
      role: "owner",
    },
  });

  // Navigation must follow successful selection.

  await expect(page).toHaveURL(`${origin}/dashboard`);

  await expect(
    page.getByRole("heading", {
      name: "Upcoming content",
    }),
  ).toBeVisible();

  const workspaceButton = page.locator("aside").getByRole("button", {
    name: workspaceName,
    exact: true,
  });

  await expect(workspaceButton).toBeVisible();

  // Verify persisted context after reload.

  await page.reload();

  await expect(page).toHaveURL(`${origin}/dashboard`);

  await expect(workspaceButton).toBeVisible();

  const restoredResponse = await page.request.get(contextEndpoint);

  expect(restoredResponse.status()).toBe(200);

  expect(await restoredResponse.json()).toEqual(selectedContext);
});

// --------------------------------------------------
// E2E-02 — Validation and accessibility
// --------------------------------------------------

test("E2E-02: invalid form is blocked on a mobile viewport", async ({
  page,
}) => {
  let posts = 0;

  await page.route(workspaceRoute, async (route) => {
    if (route.request().method() === "POST") {
      posts++;

      await route.abort();

      return;
    }

    await route.continue();
  });

  await page.setViewportSize({
    width: 375,
    height: 812,
  });

  await openCreationForm(page);

  await submitButton(page).click();

  await expect(
    page.getByText("Workspace name is required.", { exact: true }),
  ).toBeVisible();

  await expect(nameInput(page)).toHaveAttribute("aria-invalid", "true");

  await expect(nameInput(page)).toHaveAccessibleDescription(
    /Workspace name is required/,
  );

  expect(posts).toBe(0);

  // Verify keyboard interaction.

  await nameInput(page).focus();

  await nameInput(page).fill("Valid Workspace");

  await page.keyboard.press("Tab");

  await expect(timeZoneInput(page)).toBeFocused();

  await expect(nameInput(page)).toHaveAttribute("aria-invalid", "false");

  await expect(
    page.getByText("Workspace name is required.", { exact: true }),
  ).toHaveCount(0);

  expect(posts).toBe(0);
});

// --------------------------------------------------
// E2E-03 — Pending UI and duplicate prevention
// --------------------------------------------------

test("E2E-03: pending submission disables form controls", async ({ page }) => {
  let posts = 0;

  let release;

  const hold = new Promise((resolve) => {
    release = resolve;
  });

  await page.route(workspaceRoute, async (route) => {
    posts++;

    await hold;

    await route.fulfill({
      status: 201,

      json: mockWorkspace("Mock Loading Workspace"),
    });
  });

  try {
    await openCreationForm(page);

    await fillForm(page, "Mock Loading Workspace");

    await submitButton(page).click();

    const loadingButton = page.getByRole("button", {
      name: "Creating workspace…",
    });

    await expect(loadingButton).toBeDisabled();

    await expect(nameInput(page)).toBeDisabled();

    await expect(timeZoneInput(page)).toBeDisabled();

    await expect(page.locator("form[aria-busy='true']")).toBeVisible();

    // Dispatch another submit event while pending.

    await page.locator("form").evaluate((form) => {
      form.dispatchEvent(
        new Event("submit", {
          bubbles: true,
          cancelable: true,
        }),
      );
    });

    await expect.poll(() => posts).toBe(1);

    release();

    await expect(
      page.getByRole("heading", {
        name: "You're all set.",
        exact: true,
      }),
    ).toBeVisible();

    expect(posts).toBe(1);
  } finally {
    release();
  }
});

// --------------------------------------------------
// E2E-04 — Backend field errors
// --------------------------------------------------

test("E2E-04: backend field errors are displayed safely", async ({ page }) => {
  let posts = 0;

  await page.route(workspaceRoute, async (route) => {
    posts++;

    await mockProblem(route, 400, "VALIDATION_FAILED", {
      errors: {
        Name: ["Private backend diagnostic"],
      },
    });
  });

  await openCreationForm(page);

  await fillForm(page);

  await submitButton(page).click();

  await expect(
    page.getByText("Check your workspace name.", { exact: true }),
  ).toBeVisible();

  await expect(nameInput(page)).toHaveAttribute("aria-invalid", "true");

  await expect(
    page.getByText("Private backend diagnostic", { exact: true }),
  ).toHaveCount(0);

  await expect(submitButton(page)).toBeEnabled();

  await nameInput(page).fill("Corrected Workspace");

  await expect(
    page.getByText("Check your workspace name.", { exact: true }),
  ).toHaveCount(0);

  await expect(nameInput(page)).toHaveAttribute("aria-invalid", "false");

  expect(posts).toBe(1);
});

// --------------------------------------------------
// E2E-05 — Rate limit cooldown
// --------------------------------------------------

test("E2E-05: HTTP 429 disables submission until cooldown ends", async ({
  page,
}) => {
  let posts = 0;

  await page.route(workspaceRoute, async (route) => {
    posts++;

    await mockProblem(
      route,
      429,
      "RATE_LIMITED",
      {},
      {
        "Retry-After": "5",
      },
    );
  });

  await openCreationForm(page);

  await fillForm(page);

  await submitButton(page).click();

  await expect(
    page.getByText("Too many requests. Please try again later.", {
      exact: true,
    }),
  ).toBeVisible();

  await expect(
    page.getByRole("button", {
      name: /Try again in \d+s/,
    }),
  ).toBeDisabled();

  await expect(submitButton(page)).toBeEnabled({
    timeout: 12_000,
  });

  // No automatic retry after the cooldown.

  expect(posts).toBe(1);
});

// --------------------------------------------------
// E2E-06 — Uncertain server failure
// --------------------------------------------------

test("E2E-06: HTTP 500 locks the form without automatic retry", async ({
  page,
}) => {
  let posts = 0;

  await page.route(workspaceRoute, async (route) => {
    posts++;

    await mockProblem(route, 500, "INTERNAL_ERROR", {
      detail: "Private server exception",
    });
  });

  await openCreationForm(page);

  await fillForm(page);

  await submitButton(page).click();

  await verifyUnknownOutcome(page);

  await expect(
    page.getByText("Private server exception", { exact: true }),
  ).toHaveCount(0);

  expect(posts).toBe(1);
});

// --------------------------------------------------
// E2E-07 — Actual 20-second request timeout
// --------------------------------------------------

test("E2E-07: request timeout locks uncertain creation", async ({ page }) => {
  test.setTimeout(60_000);

  let posts = 0;

  let release;

  const hold = new Promise((resolve) => {
    release = resolve;
  });

  await page.route(workspaceRoute, async (route) => {
    posts++;

    // Keep the POST pending until the application aborts it.

    await hold;

    // The browser may have cancelled the request already.

    await route.abort().catch(() => {});
  });

  try {
    await openCreationForm(page);

    await fillForm(page);

    await submitButton(page).click();

    await expect(
      page.getByRole("button", {
        name: "Creating workspace…",
      }),
    ).toBeDisabled();

    // Exercise the actual application timeout.

    await expect(
      page.getByRole("button", {
        name: "Verification required",
        exact: true,
      }),
    ).toBeDisabled({
      timeout: 30_000,
    });

    await verifyUnknownOutcome(page);

    expect(posts).toBe(1);
  } finally {
    release();
  }
});

// --------------------------------------------------
// E2E-08 — Selection failure and recovery
// --------------------------------------------------

test("E2E-08: failed selection retries without duplicate creation", async ({
  page,
}) => {
  let posts = 0;

  let puts = 0;

  let rejectSelection = true;

  const name = `Recovery Workspace ${randomUUID()}`;

  // Count real workspace creation requests.

  await page.route(workspaceRoute, async (route) => {
    if (route.request().method() === "POST") {
      posts++;
    }

    await route.continue();
  });

  // Reject the first selection request only.

  await page.route(contextRoute, async (route) => {
    if (route.request().method() !== "PUT") {
      await route.continue();

      return;
    }

    puts++;

    if (rejectSelection) {
      await mockProblem(route, 409, "HTTP_ERROR");

      return;
    }

    await route.continue();
  });

  // Create a real workspace.

  await openCreationForm(page);

  await fillForm(page, name);

  const creationPromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === workspaceEndpoint &&
      response.request().method() === "POST",
  );

  await submitButton(page).click();

  const creationResponse = await creationPromise;

  expect(creationResponse.status()).toBe(201);

  const created = await creationResponse.json();

  const successHeading = page.getByRole("heading", {
    name: "You're all set.",
    exact: true,
  });

  await expect(successHeading).toBeVisible();

  // First selection attempt fails.

  const continueButton = page.getByRole("button", {
    name: "Continue to dashboard",
    exact: true,
  });

  await expect(continueButton).toBeEnabled();

  const conflictPromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === contextEndpoint &&
      response.request().method() === "PUT",
  );

  await continueButton.click();

  const conflictResponse = await conflictPromise;

  expect(conflictResponse.status()).toBe(409);

  await expect(
    page.getByText(
      "Your workspace was created, but it could not be selected. Please try again.",
      { exact: true },
    ),
  ).toBeVisible();

  await expect(successHeading).toBeVisible();

  await expect(page).toHaveURL(`${origin}/workspaces/new`);

  expect(posts).toBe(1);

  expect(puts).toBe(1);

  // Allow the next selection to reach the backend.

  rejectSelection = false;

  const retryButton = page.getByRole("button", {
    name: "Retry workspace selection",
    exact: true,
  });

  await expect(retryButton).toBeEnabled();

  const retryPromise = page.waitForResponse(
    (response) =>
      new URL(response.url()).pathname === contextEndpoint &&
      response.request().method() === "PUT",
  );

  await retryButton.click();

  const retryResponse = await retryPromise;

  expect(retryResponse.status()).toBe(200);

  expect(retryResponse.request().postDataJSON()).toEqual({
    workspaceId: created.id,
  });

  await expect(page).toHaveURL(`${origin}/dashboard`);

  await expect(
    page.locator("aside").getByRole("button", {
      name,
      exact: true,
    }),
  ).toBeVisible();

  // Confirm authoritative backend state.

  const contextResponse = await page.request.get(contextEndpoint);

  expect(contextResponse.status()).toBe(200);

  expect(await contextResponse.json()).toMatchObject({
    activeWorkspace: {
      id: created.id,
      name,
      role: "owner",
    },
  });

  // Exactly one creation and two selection attempts.

  expect(posts).toBe(1);

  expect(puts).toBe(2);
});
