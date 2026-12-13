[Documentation](../README.md) › Frontend Architecture

# Frontend Architecture (Angular, SSR, Zoneless)

*For frontend developers working on the Angular app. Assumes Angular familiarity. ~20 min read.*

---

## At a glance

| Aspect | Choice |
|---|---|
| Framework | Angular **22** (`^22.3`), TypeScript 6, 100% standalone components (zero NgModules) |
| Change detection | **Zoneless** (`provideZonelessChangeDetection()`), signal-first, `OnPush` everywhere |
| SSR | `@angular/ssr` + Express 5 ([`src/server.ts`](../../front-pvzf-modding/src/server.ts)), hybrid server/client rendering |
| Hydration | `provideClientHydration(withEventReplay(), withNoIncrementalHydration(), withHttpTransferCacheOptions({ includeRequestsWithCredentials: true }))` |
| HTTP | `provideHttpClient(withFetch(), withInterceptors([authInterceptor, ssrApiOriginInterceptor]))` |
| State | Injectable **signal stores** (no NgRx) |
| Real-time | `@microsoft/signalr` 10, single shared hub connection |
| i18n | ngx-translate 17 — HTTP loader in the browser, filesystem loader during SSR (see [i18n](../domaines/i18n.md)) |
| Styling | Tailwind 4 + Material 3 SCSS theme + CSS custom-property tokens (see [Design System](design-system.md)); Angular CDK overlay for the `app-select` panel |
| Content | markdown-it + Prism + DOMPurify, GSAP (lazy) for reveals |

The application is bootstrapped from [`src/app/app.config.ts`](../../front-pvzf-modding/src/app/app.config.ts) (browser) merged with [`src/app/app.config.server.ts`](../../front-pvzf-modding/src/app/app.config.server.ts) (SSR overrides).

### Source layout

```
front-pvzf-modding/src/
├── server.ts                  # Express SSR server (CSP nonce, sitemaps, robots, SEO redirects, HTTP status)
├── main.ts / main.server.ts   # Browser / server bootstrap entry points
├── custom-theme.scss          # Material 3 theme (mat.theme) + color-scheme handling
├── styles/                    # Token-based CSS layer (see Design System)
├── environments/              # environment{,.test,.prod,.lighthouse,.docker}.ts
└── app/
    ├── app.config.ts          # Browser providers (zoneless, router, hydration, HTTP, i18n)
    ├── app.config.server.ts   # SSR providers (server rendering, filesystem i18n loader, internal API origin)
    ├── app.routes.ts          # Root route manifest (lang shell + lazy wrappers + SEO data)
    ├── app.routes.server.ts   # Per-route RenderMode (Server vs Client)
    ├── site.config.ts         # siteConfig, NOINDEX_ROBOTS, resolveSeoIndexable() (PVZF_SEO_INDEXABLE)
    ├── routes/                # Lazy route definitions per domain + seo() helper
    ├── components/            # Feature components (tutorial, forum, admin, auth, user, payment, search, misc, shared)
    ├── services/
    │   ├── core/              # Theme, LanguageService, FilterPrefsService (signal stores)
    │   ├── user/              # Messaging/notification stores + SignalR client
    │   ├── request/           # Domain HTTP services on AbstractRequestService
    │   ├── meta/              # MetaService, content SEO helpers, sitemap builders, seo-http, ResponseStatusService
    │   ├── forum/             # MarkdownService (markdown-it + Prism + DOMPurify)
    │   ├── forms/ utils/      # Form state, display/media/format helpers
    │   └── toaster/           # Toast service + container
    ├── core/                  # interceptors (auth, ssr-api-origin), API error helpers, TranslateServerLoader
    ├── guards/                # lang / auth / no-auth / role guards (moddeur, moderator, admin, super-admin) + factory
    ├── directives/            # appReveal (GSAP), password strength
    ├── pipe/ pipes/           # truncate, loc-link, notification-text, categoryLabel (translated forum categories)
    └── models/                # TypeScript DTOs and i18n model
(src/testing/)                 # Shared spec providers and stubs (outside app/)
```

### Environments and build configurations

API base URLs and flags are compiled in from `src/environments/environment*.ts`, selected by build configuration: `development` (API on `http://localhost:5050`), `test`, `production`, `lighthouse` (used by `npm run test:lighthouse`) and `docker` (`npm run build:docker`, public origin resolved at runtime — see [Runtime origins](#runtime-origins-in-the-container-build)). There are **no runtime frontend secrets** — everything the bundle needs is public by construction. The server-side variables read by `server.ts` (`PVZF_SITE_URL`, `PVZF_API_ORIGIN`, `PVZF_SEO_INDEXABLE`, `NG_ALLOWED_HOSTS`, `PORT`) are documented in [Environment variables](../demarrage/variables-environnement.md); build-time files in [Configuration](../demarrage/configuration.md#frontend-configuration-front-pvzf-moddingsrcenvironments).

---

## Zoneless change detection

`app.config.ts` registers `provideZonelessChangeDetection()`. There is no Zone.js patching at runtime: change detection only runs when an **explicit reactive source** changes — a signal read by a template, an `async` pipe emission, or a template event binding.

What this implies for every component in the codebase:

| Rule | Why |
|---|---|
| **Signal-first state** — component state lives in `signal()` / `computed()`, never in plain mutated fields | A plain field mutated inside a `setTimeout`, `subscribe`, `Promise.then` or SignalR callback will **not** trigger a render. The UI silently goes stale. |
| **`ChangeDetectionStrategy.OnPush` on every component** | Zoneless + OnPush is the supported combination; default CD adds nothing without Zone.js. |
| **Async results land in signals** — `this.itemsState.set(res)` inside `subscribe`, never `this.items = res` | Same staleness problem as above. |
| **`@Input` setters that feed signals** when a classic input is needed (see [`block-renderer.ts`](../../front-pvzf-modding/src/app/components/shared/block-renderer/block-renderer.ts)), or `input()` / `model()` signal inputs for new code | Keeps the template reactive without manual `markForCheck`. |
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

New components use `input()` / `input.required()` / `model()` signal inputs (see [`responsive-image.ts`](../../front-pvzf-modding/src/app/components/shared/responsive-image/responsive-image.ts) and [`select.component.ts`](../../front-pvzf-modding/src/app/components/shared/select/select.component.ts)) and derive everything else with `computed()`.

---

## SSR architecture

### The Express server (`src/server.ts`)

[`src/server.ts`](../../front-pvzf-modding/src/server.ts) is a full Express 5 application wrapping `AngularNodeAppEngine`, deployed as the `web-ssr` container behind the stack's nginx (itself behind the infra-vps Caddy edge). Responsibilities, in middleware order:

1. **`compression()`** — gzip for SSR HTML, statics, and the sitemaps (the edge may compress too; this covers direct-Node measurement, e.g. local Lighthouse).
2. **Non-indexable environments** — when `resolveSeoIndexable()` is false (anything but production, see below), every response carries `X-Robots-Tag: noindex, nofollow`.
3. **`GET /healthz`** — container liveness probe (`ok`, `no-store`), declared before the language redirect and independent of the API.
4. **Sitemaps** — `GET /sitemap.xml` (a sitemap *index*) and `GET /sitemaps/:file` (one file per language, `<lang>-<n>.xml`, split under protocol limits). Static entries come from traversing the route tree (`getSitemapEntries(routes, …)`), content entries (published modules, lessons, topics) from the backend `GET /api/seo/sitemap-inventory` (5 s timeout, **1 h in-process cache**, last known set served if the API fails). With no cached set and the API down the answer is a **503 + `Retry-After`**, not a truncated sitemap. Builders live in [`sitemap.service.ts`](../../front-pvzf-modding/src/app/services/meta/sitemap.service.ts).
5. **`GET /robots.txt`** and **`GET /site.webmanifest`** — generated, `Cache-Control: public, max-age=3600`. `robots.txt` is `Disallow: /` unless the site is indexable.
6. **Static files** from `dist/…/browser` with `maxAge: '1y'` (hashed filenames).
7. **SEO redirects (single hop)** — localized path not in canonical form (`/EN/forum`, `/zh/forum`, trailing or doubled slash) gets a **301** to its canonical form; a missing file (extension, no language prefix) gets a direct **404**; any path without a language gets a **302** to `/{detectedLang}{path}` negotiated from `Accept-Language` (q-values respected) with `Vary: Accept-Language`. Query strings are preserved.
8. **Angular handler** — renders the app; for HTML responses it:
   - forwards the **HTTP status chosen during rendering** (404 / 503, see [Real HTTP statuses](#real-http-statuses)),
   - stamps `<html lang dir data-seo-indexable>` from the URL language (safety net for client-only shells, which carry the static `lang` of `index.html`),
   - sets **`X-Robots-Tag`** from [`seo-http.ts`](../../front-pvzf-modding/src/app/services/meta/seo-http.ts) (`robotsHeaderFor`): `noindex, nofollow` outside production and for every **client-rendered shell** (no `ng-server-context` marker), otherwise a mirror of the route's `<meta name="robots">` when it says `noindex` (private pages, 404), otherwise no header,
   - generates a **per-request CSP nonce** (`randomBytes(16)`), substitutes the `NG_CSP_NONCE` placeholder from `index.html` (Angular's `ngCspNonce`), and sets the `Content-Security-Policy` header.

For indexability, hreflang, JSON-LD, sharing images, pagination crawlability and sitemap content rules, see [SEO](../domaines/seo.md).

### Per-request CSP

Angular hydration/event-replay injects inline scripts into the SSR output, which is incompatible with a bare `script-src 'self'`. The server therefore builds the policy per request (`buildContentSecurityPolicy`):

```
default-src 'self'; base-uri 'self'; object-src 'none';
script-src 'self' 'nonce-<random>'; style-src 'self' 'unsafe-inline';
img-src 'self' https: data: blob: <api origin>; font-src 'self';
connect-src 'self' wss: <api origin> <api ws origin>;
frame-src https://www.youtube-nocookie.com https://player.vimeo.com;
frame-ancestors 'none'; form-action 'self'; upgrade-insecure-requests
```

`connect-src` includes the API origin (and its `ws://` form) because in development the API lives on a different port (`localhost:5050`); in staging/prod the API is same-origin and the entries collapse into `'self'`. This server is the single source of the CSP: it is set on every HTML response, shell included.

### Runtime origins in the container build

The `docker` build configuration (`npm run build:docker`, `src/environments/environment.docker.ts`) bakes **no origin** into the bundle, so a single image serves staging and production. The public origin is resolved at runtime: `PVZF_SITE_URL` on the SSR server (the server refuses to start without it), the document origin in the browser. During SSR, API calls are redirected to the internal API (`PVZF_API_ORIGIN`) by [`ssr-api-origin.interceptor.ts`](../../front-pvzf-modding/src/app/core/interceptors/ssr-api-origin.interceptor.ts), and `HTTP_TRANSFER_CACHE_ORIGIN_MAP` (set in `app.config.server.ts`) keeps the transfer-cache keys on the public origin so the browser reuses the server-fetched responses and the internal host never leaks into the HTML. The sitemap inventory fetch also uses `PVZF_API_ORIGIN` when set.

Every request carries `withCredentials` (auth interceptor), which Angular 22 excludes from the transfer cache by default: `app.config.ts` opts back in with `withHttpTransferCacheOptions({ includeRequestsWithCredentials: true })`. This is safe only because SSR never forwards the visitor's cookies (server-side responses are anonymous); remove it if SSR ever starts relaying the session. Consequence: a GET served from that cache inside the hydration window is the **anonymous** SSR response; reader-specific data (vote, favourite, reactions, draft visibility) is revalidated once the session is known, with a `fresh` request that bypasses the cache (`reloadOnViewerChange` / `ViewerReload` in `services/request/viewer-reload.ts`, window tracked by `SsrTransferWindow`).

### Host allow-list (Angular 22 anti-SSRF)

Angular 22 answers **400** to any request whose `Host` / `X-Forwarded-Host` is not allowed. `server.ts` passes `allowedHosts` explicitly: the hostname of `environment.siteUrl` (`PVZF_SITE_URL` for the docker image), `localhost`, `127.0.0.1`, plus every entry of **`NG_ALLOWED_HOSTS`** (comma/space separated, for domain aliases). Because passing the option disables Angular's native reading of that variable, the server merges it itself. `trustProxyHeaders` is limited to `x-forwarded-host` and `x-forwarded-proto`, which nginx/Caddy rewrite; other `X-Forwarded-*` headers are ignored.

### Hybrid rendering: server vs client-only routes

[`app.routes.server.ts`](../../front-pvzf-modding/src/app/app.routes.server.ts) declares the per-route render mode as an explicit list (`clientOnlyPaths`) plus a fallback:

- **`RenderMode.Client`** — private/session-dependent pages, all under `:lang/`: `check-email`, `verify`, `send-reset-password`, `reset`; the profile area (`profil`, its sub-pages and the public profile `profil/:slug`); `friend`, `notifications`, `messages`, `messages/:conversationId`; all editors and imports (`forum/new`, `forum/:slug/edit`, `tutorial/import`, `tutorial/module/new`, `tutorial/module/:slug/edit`, `tutorial/module/:moduleId/lecon/new`, `tutorial/lecon/:slug/edit`); Stripe return pages and history (`donation/success`, `donation/cancel`, `donation/history`); and `admin` + `admin/**`. These depend on browser session state and are noindex.
- **`RenderMode.Server`** — the `**` fallback: every other page — public content (modules, lessons, forum topics) but also `login`, `register`, `search`, `donation` and the 404 page. Whether a server-rendered page is *indexed* is decided by its route data (`seo(..., { indexable: false })` → `<meta name="robots">` and `X-Robots-Tag`), not by the render mode.
- **No prerender** — all public URLs are language-prefixed across 8 languages and content-driven; on-demand SSR covers everything.

```mermaid
flowchart TB
    REQ[Incoming request] --> EDGE["Caddy edge + nginx: TLS, /api routed to .NET"]
    EDGE --> EXP["Express (server.ts)"]
    EXP --> SM{"/healthz, /sitemap.xml, /sitemaps/*,<br/>/robots.txt, /site.webmanifest?"}
    SM -- yes --> GEN["Generated response<br/>(sitemaps: 1 h cache, 503 if no data)"]
    SM -- no --> ST{Static file?}
    ST -- yes --> CDN["dist/browser, maxAge 1y"]
    ST -- no --> LANG{"First segment is a<br/>supported language?"}
    LANG -- no --> R302["Missing file: 404<br/>Otherwise 302 to /{detected-lang}/...<br/>Vary: Accept-Language"]
    LANG -- yes --> CANON{"Canonical path?"}
    CANON -- no --> R301["301 to canonical form"]
    CANON -- yes --> MODE{"Route render mode<br/>(app.routes.server.ts)"}
    MODE -- "Client (private)" --> SHELL["App shell only<br/>X-Robots-Tag: noindex"]
    MODE -- "Server (default)" --> SSR["Full Angular SSR render<br/>translated meta + JSON-LD<br/>status 200 / 404 / 503"]
    SHELL --> NONCE
    SSR --> NONCE["Stamp html lang/dir, inject CSP nonce,<br/>set Content-Security-Policy + X-Robots-Tag"]
    NONCE --> RES[HTML response]
```

### Real HTTP statuses

[`ResponseStatusService`](../../front-pvzf-modding/src/app/services/meta/response-status.service.ts) writes into Angular's `RESPONSE_INIT` (a no-op in the browser). Angular SSR builds the response after the app is stable, HTTP calls included, so a status set after an async load is emitted by `server.ts` unchanged:

| Call | Status | Used by |
|---|---|---|
| `notFound()` | **404** | `NotFoundComponent` (the localized `**` route under `:lang`), unknown forum/tutorial content (`content-seo.service.ts`), out-of-range forum list page (`?page=N` with no topic, also set `noindex`) |
| `unavailable()` | **503** | Mandatory data unavailable (API down) on the forum list, the curriculum and content pages — crawlers retry instead of indexing an empty page |

An unknown path under a valid language is therefore a rendered, translated 404 page — never a redirect to the home page (no soft 404).

### Hydration and the interactivity marker

Hydration uses **event replay** (no incremental hydration): events fired on server-rendered DOM before the client app is ready are captured and replayed. Additionally, [`app.ts`](../../front-pvzf-modding/src/app/app.ts) sets a `data-app-hydrated` attribute on `<html>` after the **first** router navigation ends (`NavigationEnd`, `NavigationSkipped` or `NavigationError`, then `afterNextRender`). This exists for testability: with lazy routes, the first root render precedes the route chunk load, so an earlier marker would let E2E tests type into an inert SSR form whose values get wiped when the route component initializes. Playwright helpers wait on this attribute.

### Server-side i18n

`app.config.server.ts` overrides `TranslateLoader` with [`TranslateServerLoader`](../../front-pvzf-modding/src/app/core/i18n/translate-server.loader.ts): catalogs are read from disk during SSR (a relative HTTP loader cannot work in Node). Server-rendered titles, meta descriptions and JSON-LD are therefore fully translated. Details in [i18n](../domaines/i18n.md).

---

## Routing

### Language-prefixed URL structure

Every application route lives under `/:lang/…` ([`app.routes.ts`](../../front-pvzf-modding/src/app/app.routes.ts)):

```
''      → redirectTo /{detected-lang}           (RedirectFunction)
:lang   → LangShellComponent                    (langGuard + langChildGuard)
          └─ children = localized routes ... then `**` → NotFoundComponent (translated 404, status 404 on SSR)
**      → prefix unknown URLs with the detected language
          (a valid-language 404 never reaches it: the `:lang` child `**` serves it)
```

Two non-obvious invariants:

- **`paramsInheritanceStrategy: 'always'`** in `app.config.ts` is mandatory: without it, child routes with non-empty paths do not inherit `:lang`, `langChildGuard` sees `null`, and redirecting to "the same URL" loops forever.
- **`langGuard` is async**: it awaits `LanguageService.alignToUrl(lang)`, which loads the translation catalog *before* the route activates — so SEO titles resolved on `NavigationEnd` never run against an empty catalog (both on SSR and in the browser).

### Lazy feature routes

`app.routes.ts` is a thin manifest: one `loadChildren` wrapper per top-level URL prefix, pointing into [`src/app/routes/`](../../front-pvzf-modding/src/app/routes/) (`auth.routes.ts`, `user.routes.ts`, `forum.routes.ts`, `tutorial.routes.ts`, `payment.routes.ts`, `misc.routes.ts`) plus `components/admin/admin.routes.ts`. Each domain is one lazy chunk.

SEO metadata (translated title/description keys, canonical path, sitemap frequency/priority, indexability) is declared via the `seo()` helper from [`routes/seo.ts`](../../front-pvzf-modding/src/app/routes/seo.ts) **on the wrappers in `app.routes.ts`**, because `server.ts` walks this tree *statically* to build the sitemaps; sub-paths carry their own data inside the domain files.

### Guards

| Guard | File | Behavior |
|---|---|---|
| `langGuard` / `langChildGuard` | [`guards/lang.guard.ts`](../../front-pvzf-modding/src/app/guards/lang.guard.ts) | Invalid language → redirect to detected language with path preserved; valid → align i18n, allow |
| `authGuard` / `noAuthGuard` | `guards/auth.guard.ts`, `guards/no-auth.guard.ts` | Session required / forbidden (login & register) |
| `isModdeurGuard` | `guards/is-moddeur.guard.ts` | Tutorial authoring (editors, import) |
| `isModeratorGuard` | `guards/is-moderator.guard.ts` | Entry to `/admin` (moderation area) |
| `isAdminGuard` | `guards/is-admin.guard.ts` | Admin-only sections inside `admin.routes.ts` |
| `isSuperAdminGuard` | `guards/is-super-admin.guard.ts` | Infrastructure sections (backups) |

All role guards are produced by [`role-guard.factory.ts`](../../front-pvzf-modding/src/app/guards/role-guard.factory.ts): synchronous fast path via `auth.isLogged()`, async fallback via `ensureSession()` (cookie-based session probe), and distinct redirects for "not logged in" (login page) vs "logged in but denied" (localized root) — always language-prefixed.

Note the split between the route guard layer and the SSR layer for `/admin`: the route is guarded by `isModeratorGuard` (with admin-only sections re-guarded inside `admin.routes.ts`), *and* it is listed as `RenderMode.Client` in `app.routes.server.ts`, *and* the client-shell rule in `server.ts` adds `X-Robots-Tag: noindex` — defense in depth across all three layers.

### Admin area

[`components/admin/admin.routes.ts`](../../front-pvzf-modding/src/app/components/admin/admin.routes.ts) mounts `AdminLayout` (with `admin-nav`) and these children (default `overview`):

| Route | Guard | Section |
|---|---|---|
| `overview` (alias `general`), `analytics` | admin | Dashboard, analytics |
| `users`, `user/:email` | admin | User list and detail |
| `moderation` | admin | Review queue (drafts to review, team drafts): same ADMIN+ rule as `GET /api/admin/moderation` and the draft visibility rule |
| `reports` | moderator (parent) | Report queue (resolve / reject), open to moderators |
| `contact` | admin | Contact-form requests |
| `audit-logs` | admin | Audit log |
| **`mcp`** | admin | **AI connections (MCP)**: access tokens issued to AI clients (`AdminMcp`, `admin-mcp-request.ts`). Server side and protocol: [MCP](../MCP.md) |
| `logs-download`, `storage` | admin | Log download, storage statistics |
| **`backups`** | **super-admin** | **Backups** tab (`AdminBackups`, `backup-request.ts`): off-host backup status and on-demand snapshot; the nav entry is only rendered for SUPER_ADMIN. Operations: [Backups](../SAUVEGARDES.md) |
| `i18n-diagnostic`, `dev-test` | admin | i18n diagnostic (catalog comparison), developer test page |

Admin styling comes from the shared `admin-theme.css` classes on semantic tokens (both themes), and list filters use `<app-select appearance="compact">`.

### Language switching flow

A user picking a language in the switcher (an `app-select`, `appearance="nav"`, searchable) triggers `LanguageService.setLanguage(code)`:

1. The catalog for the new language is loaded (`translate.use`) and the choice is persisted (`lang` + `lang-explicit` keys) — an explicit choice survives browser-language changes.
2. The router **re-navigates to the same URL** with the first segment replaced (`/en/forum/x` → `/fr/forum/x`), preserving path, query params and fragment.
3. If logged in, the preferred language is synced to the account (it becomes the JWT `lang` claim used by backend content negotiation).

The *interface* language is deliberately decoupled from the **first-visit detected language** (`pvzf.lang.detected`, frozen once): the latter only seeds the default *content* language filter through `FilterPrefsService` and is never rewritten by UI switches.

---

## HTTP layer

### Base service

All domain HTTP services (organized under [`services/request/`](../../front-pvzf-modding/src/app/services/request/) by domain: `admin` (incl. MCP and backups), `forum`, `tutorial`, `user`, `search`, `payment`, `moderation`, `i18n`, `support`; plus `auth.service.ts`) extend [`AbstractRequestService`](../../front-pvzf-modding/src/app/services/request/abstract-request.service.ts):

- `baseUrl = environment.apiUrl + '/api'`; typed CRUD helpers (`httpGet`, `httpPost`, …) build URLs and normalize query params (`null`/`undefined` dropped).
- Every request is `withCredentials: true` — auth is cookie-based, no token handling in JS.
- `requestNoAuth` returns an observable that never emits during SSR (no session on the server).

### Interceptors

Registered in this order in `app.config.ts`:

1. **`authInterceptor`** — forces `withCredentials`, handles 401 → refresh → replay (below).
2. **`ssrApiOriginInterceptor`** — inert in the browser; during SSR, rewrites requests aimed at the public `/api/` origin to the internal API origin (`SSR_API_ORIGIN`, from `PVZF_API_ORIGIN`). See [Runtime origins](#runtime-origins-in-the-container-build).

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
| `Theme` | [`services/core/theme.ts`](../../front-pvzf-modding/src/app/services/core/theme.ts) | `light`/`dark` mode signal (`localStorage` key `app-theme`); effect applies `.dark` + `data-theme` to `<html>` and drives the 450 ms `theme-transitioning` cross-fade (skipped under `prefers-reduced-motion`) |
| `LanguageService` | [`services/core/language.ts`](../../front-pvzf-modding/src/app/services/core/language.ts) | Current UI language signal + supported-language list; URL alignment, explicit switching (re-navigation preserving path/query/fragment), account sync; separately freezes the **first-visit detected language** (`pvzf.lang.detected`) as the default for *content* filters |
| `FilterPrefsService` | [`services/core/filter-prefs.service.ts`](../../front-pvzf-modding/src/app/services/core/filter-prefs.service.ts) | Per-screen filter prefs under `pvzf.filters.<scope>`; shape-agnostic `get(defaults)` / `patch(delta)` API, tolerant JSON parsing, forward-compatible merge |
| `AuthService` | [`services/request/auth.service.ts`](../../front-pvzf-modding/src/app/services/request/auth.service.ts) | Session user signal, role signals (`isAdmin`, `isModerator`, `isModdeur`, `isSuperAdmin`, frozen account) consumed by the guards |

All stores are **SSR-safe**: `localStorage`/network access is gated behind `isPlatformBrowser`.

### SignalR integration

[`NotificationSignalRService`](../../front-pvzf-modding/src/app/services/user/notification-signalr.service.ts) owns the single hub connection to `${apiUrl}/api/hubs/notification` (cookie-authenticated, `withAutomaticReconnect`). The server closes the connection when the access JWT expires (`CloseOnAuthenticationExpiration`); a `SessionRefreshingHttpClient` wraps the SignalR HTTP client so the renegotiation that follows a 401 first reopens the session (refresh rotation), then replays once. It is a pure *feeder*: the SignalR service injects the stores, never the reverse (no dependency cycle).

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
| `MetaService` | [`services/meta/meta.service.ts`](../../front-pvzf-modding/src/app/services/meta/meta.service.ts) | Low-level head management: title, description, canonical `<link>`, **managed hreflang alternates** (purge-and-rewrite via `data-managed-hreflang`), robots, Open Graph block (`og:locale` + alternates), and identified JSON-LD scripts (`setJsonLd(id, data)` with `<` escaped against tag-closing injection) |
| `content-seo.service` | [`services/meta/content-seo.service.ts`](../../front-pvzf-modding/src/app/services/meta/content-seo.service.ts) | Content-level SEO: canonical URLs from the content's *own* language + slug, hreflang alternates from the real translation-group variants (`x-default` on the default-language variant), BCP-47 → `ll_CC` OG locale mapping; flags unknown/unavailable content through `ResponseStatusService` |
| `sitemap.service` | [`services/meta/sitemap.service.ts`](../../front-pvzf-modding/src/app/services/meta/sitemap.service.ts) | Pure builders shared with `server.ts`: static route traversal, content entries, per-language splitting, sitemap index / `sitemap.xml`, `robots.txt`, web manifest |
| `seo-http` | [`services/meta/seo-http.ts`](../../front-pvzf-modding/src/app/services/meta/seo-http.ts) | Pure HTTP rules used by `server.ts`: canonical localized path, robots header, `<html>` stamping |
| `ResponseStatusService` | [`services/meta/response-status.service.ts`](../../front-pvzf-modding/src/app/services/meta/response-status.service.ts) | SSR status code (404 / 503) |

Route-level metadata flows from the `seo()` route data; everything is rendered server-side (there is no post-render HTML injection — that would duplicate tags). The policy (what is indexable per environment, sitemaps, JSON-LD, share images, forum pagination) is documented in [SEO](../domaines/seo.md).

---

## Testing setup

Strategy, tooling and thresholds live in [Testing](../qualite/tests.md) and [Test execution](../qualite/execution-des-tests.md); the frontend-specific points:

- **Unit tests (Karma + Jasmine)**: `npm run test:ci` (headless Chrome + coverage) or the root runner `.\test.ps1`. The app runs without Zone.js, but the Karma `test` target in `angular.json` must keep `"polyfills": ["zone.js", "zone.js/testing"]` — `TestBed` tooling still expects them; specs scaffolded without them fail at bootstrap.
- [`src/testing/test-setup.ts`](../../front-pvzf-modding/src/testing/test-setup.ts) provides shared spec providers: a `FakeTranslateLoader` (empty catalog, i18n keys rendered verbatim, no HTTP), an `ActivatedRoute` stub, `provideHttpClientTesting`, and `provideRouter`. Specs needing HTTP must register `provideHttpClient()` — many components inject services that reach `HttpClient` transitively.
- Spec-level zoneless discipline mirrors the app: assert through signals and rendered DOM after `await fixture.whenStable()` / `detectChanges()`, not through internal mutable fields.
- Frontend coverage feeds the aggregated back+front report (`coverage-summary.ps1`); CI enforces a **fail-closed 85% global gate**.

### E2E and quality suites (Playwright)

Located in [`front-pvzf-modding/e2e/`](../../front-pvzf-modding/e2e/):

| Spec | Purpose |
|---|---|
| `smoke.spec.ts` | Public pages render, navigation works |
| `journeys.spec.ts` | Authenticated user journeys (uses the dev-seeded E2E account) |
| `select.spec.ts` | `app-select` behavior in a real browser (keyboard, panel) |
| `a11y.spec.ts` | axe-core audit on guaranteed pages |
| `contrast.spec.ts` (+ `contrast-probes.ts`) | axe `color-contrast` in **both themes** plus pixel probes (gradient/image text, focus rings, open `app-select` panels); see [Design System](design-system.md#wcag-22-aa-contrast) |
| `responsive.spec.ts` | 360 / 768 / 1280 / 1920 viewport checks |

Helpers (`helpers.ts`) force the theme before first paint, emulate `reducedMotion: reduce` (keeps `appReveal` content rendered and scannable), and wait for the `data-app-hydrated` marker before interacting. Suites are orchestrated by the root `test.ps1` / `test-e2e.ps1` runners; Lighthouse CI runs against the dedicated `lighthouse` build configuration (see [Performance](../qualite/performance.md)).

> [!TIP]
> When debugging "element not interactive" flakes in E2E, check the hydration marker first: before `data-app-hydrated` appears, events on server-rendered HTML are replayed later or lost (zoneless + lazy routes).

---

*Last verified against commit `d9c40d6`.*


[Documentation](../README.md) · Related: [Design System](design-system.md) · [Security](securite.md) · [SEO](../domaines/seo.md) · [i18n](../domaines/i18n.md) · [Testing](../qualite/tests.md)
