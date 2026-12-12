import type { Page } from '@playwright/test';

/**
 * Pixel-level contrast probes for what axe cannot judge.
 *
 * axe-core marks text over gradients, images or pseudo-element backgrounds as
 * "incomplete" and never fails it, so the scenic chrome (wood bar, sky heads,
 * night panels, sun buttons) is invisible to the `color-contrast` rule. These
 * probes measure the rendered pixels instead:
 *
 * - text: every text run on a complex background is compared with the pixels
 *   under it, captured with all text painted transparent;
 * - focus: the first focus stops reached with the keyboard have their outline
 *   compared with the pixels under each side of the ring (WCAG 1.4.11); a ring
 *   may cross a sticker shadow on one side but must stand out on the others.
 *
 * Disabled controls are held to 3:1 instead of 4.5:1: WCAG exempts them, the
 * project keeps them legible (`--disabled-opacity`).
 *
 * Screenshots are decoded in the page itself (createImageBitmap) so no image
 * library is needed on the Node side.
 */

export interface ContrastFinding {
  readonly kind: 'text' | 'focus';
  readonly target: string;
  readonly text: string;
  /** Low percentile of the sampled ratios (anti-aliasing tolerant worst case). */
  readonly ratio: number;
  readonly min: number;
}

interface Rgba {
  readonly r: number;
  readonly g: number;
  readonly b: number;
  readonly a: number;
}

interface Box {
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}

interface Probe {
  readonly kind: ContrastFinding['kind'];
  readonly target: string;
  readonly text: string;
  readonly color: Rgba;
  readonly boxes: readonly Box[];
  readonly min: number;
  readonly percentile: number;
}

const AA_TEXT = 4.5;
const AA_LARGE_TEXT = 3;
const AA_NON_TEXT = 3;
const DISABLED_FLOOR = 3;

/** Paints every glyph, stroke, shadow and caret transparent, leaving backgrounds and images. */
const HIDE_TEXT_CSS =
  '*, *::before, *::after { color: transparent !important; -webkit-text-fill-color: transparent !important; ' +
  '-webkit-text-stroke-color: transparent !important; text-shadow: none !important; ' +
  'text-decoration-color: transparent !important; caret-color: transparent !important; }';

async function screenshotBase64(page: Page): Promise<string> {
  await page.evaluate(() => window.scrollTo(0, 0));
  // scale: 'css' keeps 1 screenshot pixel = 1 CSS pixel on high-DPR devices.
  const png = await page.screenshot({ fullPage: true, animations: 'disabled', scale: 'css' });
  return png.toString('base64');
}

/** Runs in the page: low percentile of the contrast ratios of each probe colour against its pixels. */
async function measureInPage([png, probes]: readonly [string, readonly Probe[]]): Promise<number[]> {
  const bytes = Uint8Array.from(atob(png), (c) => c.charCodeAt(0));
  const bitmap = await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
  const canvas = new OffscreenCanvas(bitmap.width, bitmap.height);
  const ctx = canvas.getContext('2d', { willReadFrequently: true });
  if (!ctx) return probes.map(() => Number.POSITIVE_INFINITY);
  ctx.drawImage(bitmap, 0, 0);
  const lin = (c: number): number => {
    const v = c / 255;
    return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
  };
  const lum = (r: number, g: number, b: number): number => 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);

  return probes.map((probe) => {
    const ratios: number[] = [];
    for (const box of probe.boxes) {
      const x = Math.max(0, Math.floor(box.x));
      const y = Math.max(0, Math.floor(box.y));
      const w = Math.min(bitmap.width - x, Math.ceil(box.w));
      const h = Math.min(bitmap.height - y, Math.ceil(box.h));
      if (w <= 0 || h <= 0) continue;
      const data = ctx.getImageData(x, y, w, h).data;
      const step = Math.max(1, Math.floor((w * h) / 4000));
      const { r, g, b, a } = probe.color;
      for (let i = 0; i < w * h; i += step) {
        const br = data[i * 4];
        const bg = data[i * 4 + 1];
        const bb = data[i * 4 + 2];
        const fg = lum(r * a + br * (1 - a), g * a + bg * (1 - a), b * a + bb * (1 - a));
        const back = lum(br, bg, bb);
        ratios.push((Math.max(fg, back) + 0.05) / (Math.min(fg, back) + 0.05));
      }
    }
    if (!ratios.length) return Number.POSITIVE_INFINITY;
    ratios.sort((p, q) => p - q);
    return ratios[Math.min(ratios.length - 1, Math.floor(ratios.length * probe.percentile))];
  });
}

async function measure(page: Page, png: string, probes: readonly Probe[]): Promise<ContrastFinding[]> {
  if (!probes.length) return [];
  const ratios = await page.evaluate(measureInPage, [png, probes] as const);
  return probes.flatMap((probe, i) =>
    ratios[i] < probe.min
      ? [{ kind: probe.kind, target: probe.target, text: probe.text, ratio: +ratios[i].toFixed(2), min: probe.min }]
      : [],
  );
}

/** Runs in the page: text runs painted over a gradient or an image. */
function collectTextProbes([aaText, aaLarge, disabledFloor]: readonly [number, number, number]): Probe[] {
  const parse = (c: string): Rgba | null => {
    const m = c.match(/rgba?\(([^)]+)\)/);
    if (!m) return null;
    const p = m[1].split(/[\s,/]+/).filter(Boolean).map(Number);
    return { r: p[0], g: p[1], b: p[2], a: p.length > 3 ? p[3] : 1 };
  };
  const describe = (el: Element): string => {
    const parts: string[] = [];
    for (let n: Element | null = el; n && parts.length < 3; n = n.parentElement) {
      const classes = [...n.classList].filter((c) => !c.startsWith('ng-')).slice(0, 2);
      parts.unshift(n.tagName.toLowerCase() + (classes.length ? '.' + classes.join('.') : ''));
    }
    return parts.join(' > ');
  };
  const onComplexBackground = (el: Element): boolean => {
    for (let n: Element | null = el; n; n = n.parentElement) {
      const cs = getComputedStyle(n);
      if (cs.backgroundImage !== 'none') return true;
      const bg = parse(cs.backgroundColor);
      if (bg && bg.a >= 1) return false;
    }
    return false;
  };

  const probes: Probe[] = [];
  const seen = new Set<Element>();
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const el = node.parentElement;
    if (!el || seen.has(el) || !node.textContent?.trim()) continue;
    seen.add(el);
    if (el.closest('script, style, noscript, template, [aria-hidden="true"], .sr-only, .cdk-visually-hidden')) continue;
    const cs = getComputedStyle(el);
    if (cs.visibility === 'hidden' || !onComplexBackground(el)) continue;
    let opacity = 1;
    for (let n: Element | null = el; n; n = n.parentElement) opacity *= Number(getComputedStyle(n).opacity);
    if (opacity < 0.05) continue;

    // A stroke painted under the fill (paint-order: stroke) shows half its width.
    const stroke = parseFloat(cs.webkitTextStrokeWidth) || 0;
    const visibleStroke = cs.paintOrder.startsWith('stroke') ? stroke / 2 : stroke;
    const ink = parse(visibleStroke >= 1 ? cs.webkitTextStrokeColor : cs.color);
    const fill = parse(cs.webkitTextFillColor);
    if (!ink || (visibleStroke < 1 && fill?.a === 0)) continue;

    const boxes: Box[] = [];
    const range = document.createRange();
    for (const child of el.childNodes) {
      if (child.nodeType !== Node.TEXT_NODE || !child.textContent?.trim()) continue;
      range.selectNodeContents(child);
      for (const r of range.getClientRects()) {
        if (r.width > 1 && r.height > 1) boxes.push({ x: r.left + scrollX, y: r.top + scrollY, w: r.width, h: r.height });
      }
    }
    if (!boxes.length) continue;
    const size = parseFloat(cs.fontSize);
    const large = size >= 24 || (Number(cs.fontWeight) >= 700 && size >= 18.66);
    probes.push({
      kind: 'text',
      target: describe(el),
      text: node.textContent.trim().slice(0, 40),
      color: { ...ink, a: ink.a * opacity },
      boxes,
      min: el.closest(':disabled, [aria-disabled="true"]') ? disabledFloor : large ? aaLarge : aaText,
      percentile: 0.05,
    });
  }
  return probes;
}

/**
 * Text over gradients / images below AA (4.5:1, 3:1 for large text), measured
 * at the 5th percentile of the pixels under each text run.
 */
export async function probeTextOnComplexBackgrounds(page: Page): Promise<ContrastFinding[]> {
  await page.evaluate(() => window.scrollTo(0, 0));
  const probes = await page.evaluate(collectTextProbes, [AA_TEXT, AA_LARGE_TEXT, DISABLED_FLOOR] as const);
  if (!probes.length) return [];
  const hide = await page.addStyleTag({ content: HIDE_TEXT_CSS });
  const png = await screenshotBase64(page);
  await hide.evaluate((node) => (node as Element).remove());
  return measure(page, png, probes);
}

/** Runs in the page: outline band (one box per side) of the focused element, viewport coordinates. */
function focusedRing(aaNonText: number): (Probe & { readonly clip: Box }) | null {
  const el = document.activeElement;
  if (!el || el === document.body) return null;
  const cs = getComputedStyle(el);
  const width = parseFloat(cs.outlineWidth) || 0;
  if (cs.outlineStyle === 'none' || width < 1) return null;
  const m = cs.outlineColor.match(/rgba?\(([^)]+)\)/);
  if (!m) return null;
  const p = m[1].split(/[\s,/]+/).filter(Boolean).map(Number);
  const color = { r: p[0], g: p[1], b: p[2], a: p.length > 3 ? p[3] : 1 };
  if (color.a === 0) return null;

  const r = el.getBoundingClientRect();
  const off = parseFloat(cs.outlineOffset) || 0;
  const x = r.left - off - width;
  const y = r.top - off - width;
  const w = r.width + 2 * (off + width);
  const h = r.height + 2 * (off + width);
  // Screenshot clip: the ring plus a margin, kept inside the viewport.
  const cx = Math.max(0, Math.floor(x) - 2);
  const cy = Math.max(0, Math.floor(y) - 2);
  const clip = {
    x: cx,
    y: cy,
    w: Math.min(innerWidth, Math.ceil(x + w) + 2) - cx,
    h: Math.min(innerHeight, Math.ceil(y + h) + 2) - cy,
  };
  if (clip.w <= 0 || clip.h <= 0) return null;
  const side = (bx: number, by: number, bw: number, bh: number): Box => ({ x: bx - cx, y: by - cy, w: bw, h: bh });
  const classes = [...el.classList].filter((c) => !c.startsWith('ng-')).slice(0, 2);
  return {
    kind: 'focus',
    target: el.tagName.toLowerCase() + (classes.length ? '.' + classes.join('.') : ''),
    text: (el.textContent ?? el.getAttribute('aria-label') ?? '').trim().slice(0, 40),
    color,
    boxes: [
      side(x, y, w, width),
      side(x, y + h - width, w, width),
      side(x, y + width, width, h - 2 * width),
      side(x + w - width, y + width, width, h - 2 * width),
    ],
    min: aaNonText,
    percentile: 0.5,
    clip,
  };
}

/** Hides focus outlines so the clip shows what the ring is drawn on (the focused state itself is kept). */
const HIDE_OUTLINE_CSS = '*, *::before, *::after { outline-color: transparent !important; }';

/**
 * Focus outlines of the first `stops` keyboard focus stops, measured against
 * the pixels under each side of the ring (median per side) with the element
 * focused. A ring may cross a sticker shadow on one side, so the second worst
 * side is gated at 3:1: the ring must stand out on at least three sides.
 */
export async function probeFocusIndicators(page: Page, stops = 15): Promise<ContrastFinding[]> {
  await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());
  const findings: ContrastFinding[] = [];
  const seen = new Set<string>();
  for (let i = 0; i < stops; i++) {
    await page.keyboard.press('Tab');
    const ring = await page.evaluate(focusedRing, AA_NON_TEXT);
    if (!ring) continue;
    const key = `${ring.target}|${ring.text}`;
    if (seen.has(key)) continue;
    seen.add(key);
    const hide = await page.addStyleTag({ content: HIDE_OUTLINE_CSS });
    const png = await page.screenshot({
      clip: { x: ring.clip.x, y: ring.clip.y, width: ring.clip.w, height: ring.clip.h },
      animations: 'disabled',
      scale: 'css',
    });
    await hide.evaluate((node) => (node as Element).remove());
    const sides = await page.evaluate(measureInPage, [png.toString('base64'), ring.boxes.map((box) => ({ ...ring, boxes: [box] }))] as const);
    const secondWorst = [...sides].sort((a, b) => a - b)[1];
    if (secondWorst < ring.min) {
      findings.push({ kind: 'focus', target: ring.target, text: ring.text, ratio: +secondWorst.toFixed(2), min: ring.min });
    }
  }
  await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());
  return findings;
}

export function formatFindings(findings: readonly ContrastFinding[]): string {
  return findings
    .map((f) => `  - [${f.kind}] ${f.target} "${f.text}" ratio=${f.ratio} < ${f.min}`)
    .join('\n');
}
