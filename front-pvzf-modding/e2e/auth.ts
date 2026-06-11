import { expect, type Locator, type Page } from '@playwright/test';
import { gotoReady, type TestCredentials } from './helpers';

/**
 * `app-password-input` is a custom CVA component: the host carries the `id`
 * attribute and forwards it to its inner `input.input-field`. Targeting the
 * inner input through the host keeps the selector unambiguous even though the
 * id ends up on both elements.
 */
export function passwordField(page: Page, hostId: string): Locator {
  return page.locator(`app-password-input#${hostId} input.input-field`);
}

/**
 * Logs in through the real UI (`/en/login`) and waits for the authenticated
 * navbar state.
 *
 * After a successful login the auth service redirects away from the
 * guest-only `/login` route and the desktop navbar swaps the login/register
 * links for the "Account" `app-nav-menu`. That menu trigger is the signal
 * that the session is fully established client-side.
 */
export async function loginViaUi(page: Page, creds: TestCredentials): Promise<void> {
  // Neutralize the appReveal/GSAP entrance animations before any navigation.
  await page.emulateMedia({ reducedMotion: 'reduce' });
  // Wait for client hydration: fills on the inert SSR form are silently lost.
  await gotoReady(page, '/en/login');

  await page.locator('input#email').fill(creds.email);
  await passwordField(page, 'password').fill(creds.password);

  const submit = page.getByTestId('login-submit');
  await expect(submit).toBeEnabled();
  await submit.click();

  await expect(accountMenuTrigger(page)).toBeVisible({ timeout: 15_000 });
}

/** Desktop navbar "Account" dropdown trigger (visible only when logged in). */
export function accountMenuTrigger(page: Page): Locator {
  // The testid sits on the `app-nav-menu` host; the trigger is its only
  // `aria-haspopup` button (the panel items are plain menu entries).
  return page.getByTestId('account-menu').locator('button[aria-haspopup="true"]');
}

/**
 * Logs out through the account menu and waits for the anonymous navbar state
 * (the auth service navigates back to `/{lang}/login` on logout completion).
 */
export async function logoutViaUi(page: Page): Promise<void> {
  await accountMenuTrigger(page).click();

  const logoutItem = page.getByTestId('logout');
  await expect(logoutItem).toBeVisible();
  await logoutItem.click();

  await expect(
    page.locator('nav.nav-desktop a.nav-link').filter({ hasText: 'Log in' }),
  ).toBeVisible({ timeout: 15_000 });
}
