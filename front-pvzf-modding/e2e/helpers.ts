import AxeBuilder from '@axe-core/playwright';
import type { Page } from '@playwright/test';

export type ThemeMode = 'light' | 'dark';

export type ImpactValue = 'minor' | 'moderate' | 'serious' | 'critical';

/**
 * Minimal structural shape of an axe-core violation node, declared locally to
 * avoid depending on `axe-core`'s exported type surface.
 */
interface AxeCheckResult {
  readonly id: string;
  readonly data?: unknown;
}

interface AxeNode {
  readonly target: readonly string[];
  readonly any: readonly AxeCheckResult[];
}

export interface AxeViolation {
  readonly id: string;
  readonly help: string;
  readonly impact?: ImpactValue | null;
  readonly nodes: readonly AxeNode[];
}

/**
 * Key application pages. All URLs are language-prefixed; the default locale
 * is `en`.
 *
 * `guaranteed: true` means the page renders without any backend/auth and is
 * safe to use in hard assertions (a11y, contrast, responsive). The remaining
 * pages hit the API and are only exercised best-effort (smoke navigation),
 * never in hard assertions, so a missing API never fails the suite.
 */
export interface AppPage {
  readonly name: string;
  readonly path: string;
  readonly guaranteed: boolean;
}

export const PAGES: readonly AppPage[] = [
  { name: 'home', path: '/en', guaranteed: true },
  { name: 'about', path: '/en/about', guaranteed: true },
  { name: 'login', path: '/en/login', guaranteed: true },
  { name: 'register', path: '/en/register', guaranteed: true },
  // Legal pages are static compositions rendered from the i18n catalogue only.
  { name: 'legal-notice', path: '/en/mentions-legales', guaranteed: true },
  { name: 'privacy', path: '/en/confidentialite', guaranteed: true },
  { name: 'terms', path: '/en/cgu', guaranteed: true },
  // Contact and donation only call the API on form submission, never on load.
  { name: 'contact', path: '/en/contact', guaranteed: true },
  { name: 'donation', path: '/en/donation', guaranteed: true },
  // Block library is a fully static showcase built from the callout catalogue.
  { name: 'blocks', path: '/en/tutorial/blocks', guaranteed: true },
  // These pages fetch their main content from the API during init.
  { name: 'forum', path: '/en/forum', guaranteed: false },
  { name: 'tutorial', path: '/en/tutorial', guaranteed: false },
  { name: 'search', path: '/en/search', guaranteed: false },
];

export const GUARANTEED_PAGES: readonly AppPage[] = PAGES.filter((p) => p.guaranteed);

/** Public pages whose main content requires the backend API. */
export const BACKEND_PAGES: readonly AppPage[] = PAGES.filter((p) => !p.guaranteed);

const THEME_STORAGE_KEY = 'app-theme';

/** Base URL of the .NET API the browser talks to in dev (CORS, no proxy). */
export const API_BASE = process.env['PVZF_E2E_API'] ?? 'http://localhost:5050';

let backendProbe: Promise<boolean> | undefined;

/**
 * Probes the backend once per worker process. Any HTTP response (including
 * 401) counts as "up"; only network-level failures count as "down". Suites use
 * this to skip backend-dependent scenarios instead of failing them.
 */
export function backendUp(): Promise<boolean> {
  backendProbe ??= (async () => {
    try {
      const ctrl = new AbortController();
      const timer = setTimeout(() => ctrl.abort(), 2_000);
      const res = await fetch(`${API_BASE}/api/auth`, { signal: ctrl.signal });
      clearTimeout(timer);
      return res.status < 500;
    } catch {
      return false;
    }
  })();
  return backendProbe;
}

export interface TestCredentials {
  readonly email: string;
  readonly password: string;
}

/**
 * Credentials of a pre-verified test account, injected via environment
 * (`PVZF_E2E_EMAIL` / `PVZF_E2E_PASSWORD`). Authenticated journeys skip when
 * absent — email verification makes on-the-fly account creation insufficient.
 */
export function testCredentials(): TestCredentials | null {
  const email = process.env['PVZF_E2E_EMAIL'];
  const password = process.env['PVZF_E2E_PASSWORD'];
  return email && password ? { email, password } : null;
}

/**
 * WCAG 2.1 Level A + AA tag set used across the a11y suite.
 */
export const WCAG_AA_TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] as const;

/**
 * Forces a theme deterministically.
 *
 * The application's `Theme` service reads `localStorage['app-theme']` on init
 * and reflects it onto `<html>` via the `data-theme` attribute and the `.dark`
 * class. Seeding localStorage before navigation is therefore enough, but we
 * also re-assert the DOM state after load to guard against races and to support
 * calls made on an already-loaded page.
 */
export async function forceTheme(page: Page, mode: ThemeMode): Promise<void> {
  await page.addInitScript(
    ([key, value]) => {
      try {
        window.localStorage.setItem(key, value);
      } catch {
        /* storage may be unavailable in some contexts; DOM fallback covers it */
      }
      // Apply the theme before first paint as well: the SSR HTML ships with the
      // default (light) classes, and letting the Theme service flip them after
      // hydration triggers the 450ms color transition — axe scans landing in
      // that window measure interpolated colors and flake.
      const root = document.documentElement;
      if (root) {
        root.setAttribute('data-theme', value);
        root.classList.toggle('dark', value === 'dark');
      }
    },
    [THEME_STORAGE_KEY, mode] as const,
  );

  // Re-assert on the live document when one is already attached. This is a
  // no-op before the first navigation and harmless afterwards.
  await page
    .evaluate(
      ([key, value]) => {
        try {
          window.localStorage.setItem(key, value);
        } catch {
          /* ignore */
        }
        const root = document.documentElement;
        root.setAttribute('data-theme', value);
        root.classList.toggle('dark', value === 'dark');
      },
      [THEME_STORAGE_KEY, mode] as const,
    )
    .catch(() => {
      /* no document yet (page not navigated) — init script handles it */
    });
}

/**
 * Selector matching every transient loading indicator used across the app:
 * skeleton containers flagged `aria-busy`, inline spinners, the forum topic
 * loader and the lesson loading paragraph. Components remove these nodes from
 * the DOM once their data resolved, so zero matches means the page settled.
 */
export const LOADING_INDICATORS_SELECTOR =
  '[aria-busy="true"], .spinner, .topic-loading, p.lesson-state';

/**
 * Waits until the current page has rendered its main content: the page heading
 * becomes visible (the language guard delays route activation until the i18n
 * catalogue is loaded, and every page renders an `h1` via its head component)
 * and all transient loading indicators have been removed from the DOM (pages
 * that fetch from the API render skeletons or spinners first).
 */
export async function waitForPageReady(page: Page, timeout = 15_000): Promise<void> {
  await page.locator('h1').first().waitFor({ state: 'visible', timeout });
  await page.waitForFunction(
    (selector) => document.querySelectorAll(selector).length === 0,
    LOADING_INDICATORS_SELECTOR,
    { timeout },
  );
}

/**
 * Navigates to `path` and waits until the client application has finished
 * hydrating (`data-app-hydrated` set on `<html>` by the root component via
 * `afterNextRender`). Mandatory before any interaction (fill, click, select):
 * the SSR HTML looks complete but is inert until hydration, and events fired
 * before that point are silently lost (zoneless, no replay once expect polls).
 */
export async function gotoReady(page: Page, path: string, timeout = 30_000): Promise<void> {
  await page.goto(path, { waitUntil: 'domcontentloaded' });
  await page.locator('html[data-app-hydrated]').waitFor({ state: 'attached', timeout });
}

export interface RunAxeOptions {
  /** Restrict the scan to these axe rule ids (mutually exclusive intent with `tags`). */
  readonly rules?: readonly string[];
  /** Run only these axe tag categories. */
  readonly tags?: readonly string[];
  /** Disable specific rules (e.g. known false positives). */
  readonly disableRules?: readonly string[];
  /** Restrict the scan to these CSS selectors. */
  readonly include?: readonly string[];
  /** Exclude these CSS selectors from the scan. */
  readonly exclude?: readonly string[];
  /** Keep only violations whose impact is in this set. */
  readonly impacts?: readonly ImpactValue[];
}

/**
 * Runs axe-core against the current page state and returns the matching
 * violations.
 */
export async function runAxe(page: Page, options: RunAxeOptions = {}): Promise<AxeViolation[]> {
  let builder = new AxeBuilder({ page });

  if (options.rules?.length) {
    builder = builder.withRules([...options.rules]);
  }
  if (options.tags?.length) {
    builder = builder.withTags([...options.tags]);
  }
  if (options.disableRules?.length) {
    builder = builder.disableRules([...options.disableRules]);
  }
  for (const selector of options.include ?? []) {
    builder = builder.include(selector);
  }
  for (const selector of options.exclude ?? []) {
    builder = builder.exclude(selector);
  }

  const results = await builder.analyze();
  let violations = results.violations as unknown as AxeViolation[];

  if (options.impacts?.length) {
    const allowed = new Set<ImpactValue>(options.impacts);
    violations = violations.filter((v) => v.impact != null && allowed.has(v.impact));
  }

  return violations;
}

/**
 * Produces a readable, multi-line description of axe violations for assertion
 * failure messages.
 */
export function formatViolations(violations: readonly AxeViolation[]): string {
  return violations
    .map((v) => {
      const targets = v.nodes
        .map((node) => node.target.join(' '))
        .slice(0, 8)
        .join('\n      ');
      return `  - [${v.impact ?? 'n/a'}] ${v.id}: ${v.help}\n      ${targets}`;
    })
    .join('\n');
}

/**
 * Extracts the offending color pairs reported by the `color-contrast` rule for
 * richer failure diagnostics.
 */
export function formatContrastViolations(violations: readonly AxeViolation[]): string {
  return violations
    .map((v) => {
      const targets = v.nodes
        .map((node) => {
          const selector = node.target.join(' ');
          const summary = node.any.find((c) => c.id === 'color-contrast')?.data as
            | { fgColor?: string; bgColor?: string; contrastRatio?: number; expectedContrastRatio?: string }
            | undefined;
          if (!summary) return `      ${selector}`;
          return (
            `      ${selector}\n` +
            `        fg=${summary.fgColor ?? '?'} bg=${summary.bgColor ?? '?'} ` +
            `ratio=${summary.contrastRatio ?? '?'} expected=${summary.expectedContrastRatio ?? '?'}`
          );
        })
        .slice(0, 12)
        .join('\n');
      return `  - ${v.id}: ${v.help}\n${targets}`;
    })
    .join('\n');
}
