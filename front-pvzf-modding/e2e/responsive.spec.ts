import { expect, test } from '@playwright/test';
import { GUARANTEED_PAGES, waitForPageReady } from './helpers';

interface Viewport {
  readonly label: string;
  readonly width: number;
  readonly height: number;
}

const VIEWPORTS: readonly Viewport[] = [
  { label: '360x640', width: 360, height: 640 },
  { label: '768x1024', width: 768, height: 1024 },
  { label: '1280x800', width: 1280, height: 800 },
  { label: '1920x1080', width: 1920, height: 1080 },
];

/** Sub-pixel rounding and scrollbar gutters can add a couple of pixels. */
const OVERFLOW_TOLERANCE_PX = 2;

interface OverflowReport {
  readonly scrollWidth: number;
  readonly innerWidth: number;
  readonly worstOffenders: { selector: string; right: number }[];
}

test.describe('responsive layout (no horizontal overflow)', () => {
  for (const appPage of GUARANTEED_PAGES) {
    for (const viewport of VIEWPORTS) {
      test(`${appPage.name} @ ${viewport.label} has no horizontal overflow`, async ({ page }) => {
        await page.setViewportSize({ width: viewport.width, height: viewport.height });
        // Reduced motion keeps appReveal content untransformed: GSAP entrance
        // offsets would otherwise register as fake horizontal overflow.
        await page.emulateMedia({ reducedMotion: 'reduce' });
        await page.goto(appPage.path, { waitUntil: 'domcontentloaded' });
        // Not every page exposes a `main` landmark; wait on the shared
        // readiness signals (heading + loading indicators) instead.
        await waitForPageReady(page);

        const report = await page.evaluate((tolerance): OverflowReport => {
          const scroller = document.scrollingElement ?? document.documentElement;
          const innerWidth = window.innerWidth;
          const limit = innerWidth + tolerance;

          const worstOffenders: { selector: string; right: number }[] = [];
          const describe = (el: Element): string => {
            const id = el.id ? `#${el.id}` : '';
            const cls =
              typeof el.className === 'string' && el.className.trim()
                ? `.${el.className.trim().split(/\s+/).slice(0, 2).join('.')}`
                : '';
            return `${el.tagName.toLowerCase()}${id}${cls}`;
          };

          for (const el of Array.from(document.body.querySelectorAll('*'))) {
            const rect = el.getBoundingClientRect();
            if (rect.width === 0 && rect.height === 0) continue;
            // Significant overflow beyond the viewport's right edge.
            if (rect.right > limit + 4) {
              worstOffenders.push({ selector: describe(el), right: Math.round(rect.right) });
            }
          }

          worstOffenders.sort((a, b) => b.right - a.right);

          return {
            scrollWidth: scroller.scrollWidth,
            innerWidth,
            worstOffenders: worstOffenders.slice(0, 8),
          };
        }, OVERFLOW_TOLERANCE_PX);

        const offenders = report.worstOffenders
          .map((o) => `    ${o.selector} (right=${o.right}px)`)
          .join('\n');

        expect(
          report.scrollWidth,
          `${appPage.name} @ ${viewport.label}: horizontal overflow ` +
            `(scrollWidth=${report.scrollWidth} > innerWidth=${report.innerWidth}).` +
            (offenders ? `\n  Offenders:\n${offenders}` : ''),
        ).toBeLessThanOrEqual(report.innerWidth + OVERFLOW_TOLERANCE_PX);
      });
    }
  }
});
