#!/usr/bin/env node
/**
 * WCAG contrast audit for design tokens — no browser, no dependency.
 *
 * Parses src/styles/tokens.css, isolates the `:root` (light) and `.dark` blocks,
 * resolves nested `var(--x)` references (including `var(--x, fallback)`) down to a
 * concrete color, composites translucent colors over the theme base surface, and
 * checks a curated set of text/background pairs against the WCAG AA threshold
 * (4.5:1 for normal text).
 *
 * Exit code: 1 if any audited pair fails, 0 otherwise.
 */
import { readFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { dirname, resolve } from 'node:path';

const __dirname = dirname(fileURLToPath(import.meta.url));
const TOKENS_PATH = resolve(__dirname, '../src/styles/tokens.css');

const AA_NORMAL = 4.5;

/* ------------------------------------------------------------------ *
 * ANSI helpers
 * ------------------------------------------------------------------ */
const supportsColor = process.stdout.isTTY && !process.env.NO_COLOR;
const ansi = (code, s) => (supportsColor ? `\x1b[${code}m${s}\x1b[0m` : s);
const green = (s) => ansi('32', s);
const red = (s) => ansi('31', s);
const yellow = (s) => ansi('33', s);
const dim = (s) => ansi('2', s);
const bold = (s) => ansi('1', s);

/* ------------------------------------------------------------------ *
 * Token block extraction
 * ------------------------------------------------------------------ */

/** Strips block and line comments so selectors inside comments are not matched. */
function stripComments(css) {
  return css.replace(/\/\*[\s\S]*?\*\//g, '').replace(/\/\/.*$/gm, '');
}

/**
 * Extracts the declaration body of the first rule whose selector list matches
 * `selector` exactly (e.g. `:root`, `.dark`). The selector must be the token
 * immediately preceding the opening brace, so occurrences inside other
 * selectors or text are not matched. Brace-balanced so nested gradients with
 * parentheses are handled.
 */
function extractBlock(css, selector) {
  // Match `<selector> {` where selector is a standalone simple selector.
  const re = new RegExp(`(?:^|[}\\s;])${escapeRegExp(selector)}\\s*\\{`, 'm');
  const m = re.exec(css);
  if (!m) return null;
  const open = css.indexOf('{', m.index);
  if (open === -1) return null;

  let depth = 0;
  let i = open;
  for (; i < css.length; i++) {
    const ch = css[i];
    if (ch === '{') depth++;
    else if (ch === '}') {
      depth--;
      if (depth === 0) break;
    }
  }
  return css.slice(open + 1, i);
}

function escapeRegExp(s) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

/**
 * Parses `--name: value;` declarations from a block body. Values may contain
 * parentheses (rgb/gradients), so we split on the first `:` and read up to the
 * matching top-level `;`.
 */
function parseDeclarations(blockBody) {
  const decls = new Map();
  const re = /(--[\w-]+)\s*:\s*([^;]+);/g;
  let m;
  while ((m = re.exec(blockBody)) !== null) {
    decls.set(m[1].trim(), m[2].trim());
  }
  return decls;
}

/* ------------------------------------------------------------------ *
 * Color resolution
 * ------------------------------------------------------------------ */

/** Splits the arguments of a single `var(...)` content string at top level. */
function splitTopLevel(str, sep = ',') {
  const parts = [];
  let depth = 0;
  let cur = '';
  for (const ch of str) {
    if (ch === '(') depth++;
    else if (ch === ')') depth--;
    if (ch === sep && depth === 0) {
      parts.push(cur.trim());
      cur = '';
    } else {
      cur += ch;
    }
  }
  if (cur.trim()) parts.push(cur.trim());
  return parts;
}

/**
 * Resolves a token value to a concrete color string (hex / rgb / rgba),
 * following `var()` references within the theme's declaration set.
 * Returns null when the chain cannot be reduced to a color.
 */
function resolveValue(value, decls, seen = new Set()) {
  let v = value.trim();

  // Reject gradients / multi-value backgrounds — not a flat color.
  if (/gradient|url\(/i.test(v)) return null;

  const varMatch = v.match(/^var\(\s*(--[\w-]+)\s*(?:,([\s\S]+))?\)$/);
  if (varMatch) {
    const ref = varMatch[1];
    const fallback = varMatch[2];
    if (seen.has(ref)) return null; // cycle guard
    seen.add(ref);

    if (decls.has(ref)) {
      const resolved = resolveValue(decls.get(ref), decls, seen);
      if (resolved) return resolved;
    }
    if (fallback != null) {
      return resolveValue(fallback.trim(), decls, seen);
    }
    return null;
  }

  if (isConcreteColor(v)) return v;
  return null;
}

function isConcreteColor(v) {
  return /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.test(v) || /^rgba?\(/i.test(v);
}

/** Parses a concrete color into { r, g, b, a } with channels in [0,255], a in [0,1]. */
function parseColor(str) {
  const v = str.trim();

  const hex = v.match(/^#([0-9a-f]{3}|[0-9a-f]{6})$/i);
  if (hex) {
    let h = hex[1];
    if (h.length === 3) h = h.split('').map((c) => c + c).join('');
    return {
      r: parseInt(h.slice(0, 2), 16),
      g: parseInt(h.slice(2, 4), 16),
      b: parseInt(h.slice(4, 6), 16),
      a: 1,
    };
  }

  const rgb = v.match(/^rgba?\(([^)]+)\)$/i);
  if (rgb) {
    const parts = splitTopLevel(rgb[1]);
    if (parts.length < 3) return null;
    const r = clampChannel(parseFloat(parts[0]));
    const g = clampChannel(parseFloat(parts[1]));
    const b = clampChannel(parseFloat(parts[2]));
    const a = parts.length >= 4 ? clamp01(parseFloat(parts[3])) : 1;
    if ([r, g, b, a].some(Number.isNaN)) return null;
    return { r, g, b, a };
  }

  return null;
}

const clamp01 = (n) => Math.min(1, Math.max(0, n));
const clampChannel = (n) => Math.min(255, Math.max(0, n));

/** Composites a (possibly translucent) foreground color over an opaque base. */
function compositeOver(fg, base) {
  if (fg.a >= 1) return { r: fg.r, g: fg.g, b: fg.b, a: 1 };
  const a = fg.a;
  return {
    r: fg.r * a + base.r * (1 - a),
    g: fg.g * a + base.g * (1 - a),
    b: fg.b * a + base.b * (1 - a),
    a: 1,
  };
}

/* ------------------------------------------------------------------ *
 * WCAG luminance & contrast
 * ------------------------------------------------------------------ */
function relativeLuminance({ r, g, b }) {
  const lin = (c) => {
    const s = c / 255;
    return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
  };
  return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
}

function contrastRatio(c1, c2) {
  const l1 = relativeLuminance(c1);
  const l2 = relativeLuminance(c2);
  const [hi, lo] = l1 >= l2 ? [l1, l2] : [l2, l1];
  return (hi + 0.05) / (lo + 0.05);
}

/* ------------------------------------------------------------------ *
 * Audited pairs (token names verified against tokens.css)
 * ------------------------------------------------------------------ */
const PAIRS = [
  ['--ink-strong', '--surface-0'],
  ['--ink-strong', '--surface-1'],
  ['--ink-strong', '--surface-2'],
  ['--ink', '--surface-1'],
  ['--ink-muted', '--surface-1'],
  ['--ink-subtle', '--surface-1'],
  ['--ink-inverse', '--surface-inverse'],
  ['--accent', '--surface-1'],
  ['--success', '--surface-1'],
  ['--warning', '--surface-1'],
  ['--danger', '--surface-1'],
  ['--info', '--surface-1'],
  ['--secondary', '--surface-1'],
];

/* ------------------------------------------------------------------ *
 * Resolution helpers per theme
 * ------------------------------------------------------------------ */

/**
 * Builds a theme's declaration set. The dark theme inherits any token it does
 * not itself override from :root, mirroring CSS cascade for the `.dark` class.
 */
function buildThemeDecls(root, override) {
  const merged = new Map(root);
  if (override) {
    for (const [k, v] of override) merged.set(k, v);
  }
  return merged;
}

function resolveColor(token, decls, baseSurface) {
  if (!decls.has(token)) {
    return { color: null, reason: `token ${token} not declared` };
  }
  const resolved = resolveValue(decls.get(token), decls);
  if (!resolved) {
    return { color: null, reason: `cannot resolve ${token} to a flat color` };
  }
  const parsed = parseColor(resolved);
  if (!parsed) {
    return { color: null, reason: `unparseable color "${resolved}" for ${token}` };
  }
  const composited = baseSurface ? compositeOver(parsed, baseSurface) : parsed;
  return { color: composited, reason: null };
}

/* ------------------------------------------------------------------ *
 * Reporting
 * ------------------------------------------------------------------ */
function pad(s, len) {
  const raw = String(s);
  return raw.length >= len ? raw : raw + ' '.repeat(len - raw.length);
}

function auditTheme(label, decls) {
  console.log('\n' + bold(`Theme: ${label}`));

  // The opaque base surface used to composite translucent foregrounds.
  const baseResolved = resolveColor('--surface-0', decls, null);
  const baseSurface = baseResolved.color;
  if (!baseSurface) {
    console.warn(yellow(`  warning: --surface-0 unresolved (${baseResolved.reason}); ` +
      'translucent foregrounds will not be composited.'));
  }

  const colW = 42;
  console.log(
    dim('  ' + pad('pair (text / background)', colW) + pad('ratio', 9) + pad('min', 7) + 'status')
  );

  let pass = 0;
  let audited = 0;

  for (const [fgToken, bgToken] of PAIRS) {
    // Resolve background first (always opaque target), then foreground composited on it.
    const bg = resolveColor(bgToken, decls, baseSurface);
    if (!bg.color) {
      console.warn(yellow(`  warning: skipped ${fgToken} / ${bgToken} — ${bg.reason}`));
      continue;
    }
    const fg = resolveColor(fgToken, decls, bg.color);
    if (!fg.color) {
      console.warn(yellow(`  warning: skipped ${fgToken} / ${bgToken} — ${fg.reason}`));
      continue;
    }

    const ratio = contrastRatio(fg.color, bg.color);
    const ok = ratio >= AA_NORMAL;
    audited++;
    if (ok) pass++;

    const pairLabel = `${fgToken} / ${bgToken}`;
    const status = ok ? green('PASS') : red('FAIL');
    console.log(
      '  ' +
        pad(pairLabel, colW) +
        pad(ratio.toFixed(2) + ':1', 9) +
        pad(AA_NORMAL.toFixed(1), 7) +
        status
    );
  }

  const recap = `${pass}/${audited} pairs conform (AA normal text, >= ${AA_NORMAL}:1)`;
  console.log('  ' + (pass === audited ? green(recap) : red(recap)));

  return { audited, pass };
}

/* ------------------------------------------------------------------ *
 * Main
 * ------------------------------------------------------------------ */
async function main() {
  let css;
  try {
    css = await readFile(TOKENS_PATH, 'utf8');
  } catch (err) {
    console.error(red(`Cannot read tokens file at ${TOKENS_PATH}: ${err.message}`));
    process.exit(2);
  }

  const cleanCss = stripComments(css);
  const rootBody = extractBlock(cleanCss, ':root');
  const darkBody = extractBlock(cleanCss, '.dark');
  if (!rootBody) {
    console.error(red('Could not locate :root block in tokens.css'));
    process.exit(2);
  }

  const rootDecls = parseDeclarations(rootBody);
  const darkDecls = darkBody ? parseDeclarations(darkBody) : new Map();

  const lightTheme = rootDecls;
  const darkTheme = buildThemeDecls(rootDecls, darkDecls);

  console.log(bold('WCAG AA contrast audit — design tokens'));

  const light = auditTheme('light (:root)', lightTheme);
  const dark = darkBody ? auditTheme('dark (.dark)', darkTheme) : { audited: 0, pass: 0 };

  const totalAudited = light.audited + dark.audited;
  const totalPass = light.pass + dark.pass;
  const totalFail = totalAudited - totalPass;

  console.log('\n' + bold(`Overall: ${totalPass}/${totalAudited} pairs conform`));

  if (totalFail > 0) {
    console.log(red(`${totalFail} pair(s) below AA threshold.`));
    process.exit(1);
  }
  console.log(green('All audited pairs meet WCAG AA.'));
  process.exit(0);
}

main().catch((err) => {
  console.error(red(`Unexpected failure: ${err.stack || err.message}`));
  process.exit(2);
});
