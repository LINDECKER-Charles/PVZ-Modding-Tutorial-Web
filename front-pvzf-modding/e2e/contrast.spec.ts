import { expect, test } from '@playwright/test';
import type { ThemeMode } from './helpers';
import { GUARANTEED_PAGES, forceTheme, formatContrastViolations, runAxe } from './helpers';

const THEMES: readonly ThemeMode[] = ['light', 'dark'];

/**
 * Color-contrast gate: every guaranteed page is checked under both themes with
 * axe-core restricted to the `color-contrast` rule. Zero violations are
 * tolerated; failures list the offending targets and color pairs.
 */
test.describe('color contrast (WCAG AA)', () => {
  for (const theme of THEMES) {
    for (const appPage of GUARANTEED_PAGES) {
      test(`${appPage.name} [${theme}] meets color-contrast`, async ({ page }) => {
        // Seed the theme before navigation so the very first paint is correct.
        await forceTheme(page, theme);
        await page.goto(appPage.path, { waitUntil: 'domcontentloaded' });

        // Re-assert against the live document and confirm it took effect.
        await forceTheme(page, theme);
        await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
        await expect(page.locator('main')).toBeVisible();

        const violations = await runAxe(page, { rules: ['color-contrast'] });

        expect(
          violations,
          `color-contrast violations on ${appPage.name} [${theme}]:\n` +
            formatContrastViolations(violations),
        ).toEqual([]);
      });
    }
  }
});
