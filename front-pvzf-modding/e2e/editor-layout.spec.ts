import { expect, test } from '@playwright/test';
import { loginViaUi } from './auth';
import { backendUp, gotoReady, testCredentials } from './helpers';

/**
 * Topic editor, two-column layout (> 1024px): the actions panel (publish / save) is sticky
 * and must follow a long draft instead of scrolling away with the sidebar. Needs the
 * pre-verified account (`PVZF_E2E_EMAIL` / `PVZF_E2E_PASSWORD`).
 */
test.describe('topic editor on desktop', () => {
  test.use({ viewport: { width: 1280, height: 800 } });
  test.skip(({ isMobile }) => isMobile, 'single-column layout: the panel is static by design');

  test('the actions panel sticks under the header while a long draft scrolls', async ({ page }) => {
    const creds = testCredentials();
    test.skip(!creds, 'PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD are not configured');
    test.skip(!(await backendUp()), 'backend API not reachable');

    await loginViaUi(page, creds!);
    await gotoReady(page, '/en/forum/new');
    // Long draft (body, several snippets): the main column outgrows the sidebar.
    await page.addStyleTag({ content: '.editor-main { min-height: 3000px; }' });

    const panel = page.locator('.actions-panel');
    const stickyTop = await panel.evaluate((el) => parseFloat(getComputedStyle(el).top));
    await page.evaluate(() => window.scrollTo(0, 1800));

    await expect.poll(async () => Math.round((await panel.boundingBox())?.y ?? -1)).toBe(Math.round(stickyTop));
  });
});
