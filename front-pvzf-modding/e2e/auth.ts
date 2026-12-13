import { expect, type Browser, type BrowserContext, type Locator, type Page } from '@playwright/test';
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

/**
 * Back-office account (`PVZF_E2E_ADMIN_EMAIL` / `PVZF_E2E_ADMIN_PASSWORD`, moderator
 * role or above). Admin-gated suites skip when absent.
 */
export function adminCredentials(): TestCredentials | null {
  const email = process.env['PVZF_E2E_ADMIN_EMAIL'];
  const password = process.env['PVZF_E2E_ADMIN_PASSWORD'];
  return email && password ? { email, password } : null;
}

export type Session = Awaited<ReturnType<BrowserContext['storageState']>>;

/** Logs in once and returns the session shared by the gated tests. */
export async function sessionFor(browser: Browser, baseURL: string | undefined, creds: TestCredentials): Promise<Session> {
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
export async function restoreSession(page: Page, session: Session): Promise<void> {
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
