import { expect, test } from '@playwright/test';
import { adminCredentials, restoreSession, sessionFor, type Session } from './auth';
import { backendUp, waitForPageReady } from './helpers';

/**
 * Back-office layout on a phone-sized viewport: every admin page fits the
 * viewport width (tables scroll inside their own wrapper) and exposes a single
 * `h1`, target of its `<main aria-labelledby>` when declared.
 *
 * Overflow is judged against `clientWidth`, not `innerWidth`: under mobile
 * emulation an overflowing document widens the layout viewport, so
 * `innerWidth` grows with the overflow and a `scrollWidth <= innerWidth` check
 * would pass on a broken page. Needs `PVZF_E2E_ADMIN_EMAIL` /
 * `PVZF_E2E_ADMIN_PASSWORD` (SUPER_ADMIN for the backups page) and seeded rows
 * (users, a report, a contact request, an MCP token) to exercise the tables.
 */
const ADMIN_PAGES: readonly string[] = [
  '/en/admin/overview',
  '/en/admin/analytics',
  '/en/admin/users',
  '/en/admin/moderation',
  '/en/admin/reports',
  '/en/admin/contact',
  '/en/admin/audit-logs',
  '/en/admin/mcp',
  '/en/admin/logs-download',
  '/en/admin/storage',
  '/en/admin/backups',
];

/** Pixel 5 width, the narrowest phone on which the overflow was reported. */
const PHONE = { width: 393, height: 851 };
const TOLERANCE_PX = 2;

test.describe('admin layout on a phone (no horizontal overflow, one h1)', () => {
  test.use({ viewport: PHONE });
  // One login per worker, shared by the pages (concurrent logins of one account race).
  test.describe.configure({ mode: 'default' });
  let session: Session;

  test.beforeAll(async ({ browser }, workerInfo) => {
    const creds = adminCredentials();
    test.skip(!creds, 'admin credentials not provided');
    test.skip(!(await backendUp()), 'backend API not reachable');
    session = await sessionFor(browser, workerInfo.project.use.baseURL, creds!);
  });

  for (const path of ADMIN_PAGES) {
    test(`${path} fits a ${PHONE.width}px viewport and has one h1`, async ({ page }) => {
      await restoreSession(page, session);
      await page.emulateMedia({ reducedMotion: 'reduce' });
      await page.goto(path, { waitUntil: 'domcontentloaded' });
      await waitForPageReady(page);
      test.skip(!new URL(page.url()).pathname.startsWith(path), 'redirected by a guard');

      const layout = await page.evaluate(() => {
        const root = document.documentElement;
        const labelledBy = document.querySelector('main')?.getAttribute('aria-labelledby');
        const h1s = Array.from(document.querySelectorAll('h1'));
        return {
          scrollWidth: root.scrollWidth,
          clientWidth: root.clientWidth,
          h1Count: h1s.length,
          labelledByH1: !labelledBy || document.getElementById(labelledBy) === h1s[0],
        };
      });

      expect(layout.scrollWidth, `horizontal overflow on ${path}`).toBeLessThanOrEqual(
        layout.clientWidth + TOLERANCE_PX,
      );
      expect(layout.h1Count, `h1 count on ${path}`).toBe(1);
      expect(layout.labelledByH1, `<main aria-labelledby> target on ${path}`).toBe(true);
    });
  }
});
