import { randomUUID } from "node:crypto";
import { test, expect } from "@playwright/test";

const origin = "http://localhost:3000";

const accountsPath = "/api/v1/social-accounts";

const connectPath = "/api/v1/social-accounts/youtube/connect";

const channel = {
  id: "e30d037e-9c2f-4c50-b08b-603a264b4ddf",
  platform: "youtube",
  displayName: "SocialFlow E2E Channel",
  providerAccountId: "UC1234567890abcdefghij12",
  status: "connected",
  scopes: [
    "https://www.googleapis.com/auth/youtube.readonly",
    "https://www.googleapis.com/auth/youtube.upload",
  ],
  lastVerifiedAtUtc: "2027-01-02T12:00:00Z",
};

let cookies;

test.describe.configure({ mode: "default" });

test.beforeAll(async ({ playwright }, testInfo) => {
  if (
    testInfo.project.use.baseURL !== origin ||
    process.env.SOCIALFLOW_E2E_ALLOW_WRITE !== "1"
  ) {
    throw new Error("Use the disposable local E2E database only.");
  }

  const api = await playwright.request.newContext({
    baseURL: origin,
  });

  try {
    await authenticate(api);

    cookies = (await api.storageState()).cookies;

    expect(cookies.length).toBeGreaterThan(0);
  } finally {
    await api.dispose();
  }
});

test.beforeEach(async ({ context }) => {
  await context.addCookies(cookies);
});

test.afterAll(() => {
  cookies = undefined;
});

async function csrf(api) {
  const response = await api.get(`${origin}/api/v1/auth/csrf`);

  expect(response.status()).toBe(200);

  return (await response.json()).csrfToken;
}

async function authenticate(api) {
  const email = `youtube-${randomUUID()}@example.test`;

  const password = `E2e!${randomUUID()}Aa9`;

  const registration = await api.post(`${origin}/api/v1/auth/register`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
    },
    data: {
      fullName: "YouTube E2E",
      email,
      password,
    },
  });

  expect(registration.status()).toBe(201);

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
      name: `YouTube ${randomUUID().slice(0, 8)}`,
      timeZone: "Europe/Istanbul",
    },
  });

  expect(response.status()).toBe(201);

  return (await response.json()).id;
}

async function selectWorkspace(api, workspaceId) {
  const current = await api.get(`${origin}/api/v1/workspaces/context`);

  expect(current.status()).toBe(200);

  const { contextVersion } = await current.json();

  const response = await api.put(`${origin}/api/v1/workspaces/context`, {
    headers: {
      "X-CSRF-TOKEN": await csrf(api),
      "X-Workspace-Context-Version": String(contextVersion),
    },
    data: {
      workspaceId,
    },
  });

  expect(response.status()).toBe(200);
}

async function setup(page, baseURL) {
  if (baseURL !== origin || process.env.SOCIALFLOW_E2E_ALLOW_WRITE !== "1") {
    throw new Error("Use the disposable local E2E database only.");
  }

  const workspaceId = await createWorkspace(page.request);

  await selectWorkspace(page.request, workspaceId);

  return workspaceId;
}

function authorizationUrl() {
  const url = new URL("https://accounts.google.com/o/oauth2/v2/auth");

  url.searchParams.set("response_type", "code");
  url.searchParams.set("state", "A".repeat(43));
  url.searchParams.set("code_challenge", "B".repeat(43));
  url.searchParams.set("code_challenge_method", "S256");
  url.searchParams.set("access_type", "offline");

  return url.href;
}

async function mockAccounts(page, resolveAccounts) {
  await page.route(`${origin}${accountsPath}`, async (route) => {
    const request = route.request();

    expect(request.method()).toBe("GET");

    const workspaceId = request.headers()["x-workspace-id"];

    await route.fulfill({
      status: 200,
      json: resolveAccounts(workspaceId),
      headers: {
        "Cache-Control": "no-store",
      },
    });
  });
}

async function mockAuthorization(page, workspaceId, onConsent, result) {
  await page.route(`${origin}${connectPath}`, async (route) => {
    const request = route.request();

    expect(request.method()).toBe("POST");

    expect(request.headers()["x-workspace-id"]).toBe(workspaceId);

    expect(request.headers()["x-csrf-token"]).toBeTruthy();

    expect(request.postDataJSON()).toEqual({
      returnPath: "/social-accounts",
    });

    await route.fulfill({
      status: 200,
      json: {
        authorizationUrl: authorizationUrl(),
      },
      headers: {
        "Cache-Control": "no-store",
      },
    });
  });

  await page.route("https://accounts.google.com/**", async (route) => {
    const url = new URL(route.request().url());

    expect(url.pathname).toBe("/o/oauth2/v2/auth");

    expect(url.searchParams.get("code_challenge_method")).toBe("S256");

    expect(url.searchParams.has("client_secret")).toBe(false);

    expect(url.searchParams.has("refresh_token")).toBe(false);

    expect(url.searchParams.has("access_token")).toBe(false);

    onConsent();

    await route.fulfill({
      status: 303,
      headers: {
        Location: `${origin}/social-accounts?youtube=${result}`,
        "Cache-Control": "no-store",
      },
      body: "",
    });
  });
}

test("connects YouTube and reloads the real account UI", async ({
  page,
  baseURL,
}) => {
  const workspaceId = await setup(page, baseURL);

  let connected = false;

  await mockAccounts(page, (selected) => {
    expect(selected).toBe(workspaceId);

    return connected ? [channel] : [];
  });

  await mockAuthorization(
    page,
    workspaceId,
    () => {
      connected = true;
    },
    "connected",
  );

  await page.goto("/social-accounts");

  const connect = page.getByRole("button", {
    name: "Connect YouTube",
    exact: true,
  });

  await expect(connect).toBeEnabled();

  await connect.click();

  await expect(
    page.getByText("YouTube authorization completed."),
  ).toBeVisible();

  await expect(page.getByText(channel.displayName)).toBeVisible();

  await expect(page.getByText(channel.providerAccountId)).toBeVisible();

  await expect(
    page.getByRole("link", {
      name: "View channel",
    }),
  ).toHaveAttribute(
    "href",
    `https://www.youtube.com/channel/${channel.providerAccountId}`,
  );

  await expect(page).toHaveURL(`${origin}/social-accounts`);

  await page.reload();

  await expect(page.getByText(channel.displayName)).toBeVisible();

  await expect(page.getByText("YouTube authorization completed.")).toHaveCount(
    0,
  );

  await page.goto("/dashboard");

  await expect(page.getByText(channel.displayName)).toBeVisible();
});

test("denied consent keeps the channel disconnected", async ({
  page,
  baseURL,
}) => {
  const workspaceId = await setup(page, baseURL);

  await mockAccounts(page, () => []);

  await mockAuthorization(page, workspaceId, () => {}, "denied");

  await page.goto("/social-accounts");

  await page
    .getByRole("button", {
      name: "Connect YouTube",
      exact: true,
    })
    .click();

  await expect(
    page.getByText("YouTube authorization was cancelled."),
  ).toBeVisible();

  await expect(
    page.getByRole("button", {
      name: "Connect YouTube",
      exact: true,
    }),
  ).toBeEnabled();

  await expect(page.getByText(channel.displayName)).toHaveCount(0);
});

test("expired account can reconnect", async ({ page, baseURL }) => {
  const workspaceId = await setup(page, baseURL);

  let expired = true;

  await mockAccounts(page, () => [
    {
      ...channel,
      status: expired ? "expired" : "connected",
    },
  ]);

  await mockAuthorization(
    page,
    workspaceId,
    () => {
      expired = false;
    },
    "connected",
  );

  await page.goto("/social-accounts");

  await expect(page.getByText("Expired", { exact: true })).toBeVisible();

  await page
    .getByRole("button", {
      name: "Reconnect YouTube",
    })
    .click();

  await expect(
    page.getByRole("link", {
      name: "View channel",
    }),
  ).toBeVisible();

  await expect(
    page.getByRole("button", {
      name: "Reconnect YouTube",
    }),
  ).toHaveCount(0);
});

test("workspace B does not display workspace A channel", async ({
  page,
  baseURL,
}) => {
  const workspaceA = await setup(page, baseURL);

  const workspaceB = await createWorkspace(page.request);

  await mockAccounts(page, (workspaceId) =>
    workspaceId === workspaceA ? [channel] : [],
  );

  await page.goto("/social-accounts");

  await expect(page.getByText(channel.displayName)).toBeVisible();

  await selectWorkspace(page.request, workspaceB);

  await page.reload();

  await expect(
    page.getByRole("button", {
      name: "Connect YouTube",
      exact: true,
    }),
  ).toBeVisible();

  await expect(page.getByText(channel.displayName)).toHaveCount(0);

  await selectWorkspace(page.request, workspaceA);

  await page.reload();

  await expect(page.getByText(channel.displayName)).toBeVisible();
});

test("API failure supports retry without fake connected accounts", async ({
  page,
  baseURL,
}) => {
  await setup(page, baseURL);

  let unavailable = true;

  await page.route(`${origin}${accountsPath}`, async (route) => {
    if (unavailable) {
      await route.fulfill({
        status: 503,
        json: {
          title: "Unavailable",
          status: 503,
        },
      });

      return;
    }

    await route.fulfill({
      status: 200,
      json: [channel],
    });
  });

  await page.goto("/social-accounts");

  await expect(
    page.getByRole("button", {
      name: "Try again",
    }),
  ).toBeVisible();

  await expect(page.getByText(channel.displayName)).toHaveCount(0);

  unavailable = false;

  await page
    .getByRole("button", {
      name: "Try again",
    })
    .click();

  await expect(page.getByText(channel.displayName)).toBeVisible();
});

test("invalid authorization destination is rejected", async ({
  page,
  baseURL,
}) => {
  await setup(page, baseURL);

  await mockAccounts(page, () => []);

  await page.route(`${origin}${connectPath}`, async (route) => {
    await route.fulfill({
      status: 200,
      json: {
        authorizationUrl: "https://example.org/unexpected-destination",
      },
    });
  });

  let externalNavigation = false;

  await page.route("https://example.org/**", async (route) => {
    externalNavigation = true;

    await route.abort();
  });

  await page.goto("/social-accounts");

  await page
    .getByRole("button", {
      name: "Connect YouTube",
      exact: true,
    })
    .click();

  await expect(
    page.getByText("Unable to complete the request. Please try again."),
  ).toBeVisible();

  expect(externalNavigation).toBe(false);

  await expect(page).toHaveURL(`${origin}/social-accounts`);
});

test("mobile view displays channel without horizontal overflow", async ({
  page,
  baseURL,
}) => {
  await setup(page, baseURL);

  await page.setViewportSize({
    width: 390,
    height: 844,
  });

  await mockAccounts(page, () => [channel]);

  await page.goto("/social-accounts");

  await expect(page.getByText(channel.displayName)).toBeVisible();

  await expect(
    page.getByRole("link", {
      name: "View channel",
    }),
  ).toBeVisible();

  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth > window.innerWidth,
  );

  expect(overflow).toBe(false);

  const sensitiveStorageKeys = await page.evaluate(() => {
    const keys = [...Object.keys(localStorage), ...Object.keys(sessionStorage)];

    return keys.filter((key) =>
      /access.?token|refresh.?token|oauth.?state|code.?verifier/i.test(key),
    );
  });

  expect(sensitiveStorageKeys).toEqual([]);
});
