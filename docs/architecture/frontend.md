[Documentation Hub](../README.md) › Frontend Architecture

# Frontend Architecture (Angular, SSR, Zoneless)

*For frontend developers working on the Angular app. Assumes Angular familiarity. ~20 min read.*

---

## At a glance

| Aspect | Choice |
|---|---|
| Framework | Angular **20.3**, 100% standalone components (zero NgModules) |
| Change detection | **Zoneless** (`provideZonelessChangeDetection()`), signal-first, `OnPush` everywhere |
| SSR | `@angular/ssr` + Express 5 ([`src/server.ts`](../../front-pvzf-modding/src/server.ts)), hybrid server/client rendering |
| Hydration | `provideClientHydration(withEventReplay())` |
| HTTP | `provideHttpClient(withFetch(), withInterceptors([authInterceptor]))` |
| State | Injectable **signal stores** (no NgRx) |
| Real-time | `@microsoft/signalr` 10, single shared hub connection |
| i18n | ngx-translate — HTTP loader in the browser, filesystem loader during SSR |
| Styling | Tailwind 4 + Material 3 SCSS theme + CSS custom-property tokens (see [Design System](design-system.md)) |

The application is bootstrapped from [`src/app/app.config.ts`](../../front-pvzf-modding/src/app/app.config.ts) (browser) merged with [`src/app/app.config.server.ts`](../../front-pvzf-modding/src/app/app.config.server.ts) (SSR overrides).

### Source layout

```
front-pvzf-modding/src/
├── server.ts                  # Express SSR server (CSP nonce, sitemap, robots, compression)
├── main.ts / main.server.ts   # Browser / server bootstrap entry points
├── custom-theme.scss          # Material 3 theme (mat.theme) + color-scheme handling
├── styles/                    # Token-based CSS layer (see Design System)
└── app/
    ├── app.config.ts          # Browser providers (zoneless, router, hydration, HTTP, i18n)
    ├── app.config.server.ts   # SSR providers (server rendering, filesystem i18n loader)
    ├── app.routes.ts          # Root route manifest (lang shell + lazy wrappers + SEO data)
    ├── app.routes.server.ts   # Per-route RenderMode (Server vs Client)
    ├── routes/                # Lazy route definitions per domain + seo() helper
    ├── components/            # Feature components (tutorial, forum, admin, auth, user, payment, misc, shared)
    ├── services/
    │   ├── core/              # Theme, LanguageService, FilterPrefsService (signal stores)
    │   ├── user/              # Messaging/notification stores + SignalR client
    │   ├── request/           # Domain HTTP services on AbstractRequestService
    │   ├── meta/              # MetaService, content SEO helpers, sitemap builders
    │   ├── forum/             # MarkdownService (markdown-it + Prism + DOMPurify)
    │   └── toaster/           # Toast service + container
    ├── core/                  # authInterceptor, API error helpers, TranslateServerLoader
    ├── guards/                # lang / auth / no-auth / role guards + factory
    ├── directives/            # appReveal (GSAP), password strength
    ├── models/                # TypeScript DTOs and i18n model
    └── testing/ (src/testing) # Shared spec providers and stubs
```

### Environments and build configurations

API base URLs and flags are compiled in from `src/environments/environment*.ts`, selected by build configuration: `development` (API on `http://localhost:5050`), `test`, `production`, and a dedicated `lighthouse` configuration used by `npm run test:lighthouse`. There are **no runtime frontend secrets** — everything the bundle needs is public by construction.

---

## Zoneless change detection

`app.config.ts` registers `provideZonelessChangeDetection()`. There is no Zone.js patching at runtime: change detection only runs when an **explicit reactive source** changes — a signal read by a template, an `async` pipe emission, or a template event binding.

What this implies for every component in the codebase:

| Rule | Why |
|---|---|
| **Signal-first state** — component state lives in `signal()` / `computed()`, never in plain mutated fields | A plain field mutated inside a `setTimeout`, `subscribe`, `Promise.then` or SignalR callback will **not** trigger a render. The UI silently goes stale. |
| **`ChangeDetectionStrategy.OnPush` on every component** | Zoneless + OnPush is the supported combination; default CD adds nothing without Zone.js. |
| **Async results land in signals** — `this.itemsState.set(res)` inside `subscribe`, never `this.items = res` | Same staleness problem as above. |
| **`@Input` setters that feed signals** when a classic input is needed (see [`block-renderer.ts`](../../front-pvzf-modding/src/app/components/shared/block-renderer/block-renderer.ts)), or `input()` signal inputs for new code | Keeps the template reactive without manual `markForCheck`. |
| Animations run via `NgZone.runOutsideAngular` only as a *cost* optimization (e.g. [`reveal.directive.ts`](../../front-pvzf-modding/src/app/directives/reveal.directive.ts)) — DOM mutated directly there never needs CD | GSAP touches inline styles, not component state. |

> [!WARNING]
> Mutating a plain field from an async callback is the canonical zoneless bug: unit tests with `TestBed.tick()` may still pass while the real UI never updates. Code review treats this as a blocker.

### Signal patterns

The repository-wide store/state pattern (see [`messaging-store.service.ts`](../../front-pvzf-modding/src/app/services/user/messaging-store.service.ts)):

```ts
// 1. Private writable state
private readonly conversationsState = signal<ConversationDto[]>([]);

// 2. Public read-only projection
public readonly conversations = this.conversationsState.asReadonly();

// 3. Derived state as computed()
public readonly activeUploads = computed<PendingImageUpload[]>(() => {
  const id = this.activeIdState();
  return id == null ? [] : this.pendingUploadsState().filter((u) => u.conversationId === id);
});
```

Side effects on signal changes go through `effect()`. The `Theme` service is the reference example — DOM and persistence side effects react to the signal, components never touch the DOM themselves:

```ts
// services/core/theme.ts (excerpt)
public readonly themeModeSignal = signal<ThemeMode>(this.resolveInitialTheme());
public readonly isDark = computed(() => this.themeModeSignal() === 'dark');

constructor() {
  effect(() => {
    if (!isPlatformBrowser(this.platformId)) return;
    const mode = this.themeModeSignal();
    // ... 450 ms `theme-transitioning` class unless prefers-reduced-motion ...
    root.classList.toggle('dark', mode === 'dark');
    root.setAttribute('data-theme', mode);
    this.document.defaultView?.localStorage?.setItem(STORAGE_KEY, mode);
  });
}
```

New components use `input()` / `input.required()` signal inputs (see [`responsive-image.ts`](../../front-pvzf-modding/src/app/components/shared/responsive-image/responsive-image.ts)) and derive everything else with `computed()`.

---

## SSR architecture

### The Express server (`src/server.ts`)

[`src/server.ts`](../../front-pvzf-modding/src/server.ts) is a full Express 5 application wrapping `AngularNodeAppEngine`, deployed as the `web-ssr` container behind the stack's nginx (itself behind the infra-vps Caddy edge). It also serves a `/healthz` endpoint for the container healthcheck. Responsibilities, in middleware order:

1. **`compression()`** — gzip for SSR HTML, statics, and the sitemap (the edge may compress too; this covers direct-Node measurement, e.g. local Lighthouse).
2. **`GET /sitemap.xml`** — dynamic sitemap: static entries are produced by traversing the route tree (`getSitemapEntries(routes, …)` from [`sitemap.service.ts`](../../front-pvzf-modding/src/app/services/meta/sitemap.service.ts)), content entries (published modules, lessons, topics, per language) are fetched from the backend `GET /api/seo/sitemap-inventory` with a **1 h in-process cache** and a 5 s timeout. If the backend is down, the sitemap degrades to static entries — never a 500.
3. **`GET /robots.txt`** and **`GET /site.webmanifest`** — generated, cached 1 h.
4. **Static files** from `dist/…/browser` with `maxAge: '1y'` (hashed filenames).
5. **Language redirect middleware** — any path whose first segment is not a supported language code (and is not a file) gets a **302** to `/{detectedLang}{path}`, where the language is negotiated from `Accept-Language` (q-values respected). The response carries `Vary: Accept-Language`.
6. **Angular handler** — renders the app; for HTML responses it:
   - sets **`X-Robots-Tag: noindex, nofollow`** on private paths (admin, messages, editors, auth flows — `PRIVATE_PATH_RE`),
   - normalizes `<html lang>` to the URL language (safety net for client-only routes that serve the static shell),
   - generates a **per-request CSP nonce** (`randomBytes(16)`), substitutes the `NG_CSP_NONCE` placeholder from `index.html` (Angular's `ngCspNonce`), and sets the `Content-Security-Policy` header.

### Per-request CSP

Angular hydration/event-replay injects inline scripts into the SSR output, which is incompatible with a bare `script-src 'self'`. The server therefore builds the policy per request:

```
default-src 'self'; script-src 'self' 'nonce-<random>'; object-src 'none';
frame-src https://www.youtube-nocookie.com https://player.vimeo.com;
frame-ancestors 'none'; connect-src 'self' wss: <api origin> <api ws origin>; …
```

`connect-src` explicitly includes the API origin (and its `ws://` form) because in development the API lives on a different port (`localhost:5050`); in staging/prod the API is same-origin and the entries collapse into `'self'`. No proxy layer adds a fallback CSP: this server is the single source.

### Runtime origins in the container build

The `docker` build configuration (`npm run build:docker`, `src/environments/environment.docker.ts`) bakes **no origin** into the bundle, so a single image serves staging and production. The public origin is resolved at runtime: `PVZF_SITE_URL` on the SSR server, the document origin in the browser. During SSR, API calls are redirected to the internal API (`PVZF_API_ORIGIN`) by [`ssr-api-origin.interceptor.ts`](../../front-pvzf-modding/src/app/core/interceptors/ssr-api-origin.interceptor.ts), and `HTTP_TRANSFER_CACHE_ORIGIN_MAP` keeps the transfer-cache keys on the public origin so the browser reuses the server-fetched responses. Every request carries `withCredentials` (auth interceptor), which Angular 22 excludes from the transfer cache by default: `app.config.ts` opts back in with `withHttpTransferCacheOptions({ includeRequestsWithCredentials: true })`. This is safe only because SSR never forwards the visitor's cookies (server-side responses are anonymous); remove it if SSR ever starts relaying the session. See [Configuration](../demarrage/configuration.md#frontend-configuration-front-pvzf-moddingsrcenvironments).

### Hybrid rendering: server vs client-only routes

[`app.routes.server.ts`](../../front-pvzf-modding/src/app/app.routes.server.ts) declares the per-route render mode:

- **`RenderMode.Client`** — private/session-dependent pages: post-form auth flows (`verify`, `reset`, `check-email`…), the whole profile area, `friend` / `notifications` / `messages`, all forum/tutorial **editors**, Stripe return pages, and `admin/**`. These have no SEO value (noindex) and depend on browser session state.
- **`RenderMode.Server`** — the `**` fallback: every public, indexable page including real content (modules, lessons, forum topics). Crawlers see fully rendered, per-language content with translated titles/meta/JSON-LD.
- **No prerender** — all public URLs are language-prefixed across 8 languages and content-driven; on-demand SSR covers everything.

```mermaid
flowchart TB
    REQ[Incoming request] --> EDGE["Caddy edge + nginx: TLS, /api routed to .NET"]
    EDGE --> EXP["Express (server.ts)"]
    EXP --> SM{"/sitemap.xml, /robots.txt,<br/>/site.webmanifest?"}
    SM -- yes --> GEN["Generated response (1 h cache)"]
    SM -- no --> ST{Static file?}
    ST -- yes --> CDN["dist/browser, maxAge 1y"]
    ST -- no --> LANG{"First segment is a<br/>supported language?"}
    LANG -- no --> R302["302 → /{detected-lang}/…<br/>Vary: Accept-Language"]
    LANG -- yes --> MODE{"Route render mode<br/>(app.routes.server.ts)"}
    MODE -- "Client (private)" --> SHELL["App shell only<br/>+ X-Robots-Tag: noindex"]
    MODE -- "Server (public)" --> SSR["Full Angular SSR render<br/>translated meta + JSON-LD"]
    SHELL --> NONCE
    SSR --> NONCE["Inject CSP nonce + <html lang><br/>set Content-Security-Policy"]
    NONCE --> RES[HTML response]
```

### Hydration and the interactivity marker

Hydration uses **event replay**: events fired on server-rendered DOM before the client app is ready are captured and replayed. Additionally, [`app.ts`](../../front-pvzf-modding/src/app/app.ts) sets a `data-app-hydrated` attribute on `<html>` after the **first** router navigation completes (`NavigationEnd` + `afterNextRender`). This exists for testability: with lazy routes, the first root render precedes the route chunk load, so an earlier marker would let E2E tests type into an inert SSR form whose values get wiped when the route component initializes. Playwright helpers wait on this attribute.

### Server-side i18n

`app.config.server.ts` overrides `TranslateLoader` with [`TranslateServerLoader`](../../front-pvzf-modding/src/app/core/i18n/translate-server.loader.ts): catalogs are read from disk during SSR (a relative HTTP loader cannot work in Node). Server-rendered titles, meta descriptions and JSON-LD are therefore fully translated.

---

## Routing

### Language-prefixed URL structure

Every application route lives under `/:lang/…` ([`app.routes.ts`](../../front-pvzf-modding/src/app/app.routes.ts)):

```
''      → redirectTo /{detected-lang}           (RedirectFunction)
:lang   → LangShellComponent                    (langGuard + langChildGuard)
**      → prefix unknown URLs with the detected language,
          or redirect to the localized root if the language was valid (true 404)
```

Two non-obvious invariants:

- **`paramsInheritanceStrategy: 'always'`** in `app.config.ts` is mandatory: without it, child routes with non-empty paths do not inherit `:lang`, `langChildGuard` sees `null`, and redirecting to "the same URL" loops forever.
- **`langGuard` is async**: it awaits `LanguageService.alignToUrl(lang)`, which loads the translation catalog *before* the route activates — so SEO titles resolved on `NavigationEnd` never run against an empty catalog (both on SSR and in the browser).

### Lazy feature routes

`app.routes.ts` is a thin manifest: one `loadChildren` wrapper per top-level URL prefix, pointing into [`src/app/routes/`](../../front-pvzf-modding/src/app/routes/) (`auth.routes.ts`, `user.routes.ts`, `forum.routes.ts`, `tutorial.routes.ts`, `payment.routes.ts`, `misc.routes.ts`) plus `components/admin/admin.routes.ts`. Each domain is one lazy chunk.

SEO metadata (translated title/description keys, canonical path, sitemap frequency/priority, indexability) is declared via the `seo()` helper from [`routes/seo.ts`](../../front-pvzf-modding/src/app/routes/seo.ts) **on the wrappers in `app.routes.ts`**, because `server.ts` walks this tree *statically* to build the sitemap; sub-paths carry their own data inside the domain files.

### Guards

| Guard | File | Behavior |
|---|---|---|
| `langGuard` / `langChildGuard` | [`guards/lang.guard.ts`](../../front-pvzf-modding/src/app/guards/lang.guard.ts) | Invalid language → redirect to detected language with path preserved; valid → align i18n, allow |
| `authGuard` / `noAuthGuard` | `guards/auth.guard.ts`, `guards/no-auth.guard.ts` | Session required / forbidden (login & register) |
| `isModdeurGuard` | `guards/is-moddeur.guard.ts` | Tutorial authoring (editors, import) |
| `isModeratorGuard` | `guards/is-moderator.guard.ts` | Entry to `/admin` (moderation area) |
| `isAdminGuard` | `guards/is-admin.guard.ts` | Admin-only sections inside `admin.routes.ts` |

All role guards are produced by [`role-guard.factory.ts`](../../front-pvzf-modding/src/app/guards/role-guard.factory.ts): synchronous fast path via `auth.isLogged()`, async fallback via `ensureSession()` (cookie-based session probe), and distinct redirects for "not logged in" vs "logged in but denied" — always language-prefixed.

Note the split between the route guard layer and the SSR layer for `/admin`: the route is guarded by `isModeratorGuard` (with admin-only sections re-guarded inside `admin.routes.ts`), *and* it is listed as `RenderMode.Client` in `app.routes.server.ts`, *and* `server.ts` adds `X-Robots-Tag: noindex` — defense in depth across all three layers.

### Language switching flow

A user picking a language in the switcher triggers `LanguageService.setLanguage(code)`:

1. The catalog for the new language is loaded (`translate.use`) and the choice is persisted (`lang` + `lang-explicit` keys) — an explicit choice survives browser-language changes.
2. The router **re-navigates to the same URL** with the first segment replaced (`/en/forum/x` → `/fr/forum/x`), preserving path, query params and fragment.
3. If logged in, the preferred language is synced to the account (it becomes the JWT `lang` claim used by backend content negotiation).

The *interface* language is deliberately decoupled from the **first-visit detected language** (`pvzf.lang.detected`, frozen once): the latter only seeds the default *content* language filter through `FilterPrefsService` and is never rewritten by UI switches.

---

## HTTP layer

### Base service

All domain HTTP services (organized under [`services/request/`](../../front-pvzf-modding/src/app/services/request/) by domain: `admin`, `forum`, `tutorial`, `user`, `search`, `payment`, `moderation`, `i18n`, `support`) extend [`AbstractRequestService`](../../front-pvzf-modding/src/app/services/request/abstract-request.service.ts):

- `baseUrl = environment.apiUrl + '/api'`; typed CRUD helpers (`httpGet`, `httpPost`, …) build URLs and normalize query params (`null`/`undefined` dropped).
- Every request is `withCredentials: true` — auth is cookie-based, no token handling in JS.
- `requestNoAuth` returns an empty observable during SSR (no session on the server).

### `authInterceptor`: 401 → refresh → replay

[`core/interceptors/auth-interceptor.ts`](../../front-pvzf-modding/src/app/core/interceptors/auth-interceptor.ts) centralizes session renewal:

```mermaid
sequenceDiagram
    participant C as Component / Store
    participant I as authInterceptor
    participant API as Backend

    C->>I: HTTP request
    I->>API: request (withCredentials)
    API-->>I: 401 (access cookie expired)
    alt URL is /auth/refresh|login|register
        I-->>C: propagate 401
    else refresh already in flight
        I->>I: queue on shared BehaviorSubject
        Note over I: waits for the single refresh outcome
    else first 401
        I->>API: POST /auth/refresh (rotating cookie)
        API-->>I: new cookie pair
        I->>I: broadcast success to queued requests
    end
    I->>API: replay original request
    API-->>C: 200
```

The refresh state (`isRefreshing` flag + `BehaviorSubject`) is **module-scoped**, so any number of concurrent 401s share exactly one refresh call; followers replay on success and propagate the original 401 on failure.

---

## State management: signal stores

No NgRx. State lives in root-provided injectable services exposing read-only signals:

| Store | File | Owns |
|---|---|---|
| `MessagingStoreService` | [`services/user/messaging-store.service.ts`](../../front-pvzf-modding/src/app/services/user/messaging-store.service.ts) | Conversation list (sorted by `updatedAt`), global unread count, active conversation (messages + pagination cursor), **optimistic image uploads** keyed by `tempId` with cancel/retry |
| `NotificationStoreService` | `services/user/notification-store.service.ts` | Notification list + badge counter, optimistic read/delete mutations |
| `Theme` | [`services/core/theme.ts`](../../front-pvzf-modding/src/app/services/core/theme.ts) | `light`/`dark` mode signal; effect applies `.dark` + `data-theme` to `<html>`, persists to `localStorage`, drives the 450 ms `theme-transitioning` cross-fade (skipped under `prefers-reduced-motion`) |
| `LanguageService` | [`services/core/language.ts`](../../front-pvzf-modding/src/app/services/core/language.ts) | Current UI language signal + supported-language list; URL alignment, explicit switching (re-navigation preserving path/query/fragment), account sync; separately freezes the **first-visit detected language** (`pvzf.lang.detected`) as the default for *content* filters |
| `FilterPrefsService` | [`services/core/filter-prefs.service.ts`](../../front-pvzf-modding/src/app/services/core/filter-prefs.service.ts) | Per-screen filter prefs under `pvzf.filters.<scope>`; shape-agnostic `get(defaults)` / `patch(delta)` API, tolerant JSON parsing, forward-compatible merge |

All stores are **SSR-safe**: `localStorage`/network access is gated behind `isPlatformBrowser`.

### SignalR integration

[`NotificationSignalRService`](../../front-pvzf-modding/src/app/services/user/notification-signalr.service.ts) owns the single hub connection to `${apiUrl}/api/hubs/notification` (cookie-authenticated, `withAutomaticReconnect`). It is a pure *feeder*: the SignalR service injects the stores, never the reverse (no dependency cycle).

```mermaid
flowchart LR
    HUB["SignalR NotificationHub<br/>(backend)"] -- notification_received --> SR[NotificationSignalRService]
    HUB -- message_received --> SR
    HUB -- presence_changed --> SR
    SR -- "pushIncoming()" --> NS[NotificationStoreService]
    SR -- "pushIncoming() / applyPresence()" --> MS[MessagingStoreService]
    SR -- "toast.info()" --> TO[ToastService]
    REST["REST services<br/>(services/request/*)"] -- "load() / pagination" --> NS
    REST --> MS
    NS -- "readonly signals" --> C1["Header badge,<br/>notifications page"]
    MS -- "readonly signals" --> C2["Messages page,<br/>messaging badge"]
    SR -. "onreconnected → store.load()" .-> NS
```

On connect *and* on every reconnection the stores re-`load()` from REST — events missed while offline cannot desynchronize the state. On logout `stopConnection()` resets both stores.

---

## SEO services

| Service | File | Role |
|---|---|---|
| `MetaService` | [`services/meta/meta.service.ts`](../../front-pvzf-modding/src/app/services/meta/meta.service.ts) | Low-level head management: title, description, canonical `<link>`, **managed hreflang alternates** (purge-and-rewrite via `data-managed-hreflang`), robots, full Open Graph block (`og:locale` + alternates), and identified JSON-LD scripts (`setJsonLd(id, data)` with `<` escaped against tag-closing injection) |
| `ContentSeoService` helpers | [`services/meta/content-seo.service.ts`](../../front-pvzf-modding/src/app/services/meta/content-seo.service.ts) | Content-level SEO: canonical URLs from the content's *own* language + slug, hreflang alternates built from the real translation-group variants (different slugs per language, `x-default` on the default-language variant), BCP-47 → `ll_CC` OG locale mapping |
| `sitemap.service` | [`services/meta/sitemap.service.ts`](../../front-pvzf-modding/src/app/services/meta/sitemap.service.ts) | Pure builders shared with `server.ts`: static route traversal, content-inventory entries, `sitemap.xml` / `robots.txt` / web manifest serialization |

Route-level metadata flows from the `seo()` route data; everything is rendered server-side (since the SEO feature, there is no post-render HTML injection — that would duplicate tags).

---

## Testing setup

### Unit tests (Karma + Jasmine)

- Run via `npm run test:ci` (headless Chrome + coverage) or the root runner `.\test.ps1`.
- **Zoneless caveat**: the app itself runs without Zone.js, but the Karma `test` target in `angular.json` must keep `"polyfills": ["zone.js", "zone.js/testing"]` — `TestBed` tooling still expects them; specs scaffolded without these polyfills fail at bootstrap.
- [`src/testing/test-setup.ts`](../../front-pvzf-modding/src/testing/test-setup.ts) provides shared spec providers: a `FakeTranslateLoader` (empty catalog, i18n keys rendered verbatim, no HTTP), an `ActivatedRoute` stub, `provideHttpClientTesting`, and `provideRouter`. Specs needing HTTP must register `provideHttpClient()` — many components inject services that reach `HttpClient` transitively.
- Frontend coverage feeds the aggregated back+front report (`coverage-summary.ps1` at the repo root); CI enforces a **fail-closed 85% gate**.

Spec-level zoneless discipline mirrors the app: assert through signals and rendered DOM after `await fixture.whenStable()` / `detectChanges()`, not through internal mutable fields.

### E2E and quality suites (Playwright)

Located in [`front-pvzf-modding/e2e/`](../../front-pvzf-modding/e2e/):

| Spec | Purpose |
|---|---|
| `smoke.spec.ts` | Public pages render, navigation works |
| `journeys.spec.ts` | Authenticated user journeys (uses the dev-seeded E2E account) |
| `a11y.spec.ts` | axe-core audit on guaranteed pages |
| `contrast.spec.ts` | axe `color-contrast` rule on every guaranteed page, **both themes**, zero violations tolerated |
| `responsive.spec.ts` | 360 / 768 / 1280 / 1920 viewport checks |

Helpers (`helpers.ts`) force the theme before first paint, emulate `reducedMotion: reduce` (keeps `appReveal` content rendered and scannable), and wait for the `data-app-hydrated` marker before interacting. All suites are orchestrated by the root `test.ps1` / `test-e2e.ps1` runners; Lighthouse CI runs against the dedicated `lighthouse` build configuration.

> [!TIP]
> When debugging "element not interactive" flakes in E2E, check the hydration marker first: before `data-app-hydrated` appears, events on server-rendered HTML are replayed later or lost (zoneless + lazy routes).

---

[Documentation Hub](../README.md) · Related: [Design System](design-system.md) · [Testing](../qualite/tests.md) · [i18n](../domaines/i18n.md)
