#!/usr/bin/env node
/**
 * Static WCAG contrast audit — no browser.
 *
 * 1. Token matrix: every text token on every theme surface it can sit on
 *    (including the accent / feedback tints composited over those surfaces),
 *    on-fill inks on their fills, scenic inks on the fixed scenic chrome, and
 *    non-text tokens (control borders, focus ring) at 3:1 — light AND dark.
 * 2. Rule audit: every CSS rule of the app that paints both a text colour and a
 *    background, state and dark overrides merged, and every focus outline
 *    (3:1 on the theme surfaces) — see contrast/rule-audit.mjs.
 * 3. Undefined tokens: `var(--x)` consumed but declared nowhere.
 *
 * Exit code: 1 on any failure (accepted exceptions are listed, not counted).
 */
import { fileURLToPath, pathToFileURL } from 'node:url';
import { dirname, resolve } from 'node:path';
import { AA_NON_TEXT, AA_TEXT, compositeOver, contrastRatio } from './contrast/color.mjs';
import { flatten, loadThemes, resolvePaint } from './contrast/tokens.mjs';
import { auditRules } from './contrast/rule-audit.mjs';

const ROOT = pathToFileURL(resolve(dirname(fileURLToPath(import.meta.url)), '..') + '/');
const SRC = resolve(fileURLToPath(ROOT), 'src');

const tty = process.stdout.isTTY && !process.env.NO_COLOR;
const paint = (code) => (s) => (tty ? `\x1b[${code}m${s}\x1b[0m` : s);
const [green, red, yellow, bold, dim] = ['32', '31', '33', '1', '2'].map(paint);

/* ------------------------------------------------------------------ *
 * Token matrix
 * ------------------------------------------------------------------ */

/** Opaque reading surfaces of both themes. */
const SURFACES = ['--surface-0', '--surface-1', '--surface-2', '--surface-card', '--surface-sunk'];

/** Translucent tints that highlight a row / chip / alert on top of a surface. */
const TINTS = ['--accent-soft', '--secondary-soft', '--success-bg', '--warning-bg', '--danger-bg', '--info-bg'];

/** Text inks that must stay readable on every surface and every tint. */
const INKS = ['--ink-strong', '--ink', '--ink-muted', '--ink-subtle'];

/** Semantic inks, checked on every surface and on their own tint. */
const SEMANTIC = [
  ['--accent', '--accent-soft'],
  ['--accent-strong', '--accent-soft'],
  ['--ink-gold', '--accent-soft'],
  ['--secondary', '--secondary-soft'],
  ['--success', '--success-bg'],
  ['--warning', '--warning-bg'],
  ['--danger', '--danger-bg'],
  ['--info', '--info-bg'],
];

/** [ink, fill] pairs where the fill is opaque and painted by the component. */
const ON_FILL = [
  ['--ink-inverse', '--surface-inverse'],
  ['--ink-inverse-muted', '--surface-inverse'],
  ['--ink-on-accent', '--accent'],
  ['--ink-on-accent', '--accent-strong'],
  ['--ink-on-danger', '--danger'],
  ['--ink-on-sun', '--sun'],
  ['--ink-on-sun', '--sun-core'],
  ['--ink-on-sun', '--sun-deep'],
  ['--ink-on-sun', '--gold-fusion'],
  ['--ink-on-sun', '--sun-glow'],
  ['--ink-on-sun', '--leaf-bright'],
  ['--ink-on-sun', '--brain'],
  ['--ink-on-sun', '--silver'],
  ['--leaf-deep', '--leaf-bright'],
  ['--leaf-deep', '--sun-glow'],
  ['--cream', '--leaf-deep'],
  ['--cream', '--danger-deep'],
  ['--danger-deep', '--cream'],
  // Scenic chrome — identical in both themes by design.
  ['--ink-on-wood', '--wood-light'],
  ['--ink-on-wood', '--wood'],
  ['--ink-on-wood', '--wood-dark'],
  ['--ink-on-wood-muted', '--wood-light'],
  ['--ink-on-wood-muted', '--wood'],
  ['--ink-on-wood-muted', '--wood-dark'],
  ['--ink-on-night', '--night-top'],
  ['--ink-on-night', '--night-bottom'],
  ['--ink-on-night-muted', '--night-top'],
  ['--ink-on-night-muted', '--night-bottom'],
  ['--ink-on-sky', '--sky-top'],
  ['--ink-on-sky', '--sky-bottom'],
  ['--ink-on-sky-muted', '--sky-top'],
  ['--ink-on-sky-muted', '--sky-bottom'],
  ['--ink-on-sky', '--lawn-dark'],
  ['--ink-on-sky', '--lawn-light'],
  // Code blocks: fixed espresso surface in both themes.
  ['--code-ink', '--surface-inverse-2'],
  ['--code-ink-muted', '--surface-inverse-2'],
];

/** Tinted inks that sit on their own translucent fill (chips, badges). */
const TINTED = [['--support', '--support-bg']];

/** Callout kinds: `--co-<kind>-accent` on `--co-<kind>-bg` (gradient stops included). */
const CALLOUTS = ['objectives', 'prereq', 'steps', 'tip', 'idea', 'note', 'example', 'warning', 'danger', 'lore', 'recap'];

/** Non-text tokens (WCAG 1.4.11) checked against every surface at 3:1. */
const NON_TEXT = ['--border-control', '--focus-ring'];

/** Non-text tokens of the scenic chrome checked against the scene fills. */
const NON_TEXT_SCENIC = [
  ['--focus-ring-on-dark', '--wood-light'],
  ['--focus-ring-on-dark', '--wood'],
  ['--focus-ring-on-dark', '--wood-dark'],
  ['--focus-ring-on-dark', '--night-top'],
  ['--focus-ring-on-dark', '--night-bottom'],
  ['--focus-ring-on-dark', '--surface-inverse-2'],
  ['--focus-ring-on-light', '--sky-top'],
  ['--focus-ring-on-light', '--sky-bottom'],
  ['--focus-ring-on-light', '--cream'],
  ['--focus-ring-on-light', '--sun'],
  ['--support-on-dark', '--wood-light'],
  ['--support-on-dark', '--wood'],
  ['--support-on-dark', '--wood-dark'],
];

function stops(token, decls) {
  const resolved = resolvePaint(`var(${token})`, decls);
  if (!resolved) throw new Error(`token ${token} cannot be resolved to a colour`);
  return resolved;
}

function color(token, decls) {
  return stops(token, decls)[0];
}

/** Every opaque background a text can sit on in this theme. */
function backgrounds(decls) {
  const out = [];
  for (const s of SURFACES) {
    const base = color(s, decls);
    out.push({ label: s, bg: base });
    for (const t of TINTS) out.push({ label: `${t} on ${s}`, bg: flatten([color(t, decls)], base) });
  }
  return out;
}

function matrix(theme, decls) {
  const checks = [];
  const bgs = backgrounds(decls);
  const plainSurfaces = bgs.filter((b) => !b.label.includes(' on '));
  const check = (fgToken, bgLabel, bg, min) => {
    const pair = `${fgToken} / ${bgLabel}`;
    try {
      const fg = compositeOver(color(fgToken, decls), bg);
      checks.push({ theme, pair, ratio: contrastRatio(fg, bg), min });
    } catch {
      checks.push({ theme, pair: `${pair} (undeclared)`, ratio: 0, min });
    }
  };
  const fill = (token) => {
    try {
      return color(token, decls);
    } catch {
      return null;
    }
  };
  for (const ink of INKS) for (const b of bgs) check(ink, b.label, b.bg, AA_TEXT);
  for (const [ink, tint] of SEMANTIC) {
    for (const b of plainSurfaces) {
      check(ink, b.label, b.bg, AA_TEXT);
      check(ink, `${tint} on ${b.label}`, flatten([color(tint, decls)], b.bg), AA_TEXT);
    }
  }
  for (const [ink, bg] of ON_FILL) check(ink, bg, fill(bg) ?? { r: 0, g: 0, b: 0, a: 1 }, AA_TEXT);
  for (const [ink, tint] of TINTED) {
    for (const b of plainSurfaces) {
      check(ink, b.label, b.bg, AA_TEXT);
      check(ink, `${tint} on ${b.label}`, flatten([color(tint, decls)], b.bg), AA_TEXT);
    }
  }
  for (const kind of CALLOUTS) {
    const bg = `--co-${kind}-bg`;
    const layers = stops(bg, decls);
    for (const b of plainSurfaces) {
      layers.forEach((stop, i) => {
        const label = layers.length > 1 ? `${bg}[${i}] on ${b.label}` : `${bg} on ${b.label}`;
        check(`--co-${kind}-accent`, label, flatten([stop], b.bg), AA_TEXT);
      });
    }
  }
  for (const token of NON_TEXT) for (const b of plainSurfaces) check(token, b.label, b.bg, AA_NON_TEXT);
  for (const [token, bg] of NON_TEXT_SCENIC) check(token, bg, fill(bg) ?? { r: 0, g: 0, b: 0, a: 1 }, AA_NON_TEXT);
  return checks;
}

/* ------------------------------------------------------------------ *
 * Accepted exceptions of the rule audit (reason mandatory).
 *
 * Only translucent fills over FIXED scenic chrome belong here: the static
 * audit composites translucent backgrounds over the theme surfaces, which is
 * not where these sit. Their real contrast is measured in the browser by the
 * pixel-sampling pass of e2e/contrast.spec.ts.
 * ------------------------------------------------------------------ */
const WOOD = 'translucent fill on the fixed wood chrome';
const SKY = 'translucent cream panel on the fixed sky chrome';
const NIGHT = 'translucent fill on a fixed dark backdrop';
const ALLOW = [
  { file: /home\/home\.component\.css$/, selector: /^\.hero-lead$/, reason: SKY },
  { file: /page-head\/page-head\.css$/, selector: /^\.ph-lead$/, reason: SKY },
  { file: /home\/home\.component\.css$/, selector: /^\.cta-panel \.btn-secondary/, reason: NIGHT },
  { file: /messaging\/messaging\.component\.css$/, selector: /^\.msg-lightbox-close/, reason: NIGHT },
  { file: /nav-bar\/nav-bar\.component\.css$/, selector: /^\.donate-icon-btn/, reason: WOOD },
  { file: /code-block\/code-block\.css$/, selector: /^\.code-block-lang$/, reason: WOOD },
  { file: /markdown-editor\/markdown-editor\.css$/, selector: /^\.md-(?:tab|tool)$/, reason: WOOD },
  { file: /curriculum\/curriculum\.css$/, selector: /^\.(?:module-lang|module-badge|icon-btn)$/, reason: WOOD },
];

/* ------------------------------------------------------------------ *
 * Main
 * ------------------------------------------------------------------ */
async function main() {
  const themes = await loadThemes(ROOT);
  let failed = 0;

  console.log(bold('WCAG AA contrast audit — design tokens'));
  for (const [theme, decls] of Object.entries(themes)) {
    let checks;
    try {
      checks = matrix(theme, decls);
    } catch (err) {
      console.log(red(`  ${err.message}`));
      failed++;
      continue;
    }
    const ko = checks.filter((c) => c.ratio < c.min);
    failed += ko.length;
    console.log(`\n${bold(`Theme: ${theme}`)}  ${checks.length - ko.length}/${checks.length} pairs conform`);
    for (const c of ko) {
      console.log(`  ${red('FAIL')} ${c.pair.padEnd(62)} ${c.ratio.toFixed(2)}:1 < ${c.min}`);
    }
  }

  const underlays = Object.fromEntries(
    Object.entries(themes).map(([t, d]) => [t, SURFACES.map((s) => color(s, d))]),
  );
  const rules = await auditRules({ srcDir: SRC, themes, underlays, allow: ALLOW });
  const ruleKo = rules.failures.filter((f) => !f.allowed);
  const ruleAllowed = rules.failures.filter((f) => f.allowed);
  failed += ruleKo.length;
  console.log(
    `\n${bold('Rules')}  ${rules.rules} selectors in ${rules.files} stylesheets — ` +
      `${ruleKo.length} failing pair(s), ${ruleAllowed.length} accepted`,
  );
  const KINDS = {
    text: { tag: '', detail: (f) => `${f.fg} on ${f.bg} = ${f.ratio.toFixed(2)}:1 < ${f.min}` },
    focus: { tag: '(focus ring) ', detail: (f) => `${f.fg} on ${f.bg} = ${f.ratio.toFixed(2)}:1 < ${f.min}` },
    disabled: { tag: '(disabled) ', detail: (f) => `opacity ${f.ratio} < ${f.min} (use var(--disabled-opacity))` },
    'layered-focus': {
      tag: '(dead focus ring) ',
      detail: () =>
        'outline inside @layer: the unlayered global :focus-visible wins. Scope --focus-ring on the container, or declare the rule outside the layer',
    },
  };
  for (const f of ruleKo) {
    const k = KINDS[f.kind];
    console.log(`  ${red('FAIL')} [${f.theme}] ${k.tag}${f.file}:${f.line} ${f.selector}\n       ${k.detail(f)}`);
  }
  for (const f of ruleAllowed) {
    console.log(dim(`  skip [${f.theme}] ${f.file}:${f.line} ${f.selector} (${f.ratio.toFixed(2)}:1) — ${f.allowed}`));
  }

  failed += rules.undefinedTokens.length;
  console.log(`\n${bold('Undefined tokens')}  ${rules.undefinedTokens.length}`);
  for (const u of rules.undefinedTokens) console.log(`  ${red('FAIL')} ${u.name} (first use ${u.at})`);

  console.log('\n' + (failed ? red(`${failed} contrast issue(s).`) : green('All audited pairs meet WCAG AA.')));
  process.exit(failed ? 1 : 0);
}

main().catch((err) => {
  console.error(yellow(`Unexpected failure: ${err.stack || err.message}`));
  process.exit(2);
});
