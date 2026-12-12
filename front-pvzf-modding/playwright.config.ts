import { defineConfig, devices } from '@playwright/test';

const isCI = !!process.env.CI;

/**
 * `PVZF_E2E_BASE_URL` points the suite at an already running front (another
 * port, a Docker stack): no dev server is spawned then.
 */
const externalBaseURL = process.env['PVZF_E2E_BASE_URL'];
const baseURL = externalBaseURL ?? 'http://localhost:4200';

/**
 * Playwright configuration for the Angular 20 SSR front.
 *
 * The dev server (`npm start` = `ng serve`) is reused when already running
 * locally to avoid the slow cold start; in CI it is always spawned fresh.
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  forbidOnly: isCI,
  retries: isCI ? 1 : 0,
  // Local cap: a single SSR dev server cannot absorb one worker per core;
  // saturation delays client bootstrap past expect timeouts (hydration race).
  // PVZF_E2E_WORKERS overrides it for a production build (Docker stack, CI).
  workers: Number(process.env['PVZF_E2E_WORKERS']) || (isCI ? 1 : 4),
  timeout: 60_000,
  expect: {
    timeout: 10_000,
  },
  reporter: [
    ['list'],
    ['html', { outputFolder: 'playwright-report', open: 'never' }],
    ['json', { outputFile: 'playwright-report/results.json' }],
  ],
  use: {
    baseURL,
    // Failure evidence: the retry of a failing test records trace + video.
    trace: 'on-first-retry',
    video: 'on-first-retry',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
    {
      name: 'Mobile Chrome',
      use: { ...devices['Pixel 7'] },
    },
  ],
  webServer: externalBaseURL
    ? undefined
    : {
        command: 'npm start',
        url: baseURL,
        reuseExistingServer: !isCI,
        timeout: 120_000,
        stdout: 'pipe',
        stderr: 'pipe',
      },
});
