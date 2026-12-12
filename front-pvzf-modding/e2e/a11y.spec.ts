import { expect, test, type Page } from '@playwright/test';
import {
  BACKEND_PAGES,
  GUARANTEED_PAGES,
  WCAG_AA_TAGS,
  type ThemeMode,
  backendUp,
  forceTheme,
  formatViolations,
  runAxe,
  waitForPageReady,
} from './helpers';

/**
 * Accessibility suite: key public pages are scanned with axe-core against
 * WCAG 2.1 A + AA, in both themes. Only `critical` and `serious` impacts fail
 * the build; `moderate`/`minor` are surfaced via reports but not blocking.
 *
 * Three layers, each crossed with the light and dark themes:
 * - guaranteed (backend-free) pages: hard gate, always runs;
 * - backend-dependent public pages: skipped when the API is unreachable;
 * - discovered detail pages (forum topic, tutorial module/lesson): navigated
 *   from their list pages, skipped when the API is down or the dataset empty.
 */

const THEMES: readonly ThemeMode[] = ['light', 'dark'];

/**
 * Forces the theme, then navigates to `path` and waits for the main content
 * to settle.
 *
 * `prefers-reduced-motion: reduce` must be emulated before navigation so the
 * GSAP-backed `appReveal` directive keeps below-the-fold content fully opaque;
 * otherwise axe would scan `opacity: 0` placeholders. The theme is seeded via
 * localStorage before the first document loads, so in-page SPA navigations
 * performed afterwards inherit it.
 */
async function openPage(page: Page, path: string, theme: ThemeMode): Promise<void> {
  await forceTheme(page, theme);
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto(path, { waitUntil: 'domcontentloaded' });
  await waitForPageReady(page);
  // Cold dev servers re-optimize lazy-route dependencies on first visit and
  // force a full reload; scanning across it destroys axe's execution context.
  // Waiting for the network to settle absorbs that reload deterministically.
  await page.waitForLoadState('networkidle');
  // The Theme service re-applies the persisted theme after hydration, which
  // can restart the 450ms color transition; axe scanning that window measures
  // interpolated colors and flakes. Wait for the requested theme to be the
  // settled one, then cancel every transition so computed colors snap to
  // their final values before the scan.
  await page.locator(`html[data-theme="${theme}"]`).waitFor({ state: 'attached' });
  await page.addStyleTag({
    content: '*, *::before, *::after { transition: none !important; animation: none !important; }',
  });
}

/** Scans the current page state and asserts no critical/serious violations. */
async function expectPageAccessible(page: Page, label: string): Promise<void> {
  const violations = await runAxe(page, {
    tags: WCAG_AA_TAGS,
    impacts: ['critical', 'serious'],
  });

  expect(
    violations,
    `axe-core violations on ${label}:\n${formatViolations(violations)}`,
  ).toEqual([]);
}

/**
 * Clicks the first link matching `selector`, waits for the SPA navigation to
 * settle on `urlPattern`, then scans the destination. Returns `false` when no
 * matching link exists (empty dataset) so callers can skip with a reason.
 */
async function openFirstLinkAndScan(
  page: Page,
  selector: string,
  urlPattern: RegExp,
  label: string,
): Promise<boolean> {
  // Visible matches only: on phones the first match may sit in a collapsed sidebar.
  const link = page.locator(selector).filter({ visible: true }).first();
  if ((await link.count()) === 0) {
    return false;
  }

  await link.click();
  await page.waitForURL(urlPattern);
  await waitForPageReady(page);
  await expectPageAccessible(page, label);
  return true;
}

for (const theme of THEMES) {
  test.describe(`accessibility (WCAG 2.1 A/AA, ${theme} theme)`, () => {
    for (const appPage of GUARANTEED_PAGES) {
      test(`${appPage.name} has no critical or serious a11y violations`, async ({ page }) => {
        await openPage(page, appPage.path, theme);
        await expectPageAccessible(page, `${appPage.name} (${appPage.path}, ${theme})`);
      });
    }
  });

  test.describe(`accessibility (WCAG 2.1 A/AA, ${theme} theme) - backend-dependent pages`, () => {
    test.beforeEach(async () => {
      test.skip(!(await backendUp()), 'backend API is not reachable');
    });

    for (const appPage of BACKEND_PAGES) {
      test(`${appPage.name} has no critical or serious a11y violations`, async ({ page }) => {
        await openPage(page, appPage.path, theme);
        await expectPageAccessible(page, `${appPage.name} (${appPage.path}, ${theme})`);
      });
    }
  });

  test.describe(`accessibility (WCAG 2.1 A/AA, ${theme} theme) - discovered detail pages`, () => {
    test.beforeEach(async () => {
      test.skip(!(await backendUp()), 'backend API is not reachable');
    });

    test('forum topic detail has no critical or serious a11y violations', async ({ page }) => {
      await openPage(page, '/en/forum', theme);

      // Topic cards link to `/:lang/forum/:slug`; the `/forum/new` CTA is
      // excluded defensively (it only renders for authenticated users anyway).
      const found = await openFirstLinkAndScan(
        page,
        '.topic-list a[href*="/forum/"]:not([href$="/forum/new"])',
        /\/forum\/[^/?#]+$/,
        `forum topic detail (${theme})`,
      );
      test.skip(!found, 'no forum topic available to scan');
    });

    test('tutorial module detail has no critical or serious a11y violations', async ({ page }) => {
      await openPage(page, '/en/tutorial', theme);

      const found = await openFirstLinkAndScan(
        page,
        'a.module-name-link[href*="/tutorial/module/"]',
        /\/tutorial\/module\/[^/?#]+$/,
        `tutorial module detail (${theme})`,
      );
      test.skip(!found, 'no tutorial module available to scan');
    });

    test('tutorial lesson detail has no critical or serious a11y violations', async ({ page }) => {
      await openPage(page, '/en/tutorial', theme);

      const moduleLink = page.locator('a.module-name-link[href*="/tutorial/module/"]').first();
      test.skip((await moduleLink.count()) === 0, 'no tutorial module available to scan');

      await moduleLink.click();
      await page.waitForURL(/\/tutorial\/module\/[^/?#]+$/);
      await waitForPageReady(page);

      // Module detail rows and resume CTAs link to `/:lang/tutorial/lecon/:slug`;
      // locked lessons render as plain spans, so any match is navigable.
      const found = await openFirstLinkAndScan(
        page,
        'a[href*="/tutorial/lecon/"]',
        /\/tutorial\/lecon\/[^/?#]+$/,
        `tutorial lesson detail (${theme})`,
      );
      test.skip(!found, 'no tutorial lesson available to scan');
    });
  });
}
