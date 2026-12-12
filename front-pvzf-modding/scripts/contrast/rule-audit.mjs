/**
 * Rule-level static contrast audit.
 *
 * Walks every stylesheet of the app (global sheets + component styles) and, for
 * each rule that paints BOTH a text colour and a background on the same element,
 * resolves them against the design tokens of each theme and checks WCAG AA.
 *
 * State rules (`:hover`, `:focus-visible`, `.is-active`, `:disabled`…) and theme
 * rules (`.dark x`, `:host-context(.dark) x`) are merged onto their base rule of
 * the same file, so a hover that only swaps the background is still checked
 * against the base text colour, and a dark override is checked in dark only.
 *
 * Focus indicators: every `:focus*` rule that draws an outline must reach 3:1
 * (WCAG 1.4.11) against the theme surfaces. Rings drawn on the fixed scenic
 * chrome opt out by using `--focus-ring-on-dark|light`, which the token matrix
 * checks against the scene fills instead.
 *
 * The global ring (`styles/base.css` `:focus-visible`) is unlayered, so it beats
 * every outline declared inside an `@layer`: such a declaration never applies
 * and is reported. A scenic container re-points `--focus-ring` instead; a ring
 * that needs its own geometry is declared outside the layer.
 *
 * Disabled states: a `:disabled` rule may not fade below `--disabled-opacity`
 * (0.7, which keeps every button variant >= 3:1 in both themes).
 *
 * Also reports custom properties consumed with `var()` but defined nowhere
 * (silent fallbacks are how undefined tokens leak raw greys into a theme).
 */
import { readFile, readdir } from 'node:fs/promises';
import { join, relative } from 'node:path';
import postcss from 'postcss';
import { AA_LARGE_TEXT, AA_NON_TEXT, AA_TEXT, compositeOver, contrastRatio, toHex } from './color.mjs';
import { resolvePaint } from './tokens.mjs';

const STATE_RE =
  /:(?:hover|focus-visible|focus-within|focus|active|visited|checked|disabled|enabled)\b|:not\(:disabled\)|:not\(\[disabled\]\)|\.(?:is-active|active|is-selected|selected|is-on|on|mine|is-current|current)\b/g;
const DARK_RE = /:host-context\(\.dark\)\s*|(?:^|\s)\.dark\s+|html\.dark\s+|\[data-theme=["']?dark["']?\]\s*/g;
const FOCUS_RE = /:focus(?:-visible|-within)?\b/;
const DISABLED_RE =
  /:disabled(?![^(]*\))|\[disabled\](?![^(]*\))|\[aria-disabled=["']?true["']?\](?![^(]*\))|\.(?:is-|[\w-]+--)disabled(?![\w-])(?![^(]*\))/;
const MIN_DISABLED_OPACITY = 0.7;
const OUTLINE_PROP_RE = /^outline(?:-color|-offset|-width|-style)?$/;
const SCENIC_RING_RE = /var\(\s*--focus-ring-on-(?:dark|light)\s*\)/;
const TEXT_PROPS = ['color', '-webkit-text-fill-color'];
const BG_PROPS = ['background-color', 'background'];

const COLOR_PROP_RE = /^(?:color|background(?:-color|-image)?|border(?:-[a-z]+)*-color|border(?:-(?:top|right|bottom|left))?|outline(?:-color)?|fill|stroke|box-shadow|text-shadow|text-decoration(?:-color)?|caret-color|accent-color|-webkit-text-(?:fill|stroke)-color|-webkit-text-stroke)$/;
const DYNAMIC_PROP_RE = /['"`](--[\w-]+)['"`]\s*[:,]|style\.(--[\w-]+)|style="[^"]*?(--[\w-]+)\s*:/g;

async function listSources(dir) {
  const out = [];
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) out.push(...(await listSources(full)));
    else if (/\.(ts|html)$/.test(entry.name) && !entry.name.endsWith('.spec.ts')) out.push(full);
  }
  return out;
}

async function listCss(dir) {
  const out = [];
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) out.push(...(await listCss(full)));
    else if (entry.name.endsWith('.css')) out.push(full);
  }
  return out;
}

const normalize = (sel) => sel.replace(/\s+/g, ' ').trim();
const stripDark = (sel) => normalize(sel.replace(DARK_RE, ' '));
const baseOf = (sel) => normalize(stripDark(sel).replace(STATE_RE, ''));
const isDark = (sel) => stripDark(sel) !== normalize(sel);

function fontIsLarge(decls) {
  const size = decls.get('font-size');
  const weight = decls.get('font-weight');
  if (!size) return false;
  const m = size.match(/^([\d.]+)(px|rem|em)$/);
  if (!m) return false;
  const px = m[2] === 'px' ? parseFloat(m[1]) : parseFloat(m[1]) * 16;
  const bold = weight && (weight === 'bold' || Number(weight) >= 700);
  return px >= 24 || (bold && px >= 18.66);
}

/**
 * Collects declarations per (file, base selector, theme). Each theme bucket is
 * the ordered merge: base rule, then state rule, then dark rule (dark only).
 */
function inLayer(node) {
  for (let p = node.parent; p; p = p.parent) if (p.type === 'atrule' && p.name === 'layer') return true;
  return false;
}

function collect(root, file) {
  const rules = [];
  root.walkRules((rule) => {
    if (rule.parent?.type === 'atrule' && /keyframes/i.test(rule.parent.name)) return;
    const layered = inLayer(rule);
    const decls = new Map();
    const locals = new Map();
    rule.each((node) => {
      if (node.type !== 'decl') return;
      if (node.prop.startsWith('--')) locals.set(node.prop, node.value);
      else decls.set(node.prop, node.value.replace(/\s*!important$/, ''));
    });
    for (const selector of rule.selectors) {
      rules.push({ file, line: rule.source?.start?.line ?? 0, selector: normalize(selector), decls, locals, layered });
    }
  });
  return rules;
}

const statesOf = (sel) => new Set(stripDark(sel).match(STATE_RE) ?? []);

/**
 * Effective declarations of `rule` in `theme`: plain base rule, its dark
 * override, then every state rule whose states are a subset of `rule`'s
 * (`.x.active` applies under `.x.active:focus-visible`), fewest states first,
 * each followed by its dark override.
 */
function effective(siblings, rule, theme) {
  const merged = new Map();
  const locals = new Map();
  const target = statesOf(rule.selector);
  const applies = (r) => (theme === 'dark' || !isDark(r.selector)) && [...statesOf(r.selector)].every((t) => target.has(t));
  const layers = siblings
    .filter(applies)
    .map((r) => ({ r, rank: statesOf(r.selector).size * 2 + (isDark(r.selector) ? 1 : 0) }))
    .sort((a, b) => a.rank - b.rank);
  for (const { r } of layers) {
    for (const [k, v] of r.decls) merged.set(k, v);
    for (const [k, v] of r.locals) locals.set(k, v);
  }
  return { decls: merged, locals };
}

/** Worst ratio of a translucent-or-opaque paint against a set of opaque surfaces. */
function worstOn(color, surfaces) {
  let worst = null;
  for (const s of surfaces) {
    const fg = compositeOver(color, s);
    const ratio = contrastRatio(fg, s);
    if (!worst || ratio < worst.ratio) worst = { ratio, fg, bg: s };
  }
  return worst;
}

/** Outline colour of a focus rule, or null when it draws none / a scenic ring. */
function focusRing(decls, themeDecls) {
  const value = decls.get('outline-color') ?? decls.get('outline');
  if (!value || /^(?:none|0|0px)$/i.test(value.trim()) || SCENIC_RING_RE.test(value)) return null;
  const ring = resolvePaint(value, themeDecls);
  return ring?.[0]?.a > 0 ? ring[0] : null;
}

function paintOf(decls, props, themeDecls) {
  for (const prop of props) {
    const value = decls.get(prop);
    if (!value) continue;
    if (prop === 'background' && /url\(/i.test(value)) return null;
    return resolvePaint(value, themeDecls);
  }
  return undefined;
}

/**
 * @param {object} opts
 * @param {string} opts.srcDir absolute path of `src/`
 * @param {{light: Map, dark: Map}} opts.themes
 * @param {Record<string, Array<{r,g,b,a}>>} opts.underlays opaque surfaces a translucent background may sit on, per theme
 * @param {Array<{file: RegExp, selector: RegExp, reason: string}>} opts.allow accepted exceptions
 */
export async function auditRules({ srcDir, themes, underlays, allow = [] }) {
  const files = await listCss(srcDir);
  const all = [];
  const definedProps = new Set([...themes.light.keys(), ...themes.dark.keys()]);
  const used = new Map();
  for (const file of files) {
    const css = await readFile(file, 'utf8');
    const root = postcss.parse(css, { from: file });
    const rel = relative(srcDir, file).replaceAll('\\', '/');
    all.push(...collect(root, rel));
    root.walkDecls((d) => {
      if (d.prop.startsWith('--')) definedProps.add(d.prop);
      if (!COLOR_PROP_RE.test(d.prop)) return;
      for (const m of d.value.matchAll(/var\(\s*(--[\w-]+)/g)) {
        if (!used.has(m[1])) used.set(m[1], `${rel}:${d.source?.start?.line ?? 0}`);
      }
    });
  }

  // Custom properties set from templates / components (style bindings).
  for (const file of await listSources(srcDir)) {
    const text = await readFile(file, 'utf8');
    for (const m of text.matchAll(DYNAMIC_PROP_RE)) definedProps.add(m[1] ?? m[2] ?? m[3]);
  }

  const byFileBase = new Map();
  for (const r of all) {
    const key = `${r.file}::${baseOf(r.selector)}`;
    if (!byFileBase.has(key)) byFileBase.set(key, []);
    byFileBase.get(key).push(r);
  }

  const failures = [];
  const seen = new Set();
  for (const rule of all) {
    const siblings = byFileBase.get(`${rule.file}::${baseOf(rule.selector)}`);
    for (const theme of ['light', 'dark']) {
      if (isDark(rule.selector) && theme === 'light') continue;
      const { decls, locals } = effective(siblings, rule, theme);
      const own = [...rule.decls.keys()];
      const allowed = allow.find((a) => a.file.test(rule.file) && a.selector.test(rule.selector));
      const report = (kind, worst, min) => {
        const key = `${kind}|${rule.file}|${rule.selector}|${theme}`;
        if (seen.has(key)) return;
        seen.add(key);
        failures.push({
          kind,
          file: rule.file,
          line: rule.line,
          selector: rule.selector,
          theme,
          ratio: worst?.ratio ?? null,
          min,
          fg: worst ? toHex(worst.fg) : null,
          bg: worst ? toHex(worst.bg) : null,
          // Dead code is never an accepted exception.
          allowed: kind === 'layered-focus' ? null : (allowed?.reason ?? null),
        });
      };

      const outlines = FOCUS_RE.test(rule.selector) ? own.filter((p) => OUTLINE_PROP_RE.test(p)) : [];
      const drawsOutline = outlines.some((p) => !/^(?:none|0(?:px)?)$/.test(rule.decls.get(p).trim()));
      if (rule.layered && drawsOutline) {
        // Overridden by the unlayered global :focus-visible ring: dead code.
        if (theme === 'light') report('layered-focus', null, null);
      } else if (outlines.some((p) => p === 'outline' || p === 'outline-color')) {
        const ringDecls = new Map([...themes[theme], ...locals]);
        const ring = focusRing(decls, ringDecls);
        // An inset ring (negative offset) is drawn on the element's own fill.
        const inset = parseFloat(decls.get('outline-offset') ?? '0') < 0;
        const ownFill = inset ? paintOf(decls, BG_PROPS, ringDecls)?.filter((c) => c.a >= 1) : null;
        const worst = ring && worstOn(ring, ownFill?.length ? ownFill : underlays[theme]);
        if (worst && worst.ratio < AA_NON_TEXT) report('focus', worst, AA_NON_TEXT);
      }

      if (DISABLED_RE.test(rule.selector) && rule.decls.has('opacity')) {
        const opacity = parseFloat(rule.decls.get('opacity'));
        if (opacity < MIN_DISABLED_OPACITY) {
          failures.push({
            kind: 'disabled',
            file: rule.file,
            line: rule.line,
            selector: rule.selector,
            theme,
            ratio: opacity,
            min: MIN_DISABLED_OPACITY,
            fg: null,
            bg: null,
            allowed: allowed?.reason ?? null,
          });
        }
      }

      // Only rules that themselves paint text or background are evaluated, the
      // merged bucket supplies the other half.
      if (!own.some((p) => TEXT_PROPS.includes(p) || BG_PROPS.includes(p))) continue;
      const themeDecls = new Map([...themes[theme], ...locals]);
      const fg = paintOf(decls, TEXT_PROPS, themeDecls);
      // A transparent background shows whatever the parent paints: unknown here.
      const bg = paintOf(decls, BG_PROPS, themeDecls)?.filter((c) => c.a > 0);
      if (!fg || !bg?.length || fg[0].a === 0) continue;
      const opaqueStops = bg.filter((c) => c.a >= 1);
      const backgrounds = opaqueStops.length
        ? opaqueStops
        : bg.flatMap((layer) => underlays[theme].map((u) => compositeOver(layer, u)));
      const worst = worstOn(fg[0], backgrounds);
      if (!worst) continue;
      const min = fontIsLarge(decls) ? AA_LARGE_TEXT : AA_TEXT;
      if (worst.ratio < min) report('text', worst, min);
    }
  }

  const undefinedTokens = [...used].filter(([name]) => !definedProps.has(name)).map(([name, at]) => ({ name, at }));
  return { failures, undefinedTokens, files: files.length, rules: all.length };
}
