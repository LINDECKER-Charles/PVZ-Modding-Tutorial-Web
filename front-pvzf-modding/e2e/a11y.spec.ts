import { expect, test } from '@playwright/test';
import { GUARANTEED_PAGES, WCAG_AA_TAGS, formatViolations, runAxe } from './helpers';

/**
 * Accessibility gate: each guaranteed (backend-free) page is scanned with
 * axe-core against WCAG 2.1 A + AA. Only `critical` and `serious` impacts fail
 * the build; `moderate`/`minor` are surfaced via reports but not blocking.
 */
test.describe('accessibility (WCAG 2.1 A/AA)', () => {
  for (const appPage of GUARANTEED_PAGES) {
    test(`${appPage.name} has no critical or serious a11y violations`, async ({ page }) => {
      await page.goto(appPage.path, { waitUntil: 'domcontentloaded' });
      await expect(page.locator('main')).toBeVisible();

      const violations = await runAxe(page, {
        tags: WCAG_AA_TAGS,
        impacts: ['critical', 'serious'],
      });

      expect(
        violations,
        `axe-core violations on ${appPage.name} (${appPage.path}):\n${formatViolations(violations)}`,
      ).toEqual([]);
    });
  }
});
