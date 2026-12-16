import { defineConfig } from "@playwright/test";

if (process.env.SOCIALFLOW_E2E_ALLOW_WRITE !== "1") {
  throw new Error(
    "Workspace E2E creates test data. Set SOCIALFLOW_E2E_ALLOW_WRITE=1 only for a disposable local database.",
  );
}

export default defineConfig({
  testDir: "./tests/e2e",

  testMatch: "**/*.spec.mjs",

  fullyParallel: false,

  workers: 1,

  retries: 0,

  timeout: 45_000,

  expect: {
    timeout: 8_000,
  },

  reporter: "list",

  outputDir: "build/playwright-results",

  use: {
    baseURL: "http://localhost:3000",

    browserName: "chromium",

    headless: true,

    viewport: {
      width: 1280,
      height: 800,
    },

    trace: "off",

    screenshot: "off",

    video: "off",
  },
});
