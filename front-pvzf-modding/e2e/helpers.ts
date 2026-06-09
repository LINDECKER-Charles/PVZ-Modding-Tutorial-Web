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
  { name: 'forum', path: '/en/forum', guaranteed: false },
  { name: 'tutorial', path: '/en/tutorial', guaranteed: false },
];

export const GUARANTEED_PAGES: readonly AppPage[] = PAGES.filter((p) => p.guaranteed);

const THEME_STORAGE_KEY = 'app-theme';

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
