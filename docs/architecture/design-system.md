[Documentation](../README.md) › Design System

# Design System & UI Conventions

*For designers and frontend developers. No deep Angular knowledge required for the design sections. ~15 min read.*

---

## Visual identity in one paragraph

The UI follows a "Plants vs. Zombies: Fusion" art direction: a sunny, hand-painted **lawn defense** base (parchment surfaces, thick outlines, sticker shadows, chunky cartoon radii) with a **Fusion** overlay where green means content and gold means action. The dark theme is the charter's *night palette* — deep blue surfaces with gold-led accents — not a generic grey inversion.

All of it is driven by CSS custom properties in [`src/styles/tokens.css`](../../front-pvzf-modding/src/styles/tokens.css), in two layers:

1. **PvZ primitives** — raw palette (`--sun`, `--leaf`, `--wood`, `--parchment`, `--outline`), signature gradients (`--grad-sky`, `--grad-fusion`, `--grad-wood`), sticker shadows, display fonts.
2. **Semantic aliases** — what components actually consume: `--surface-*`, `--ink-*`, `--accent*`, `--border*`, feedback triplets, radii, shadows. Remapping the aliases onto the primitives themes the whole app without per-component edits.

> [!WARNING]
> Never mix a light-theme primitive (e.g. `--parchment`) with a semantic ink token in the same rule. Semantic tokens flip in `.dark`; primitives do not. A `--parchment` background under `--ink` text turns illegible at night.

---

## Theming: light / dark

| Mechanism | Where | Detail |
|---|---|---|
| Mode state | [`services/core/theme.ts`](../../front-pvzf-modding/src/app/services/core/theme.ts) | Signal store; initial value = `localStorage('app-theme')`, falling back to `prefers-color-scheme` |
| Activation | same | An `effect()` toggles `class="dark"` + `data-theme` on `<html>` |
| Token switch | `tokens.css` | `.dark { … }` overrides every semantic alias with the night palette |
| Material 3 | [`src/custom-theme.scss`](../../front-pvzf-modding/src/custom-theme.scss) | `mat.theme()` (M3 system variables) + `color-scheme: light` on `body`, overridden by `html.dark body { color-scheme: dark; }` so native controls (scrollbars, date pickers) do not flash white in dark mode |
| Utilities | Tailwind 4 | Utility classes compose with the tokens; theme decisions stay in tokens, not in utilities |

### Theme transition (450 ms)

Switching theme adds a `theme-transitioning` class on `<html>` for ~450 ms (managed by the `Theme` service). [`src/styles/base.css`](../../front-pvzf-modding/src/styles/base.css) then transitions **only** `background-color`, `background-image`, `color`, `border-color`, `box-shadow`, `fill` and `stroke` (0.35 s) — `transform`/`opacity` animations elsewhere (GSAP, hover lifts) keep their own timing. Users with `prefers-reduced-motion: reduce` get an instant switch: the class is never added.

### Surface tokens: theme-aware vs fixed scenic chrome

Two families of surfaces coexist, and each has its own ink family:

| Family | Tokens | Behavior | Text on it |
|---|---|---|---|
| **Theme-aware surfaces** | `--surface-0`, `--surface-1`, `--surface-2`, `--surface-card`, `--surface-sunk`, `--surface-inverse` | Flip between light and dark | Semantic inks `--ink-strong`, `--ink`, `--ink-muted`, `--ink-subtle` |
| **Fixed scenic chrome** (wood, night, sky panels; sun/gold stickers) | PvZ primitives and gradients (`--wood`, `--night-top`/`--night-bottom`, `--grad-sky`, `--sun`…) | Identical in both themes | Fixed inks `--ink-on-wood`, `--ink-on-night`, `--ink-on-sky` (and `-muted` variants), `--ink-on-sun` |

| Token | Light | Dark | Use for |
|---|---|---|---|
| `--surface-0` | parchment | night bottom | Page background |
| `--surface-card` | cream ("almanac sheet") | `#2f3560` night panel | Cards, panels |
| `--surface-sunk` | deep parchment | `#21264a` recessed fill | Inset rows, neutral alerts |
| `--surface-inverse` | dark wood | cream | Primary buttons |
| `--ink` / `--ink-muted` / `--ink-subtle` | warm browns | warm creams / cool greys | Text hierarchy |
| `--accent` | `--leaf-deep` (green = links/content) | `--sun` (gold leads on dark) | Links, active states |
| `--ink-on-accent`, `--ink-on-danger` | cream / paper white | dark ink | Text painted on an opaque accent or danger fill |
| `--border-control` | `#8f6a3f` | `--wood-tan` | Outline of form controls (3:1 on every surface) |
| `--disabled-opacity` | `0.7` | `0.7` | Floor for every disabled state |
| `--sticky-top` | `calc(var(--app-header-h) + var(--space-4))` | same | `top` of sticky side panels so they clear the sticky header |

Rule of thumb: on a theme-aware surface use semantic inks; on scenic chrome use the fixed `--ink-on-*`; never pair a primitive with a semantic ink (see the warning above).

Typography: `--font-display` (Luckiest Guy) for hero titles, `--font-head` (Fredoka) for headings, `--font-body` (Nunito) for prose, `--font-mono` (JetBrains Mono) for code, `--font-note` (Caveat) for handwritten annotations. Spacing rides a 4 px scale (`--space-1` … `--space-9`); corners are deliberately chunky (`--radius-xs` 8 px → `--radius-xl` 28 px); elevation uses "sticker" shadows (hard offset on `--outline` + soft drop).

<details>
<summary>The styles layer — what lives where (<code>src/styles/</code>)</summary>

| File | Scope |
|---|---|
| `tokens.css` | All design tokens: PvZ primitives, semantic aliases, `.dark` overrides, callout palette |
| `base.css` | Resets, the global `:focus-visible` ring (outside any `@layer`), `::selection`, the `theme-transitioning` cross-fade |
| `pvz-primitives.css` | Charter building blocks: sticker buttons, wood panels, decorative animations (with reduced-motion overrides) |
| `card.css` / `layout.css` / `menu.css` | Card surfaces, page grid, navigation chrome |
| `action.css` / `input.css` / `link.css` | Buttons, form controls, link styles |
| `title.css` / `markdown.css` / `code.css` | Heading scale, rendered-markdown prose, code surfaces |
| `admin-theme.css` / `moderation.css` / `pvz-editor.css` | Back-office and editor-specific skins (admin classes `adm-*` on semantic tokens) |
| `utils.css` | Small shared utilities |

New component styles should consume **semantic tokens** from `tokens.css`; adding raw hex values in component CSS is a review flag.

</details>

---

## WCAG 2.2 AA contrast

Both themes are held to **WCAG 2.2 AA**: 4.5:1 for text, 3:1 for large text, control boundaries, graphics and focus rings. The guarantees are encoded in the tokens and enforced by automated nets (commands and details: [Test execution](../qualite/execution-des-tests.md), section "Contraste").

**What the tokens guarantee**

- Every `--ink-*` reaches 4.5:1 on every theme-aware surface *and* on every accent/feedback tint composited over them (worst case `--danger-bg` on `--surface-sunk`); the contract is written above the ink block in `tokens.css`.
- Fixed inks (`--ink-on-wood`, `--ink-on-night`, `--ink-on-sky`, `--ink-on-sun`, …) cover the scenic chrome; the callout palette carries per-theme `--co-*-accent` inks, and `--ink-gold` is the "fusion gold" ink for text.
- `--border-control` gives form controls a 3:1 boundary (WCAG 1.4.11); `--border` / `--border-strong` stay decorative.
- **Disabled states** never fall below `--disabled-opacity` (0.7), which keeps every button variant at 3:1 in both themes.
- The admin read-only banner (`.adm-readonly-note`) paints its tint over an opaque surface, so its text keeps its ratio over the admin canvas gradient.

**Focus**

- One global ring in `base.css`: `:focus-visible { outline: 2px solid var(--focus-ring); outline-offset: 2px }`, deliberately **outside any `@layer`** so it always wins over layered component rules (a layered `outline` on `:focus*` is rejected by the audit).
- `--focus-ring` is 3:1 on theme-aware surfaces. A fixed scenic container re-points it: `--focus-ring-on-dark` (wood, night; gold) or `--focus-ring-on-light` (sky, lawn, cream and sun stickers; dark wood). A ring on the light `--glow-fusion` band uses `--focus-ring-on-light` in both themes.
- Never remove an outline without a replacement of equal contrast.

**Sticky panels** use `--sticky-top` (below the sticky header) so a focused element is never hidden behind it.

**How it is verified (regression net)**

| Layer | Tool | Covers |
|---|---|---|
| Static token + CSS audit | `npm run audit:contrast` ([`scripts/audit-token-contrast.mjs`](../../front-pvzf-modding/scripts/audit-token-contrast.mjs), helpers in `scripts/contrast/`) | Token matrix in both themes (inks on surfaces and tints, on-fill and scenic inks, callouts, control borders, focus rings); every CSS rule that paints text + background (states and dark overrides merged); every `:focus*` outline; layered focus outlines (refused); disabled opacity below the floor; tokens consumed but never declared. Exceptions need a justification in the script's `ALLOW` list |
| Browser, both themes | `e2e/contrast.spec.ts` + `e2e/contrast-probes.ts` | axe `color-contrast`; **pixel probes** for text over gradients/images (which axe leaves "incomplete") and for focus rings measured on rendered pixels (keyboard stops from the top of the page and from `main`, plus the open `app-select` panel for each appearance) |
| Browser, structure | `e2e/a11y.spec.ts` | axe-core audit on guaranteed pages |

---

## Iconography — the no-emoji rule

> [!WARNING]
> **Emoji are banned from the UI.** Not in templates, not in rendered text, not in toasts, not in i18n catalogs (`node scripts/check-i18n.mjs` rejects emoji in catalog values). This is a strict project rule, enforced in code review. Emoji render inconsistently across platforms, ignore the theme, and clash with the hand-painted art direction.

The sanctioned icon mechanisms:

### 1. Inline SVG with `currentColor`

Either the shared [`<app-icon>`](../../front-pvzf-modding/src/app/components/shared/icon/icon.component.ts) component or a local inline `<svg>` with `stroke="currentColor"` (e.g. the `app-select` chevron). Both inherit text color and therefore theme for free; decorative SVGs carry `aria-hidden="true"`.

`app-icon` holds a typed set (`IconName`: `eye`, `eye-off`, `bookmark`, `flag`, `image`, `link`, `globe`, `clock`). Each icon is a 24×24 `viewBox`, `fill="none"`, `stroke="currentColor"` fragment.

- Icons are rendered through a template `@switch`, **not** `[innerHTML]`: setting `innerHTML` on an `SVGSVGElement` throws `NotYetImplemented` during SSR, and direct rendering avoids the sanitizer entirely.
- Decorative by default (`aria-hidden="true"`). For a standalone meaningful icon, pass `[decorative]="false"` + a `label` (rendered as `role="img"` + `aria-label`); in practice prefer labelling the parent control.

### 2. `<app-pvzf-sprite>` — typed PvZ sprite registry

[`components/shared/pvzf-sprite/`](../../front-pvzf-modding/src/app/components/shared/pvzf-sprite/) renders the hand-painted PvZ artwork (`public/assets/pvzf/*.png`). It is a thin wrapper over `ResponsiveImageComponent` fed by the typed registry [`pvzf-sprites.ts`](../../front-pvzf-modding/src/app/components/shared/pvzf-sprite/pvzf-sprites.ts) (`PVZF_SPRITES`, currently 22 sprites):

```html
<app-pvzf-sprite name="mascotte-protips" [displaySize]="96" />
```

- `name` is a `PvzfSpriteName` — an unknown sprite is a **compile error**.
- Each entry declares the derivative widths that actually exist on disk plus the source PNG's intrinsic `width`/`height` (CLS prevention, see below).
- Inputs: `name` (required), `displaySize` (CSS px), `sizes` (explicit, wins over `displaySize`), `alt`. Empty `alt` (the default) marks the sprite decorative: `alt=""` + `aria-hidden="true"` on the host.
- `displaySize` derives both the `sizes` attribute and rendered `width`/`height` (intrinsic ratio preserved), so the browser downloads the smallest sufficient variant.
- Adding a sprite: drop the PNG in `public/assets/pvzf/`, run `npm run assets:images`, add the entry to the registry, then run `npm run check:sprites` (see below).

Sprites can also decorate `app-select` options (`SelectOption.sprite`).

### Tolerated glyphs

Neutral monochrome geometric glyphs (`▲ ▾ ✕ ← →`) are acceptable for micro-UI (sort arrows, close buttons) because they follow `currentColor`. Any *textual* icon label still goes through i18n.

---

## Responsive image strategy

All static imagery flows through [`ResponsiveImageComponent`](../../front-pvzf-modding/src/app/components/shared/responsive-image/responsive-image.ts), which emits a `<picture>` with AVIF → WebP → PNG fallback:

```mermaid
flowchart LR
    SRC["Source PNG/JPG<br/>public/assets/…"] --> GEN["npm run assets:images<br/>(generate-image-derivatives.mjs)"]
    GEN --> AVIF["AVIF q50<br/>96–768 px widths"]
    GEN --> WEBP["WebP q80<br/>96–768 px widths"]
    GEN --> MAN[".cache manifest<br/>(SHA-256, idempotent)"]
    AVIF & WEBP --> PIC["app-responsive-image<br/>&lt;picture&gt; + sizes"]
    MAN --> CHECK["npm run check:sprites<br/>(registry ↔ disk gate)"]
```

Rules that matter:

- **Derivatives are pre-generated and committed** — `npm run assets:images` ([`scripts/generate-image-derivatives.mjs`](../../front-pvzf-modding/scripts/generate-image-derivatives.mjs)) converts sources to WebP (q80) and AVIF (q50) at responsive widths (96–768 px), **never upscaling** (narrow sources only get 96/192/480), and purges orphaned derivatives. A SHA-256 manifest keeps the run idempotent.
- **CLS prevention by intrinsic dimensions** — every image renders explicit `width`/`height` so the layout reserves the aspect ratio before the bytes arrive. For sprites these come from the registry; nothing ships without them.
- **`npm run check:sprites`** ([`scripts/check-sprite-registry.mjs`](../../front-pvzf-modding/scripts/check-sprite-registry.mjs)) is the consistency gate: for each registry entry it verifies (1) the source PNG exists, (2) declared dimensions match the PNG header, (3) every declared width has both `.webp` and `.avif` derivatives, (4) declared widths match the manifest exactly — no missing, no phantom variants. It is a manual script (not wired into the CI workflows): run it after touching sprites.
- `loading="lazy"` is the default; above-the-fold images opt into `eager` + `fetchpriority="high"`.

Budgets and Lighthouse results: [Performance](../qualite/performance.md).

---

## Motion

### `appReveal` — scroll reveals (GSAP, lazy)

[`directives/reveal.directive.ts`](../../front-pvzf-modding/src/app/directives/reveal.directive.ts) (`[appReveal]`) provides scroll-triggered entrance animations (`up`, `down`, `left`, `right`, `fade`, `scale`, `stagger`) via an `IntersectionObserver` running outside Angular and a **lazily imported, shared GSAP instance** (`import('gsap')`; GSAP is not in the main bundle).

> [!NOTE]
> **Fail-open contract.** Content is authored visible; the directive only ever *hides* an element when it is certain it can reveal it again. SSR pass, missing `IntersectionObserver`, `prefers-reduced-motion`, a failed GSAP chunk load (offline, CSP, deploy mismatch) — every uncertain path leaves the content untouched or restores it without animation. A reveal animation must never be able to strand content at `opacity: 0`. Any new motion directive must follow the same rule.

Two more subtleties baked in: elements already in the viewport at init are **not** hidden (they were painted by SSR and hiding them causes a flash and makes interactive content appear deferred), and `stagger` only reveals the children it actually hid — children added later by async `@if`/`@for` stay visible.

Tokens: `--ease-out`, `--ease-bounce`, `--duration-fast/base/slow` (150/250/450 ms). Decorative CSS animations elsewhere (e.g. `pvz-primitives.css`, markdown) all carry `@media (prefers-reduced-motion: reduce)` overrides.

---

## `app-select` — the designed dropdown

[`components/shared/select/`](../../front-pvzf-modding/src/app/components/shared/select/) replaces **every native `<select>`** in the app (the open panel of a native select is not stylable and ignores the theme). It implements the WAI-ARIA APG *select-only combobox*: a `<button role="combobox">` trigger plus a `listbox` panel in a CDK overlay; the visual focus moves with `aria-activedescendant`, DOM focus stays on the trigger (or the filter field). Do not introduce a native `<select>` — use this component.

```html
<app-select
  appearance="compact"
  [options]="statusOptions"
  [(value)]="status"
  [ariaLabel]="'admin.filters.status' | translate" />
```

It is also usable with `formControlName` / `formControl` / `ngModel`: the component is a `ControlValueAccessor` and reflects the control's invalid / touched / required state visually and in ARIA.

**Inputs**

| Input | Type / default | Purpose |
|---|---|---|
| `options` | `SelectItem<T>[]` — options and/or groups | Content (see below) |
| `value` | `model<T \| null>` (two-way `[(value)]`) | Selected value, compared with `compareWith` |
| `placeholder` | `string` (default: i18n `shared.select.placeholder`) | Shown when no option matches the value |
| `appearance` | `'field'` (default) · `'wood'` · `'pill'` · `'compact'` · `'nav'` | Trigger skin, aligned with the neighbouring controls of each context (forms, wood chrome, filter pills, admin toolbars, header) |
| `searchable` | `false` | Filter field at the top of the panel (long lists, languages) |
| `disabled`, `invalid`, `required` | `false` | States (also driven by the form control) |
| `inputId` | `string` | Id of the trigger, target of a `<label for>` |
| `ariaLabel`, `ariaLabelledby`, `ariaDescribedby` | `string` | Accessible naming and description |
| `compareWith` | `(a, b) => boolean`, default `Object.is` | Option identity for object values |
| `panelAlign` | `'start'` (default) · `'end'` | Trigger edge the panel aligns to first |

**Output**: `selectionChange` emits the new value on **user** choices only (never from `writeValue` or programmatic changes).

**Options**: a `SelectOption<T>` has `value`, a literal `label` or an i18n `labelKey` (the key wins), optional `disabled`, `icon` (`IconName`), `sprite` (`PvzfSpriteName`, takes precedence over `icon`), `lang` (BCP-47 tag of the label, e.g. native language names) and `keywords` (extra search terms for the filter). A `SelectGroup<T>` (`label`/`labelKey` + `options`) renders a `role="group"`. Helpers in `select-options.ts`: `keyedOptions(values, keyPrefix)`, `literalOptions(values)`, `languageOptions(languages)` (native name as label, English name and code as keywords). Content projected with the `appSelectLeading` attribute is rendered before the value in the trigger.

**Keyboard** (same keys from the filter field, except `Home`/`End` which move the caret)

| Key | Closed | Open |
|---|---|---|
| `Enter`, `Space`, `ArrowDown`, `ArrowUp` | Open on the selected option | `ArrowDown/Up` move; `Enter` (or `Space` when not typing) selects; `Alt+ArrowUp` selects the active option |
| `Home` / `End` | Open on first / last enabled option | Jump to first / last enabled option |
| `PageDown` / `PageUp` | — | Move by 10 |
| Printable character | Opens, then type-ahead (or seeds the filter when `searchable`) | Type-ahead (500 ms buffer reset) or filter |
| `Escape` | — | Close and restore focus to the trigger |
| `Tab` | Native | Commits the active option, closes, and lets Tab leave |

Disabled options are skipped by every movement. A click on a `<label for>` bound to the trigger toggles the panel once (no close-then-reopen). The panel flips above the trigger near the bottom of the viewport, follows scroll and keeps the active option in view. Touch opens without focusing the filter so the virtual keyboard does not pop up.

**Theming and tests**: the panel lives in an overlay outside the host, so it relies exclusively on semantic tokens inherited from `html.dark`. It is covered by the pixel probes of the contrast suite for the `nav`, `pill` and `compact` appearances, by `e2e/select.spec.ts`, and by unit specs (model, component, zoneless).

---

## Content rendering components

Forum posts and lessons share one rendering pipeline so the editor preview is pixel-identical to the published page.

| Component | Path (under `components/shared/`) | Notes |
|---|---|---|
| `app-block-renderer` | `block-renderer/` | Renders an ordered `ContentBlock[]`; shared between the lesson reading page and the editor's live preview ("editor == reader output") |
| `app-code-block` | `code-block/` | Dark-wood charter style, language label, optional filename, copy button with i18n + `aria-live` feedback; highlighting delegated to `MarkdownService` (Prism) for parity with inline markdown code |
| `app-callout` | `callout/` | 11 charter variants (objectives, prereq, steps, tip, idea, note, example, warning, danger, lore, recap), each with a theme-aware `--co-*-accent/bg/border` token triplet from `tokens.css` |
| `app-video-embed` | `video-embed/` | YouTube (**youtube-nocookie.com**) and Vimeo only; the iframe URL is *constructed* from a whitelisted provider + validated id — `bypassSecurityTrustResourceUrl` is never applied to raw input, and unknown providers render a safe link instead of an iframe. The CSP `frame-src` mirrors this whitelist |
| `app-media-image` / `app-media-gallery` / `app-media-compare` | `media-*/` | Single image, gallery, and before/after compare slider blocks |

Markdown itself goes through `MarkdownService` ([`services/forum/markdown.service.ts`](../../front-pvzf-modding/src/app/services/forum/markdown.service.ts)): markdown-it → Prism highlighting → **DOMPurify** sanitization. User content never reaches the DOM unsanitized.

### Shared UI component inventory

Beyond content rendering, [`components/shared/`](../../front-pvzf-modding/src/app/components/shared/) is the reusable kit. Reach for these before building anything new:

| Component | Purpose |
|---|---|
| `select` | Designed dropdown replacing the native `<select>` (section above) |
| `page-head` | Page title block (display font, charter styling) |
| `avatar`, `author-link`, `role-badge`, `supporter-badge` | User identity chrome (only the MODDEUR role badge is public) |
| `pagination`, `empty-state`, `error-state`, `skeleton`, `prog-bar` | List/loading states — consistent across forum, tutorial and admin |
| `sun-picker`, `sun-rating` | Charter-styled rating input/display (suns instead of stars) |
| `checkbox`, `password-input`, `form-action`, `image-upload`, `markdown-editor` | Form controls |
| `icon`, `pvzf-sprite`, `responsive-image` | Iconography and images (sections above) |
| `fusion-sep` | Decorative "fusion" section separator |
| `translation-switcher` | Switch between language variants of a content item (translation groups) |
| `moderation-modal` | Staff masking/reporting dialogs |

Private drafts (forum topics, tutorial content) are flagged by a status badge (`cbadge cb-draft`, label via i18n); on a module page the author's drafts are listed apart from the learning path and always openable.

> [!TIP]
> If a screen needs an empty list message, a loading shimmer or an error retry block, use `empty-state` / `skeleton` / `error-state` rather than ad-hoc markup — the a11y and contrast suites already cover them in both themes.

---

## Accessibility practices

Accessibility is gated by automated suites (see [Testing](../qualite/tests.md)), not by good intentions:

- **`e2e/a11y.spec.ts`** — axe-core audit over the guaranteed page set.
- **`e2e/contrast.spec.ts`** — axe `color-contrast` plus pixel probes, on every guaranteed page, **in both themes** (see [WCAG 2.2 AA contrast](#wcag-22-aa-contrast)).
- **`e2e/responsive.spec.ts`** — 360 / 768 / 1280 / 1920 viewports.
- **`npm run audit:contrast`** — static token and CSS-rule audit, no browser needed.

Conventions to follow when building UI:

| Convention | Rule |
|---|---|
| Decorative imagery | `alt=""` + `aria-hidden="true"` (automatic with `app-icon` / `app-pvzf-sprite` defaults) |
| Meaningful icons | Label the parent control (`aria-label` on the button), not the icon |
| Async feedback | `aria-live` regions (e.g. the code-block "copied" confirmation) |
| Focus | Visible `:focus-visible` ring from tokens (`base.css`, outside any `@layer`); never remove outlines without replacement; scenic containers re-point `--focus-ring` |
| Disabled | Fade through `--disabled-opacity`, never below |
| Dropdowns | `app-select`, never a native `<select>` |
| Motion | Everything honors `prefers-reduced-motion` (theme transition, `appReveal`, CSS animations) |
| Language | `<html lang>` always matches the URL language (set by SSR and the language service) |
| Icon text / labels | Always through i18n keys — never hard-coded strings, never emoji |

---

[Documentation](../README.md) · Related: [Frontend Architecture](frontend.md) · [Testing](../qualite/tests.md) · [Test execution](../qualite/execution-des-tests.md) · [Conventions](../../CONTRIBUTING.md)
