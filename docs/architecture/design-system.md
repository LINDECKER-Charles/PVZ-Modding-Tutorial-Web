[Documentation Hub](../README.md) › Design System

# Design System & UI Conventions

*For designers and frontend developers. No deep Angular knowledge required for the design sections. ~12 min read.*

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
| Material 3 | [`src/custom-theme.scss`](../../front-pvzf-modding/src/custom-theme.scss) | `mat.theme()` (M3 system variables) + `color-scheme: light` on `body`, overridden by `html.dark body { color-scheme: dark; }` so native controls (`<select>` panels, scrollbars) do not flash white in dark mode |
| Utilities | Tailwind 4.1 | Utility classes compose with the tokens; theme decisions stay in tokens, not in utilities |

### Theme transition (450 ms)

Switching theme adds a `theme-transitioning` class on `<html>` for ~450 ms (managed by the `Theme` service). [`src/styles/base.css`](../../front-pvzf-modding/src/styles/base.css) then transitions **only** `background-color`, `background-image`, `color`, `border-color`, `box-shadow`, `fill` and `stroke` (0.35 s) — `transform`/`opacity` animations elsewhere (GSAP, hover lifts) keep their own timing. Users with `prefers-reduced-motion: reduce` get an instant switch: the class is never added.

### Key surface tokens

| Token | Light | Dark | Use for |
|---|---|---|---|
| `--surface-0` | parchment | night bottom | Page background |
| `--surface-card` | cream ("almanac sheet") | `#2f3560` night panel | Cards, panels |
| `--surface-sunk` | deep parchment | `#21264a` recessed fill | Inset rows, neutral alerts |
| `--surface-inverse` | dark wood | cream | Primary buttons, scenic chrome |
| `--ink` / `--ink-muted` / `--ink-subtle` | warm browns | warm creams (AA-checked on `--surface-card`) | Text hierarchy |
| `--accent` | `--leaf-deep` (green = links/content) | `--sun` (gold leads on dark) | Links, active states |

Typography: `--font-display` (Luckiest Guy) for hero titles, `--font-head` (Fredoka) for headings, `--font-body` (Nunito) for prose, `--font-mono` (JetBrains Mono) for code, `--font-note` (Caveat) for handwritten annotations. Spacing rides a 4 px scale (`--space-1` … `--space-9`); corners are deliberately chunky (`--radius-xs` 8 px → `--radius-xl` 28 px); elevation uses "sticker" shadows (hard offset on `--outline` + soft drop).

<details>
<summary>The styles layer — what lives where (<code>src/styles/</code>)</summary>

| File | Scope |
|---|---|
| `tokens.css` | All design tokens: PvZ primitives, semantic aliases, `.dark` overrides, callout palette |
| `base.css` | Resets, `:focus-visible` outline, `::selection`, the `theme-transitioning` cross-fade |
| `pvz-primitives.css` | Charter building blocks: sticker buttons, wood panels, decorative animations (with reduced-motion overrides) |
| `card.css` / `layout.css` / `menu.css` | Card surfaces, page grid, navigation chrome |
| `action.css` / `input.css` / `link.css` | Buttons, form controls, link styles |
| `title.css` / `markdown.css` / `code.css` | Heading scale, rendered-markdown prose, code surfaces |
| `admin-theme.css` / `moderation.css` / `pvz-editor.css` | Back-office and editor-specific skins |
| `utils.css` | Small shared utilities |

New component styles should consume **semantic tokens** from `tokens.css`; adding raw hex values in component CSS is a review flag.

</details>

---

## Iconography — the no-emoji rule

> [!WARNING]
> **Emoji are banned from the UI.** Not in templates, not in rendered text, not in toasts. This is a strict project rule, enforced in code review. Emoji render inconsistently across platforms, ignore the theme, and clash with the hand-painted art direction.

The two sanctioned icon mechanisms:

### 1. `<app-icon>` — inline SVG, `currentColor`

[`components/shared/icon/icon.component.ts`](../../front-pvzf-modding/src/app/components/shared/icon/icon.component.ts) holds a typed set (`IconName`: `eye`, `eye-off`, `bookmark`, `flag`, `image`, `link`, `globe`, `clock`, …). Each icon is a 24×24 `viewBox`, `fill="none"`, `stroke="currentColor"` fragment — it inherits text color and therefore themes for free.

Implementation notes:
- Icons are rendered through a template `@switch`, **not** `[innerHTML]`: setting `innerHTML` on an `SVGSVGElement` throws `NotYetImplemented` during SSR, and direct rendering avoids the sanitizer entirely.
- Decorative by default (`aria-hidden="true"`). For a standalone meaningful icon, pass `[decorative]="false"` + a `label` (rendered as `role="img"` + `aria-label`); in practice prefer labelling the parent control.

### 2. `<app-pvzf-sprite>` — typed PvZ sprite registry

[`components/shared/pvzf-sprite/`](../../front-pvzf-modding/src/app/components/shared/pvzf-sprite/) renders the hand-painted PvZ artwork (`public/assets/pvzf/*.png`). It is a thin wrapper over `ResponsiveImageComponent` fed by the typed registry [`pvzf-sprites.ts`](../../front-pvzf-modding/src/app/components/shared/pvzf-sprite/pvzf-sprites.ts):

```ts
<app-pvzf-sprite name="mascotte-protips" [displaySize]="96" />
```

- `name` is a `PvzfSpriteName` — unknown sprites are a **compile error**.
- Each entry declares the derivative widths that actually exist on disk plus the source PNG's intrinsic `width`/`height` (CLS prevention, see below).
- Empty `alt` (the default) marks the sprite decorative: `alt=""` + `aria-hidden="true"` on the host.
- `displaySize` derives both the `sizes` attribute and rendered `width`/`height` (intrinsic ratio preserved), so the browser downloads the smallest sufficient variant.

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
- **`npm run check:sprites`** ([`scripts/check-sprite-registry.mjs`](../../front-pvzf-modding/scripts/check-sprite-registry.mjs)) is the consistency gate: for each registry entry it verifies (1) the source PNG exists, (2) declared dimensions match the PNG header, (3) every declared width has both `.webp` and `.avif` derivatives, (4) declared widths match the manifest exactly — no missing, no phantom variants.
- `loading="lazy"` is the default; above-the-fold images opt into `eager` + `fetchpriority="high"`.

---

## Motion

### `appReveal` — scroll reveals (GSAP, lazy)

[`directives/reveal.directive.ts`](../../front-pvzf-modding/src/app/directives/reveal.directive.ts) provides scroll-triggered entrance animations (`up`, `down`, `left`, `right`, `fade`, `scale`, `stagger`) via an `IntersectionObserver` running outside Angular and a **lazily imported, shared GSAP instance** (GSAP is not in the main bundle).

> [!NOTE]
> **Fail-open contract.** Content is authored visible; the directive only ever *hides* an element when it is certain it can reveal it again. SSR pass, missing `IntersectionObserver`, `prefers-reduced-motion`, a failed GSAP chunk load (offline, CSP, deploy mismatch) — every uncertain path leaves the content untouched or restores it without animation. A reveal animation must never be able to strand content at `opacity: 0`.

Two more subtleties baked in: elements already in the viewport at init are **not** hidden (they were painted by SSR and hiding them causes a flash and makes interactive content appear deferred), and `stagger` only reveals the children it actually hid — children added later by async `@if`/`@for` stay visible.

Tokens: `--ease-out`, `--ease-bounce`, `--duration-fast/base/slow` (150/250/450 ms). Decorative CSS animations elsewhere (e.g. `pvz-primitives.css`, markdown) all carry `@media (prefers-reduced-motion: reduce)` overrides.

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
| `page-head` | Page title block (display font, charter styling) |
| `avatar`, `author-link`, `role-badge`, `supporter-badge` | User identity chrome (only the MODDEUR role badge is public) |
| `pagination`, `empty-state`, `error-state`, `skeleton`, `prog-bar` | List/loading states — consistent across forum, tutorial and admin |
| `sun-picker`, `sun-rating` | Charter-styled rating input/display (suns instead of stars) |
| `checkbox`, `password-input`, `form-action`, `image-upload`, `markdown-editor` | Form controls |
| `fusion-sep` | Decorative "fusion" section separator |
| `translation-switcher` | Switch between language variants of a content item (translation groups) |
| `moderation-modal` | Staff masking/reporting dialogs |

> [!TIP]
> If a screen needs an empty list message, a loading shimmer or an error retry block, use `empty-state` / `skeleton` / `error-state` rather than ad-hoc markup — the a11y and contrast suites already cover them in both themes.

---

## Accessibility practices

Accessibility is gated by automated suites (see [Testing](../qualite/tests.md)), not by good intentions:

- **`e2e/a11y.spec.ts`** — axe-core audit over the guaranteed page set.
- **`e2e/contrast.spec.ts`** — axe `color-contrast` only, on every guaranteed page, **in both themes**, zero violations tolerated. Dark-theme ink tokens are documented with their measured ratios in `tokens.css` (e.g. `--ink-subtle` at 4.9:1 on `--surface-card`).
- **`e2e/responsive.spec.ts`** — 360 / 768 / 1280 / 1920 viewports.
- There is also a standalone token audit: `npm run audit:contrast` ([`scripts/audit-token-contrast.mjs`](../../front-pvzf-modding/scripts/audit-token-contrast.mjs)).

Conventions to follow when building UI:

| Convention | Rule |
|---|---|
| Decorative imagery | `alt=""` + `aria-hidden="true"` (automatic with `app-icon` / `app-pvzf-sprite` defaults) |
| Meaningful icons | Label the parent control (`aria-label` on the button), not the icon |
| Async feedback | `aria-live` regions (e.g. the code-block "copied" confirmation) |
| Focus | Visible `:focus-visible` outline driven by tokens (`base.css`); never remove outlines without replacement |
| Motion | Everything honors `prefers-reduced-motion` (theme transition, `appReveal`, CSS animations) |
| Language | `<html lang>` always matches the URL language (set by SSR and the language service) |
| Icon text / labels | Always through i18n keys — never hard-coded strings, never emoji |

---

[Documentation Hub](../README.md) · Related: [Frontend Architecture](frontend.md) · [Testing](../qualite/tests.md) · [Conventions](../../CONTRIBUTING.md)
