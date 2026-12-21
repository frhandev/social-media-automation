import { randomUUID } from "node:crypto";

import { test, expect } from "@playwright/test";

const origin = "http://localhost:3000";

const endpoint = "/api/v1/workspaces";

const contextEndpoint = "/api/v1/workspaces/context";

const contextRoute = "**/api/v1/workspaces/context";

const listingRoute = /\/api\/v1\/workspaces(?:\?.*)?$/;

const runId = randomUUID().slice(0, 12);

let accountA;
let accountB;
let accountC;

let workspacesA;
let workspacesB;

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

async function createAccount(playwright, label, count) {
  const email = `listing-${label}-${randomUUID()}@example.test`;

  const password = `E2e!${randomUUID()}Aa9`;

  const api = await playwright.request.newContext({
    baseURL: origin,
    maxRedirects: 0,
  });

  try {
    const registerToken = await getCsrf(api);

    const register = await api.post("/api/v1/auth/register", {
      headers: {
        "X-CSRF-TOKEN": registerToken,
      },
      data: {
        fullName: `Listing E2E ${label}`,
        email,
        password,
      },
    });

    expect(register.status(), "Registration failed").toBe(201);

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

    expect(login.status(), "Login failed").toBe(200);

    const me = await api.get("/api/v1/auth/me");

    expect(me.status()).toBe(200);

    const user = await me.json();

    const created = [];

    for (let index = 1; index <= count; index++) {
      const name = `WL ${runId} ${label}${index}`;

      const token = await getCsrf(api);

      const result = await api.post(endpoint, {
        headers: {
          "X-CSRF-TOKEN": token,
        },
        data: {
          name,
          timeZone: "Europe/Istanbul",
        },
      });

      expect(
        result.status(),
        `Workspace creation failed: ${label}${index}`,
      ).toBe(201);

      const workspace = await result.json();

      expect(workspace).toMatchObject({
        name,
        timeZone: "Europe/Istanbul",
        currentUserRole: "owner",
        version: 1,
      });

      created.push(workspace);
    }

    const listing = await api.get(`${endpoint}?page=1&pageSize=100`);

    expect(listing.status()).toBe(200);

    const data = await listing.json();

    expect(data.totalItems).toBe(count);

    expect(data.items.map((item) => item.id).sort()).toEqual(
      created.map((item) => item.id).sort(),
    );

    const state = await api.storageState();

    expect(state.cookies.length).toBeGreaterThan(0);

    return {
      userId: user.id,
      email,
      password,
      cookies: state.cookies,
      workspaces: data.items,
    };
  } finally {
    await api.dispose();
  }
}

async function authenticate(context, account) {
  await context.addCookies(account.cookies);
}

function list(page) {
  return page.getByRole("list", {
    name: "Workspace list",
    exact: true,
  });
}

function previous(page) {
  return page.getByRole("button", {
    name: "Previous workspace page",
  });
}

function next(page) {
  return page.getByRole("button", {
    name: "Next workspace page",
  });
}

function pageSize(page) {
  return page.getByLabel("Workspaces per page", {
    exact: true,
  });
}

function pagination(page) {
  return page.getByRole("navigation", {
    name: "Workspace pagination",
  });
}

function workspaceRoot(page) {
  return page.locator("[data-workspace-id]");
}

function listingResponse(page, requestedPage, size) {
  return page.waitForResponse((response) => {
    const url = new URL(response.url());

    return (
      url.pathname === endpoint &&
      response.request().method() === "GET" &&
      url.searchParams.get("page") === String(requestedPage) &&
      url.searchParams.get("pageSize") === String(size)
    );
  });
}

function waitForContextResponse(page, method) {
  return page.waitForResponse((response) => {
    return (
      new URL(response.url()).pathname === contextEndpoint &&
      response.request().method() === method
    );
  });
}

async function readContext(api) {
  const response = await api.get(contextEndpoint);

  expect(response.status()).toBe(200);

  return response.json();
}

async function clearContext(api) {
  const current = await readContext(api);

  const csrfToken = await getCsrf(api);

  const response = await api.delete(contextEndpoint, {
    headers: {
      "X-CSRF-TOKEN": csrfToken,
      "X-Workspace-Context-Version": String(current.contextVersion),
    },
  });

  expect(response.status()).toBe(200);

  const result = await response.json();

  expect(result.activeWorkspace).toBeNull();

  expect(result.contextVersion).toBe(
    current.contextVersion + (current.activeWorkspace === null ? 0 : 1),
  );

  return result;
}

async function openListing(page) {
  await page.goto("/workspaces");

  await expect(
    page.getByRole("heading", {
      name: "Your workspaces.",
      exact: true,
    }),
  ).toBeVisible();
}

async function assertCards(page, items) {
  const cards = list(page).getByRole("listitem");

  await expect(cards).toHaveCount(items.length);

  for (let index = 0; index < items.length; index++) {
    await expect(
      cards.nth(index).getByText(items[index].name, {
        exact: true,
      }),
    ).toBeVisible();

    await expect(
      cards.nth(index).getByText("Owner", {
        exact: true,
      }),
    ).toBeVisible();

    await expect(
      cards.nth(index).getByText("Europe/Istanbul", {
        exact: true,
      }),
    ).toBeVisible();
  }
}

async function realListing(api, requestedPage = 1, size = 20) {
  const response = await api.get(
    `${endpoint}?page=${requestedPage}&pageSize=${size}`,
  );

  expect(response.status()).toBe(200);

  expect(response.headers()["cache-control"]).toContain("no-store");

  return response.json();
}

async function problem(route, status, code) {
  await route.fulfill({
    status,
    headers: {
      "Content-Type": "application/problem+json",
      "Cache-Control": "no-store",
    },
    body: JSON.stringify({
      status,
      code,
      traceId: "workspace-listing-e2e",
      detail: "Private listing diagnostic",
    }),
  });
}

async function failContext(route) {
  if (route.request().method() === "GET") {
    await problem(route, 503, "HTTP_ERROR");

    return;
  }

  await route.continue();
}

function deferred() {
  let resolve;

  const promise = new Promise((done) => {
    resolve = done;
  });

  return {
    promise,
    resolve,
  };
}

// --------------------------------------------------
// Disposable real backend data
// --------------------------------------------------

test.beforeAll(async ({ playwright }) => {
  test.setTimeout(120_000);

  accountA = await createAccount(playwright, "A", 7);

  accountB = await createAccount(playwright, "B", 1);

  accountC = await createAccount(playwright, "C", 0);

  workspacesA = accountA.workspaces;

  workspacesB = accountB.workspaces;
});

// --------------------------------------------------
// WL-E2E-01 - Real listing
// --------------------------------------------------

test("WL-E2E-01: real workspace listing displays persisted data", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  const pending = listingResponse(page, 1, 20);

  await openListing(page);

  const response = await pending;

  expect(response.status()).toBe(200);

  const data = await response.json();

  expect(data.totalItems).toBe(7);
  expect(data.totalPages).toBe(1);

  expect(data.items).toEqual(workspacesA);

  await assertCards(page, data.items);

  await expect(
    page.getByText("7 shown · 7 total", {
      exact: true,
    }),
  ).toBeVisible();

  await expect(previous(page)).toBeDisabled();

  await expect(next(page)).toBeDisabled();
});

// --------------------------------------------------
// WL-E2E-02 - Real pagination
// --------------------------------------------------

test("WL-E2E-02: page size and pagination use real backend data", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  await openListing(page);

  await assertCards(page, workspacesA);

  const firstRequest = listingResponse(page, 1, 6);

  await pageSize(page).selectOption("6");

  const firstResponse = await firstRequest;

  expect(firstResponse.status()).toBe(200);

  const firstData = await firstResponse.json();

  expect(firstData.totalItems).toBe(7);
  expect(firstData.totalPages).toBe(2);

  expect(firstData.items).toEqual(workspacesA.slice(0, 6));

  await assertCards(page, firstData.items);

  await expect(pagination(page)).toContainText("Page 1 of 2");

  await expect(previous(page)).toBeDisabled();

  await expect(next(page)).toBeEnabled();

  const secondRequest = listingResponse(page, 2, 6);

  await next(page).click();

  const secondResponse = await secondRequest;

  expect(secondResponse.status()).toBe(200);

  const secondData = await secondResponse.json();

  expect(secondData.items).toEqual(workspacesA.slice(6));

  await assertCards(page, secondData.items);

  await expect(pagination(page)).toContainText("Page 2 of 2");

  await expect(next(page)).toBeDisabled();

  await expect(previous(page)).toBeEnabled();

  const previousRequest = listingResponse(page, 1, 6);

  await previous(page).click();

  expect((await previousRequest).status()).toBe(200);

  await assertCards(page, firstData.items);

  await expect(pagination(page)).toContainText("Page 1 of 2");

  await next(page).click();

  await expect(pagination(page)).toContainText("Page 2 of 2");

  const resetRequest = listingResponse(page, 1, 12);

  await pageSize(page).selectOption("12");

  const resetResponse = await resetRequest;

  expect(resetResponse.status()).toBe(200);

  await assertCards(page, workspacesA);

  await expect(pagination(page)).toContainText("Page 1 of 1");
});

// --------------------------------------------------
// WL-E2E-03 - Real empty membership and onboarding
// --------------------------------------------------

test("WL-E2E-03: user without memberships receives the real empty state", async ({
  page,
  context,
}) => {
  await authenticate(context, accountC);

  // Protected routes must redirect users without
  // memberships to workspace onboarding.

  await page.goto("/dashboard");

  await expect(page).toHaveURL(`${origin}/workspaces/new`);

  await expect(
    page.getByRole("heading", {
      name: "Create your workspace.",
      exact: true,
    }),
  ).toBeVisible();

  const pending = listingResponse(page, 1, 20);

  await openListing(page);

  const response = await pending;

  expect(response.status()).toBe(200);

  expect(await response.json()).toEqual({
    items: [],
    page: 1,
    pageSize: 20,
    totalItems: 0,
    totalPages: 0,
  });

  await expect(
    page.getByText("No workspaces yet", {
      exact: true,
    }),
  ).toBeVisible();

  await expect(list(page)).toHaveCount(0);

  await expect(previous(page)).toBeDisabled();

  await expect(next(page)).toBeDisabled();

  await page
    .getByRole("link", {
      name: "Create your first workspace",
    })
    .click();

  await expect(page).toHaveURL(`${origin}/workspaces/new`);
});

// --------------------------------------------------
// WL-E2E-04 - Real account isolation
// --------------------------------------------------

test("WL-E2E-04: independent browser contexts isolate account data", async ({
  browser,
}) => {
  const contextA = await browser.newContext({
    baseURL: origin,
  });

  const contextB = await browser.newContext({
    baseURL: origin,
  });

  try {
    await authenticate(contextA, accountA);

    await authenticate(contextB, accountB);

    const pageA = await contextA.newPage();

    const pageB = await contextB.newPage();

    await Promise.all([openListing(pageA), openListing(pageB)]);

    await assertCards(pageA, workspacesA);

    await assertCards(pageB, workspacesB);

    for (const workspace of workspacesA) {
      await expect(
        pageB.getByText(workspace.name, {
          exact: true,
        }),
      ).toHaveCount(0);
    }

    await expect(
      pageA.getByText(workspacesB[0].name, {
        exact: true,
      }),
    ).toHaveCount(0);

    const [dataA, dataB] = await Promise.all([
      realListing(contextA.request),
      realListing(contextB.request),
    ]);

    expect(dataA.totalItems).toBe(7);

    expect(dataB.totalItems).toBe(1);

    expect(dataA.items).toEqual(workspacesA);

    expect(dataB.items).toEqual(workspacesB);
  } finally {
    await Promise.all([contextA.close(), contextB.close()]);
  }
});

// --------------------------------------------------
// WL-E2E-05 - Guest protection
// --------------------------------------------------

test("WL-E2E-05: guest cannot access the workspace listing", async ({
  page,
}) => {
  // Protected application routes require authentication.

  await page.goto("/dashboard");

  await expect(page).toHaveURL(/\/login(?:\?.*)?$/);

  await expect(workspaceRoot(page)).toHaveCount(0);

  await page.goto("/workspaces");

  await expect(page).toHaveURL(/\/login(?:\?.*)?$/);

  await expect(list(page)).toHaveCount(0);

  const response = await page.request.get(`${endpoint}?page=1&pageSize=20`);

  expect(response.status()).toBe(401);
});

// --------------------------------------------------
// WL-E2E-06 - Selection, switching, state isolation
// and context restoration
// --------------------------------------------------

test("WL-E2E-06: workspace selection, switching and restoration work", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  const first = workspacesA[0];

  const second = workspacesA[1];

  const initial = await readContext(page.request);

  await openListing(page);

  await assertCards(page, workspacesA);

  const firstSelection = list(page).getByRole("button", {
    name: new RegExp(`^(Select|Open) ${first.name}$`),
  });

  await expect(firstSelection).toBeEnabled();

  const [selectionResponse] = await Promise.all([
    waitForContextResponse(page, "PUT"),
    firstSelection.click(),
  ]);

  expect(selectionResponse.status()).toBe(200);

  await expect(page).toHaveURL(`${origin}/dashboard`);

  const selected = await readContext(page.request);

  expect(selected.activeWorkspace.id).toBe(first.id);

  expect(selected.contextVersion).toBe(
    initial.contextVersion + (initial.activeWorkspace?.id === first.id ? 0 : 1),
  );

  const sidebar = page.locator("aside");

  const firstWorkspaceButton = sidebar.getByRole("button", {
    name: first.name,
    exact: true,
  });

  await expect(firstWorkspaceButton).toBeVisible();

  // Verify the initial workspace-scoped application root.

  const root = workspaceRoot(page);

  await expect(root).toHaveAttribute(
    "data-workspace-id",
    first.id.toLowerCase(),
  );

  await expect(root).toBeVisible();

  const previousRoot = await root.elementHandle();

  expect(previousRoot).not.toBeNull();

  try {
    await firstWorkspaceButton.click();

    const switchButton = sidebar.getByRole("button", {
      name: `Switch to ${second.name}`,
      exact: true,
    });

    await expect(switchButton).toBeEnabled();

    const [switchResponse] = await Promise.all([
      waitForContextResponse(page, "PUT"),
      switchButton.click(),
    ]);

    expect(switchResponse.status()).toBe(200);

    await expect(
      sidebar.getByRole("button", {
        name: second.name,
        exact: true,
      }),
    ).toBeVisible();

    // Verify that the new workspace has its own
    // application subtree.

    await expect(root).toHaveAttribute(
      "data-workspace-id",
      second.id.toLowerCase(),
    );

    await expect(root).toBeVisible();

    // The previous workspace root must be detached,
    // not merely hidden or renamed.

    expect(await previousRoot.evaluate((element) => element.isConnected)).toBe(
      false,
    );
  } finally {
    await previousRoot?.dispose();
  }

  const switched = await readContext(page.request);

  expect(switched.activeWorkspace.id).toBe(second.id);

  expect(switched.contextVersion).toBe(selected.contextVersion + 1);

  // Verify context restoration after a full reload.

  await page.reload();

  await expect(
    sidebar.getByRole("button", {
      name: second.name,
      exact: true,
    }),
  ).toBeVisible();

  await expect(root).toHaveAttribute(
    "data-workspace-id",
    second.id.toLowerCase(),
  );

  expect(await readContext(page.request)).toEqual(switched);

  await sidebar
    .getByRole("link", {
      name: "Workspaces",
      exact: true,
    })
    .click();

  await expect(page).toHaveURL(`${origin}/workspaces`);

  await expect(
    list(page).getByRole("button", {
      name: `Open ${second.name}`,
      exact: true,
    }),
  ).toBeEnabled();

  await page
    .getByRole("button", {
      name: "Dashboard",
      exact: true,
    })
    .click();

  await expect(page).toHaveURL(`${origin}/dashboard`);

  await expect(root).toHaveAttribute(
    "data-workspace-id",
    second.id.toLowerCase(),
  );

  expect(await readContext(page.request)).toEqual(switched);
});

// --------------------------------------------------
// WL-E2E-07 - Delayed real response
// --------------------------------------------------

test("WL-E2E-07: loading controls remain safe during a delayed real response", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  const hold = deferred();

  const fetched = deferred();

  await page.route(listingRoute, async (route) => {
    if (route.request().method() !== "GET") {
      await route.continue();

      return;
    }

    const upstream = await route.fetch();

    fetched.resolve();

    await hold.promise;

    await route
      .fulfill({
        response: upstream,
      })
      .catch(() => {});
  });

  try {
    await openListing(page);

    await fetched.promise;

    await expect(
      page.getByText("Loading workspaces...", {
        exact: true,
      }),
    ).toBeVisible();

    await expect(page.locator("div[aria-busy='true']")).toBeVisible();

    await expect(list(page)).toHaveCount(0);

    await expect(previous(page)).toBeDisabled();

    await expect(next(page)).toBeDisabled();

    hold.resolve();

    await assertCards(page, workspacesA);

    await expect(
      page.getByText("Loading workspaces...", {
        exact: true,
      }),
    ).toHaveCount(0);
  } finally {
    hold.resolve();
  }
});

// --------------------------------------------------
// WL-E2E-08 - HTTP 500 and retry
// --------------------------------------------------

test("WL-E2E-08: server failure is sanitized and retry uses the real API", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  let attempts = 0;

  await page.route(listingRoute, async (route) => {
    if (route.request().method() !== "GET") {
      await route.continue();

      return;
    }

    attempts++;

    if (attempts === 1) {
      await problem(route, 500, "INTERNAL_ERROR");

      return;
    }

    await route.continue();
  });

  await openListing(page);

  const alert = page.getByRole("alert").filter({
    hasText: "Unable to load workspaces",
  });

  await expect(alert).toBeVisible();

  await expect(page.getByText("Private listing diagnostic")).toHaveCount(0);

  await expect(list(page)).toHaveCount(0);

  expect(attempts).toBe(1);

  await alert
    .getByRole("button", {
      name: "Try again",
    })
    .click();

  await assertCards(page, workspacesA);

  expect(attempts).toBe(2);

  await expect(alert).toHaveCount(0);
});

// --------------------------------------------------
// WL-E2E-09 - Network failure and retry
// --------------------------------------------------

test("WL-E2E-09: network failure allows explicit recovery", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  let attempts = 0;

  await page.route(listingRoute, async (route) => {
    if (route.request().method() !== "GET") {
      await route.continue();

      return;
    }

    attempts++;

    if (attempts === 1) {
      await route.abort("failed");

      return;
    }

    await route.continue();
  });

  await openListing(page);

  await expect(
    page.getByText("Unable to connect to the server. Check your connection.", {
      exact: true,
    }),
  ).toBeVisible();

  await expect(list(page)).toHaveCount(0);

  expect(attempts).toBe(1);

  await page
    .getByRole("button", {
      name: "Try again",
      exact: true,
    })
    .click();

  await assertCards(page, workspacesA);

  expect(attempts).toBe(2);
});

// --------------------------------------------------
// WL-E2E-10 - Session revalidation
// --------------------------------------------------

test("WL-E2E-10: HTTP 401 requires session verification before recovery", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  let attempts = 0;

  await page.route(listingRoute, async (route) => {
    if (route.request().method() !== "GET") {
      await route.continue();

      return;
    }

    attempts++;

    if (attempts === 1) {
      await problem(route, 401, "UNAUTHORIZED");

      return;
    }

    await route.continue();
  });

  await openListing(page);

  const checkSession = page.getByRole("button", {
    name: "Check session",
    exact: true,
  });

  await expect(checkSession).toBeVisible();

  await expect(pageSize(page)).toBeDisabled();

  await expect(previous(page)).toBeDisabled();

  await expect(next(page)).toBeDisabled();

  await expect(list(page)).toHaveCount(0);

  expect(attempts).toBe(1);

  const meRequest = page.waitForResponse((response) => {
    return (
      new URL(response.url()).pathname === "/api/v1/auth/me" &&
      response.request().method() === "GET"
    );
  });

  await checkSession.click();

  const meResponse = await meRequest;

  expect(meResponse.status()).toBe(200);

  await assertCards(page, workspacesA);

  await expect(pageSize(page)).toBeEnabled();

  await expect(checkSession).toHaveCount(0);
});

// --------------------------------------------------
// WL-E2E-11 - Out-of-range recovery
// --------------------------------------------------

test("WL-E2E-11: unavailable page recovers to a valid real page", async ({
  page,
  context,
}) => {
  await authenticate(context, accountA);

  let simulated = false;

  await page.route(listingRoute, async (route) => {
    if (route.request().method() !== "GET") {
      await route.continue();

      return;
    }

    const url = new URL(route.request().url());

    if (
      !simulated &&
      url.searchParams.get("page") === "2" &&
      url.searchParams.get("pageSize") === "6"
    ) {
      simulated = true;

      await route.fulfill({
        status: 200,
        json: {
          items: [],
          page: 2,
          pageSize: 6,
          totalItems: 6,
          totalPages: 1,
        },
      });

      return;
    }

    await route.continue();
  });

  await openListing(page);

  await assertCards(page, workspacesA);

  await pageSize(page).selectOption("6");

  await assertCards(page, workspacesA.slice(0, 6));

  await next(page).click();

  await expect(
    page.getByText("Page unavailable", {
      exact: true,
    }),
  ).toBeVisible();

  await expect(list(page)).toHaveCount(0);

  const recovery = listingResponse(page, 1, 6);

  await page
    .getByRole("button", {
      name: "Go to page 1",
      exact: true,
    })
    .click();

  expect((await recovery).status()).toBe(200);

  await assertCards(page, workspacesA.slice(0, 6));

  await expect(pagination(page)).toContainText("Page 1 of 2");

  expect(simulated).toBe(true);
});

// --------------------------------------------------
// WL-E2E-12 - Real cross-tab logout
// --------------------------------------------------

test("WL-E2E-12: cross-tab logout removes access to listing data", async ({
  page,
  context,
}) => {
  // Use a separate login session for this test.

  const token = await getCsrf(context.request);

  const login = await context.request.post("/api/v1/auth/login", {
    headers: {
      "X-CSRF-TOKEN": token,
    },
    data: {
      email: accountA.email,
      password: accountA.password,
    },
  });

  expect(login.status()).toBe(200);

  await openListing(page);

  await assertCards(page, workspacesA);

  const otherTab = await context.newPage();

  try {
    await openListing(otherTab);

    await assertCards(otherTab, workspacesA);

    const logoutToken = await getCsrf(context.request);

    const logout = await context.request.post("/api/v1/auth/logout", {
      headers: {
        "X-CSRF-TOKEN": logoutToken,
      },
    });

    expect(logout.status()).toBe(204);

    // Simulate returning to a tab after its shared
    // authentication cookie has been invalidated.

    await otherTab.bringToFront();

    await otherTab.evaluate(() => {
      window.dispatchEvent(new Event("focus"));
    });

    await expect(otherTab).toHaveURL(/\/login(?:\?.*)?$/, {
      timeout: 20_000,
    });

    await expect(list(otherTab)).toHaveCount(0);

    await page.bringToFront();

    await page.evaluate(() => {
      window.dispatchEvent(new Event("focus"));
    });

    await expect(page).toHaveURL(/\/login(?:\?.*)?$/, {
      timeout: 20_000,
    });

    await expect(list(page)).toHaveCount(0);

    const response = await context.request.get(
      `${endpoint}?page=1&pageSize=20`,
    );

    expect(response.status()).toBe(401);
  } finally {
    await otherTab.close();
  }
});

// --------------------------------------------------
// WL-E2E-13 - Active workspace route protection
// and application state recovery
// --------------------------------------------------

test("WL-E2E-13: active workspace is required and context failure is recoverable", async ({
  page,
  context,
}) => {
  await authenticate(context, accountB);

  // 1. Establish a known initial context.

  const initial = await clearContext(page.request);

  expect(initial.activeWorkspace).toBeNull();

  // 2. Membership alone must not grant access.

  await page.goto("/dashboard");

  await expect(page).toHaveURL(`${origin}/workspaces`);

  await assertCards(page, workspacesB);

  const dashboardHeading = page.getByRole("heading", {
    name: "Upcoming content",
    exact: true,
  });

  await expect(dashboardHeading).toBeHidden();

  await expect(workspaceRoot(page)).toHaveCount(0);

  // 3. Select the real workspace.

  const workspace = workspacesB[0];

  const selectionButton = list(page).getByRole("button", {
    name: `Select ${workspace.name}`,
    exact: true,
  });

  await expect(selectionButton).toBeEnabled();

  const [selectionResponse] = await Promise.all([
    waitForContextResponse(page, "PUT"),
    selectionButton.click(),
  ]);

  expect(selectionResponse.status()).toBe(200);

  const selected = await selectionResponse.json();

  expect(selected.activeWorkspace.id).toBe(workspace.id);

  expect(selected.contextVersion).toBe(initial.contextVersion + 1);

  await expect(page).toHaveURL(`${origin}/dashboard`);

  await expect(dashboardHeading).toBeVisible();

  await expect(workspaceRoot(page)).toHaveAttribute(
    "data-workspace-id",
    workspace.id.toLowerCase(),
  );

  // 4. Simulate a browser-side context failure.

  await page.route(contextRoute, failContext);

  try {
    // Trigger the existing authentication revalidation.

    await page.evaluate(() => {
      window.dispatchEvent(new Event("focus"));
    });

    await expect(
      page.getByRole("heading", {
        name: "Workspace unavailable",
        exact: true,
      }),
    ).toBeVisible({
      timeout: 15_000,
    });

    await expect(dashboardHeading).toBeHidden();

    // Failed context verification must remove the
    // previously admitted workspace subtree.

    await expect(workspaceRoot(page)).toHaveCount(0);

    await expect(page.getByText("Private listing diagnostic")).toHaveCount(0);
  } finally {
    await page.unroute(contextRoute, failContext);
  }

  // 5. Recover using the real context API.

  const retry = page.getByRole("button", {
    name: "Retry context",
    exact: true,
  });

  await expect(retry).toBeEnabled();

  const [recoveryResponse] = await Promise.all([
    waitForContextResponse(page, "GET"),
    retry.click(),
  ]);

  expect(recoveryResponse.status()).toBe(200);

  const recovered = await recoveryResponse.json();

  expect(recovered.activeWorkspace.id).toBe(workspace.id);

  expect(recovered.contextVersion).toBe(selected.contextVersion);

  await expect(dashboardHeading).toBeVisible();

  await expect(workspaceRoot(page)).toHaveAttribute(
    "data-workspace-id",
    workspace.id.toLowerCase(),
  );

  await expect(workspaceRoot(page)).toBeVisible();

  await expect(page).toHaveURL(`${origin}/dashboard`);

  // Recovery must not modify the authoritative context.

  expect(await readContext(page.request)).toEqual(selected);
});

// --------------------------------------------------
// WL-E2E-14 - Workspace listing context recovery
// --------------------------------------------------

test("WL-E2E-14: listing recovers from initial context failure", async ({
  page,
  context,
}) => {
  await authenticate(context, accountB);

  const initial = await readContext(page.request);

  const workspace = workspacesB[0];

  await page.route(contextRoute, failContext);

  const retry = page.getByRole("button", {
    name: "Retry workspace context",
    exact: true,
  });

  const selection = list(page).getByRole("button", {
    name: new RegExp(`^(Select|Open) ${workspace.name}$`),
  });

  try {
    await openListing(page);

    // Workspace membership data can remain visible,
    // but selection must be disabled.

    await assertCards(page, workspacesB);

    await expect(retry).toBeVisible();

    await expect(selection).toBeDisabled();

    await expect(page.getByText("Private listing diagnostic")).toHaveCount(0);
  } finally {
    await page.unroute(contextRoute, failContext);
  }

  // Recover the context without selecting a workspace
  // or navigating automatically.

  await expect(retry).toBeEnabled();

  const [recoveryResponse] = await Promise.all([
    waitForContextResponse(page, "GET"),
    retry.click(),
  ]);

  expect(recoveryResponse.status()).toBe(200);

  expect(await recoveryResponse.json()).toEqual(initial);

  await expect(selection).toBeEnabled();

  await expect(retry).toHaveCount(0);

  await expect(page).toHaveURL(`${origin}/workspaces`);

  await expect(workspaceRoot(page)).toHaveCount(0);

  expect(await readContext(page.request)).toEqual(initial);
});
