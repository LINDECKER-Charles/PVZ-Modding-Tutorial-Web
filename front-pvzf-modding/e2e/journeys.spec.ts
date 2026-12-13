import { expect, test, type Locator, type Page } from '@playwright/test';

import { accountMenuTrigger, loginViaUi, logoutViaUi, passwordField } from './auth';
import {
  API_BASE,
  backendUp,
  formatViolations,
  gotoReady,
  runAxe,
  testCredentials,
  WCAG_AA_TAGS,
} from './helpers';

/**
 * End-to-end user journeys (feature 12).
 *
 * Group A runs without any backend and is a hard gate. Group B requires the
 * .NET API on :5050 and skips cleanly when it is down. Group C additionally
 * requires a pre-verified account (PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD).
 *
 * The journeys exercise the desktop navigation chrome (`nav.nav-desktop`),
 * which is hidden behind the burger drawer on small viewports. Responsive
 * behavior is covered by responsive.spec.ts, so the viewport is pinned to a
 * desktop size here for both Playwright projects.
 */
test.use({ viewport: { width: 1280, height: 800 } });

test.beforeEach(async ({ page }) => {
  // The appReveal directive hides below-the-fold content via GSAP entrance
  // animations; reduced motion makes it render synchronously and removes the
  // only animation-driven flakiness source (450ms theme transition aside).
  await page.emulateMedia({ reducedMotion: 'reduce' });
});

/** Desktop navbar link by visible label (i18n-rendered text). */
function navLink(page: Page, label: string): Locator {
  return page.locator('nav.nav-desktop a.nav-link').filter({ hasText: label });
}

/** Standard page heading rendered by `app-page-head` (forum, tutorial...). */
function pageHeading(page: Page): Locator {
  return page.locator('h1.ph-title');
}

/**
 * Collects uncaught exceptions and console errors. Resource-load noise that
 * is unrelated to application code (favicon probing) is filtered out, as are
 * the 401/429 responses the session bootstrap currently emits for anonymous
 * visitors (`GET /api/auth` then `POST /api/auth/refresh`, rate-limited under
 * repeated test runs) — a known, documented issue (FIX-12 P2: session witness)
 * whose fix is out of this suite's scope. Any other failing request or runtime
 * error still fails the gate.
 */
function trackRuntimeErrors(page: Page): string[] {
  const errors: string[] = [];
  const anonymousAuthProbe = /\/api\/auth(\/refresh)?$/;
  page.on('pageerror', (error) => errors.push(`pageerror: ${error.message}`));
  page.on('console', (message) => {
    if (message.type() !== 'error' || message.text().includes('favicon')) {
      return;
    }
    const sourceUrl = message.location()?.url ?? '';
    if (/status of (401|429)/.test(message.text()) && anonymousAuthProbe.test(sourceUrl)) {
      return;
    }
    errors.push(`console.error: ${message.text()}`);
  });
  return errors;
}

/** Topic detail URL: a forum child segment that is not the editor route. */
const TOPIC_DETAIL_URL = /\/(en|fr)\/forum\/(?!new$)[^/]+$/;

// ---------------------------------------------------------------------------
// Group A — backend-independent journeys (hard gate)
// ---------------------------------------------------------------------------

test.describe('journeys: public navigation and forms (no backend)', () => {
  test('main navigation reaches forum, tutorial and about', async ({ page }) => {
    // Hydration must be complete before clicking router links: clicks on the
    // inert SSR DOM are silently lost in the zoneless app.
    await gotoReady(page, '/en');
    await expect(page.locator('main')).toBeVisible();

    await navLink(page, 'Forum').click();
    await expect(page).toHaveURL(/\/en\/forum$/);
    await expect(pageHeading(page)).toBeVisible();

    await navLink(page, 'Tutorial').click();
    await expect(page).toHaveURL(/\/en\/tutorial$/);
    await expect(pageHeading(page)).toBeVisible();

    // The about page has no navbar/footer entry point; it is only linked
    // contextually. Direct navigation still validates the route renders.
    await page.goto('/en/about', { waitUntil: 'domcontentloaded' });
    await expect(page).toHaveURL(/\/en\/about$/);
    await expect(page.locator('main')).toBeVisible();
  });

  test('language switch to French updates URL, navbar text and persists', async ({ page }) => {
    await gotoReady(page, '/en');

    const homeLink = page.locator('nav.nav-desktop a.nav-link').first();
    await expect(homeLink).toHaveText('Home');

    await page.getByTestId('lang-select').getByRole('combobox').click();
    await page.getByRole('option', { name: 'Français' }).click();

    await expect(page).toHaveURL(/\/fr(\/|$)/);
    await expect(homeLink).toHaveText('Accueil');

    const storedLang = await page.evaluate(() => window.localStorage.getItem('lang'));
    expect(storedLang).toBe('fr');

    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(page).toHaveURL(/\/fr(\/|$)/);
    await expect(page.locator('nav.nav-desktop a.nav-link').first()).toHaveText('Accueil');
  });

  test('key navigation also works in French (multilingual requirement)', async ({ page }) => {
    await gotoReady(page, '/fr');
    await expect(page.locator('main')).toBeVisible();

    await navLink(page, 'Forum').click();
    await expect(page).toHaveURL(/\/fr\/forum$/);
    await expect(pageHeading(page)).toBeVisible();

    await navLink(page, 'Tutoriel').click();
    await expect(page).toHaveURL(/\/fr\/tutorial$/);
    await expect(pageHeading(page)).toBeVisible();
  });

  test('theme toggle flips aria-pressed and data-theme, and persists', async ({ page }) => {
    await gotoReady(page, '/en');

    const root = page.locator('html');
    const toggle = page.getByTestId('theme-toggle');

    // The Theme service reflects the mode on <html> once initialized.
    await expect(root).toHaveAttribute('data-theme', /^(light|dark)$/);
    const before = (await root.getAttribute('data-theme')) as 'light' | 'dark';
    const after = before === 'dark' ? 'light' : 'dark';

    await expect(toggle).toHaveAttribute('aria-pressed', String(before === 'dark'));

    await toggle.click();

    await expect(root).toHaveAttribute('data-theme', after);
    await expect(toggle).toHaveAttribute('aria-pressed', String(after === 'dark'));
    const hasDarkClass = await page.evaluate(() =>
      document.documentElement.classList.contains('dark'),
    );
    expect(hasDarkClass).toBe(after === 'dark');

    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(root).toHaveAttribute('data-theme', after);
  });

  test('login form gates submission and surfaces errors', async ({ page }) => {
    await gotoReady(page, '/en/login');

    const submit = page.getByTestId('login-submit');
    await expect(submit).toBeDisabled();

    await page.locator('input#email').fill('not-an-email');
    await passwordField(page, 'password').fill('whatever-password');

    // The template only enforces `required` (no email-format validator), so a
    // fully filled form enables the button. Submitting bogus credentials must
    // then surface the i18n error alert (network failure without backend,
    // 400/401 with backend) and keep the user on the login page.
    await expect(submit).toBeEnabled();
    await submit.click();

    await expect(page.getByTestId('form-alert')).toBeVisible({
      timeout: 15_000,
    });
    await expect(page).toHaveURL(/\/en\/login$/);
  });

  test('register form: password checklist reacts and mismatch blocks submit', async ({ page }) => {
    await gotoReady(page, '/en/register');

    const checklistSuccess = page
      .getByTestId('password-checklist')
      .locator('[data-testid="password-requirement"][data-met="true"]');
    const password = passwordField(page, 'password');

    // A single lowercase letter satisfies exactly one requirement.
    await password.fill('a');
    await expect(checklistSuccess).toHaveCount(1);

    // A compliant password satisfies all five requirements
    // (length, uppercase, lowercase, digit, special).
    await password.fill('E2e!Passw0rd');
    await expect(checklistSuccess).toHaveCount(5);

    await page.locator('input#username').fill('e2e-checker');
    await page.locator('input#email').fill('e2e-checker@example.test');
    await passwordField(page, 'passwordConfirm').fill('E2e!Different1');

    const match = page.getByTestId('password-match');
    await expect(match).toBeVisible();
    await expect(match).toHaveAttribute('data-match', 'false');
    await expect(page.getByTestId('register-submit')).toBeDisabled();
  });

  test('keyboard navigation: navbar links are focusable with visible focus', async ({ page }) => {
    await gotoReady(page, '/en');
    await expect(navLink(page, 'Forum')).toBeVisible();

    const focusedNavLinkText = (): Promise<string | null> =>
      page.evaluate(() => {
        const el = document.activeElement;
        return el instanceof HTMLAnchorElement && el.classList.contains('nav-link')
          ? (el.textContent ?? '').trim()
          : null;
      });

    // Tab from the document start until a navbar link receives focus
    // (the skip link and brand link come first in the tab order).
    let focusedText: string | null = null;
    for (let i = 0; i < 30 && focusedText === null; i++) {
      await page.keyboard.press('Tab');
      focusedText = await focusedNavLinkText();
    }
    expect(focusedText, 'a navbar link should receive keyboard focus').not.toBeNull();

    // The focused link must have a visible focus indicator.
    const indicator = await page.evaluate(() => {
      const style = getComputedStyle(document.activeElement as Element);
      return {
        outlineStyle: style.outlineStyle,
        outlineWidth: style.outlineWidth,
        boxShadow: style.boxShadow,
      };
    });
    const hasOutline =
      indicator.outlineStyle !== 'none' && parseFloat(indicator.outlineWidth) > 0;
    const hasBoxShadow = indicator.boxShadow !== '' && indicator.boxShadow !== 'none';
    expect(
      hasOutline || hasBoxShadow,
      `focused navbar link should have a visible indicator, got ${JSON.stringify(indicator)}`,
    ).toBe(true);

    // Continue tabbing to the Forum link, then activate it with Enter.
    for (let i = 0; i < 30 && focusedText !== 'Forum'; i++) {
      await page.keyboard.press('Tab');
      focusedText = await focusedNavLinkText();
    }
    expect(focusedText).toBe('Forum');

    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/\/en\/forum$/);
  });
});

// ---------------------------------------------------------------------------
// Group B — journeys requiring the API (skip when :5050 is unreachable)
// ---------------------------------------------------------------------------

test.describe('journeys: backend flows', () => {
  test.beforeEach(async () => {
    test.skip(!(await backendUp()), 'backend API on :5050 is not reachable');
  });

  test('login with bogus credentials shows an error and stays on the page', async ({ page }) => {
    await gotoReady(page, '/en/login');

    await page.locator('input#email').fill('nobody@example.test');
    await passwordField(page, 'password').fill('Wrong!Password1');

    const submit = page.getByTestId('login-submit');
    await expect(submit).toBeEnabled();
    await submit.click();

    await expect(page.getByTestId('form-alert')).toBeVisible({
      timeout: 15_000,
    });
    await expect(page).toHaveURL(/\/en\/login$/);
  });

  test('registration with a unique account redirects off the register page', async ({ page }) => {
    const stamp = Date.now().toString(36);

    await gotoReady(page, '/en/register');

    await page.locator('input#username').fill(`e2e-${stamp}`);
    await page.locator('input#email').fill(`e2e+${stamp}@example.test`);
    await passwordField(page, 'password').fill('E2e!Passw0rd');
    await passwordField(page, 'passwordConfirm').fill('E2e!Passw0rd');

    const submit = page.getByTestId('register-submit');
    await expect(submit).toBeEnabled();

    // The register endpoint is rate-limited (3 requests / 60s). Repeated suite
    // runs can therefore hit a 429; that is an environment limitation, not an
    // application regression, so the journey skips instead of failing as long
    // as the UI surfaced the error gracefully (visible alert, no crash).
    const [registerResponse] = await Promise.all([
      page.waitForResponse(
        (res) => res.url().includes('/api/auth/register') && res.request().method() === 'POST',
        { timeout: 20_000 },
      ),
      submit.click(),
    ]);

    if (registerResponse.status() === 429) {
      await expect(page.getByTestId('form-alert')).toBeVisible({
        timeout: 15_000,
      });
      test.skip(true, 'register endpoint rate-limited (429), error surfaced correctly');
    }

    // Spec deviation, verified against AuthController.Register: a successful
    // registration sets the auth cookies immediately (CompleteAuth) and the
    // front then redirects authenticated users away from the guest-only
    // /register route to /profil. The profile page is where the pending
    // email-verification state is surfaced; there is no automatic
    // /check-email redirect. No login is attempted afterwards (unverified).
    await expect(page).toHaveURL(/\/en\/(profil|check-email)$/, { timeout: 20_000 });
  });

  test('forum reading: open the first topic or verify the empty state', async ({ page }) => {
    const errors = trackRuntimeErrors(page);
    await gotoReady(page, '/en/forum');

    // Either real content or the dedicated empty state must settle.
    await expect(
      page.locator('article.topic-card, app-empty-state').first(),
    ).toBeVisible({ timeout: 15_000 });

    const cards = page.locator('article.topic-card');
    if ((await cards.count()) > 0) {
      const titleLink = cards.first().locator('a.tc-title');
      const title = (await titleLink.innerText()).trim();

      await titleLink.click();
      await expect(page).toHaveURL(TOPIC_DETAIL_URL);
      await expect(page.locator('h1.topic-title')).toContainText(title);
      await expect(page.locator('article.topic-body.markdown-body')).toBeVisible();
    } else {
      await expect(page.locator('app-empty-state')).toBeVisible();
      expect(errors, `runtime errors on empty forum:\n${errors.join('\n')}`).toEqual([]);
    }
  });

  test('tutorial reading: module then lesson, or verify the empty state', async ({ page }) => {
    const errors = trackRuntimeErrors(page);
    await gotoReady(page, '/en/tutorial');

    await expect(
      page.locator('li.module-card, app-empty-state').first(),
    ).toBeVisible({ timeout: 15_000 });

    const moduleLinks = page.locator('a.module-name-link');
    if ((await moduleLinks.count()) > 0) {
      const moduleTitle = (await moduleLinks.first().innerText()).trim();

      await moduleLinks.first().click();
      await expect(page).toHaveURL(/\/en\/tutorial\/module\/[^/]+$/);
      await expect(pageHeading(page)).toContainText(moduleTitle);

      // Open the first unlocked lesson when the module exposes one.
      const lessonLink = page.locator('a.md-row-go').first();
      if (await lessonLink.count()) {
        await lessonLink.click();
        await expect(page).toHaveURL(/\/en\/tutorial\/lecon\/[^/]+$/);
        await expect(page.locator('h1.lesson-title')).toBeVisible();
      }
    } else {
      await expect(page.locator('app-empty-state')).toBeVisible();
      expect(errors, `runtime errors on empty tutorial:\n${errors.join('\n')}`).toEqual([]);
    }
  });
});

// ---------------------------------------------------------------------------
// Group C — journeys requiring a verified account
// ---------------------------------------------------------------------------

test.describe('journeys: authenticated flows', () => {
  test.beforeEach(async () => {
    test.skip(!(await backendUp()), 'backend API on :5050 is not reachable');
    test.skip(
      testCredentials() === null,
      'PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD are not configured',
    );
  });

  test('login shows the account menu, logout restores the anonymous navbar', async ({ page }) => {
    await loginViaUi(page, testCredentials()!);

    await expect(accountMenuTrigger(page)).toBeVisible();
    await expect(navLink(page, 'Log in')).toHaveCount(0);

    await logoutViaUi(page);

    await expect(accountMenuTrigger(page)).toHaveCount(0);
    await expect(navLink(page, 'Log in')).toBeVisible();
  });

  test('notifications page renders and passes the axe gate', async ({ page }) => {
    await loginViaUi(page, testCredentials()!);

    await page.goto('/en/notifications', { waitUntil: 'domcontentloaded' });
    await expect(page).toHaveURL(/\/en\/notifications$/);
    await expect(pageHeading(page)).toBeVisible();

    const violations = await runAxe(page, {
      tags: WCAG_AA_TAGS,
      impacts: ['critical', 'serious'],
    });
    expect(violations, formatViolations(violations)).toEqual([]);
  });

  test('messaging page renders and passes the axe gate', async ({ page }) => {
    await loginViaUi(page, testCredentials()!);

    await page.goto('/en/messages', { waitUntil: 'domcontentloaded' });
    await expect(page).toHaveURL(/\/en\/messages$/);
    await expect(page.locator('h1.msg-title')).toBeVisible();

    const violations = await runAxe(page, {
      tags: WCAG_AA_TAGS,
      impacts: ['critical', 'serious'],
    });
    expect(violations, formatViolations(violations)).toEqual([]);
  });

  test('direct load of a topic shows the viewer own reaction, even when the session resolves late', async ({ page }) => {
    await loginViaUi(page, testCredentials()!);

    // Topic of its own (no state shared between projects or runs), published then reacted to
    // by the viewer. Same cookie jar as the page: these API calls act as the logged-in viewer.
    // Writes carry the site Origin, as the browser would (the API refuses cross-origin writes).
    const headers = { Origin: new URL(API_BASE).origin };
    const created = await page.request.post(`${API_BASE}/api/topics`, {
      headers,
      data: {
        title: `E2E reaction ${test.info().project.name} ${Date.now().toString(36)}`,
        type: 'question',
        bodyMarkdown: 'Automated end-to-end reaction check. Safe to delete.',
        publish: true,
      },
    });
    expect(created.ok(), await created.text()).toBeTruthy();
    const slug = ((await created.json()) as { data: string }).data;
    const { id } = (await (await page.request.get(`${API_BASE}/api/topics/${slug}`)).json()) as { id: number };
    const reacted = await page.request.post(`${API_BASE}/api/reactions`, {
      headers,
      data: { target: 'topic', targetId: id, type: 'heart' },
    });
    expect(reacted.ok()).toBeTruthy();

    try {
      const ownChip = page.locator('.topic-reactions button.reaction-chip[aria-pressed="true"]');

      // A full document load hydrates from the anonymous SSR render (transfer cache):
      // the page must revalidate for the real viewer.
      await gotoReady(page, `/en/forum/${slug}`);
      await expect(ownChip).toHaveCount(1);

      // Same check when the session is only known after the first render.
      await page.route('**/api/auth', async (route) => {
        await new Promise((resolve) => setTimeout(resolve, 1_500));
        await route.continue();
      });
      await gotoReady(page, `/en/forum/${slug}`);
      await expect(ownChip).toHaveCount(1, { timeout: 10_000 });
    } finally {
      await page.unrouteAll({ behavior: 'ignoreErrors' });
      await page.request.delete(`${API_BASE}/api/topics/${id}`, { headers });
    }
  });

  test('ask a question: publish a topic and land on its detail page', async ({ page }) => {
    await loginViaUi(page, testCredentials()!);

    // Full navigation (new document), so the SPA must re-hydrate before the
    // editor form is interactive.
    await gotoReady(page, '/en/forum/new');
    await expect(page.locator('form.editor-form')).toBeVisible();

    const title = `E2E question ${Date.now().toString(36)}`;

    // The title field is the first text input of the editor main column
    // (snippet inputs only appear once a snippet is added).
    await page.locator('main.editor-main input.text-input').first().fill(title);

    // The body is a Markdown editor backed by a plain textarea (write tab
    // active by default), so it is automatable directly.
    await page
      .locator('textarea.md-textarea')
      .fill('Automated end-to-end question body. Safe to close or delete.');

    // Publish immediately (default creates a draft and stays in the editor).
    await page.locator('.checkbox-field label.pvz-checkbox').click();
    await expect(page.locator('.checkbox-field input.pvz-checkbox__native')).toBeChecked();

    const submit = page.locator('button.submit-btn');
    await expect(submit).toBeEnabled();
    await submit.click();

    await expect(page).toHaveURL(TOPIC_DETAIL_URL, { timeout: 20_000 });
    await expect(page.locator('h1.topic-title')).toContainText(title);
  });
});
