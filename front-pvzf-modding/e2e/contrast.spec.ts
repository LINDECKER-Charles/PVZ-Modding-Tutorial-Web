import { expect, test, type Browser, type BrowserContext, type Locator, type Page } from '@playwright/test';
import { loginViaUi, passwordField } from './auth';
import {
  formatFindings,
  probeFocusIndicators,
  probeTextOnComplexBackgrounds,
  type ContrastFinding,
} from './contrast-probes';
import type { AppPage, TestCredentials, ThemeMode } from './helpers';
import {
  BACKEND_PAGES,
  GUARANTEED_PAGES,
  backendUp,
  forceTheme,
  formatContrastViolations,
  gotoReady,
  runAxe,
  testCredentials,
  waitForPageReady,
} from './helpers';

const THEMES: readonly ThemeMode[] = ['light', 'dark'];

/** `ready`: element proving the page rendered, for pages without an `h1`. */
type ContrastPage = AppPage & { readonly ready?: string };

/** Static pages outside the shared smoke list (no API call on load). */
const EXTRA_PUBLIC_PAGES: readonly ContrastPage[] = [
  { name: 'forgot-password', path: '/en/send-reset-password', guaranteed: true },
  { name: 'donation-success', path: '/en/donation/success', guaranteed: true, ready: 'main h2' },
  { name: 'donation-cancel', path: '/en/donation/cancel', guaranteed: true, ready: 'main h2' },
];

/** Pages behind the auth guard, checked with the `PVZF_E2E_EMAIL` account. */
const MEMBER_PAGES: readonly ContrastPage[] = [
  { name: 'profile', path: '/en/profil', guaranteed: false },
  { name: 'friends', path: '/en/friend', guaranteed: false },
  { name: 'notifications', path: '/en/notifications', guaranteed: false },
  { name: 'messages', path: '/en/messages', guaranteed: false },
  { name: 'donation-history', path: '/en/donation/history', guaranteed: false },
  { name: 'topic-editor', path: '/en/forum/new', guaranteed: false },
];

/**
 * Moderation back-office, checked with `PVZF_E2E_ADMIN_EMAIL` /
 * `PVZF_E2E_ADMIN_PASSWORD` (an account holding a moderator role or above).
 */
const ADMIN_PAGES: readonly ContrastPage[] = [
  { name: 'admin-overview', path: '/en/admin/overview', guaranteed: false },
  { name: 'admin-analytics', path: '/en/admin/analytics', guaranteed: false },
  { name: 'admin-users', path: '/en/admin/users', guaranteed: false },
  { name: 'admin-moderation', path: '/en/admin/moderation', guaranteed: false },
  { name: 'admin-reports', path: '/en/admin/reports', guaranteed: false, ready: 'main.reports-page' },
  { name: 'admin-contact', path: '/en/admin/contact', guaranteed: false, ready: 'main.contact-page' },
  { name: 'admin-audit-logs', path: '/en/admin/audit-logs', guaranteed: false },
  { name: 'admin-storage', path: '/en/admin/storage', guaranteed: false, ready: 'main.storage-page' },
  { name: 'admin-mcp', path: '/en/admin/mcp', guaranteed: false, ready: 'main.mcp-page' },
  { name: 'admin-backups', path: '/en/admin/backups', guaranteed: false },
];

/**
 * Open `app-select` panels, one per trigger appearance: `nav` (language, no
 * API), `pill` (forum filters), `compact` (admin toolbars).
 */
const SELECT_PUBLIC = { name: 'select nav', path: '/en/about', trigger: '[data-testid="lang-select"]' };
const SELECT_BACKEND = { name: 'select pill', path: '/en/forum', trigger: 'main app-select[data-appearance="pill"]' };
const SELECT_ADMIN = { name: 'select compact', path: '/en/admin/users', trigger: 'main app-select[data-appearance="compact"]' };

function adminCredentials(): TestCredentials | null {
  const email = process.env['PVZF_E2E_ADMIN_EMAIL'];
  const password = process.env['PVZF_E2E_ADMIN_PASSWORD'];
  return email && password ? { email, password } : null;
}

const SETTLE_CSS = '*, *::before, *::after { transition: none !important; animation: none !important; }';

/** Seeds the theme before first paint (reduced motion keeps appReveal content rendered). */
async function prepare(page: Page, theme: ThemeMode): Promise<void> {
  await forceTheme(page, theme);
  await page.emulateMedia({ reducedMotion: 'reduce' });
}

/** Navigates themed, then waits for settled content. */
async function openThemed(page: Page, path: string, theme: ThemeMode, ready?: string): Promise<void> {
  await prepare(page, theme);
  await page.goto(path, { waitUntil: 'domcontentloaded' });
  // Re-assert against the live document and confirm it took effect.
  await forceTheme(page, theme);
  await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
  if (ready) await page.locator(ready).first().waitFor({ state: 'visible' });
  else await waitForPageReady(page);
  // Cancel in-flight theme transitions so every probe measures settled colors.
  await page.addStyleTag({ content: SETTLE_CSS });
}

/**
 * Full contrast gate on the current page state:
 * - axe `color-contrast` (text on flat backgrounds);
 * - pixel probe for text on gradients / images (axe leaves those incomplete);
 * - focus outlines of the first keyboard stops at 3:1.
 */
async function expectContrast(page: Page, label: string, { focus = true } = {}): Promise<void> {
  const violations = await runAxe(page, { rules: ['color-contrast'] });
  expect(violations, `color-contrast violations on ${label}:\n${formatContrastViolations(violations)}`).toEqual([]);

  const findings: ContrastFinding[] = await probeTextOnComplexBackgrounds(page);
  if (focus) findings.push(...(await probeFocusIndicators(page)));
  expect(findings, `pixel contrast findings on ${label}:\n${formatFindings(findings)}`).toEqual([]);
}

/**
 * Opens the panel from the keyboard (filter focused, active option on the
 * selection), moves the active option once so the selected token and the active
 * slot both show, then gates the open panel. The focus probe would close it.
 */
async function expectOpenSelect(page: Page, host: Locator, label: string): Promise<void> {
  // Keys sent to the inert SSR markup are lost: interact once hydrated.
  await page.locator('html[data-app-hydrated]').waitFor({ state: 'attached' });
  const trigger = host.first().getByRole('combobox');
  await trigger.focus();
  await page.keyboard.press('ArrowDown');
  await expect(trigger).toHaveAttribute('aria-expanded', 'true');
  await expect(page.getByRole('listbox')).toBeVisible();
  await page.keyboard.press('ArrowDown');
  await expectContrast(page, label, { focus: false });
}

type Session = Awaited<ReturnType<BrowserContext['storageState']>>;

/** Logs in once and returns the session shared by the gated tests. */
async function sessionFor(browser: Browser, baseURL: string | undefined, creds: TestCredentials): Promise<Session> {
  // Desktop layout: the login helper waits on the desktop account menu.
  const context = await browser.newContext({ baseURL, viewport: { width: 1280, height: 800 }, isMobile: false, hasTouch: false });
  try {
    await loginViaUi(await context.newPage(), creds);
    return await context.storageState();
  } finally {
    await context.close();
  }
}

/** Replays a session into the test's own page (keeps the project device and baseURL). */
async function restoreSession(page: Page, session: Session): Promise<void> {
  await page.context().addCookies(session.cookies);
  for (const { origin, localStorage: items } of session.origins) {
    await page.addInitScript(
      ([o, entries]) => {
        if (location.origin !== o) return;
        for (const { name, value } of entries) window.localStorage.setItem(name, value);
      },
      [origin, items] as const,
    );
  }
}

test.describe('color contrast (WCAG AA)', () => {
  for (const theme of THEMES) {
    for (const appPage of [...GUARANTEED_PAGES, ...EXTRA_PUBLIC_PAGES] as readonly ContrastPage[]) {
      test(`${appPage.name} [${theme}] meets contrast`, async ({ page }) => {
        await openThemed(page, appPage.path, theme, appPage.ready);
        await expectContrast(page, `${appPage.name} [${theme}]`);
      });
    }

    test(`${SELECT_PUBLIC.name} open panel [${theme}] meets contrast`, async ({ page }) => {
      await openThemed(page, SELECT_PUBLIC.path, theme);
      await expectOpenSelect(page, page.locator(SELECT_PUBLIC.trigger), `${SELECT_PUBLIC.name} [${theme}]`);
    });
  }
});

test.describe('color contrast — API-backed pages', () => {
  test.beforeEach(async () => {
    test.skip(!(await backendUp()), 'backend API not reachable');
  });

  for (const theme of THEMES) {
    for (const appPage of BACKEND_PAGES) {
      test(`${appPage.name} [${theme}] meets contrast`, async ({ page }) => {
        await openThemed(page, appPage.path, theme);
        await expectContrast(page, `${appPage.name} [${theme}]`);
      });
    }

    // Detail pages are discovered by following links: no seed slug is assumed.
    for (const [name, path] of [
      ['topic detail', [['/en/forum', 'a[href*="/forum/"]:not([href$="/forum/new"])']]],
      ['module detail', [['/en/tutorial', 'a[href*="/tutorial/module/"]']]],
      [
        'lesson detail',
        [
          ['/en/tutorial', 'a[href*="/tutorial/module/"]'],
          [null, 'a[href*="/tutorial/lecon/"]:not([href$="/edit"])'],
        ],
      ],
    ] as const) {
      test(`${name} [${theme}] meets contrast`, async ({ page }) => {
        let at: string = path[0][0] as string;
        for (const [from, link] of path) {
          await openThemed(page, from ?? at, theme);
          const href = await page.locator(`main ${link}`).first().getAttribute('href', { timeout: 5_000 }).catch(() => null);
          test.skip(!href, `no link ${link} on ${from ?? at}`);
          at = href as string;
        }
        await openThemed(page, at, theme);
        await expectContrast(page, `${name} [${theme}]`);
      });
    }

    test(`${SELECT_BACKEND.name} open panel [${theme}] meets contrast`, async ({ page }) => {
      await openThemed(page, SELECT_BACKEND.path, theme);
      await expectOpenSelect(page, page.locator(SELECT_BACKEND.trigger), `${SELECT_BACKEND.name} [${theme}]`);
    });

    test(`login error alert [${theme}] meets contrast`, async ({ page }) => {
      await prepare(page, theme);
      await gotoReady(page, '/en/login');
      await page.addStyleTag({ content: SETTLE_CSS });
      await page.locator('input#email').fill('nobody@example.invalid');
      await passwordField(page, 'password').fill('Wrong-Passw0rd!');
      await page.getByTestId('login-submit').click();
      await expect(page.getByTestId('form-alert')).toBeVisible({ timeout: 15_000 });
      await expectContrast(page, `login error [${theme}]`, { focus: false });
    });
  }
});

for (const [suite, creds, pages] of [
  ['member pages', testCredentials(), MEMBER_PAGES],
  ['admin pages', adminCredentials(), ADMIN_PAGES],
] as const) {
  test.describe(`color contrast — ${suite}`, () => {
    // One worker per group (one login), without serial mode's skip-on-failure:
    // concurrent logins of the same account race.
    test.describe.configure({ mode: 'default' });
    let session: Session;

    test.beforeAll(async ({ browser }, workerInfo) => {
      test.skip(!creds, `credentials for ${suite} not provided`);
      test.skip(!(await backendUp()), 'backend API not reachable');
      session = await sessionFor(browser, workerInfo.project.use.baseURL, creds as TestCredentials);
    });

    for (const theme of THEMES) {
      for (const appPage of pages) {
        test(`${appPage.name} [${theme}] meets contrast`, async ({ page }) => {
          await restoreSession(page, session);
          await openThemed(page, appPage.path, theme, appPage.ready);
          // A guard redirect (role missing) is a configuration issue, not a contrast one.
          test.skip(!new URL(page.url()).pathname.startsWith(appPage.path), 'redirected by a guard');
          await expectContrast(page, `${appPage.name} [${theme}]`);
        });
      }

      if (pages === ADMIN_PAGES) {
        test(`${SELECT_ADMIN.name} open panel [${theme}] meets contrast`, async ({ page }) => {
          await restoreSession(page, session);
          await openThemed(page, SELECT_ADMIN.path, theme);
          test.skip(!new URL(page.url()).pathname.startsWith(SELECT_ADMIN.path), 'redirected by a guard');
          await expectOpenSelect(page, page.locator(SELECT_ADMIN.trigger), `${SELECT_ADMIN.name} [${theme}]`);
        });
      }
    }
  });
}
