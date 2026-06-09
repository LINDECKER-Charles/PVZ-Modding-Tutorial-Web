import { expect, test } from '@playwright/test';

/**
 * Backend-independent smoke coverage: the public shell renders, primary
 * navigation exists, the guaranteed routes are reachable, and locale switching
 * produces a rendered page.
 */
test.describe('smoke', () => {
  test('home renders with a populated document shell', async ({ page }) => {
    const response = await page.goto('/en', { waitUntil: 'domcontentloaded' });

    expect(response, 'navigation response should exist').not.toBeNull();
    expect(response!.status(), 'home should respond 200').toBe(200);

    await expect(page.locator('main')).toBeVisible();

    const title = await page.title();
    expect(title.trim().length, 'document title should be non-empty').toBeGreaterThan(0);
  });

  test('primary navigation landmark is present', async ({ page }) => {
    await page.goto('/en', { waitUntil: 'domcontentloaded' });

    const nav = page.getByRole('navigation').first();
    await expect(nav).toBeVisible();
  });

  test('about page is reachable', async ({ page }) => {
    const response = await page.goto('/en/about', { waitUntil: 'domcontentloaded' });

    expect(response!.status()).toBe(200);
    await expect(page.locator('main')).toBeVisible();
  });

  test('login page is reachable and exposes a form', async ({ page }) => {
    const response = await page.goto('/en/login', { waitUntil: 'domcontentloaded' });

    expect(response!.status()).toBe(200);
    await expect(page.locator('main')).toBeVisible();

    // Login is a guaranteed, auth-free page; a form control should be present.
    const passwordField = page.locator('input[type="password"]');
    await expect(passwordField.first()).toBeVisible();
  });

  test('locale switch yields a rendered page', async ({ page }) => {
    await page.goto('/en', { waitUntil: 'domcontentloaded' });

    // Prefer an in-page language control if one is exposed by role/name.
    const langControl = page
      .getByRole('link', { name: /\b(fr|fran[cç]ais|french)\b/i })
      .or(page.getByRole('button', { name: /\b(fr|fran[cç]ais|french)\b/i }))
      .first();

    if (await langControl.count()) {
      await langControl.click();
      await page.waitForLoadState('domcontentloaded');
    } else {
      // Fallback: navigate directly to the French locale.
      const response = await page.goto('/fr', { waitUntil: 'domcontentloaded' });
      expect(response!.status()).toBe(200);
    }

    await expect(page.locator('main')).toBeVisible();
    expect((await page.title()).trim().length).toBeGreaterThan(0);
  });
});
