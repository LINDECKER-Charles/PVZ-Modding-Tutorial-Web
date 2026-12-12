/**
 * WCAG 2.x colour maths shared by the contrast audits (no dependency).
 *
 * Colours are plain `{ r, g, b, a }` objects, channels in [0,255], alpha in [0,1].
 */

/** Splits a function argument list at top-level commas (nested parentheses kept). */
export function splitTopLevel(str, sep = ',') {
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

const NAMED = {
  white: '#ffffff',
  black: '#000000',
  transparent: 'rgba(0, 0, 0, 0)',
};

/** Parses `#rgb`, `#rrggbb`, `#rrggbbaa`, `rgb()/rgba()` (comma or space syntax) and a few keywords. */
export function parseColor(input) {
  const v = (NAMED[input.trim().toLowerCase()] ?? input).trim();

  const hex = v.match(/^#([0-9a-f]{3}|[0-9a-f]{6}|[0-9a-f]{8})$/i);
  if (hex) {
    let h = hex[1];
    if (h.length === 3) h = [...h].map((c) => c + c).join('');
    return {
      r: parseInt(h.slice(0, 2), 16),
      g: parseInt(h.slice(2, 4), 16),
      b: parseInt(h.slice(4, 6), 16),
      a: h.length === 8 ? parseInt(h.slice(6, 8), 16) / 255 : 1,
    };
  }

  const fn = v.match(/^rgba?\(([^)]+)\)$/i);
  if (fn) {
    const parts = fn[1].split(/[\s,/]+/).filter(Boolean);
    if (parts.length < 3) return null;
    const channel = (p) => (p.endsWith('%') ? (parseFloat(p) * 255) / 100 : parseFloat(p));
    const alpha = (p) => (p.endsWith('%') ? parseFloat(p) / 100 : parseFloat(p));
    const color = {
      r: clamp(channel(parts[0]), 0, 255),
      g: clamp(channel(parts[1]), 0, 255),
      b: clamp(channel(parts[2]), 0, 255),
      a: parts.length > 3 ? clamp(alpha(parts[3]), 0, 1) : 1,
    };
    return Object.values(color).some(Number.isNaN) ? null : color;
  }
  return null;
}

const clamp = (n, lo, hi) => Math.min(hi, Math.max(lo, n));

/** Composites a (possibly translucent) colour over an opaque base. */
export function compositeOver(fg, base) {
  const a = fg.a ?? 1;
  return {
    r: fg.r * a + base.r * (1 - a),
    g: fg.g * a + base.g * (1 - a),
    b: fg.b * a + base.b * (1 - a),
    a: 1,
  };
}

/** `color-mix(in srgb, a p%, b)` for opaque operands. */
export function mix(a, b, weightA) {
  return {
    r: a.r * weightA + b.r * (1 - weightA),
    g: a.g * weightA + b.g * (1 - weightA),
    b: a.b * weightA + b.b * (1 - weightA),
    a: (a.a ?? 1) * weightA + (b.a ?? 1) * (1 - weightA),
  };
}

export function relativeLuminance({ r, g, b }) {
  const lin = (c) => {
    const s = c / 255;
    return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
  };
  return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
}

export function contrastRatio(c1, c2) {
  const l1 = relativeLuminance(c1);
  const l2 = relativeLuminance(c2);
  return (Math.max(l1, l2) + 0.05) / (Math.min(l1, l2) + 0.05);
}

export function toHex({ r, g, b }) {
  return '#' + [r, g, b].map((c) => Math.round(c).toString(16).padStart(2, '0')).join('');
}

/** WCAG AA thresholds. */
export const AA_TEXT = 4.5;
export const AA_LARGE_TEXT = 3;
export const AA_NON_TEXT = 3;
