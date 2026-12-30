import { defineConfig } from "@playwright/test";

// Start this through scripts/test-browser.sh, which runs a separate API and website on the test database.
export default defineConfig({
  testDir: "tests/browser",
  // The live test needs the real virus scanner and reading service, so it runs only when asked: scripts/test-browser.sh live
  testMatch: process.env.ZUBECLAIM_TEST_DOCUMENTS ? "documents.live.ts" : "*.spec.ts",
  workers: 1,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  forbidOnly: true,
  retries: 0, // a test that fails now and then is a finding, not noise
  // On GitHub a failure also appears on the run's page, because its log needs a login. The run holds only made-up data.
  reporter: process.env.GITHUB_ACTIONS ? [["list"], ["github"]] : "list",
  use: {
    actionTimeout: 15_000,
    navigationTimeout: 20_000,
    baseURL: process.env.ZUBECLAIM_WEB_URL,
    ignoreHTTPSErrors: true, // the local certificate is not trusted inside the test browser
    trace: "off", screenshot: "off", video: "off", // these could keep passwords and tokens
  },
});
