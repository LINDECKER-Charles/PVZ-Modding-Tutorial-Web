/**
 * Design-token loading and resolution for the static contrast audits.
 *
 * Reads the `:root` (light) and `.dark` blocks of the global token sheets and
 * resolves any CSS value (nested `var()` with fallbacks, colours, gradients,
 * `color-mix(in srgb, …)`) down to concrete colours for a given theme.
 */
import { readFile } from 'node:fs/promises';
import { compositeOver, mix, parseColor, splitTopLevel } from './color.mjs';

/** Global sheets declaring custom properties under `:root` / `.dark`. */
export const TOKEN_SHEETS = ['src/styles/tokens.css', 'src/styles/admin-theme.css'];

export function stripComments(css) {
  return css.replace(/\/\*[\s\S]*?\*\//g, '');
}

/** Returns the bodies of every top-level rule whose selector is exactly `selector`. */
function extractBlocks(css, selector) {
  const bodies = [];
  const re = new RegExp(`(^|[}\\s;])${selector.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}\\s*\\{`, 'gm');
  let m;
  while ((m = re.exec(css)) !== null) {
    const open = css.indexOf('{', m.index + m[1].length);
    let depth = 0;
    let i = open;
    for (; i < css.length; i++) {
      if (css[i] === '{') depth++;
      else if (css[i] === '}' && --depth === 0) break;
    }
    bodies.push(css.slice(open + 1, i));
  }
  return bodies;
}

function parseDeclarations(body, into) {
  const re = /(--[\w-]+)\s*:\s*([^;]+);/g;
  let m;
  while ((m = re.exec(body)) !== null) into.set(m[1].trim(), m[2].trim());
  return into;
}

/**
 * Loads both themes. The dark map inherits every token it does not override,
 * mirroring the cascade of the `.dark` class on `<html>`.
 */
export async function loadThemes(rootDir) {
  const light = new Map();
  const darkOverrides = new Map();
  for (const sheet of TOKEN_SHEETS) {
    const css = stripComments(await readFile(new URL(sheet, rootDir), 'utf8'));
    for (const body of extractBlocks(css, ':root')) parseDeclarations(body, light);
    for (const body of extractBlocks(css, '.dark')) parseDeclarations(body, darkOverrides);
  }
  const dark = new Map([...light, ...darkOverrides]);
  return { light, dark };
}

const MAX_DEPTH = 24;

/** Substitutes every `var(--x[, fallback])` of `value` using `decls`. */
export function substituteVars(value, decls, depth = 0) {
  if (depth > MAX_DEPTH) return null;
  let out = '';
  let i = 0;
  while (i < value.length) {
    const start = value.indexOf('var(', i);
    if (start === -1) {
      out += value.slice(i);
      break;
    }
    out += value.slice(i, start);
    let depthP = 0;
    let end = start + 3;
    for (; end < value.length; end++) {
      if (value[end] === '(') depthP++;
      else if (value[end] === ')' && --depthP === 0) break;
    }
    const [name, ...fallback] = splitTopLevel(value.slice(start + 4, end));
    const declared = decls.get(name.trim());
    const replacement = declared ?? (fallback.length ? fallback.join(',') : null);
    if (replacement == null) return null;
    const resolved = substituteVars(replacement, decls, depth + 1);
    if (resolved == null) return null;
    out += resolved;
    i = end + 1;
  }
  return out;
}

/** Extracts every colour literal of a (var-free) value, in order. */
export function colorsIn(value) {
  const found = [];
  const re = /#[0-9a-f]{3,8}\b|rgba?\([^)]*\)|\b(?:white|black|transparent)\b/gi;
  let m;
  while ((m = re.exec(value)) !== null) {
    const c = parseColor(m[0]);
    if (c) found.push(c);
  }
  return found;
}

/**
 * Resolves a paint value to the list of colours it can show behind/as text:
 * a single colour, or every stop of a gradient (worst case is evaluated by the
 * caller). `color-mix(in srgb, A p%, B)` is supported for flat operands.
 * Returns null when nothing concrete can be derived (url(), currentColor…).
 */
export function resolvePaint(value, decls) {
  const substituted = substituteVars(value, decls);
  if (substituted == null) return null;
  const v = substituted.trim();
  if (/currentcolor|inherit|initial|unset|url\(/i.test(v)) return null;
  const mixMatch = v.match(/^color-mix\(\s*in srgb\s*,(.*)\)$/i);
  if (mixMatch) {
    const [a, b] = splitTopLevel(mixMatch[1]);
    const pa = a.match(/^(.*?)\s+([\d.]+)%$/);
    const ca = parseColor(pa ? pa[1] : a);
    const cb = parseColor(b.replace(/\s+[\d.]+%$/, ''));
    if (!ca || !cb) return null;
    return [mix(ca, cb, pa ? parseFloat(pa[2]) / 100 : 0.5)];
  }
  const colors = colorsIn(v);
  return colors.length ? colors : null;
}

/** Resolves a token to a single colour (first one) or null. */
export function resolveToken(name, decls) {
  const paint = resolvePaint(`var(${name})`, decls);
  return paint?.[0] ?? null;
}

/** Flattens (possibly translucent) layers, listed bottom to top, over an opaque base. */
export function flatten(layers, base) {
  return layers.reduce((acc, layer) => compositeOver(layer, acc), base);
}
