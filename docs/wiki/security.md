[Documentation Hub](README.md) › Security

# Security Architecture

*For developers and security reviewers. ~15 min read.*

---

## Layered model

Defense-in-depth across four layers; each one assumes the layer above it can be misconfigured or bypassed.

```mermaid
flowchart TB
    subgraph L1["Layer 1 — Transport (Apache)"]
        TLS["TLS (Let's Encrypt)"] --- HSTS["HSTS preload"] --- RED["HTTP → HTTPS, www → apex"]
    end
    subgraph L2["Layer 2 — Edge headers"]
        CSPF["Fallback CSP (setifempty)"] --- XFO["X-Frame-Options DENY"] --- NOSNIFF["nosniff, Referrer-Policy"]
    end
    subgraph L3["Layer 3 — SSR server (Node)"]
        NONCE["Per-request CSP nonce"] --- ROBOTS["X-Robots-Tag on private paths"]
    end
    subgraph L4["Layer 4 — API (ASP.NET Core)"]
        FH["Forwarded headers: loopback only"] --> SH["API security headers"]
        SH --> AUTHN["JWT in HttpOnly cookies"]
        AUTHN --> AUTHZ["Ranked roles + CanActOn"]
        AUTHZ --> RL["Per-endpoint rate limiting"]
        RL --> VAL["DTO validation, EF parameterization,<br/>upload re-encoding"]
        VAL --> ERR["RFC 7807, generic 5xx"]
        ERR --> AUD["Audit log (non-GET)"]
    end
    L1 --> L2 --> L3 --> L4
```

---

## Transport

- TLS terminated by Apache with Let's Encrypt certificates; `Protocols h2 http/1.1`.
- `Strict-Transport-Security: max-age=31536000; includeSubDomains; preload` set by Apache on every HTTPS response. The API also sets its own HSTS header in Production (without `preload`) as a belt-and-suspenders measure for any path that might bypass the proxy.
- The port-80 vhost only redirects (`www` → apex 301, then HTTP → HTTPS permanent); no content is ever proxied over plain HTTP.
- Both app processes bind to **loopback only** — the proxy is the single network entry point.

---

## Content Security Policy

### Per-request nonce (SSR server)

Angular's SSR output (hydration bootstrap, event replay) includes inline scripts, which are incompatible with a bare `script-src 'self'`. Instead of `'unsafe-inline'`, `front-pvzf-modding/src/server.ts`:

1. Generates a fresh nonce per HTML response: `randomBytes(16).toString('base64')`.
2. Replaces the `ngCspNonce` placeholder (`NG_CSP_NONCE` in `index.html`) throughout the rendered HTML, so Angular stamps the nonce on every inline script it emits.
3. Sets the `Content-Security-Policy` header itself on the HTML response.

The CSP only travels with **HTML** responses; static assets pass through `express.static` untouched (Apache's fallback covers them).

### Directive-by-directive

| Directive | Value | Rationale |
|---|---|---|
| `default-src` | `'self'` | Deny-by-default baseline for anything not listed |
| `base-uri` | `'self'` | Blocks `<base>` hijacking of relative URLs |
| `object-src` | `'none'` | No plugins, ever |
| `script-src` | `'self' 'nonce-<random>'` | Bundles from the origin + nonce-stamped inline scripts only; no `'unsafe-inline'`, no `'unsafe-eval'` |
| `style-src` | `'self' 'unsafe-inline'` | Angular component styles and Material inject inline `<style>`; accepted trade-off (style injection is far less exploitable than script injection) |
| `img-src` | `'self' https: data: blob:` (+ dev API origin) | User-supplied markdown may embed external HTTPS images; `blob:`/`data:` for previews and generated thumbnails |
| `font-src` | `'self'` | Fonts are self-hosted |
| `connect-src` | `'self' wss:` (+ dev API origin and `ws://` variant) | Same-origin XHR + SignalR WebSocket; in production the API is same-origin so `'self'` covers it, in dev the `localhost:5050` origin is added explicitly |
| `frame-src` | `https://www.youtube-nocookie.com https://player.vimeo.com` | The only embeds the lesson/forum video block allows |
| `frame-ancestors` | `'none'` | Anti-clickjacking (redundant with `X-Frame-Options: DENY`, intentionally) |
| `form-action` | `'self'` | No exfiltration via forged form targets |
| `upgrade-insecure-requests` | — | Mixed-content safety net for legacy `http:` references in user content |

### Apache fallback (`setifempty`)

The HTTPS vhost sets a static CSP via `Header setifempty Content-Security-Policy "…"`. Since `setifempty` only fires when the upstream did **not** send the header, the SSR nonce policy always wins for HTML; the fallback covers static assets, error pages, and the case where the Node service is replaced or misbehaving. The fallback policy mirrors the SSR one but with `script-src 'self'` (no nonce — a static header cannot carry one).

> [!WARNING]
> **Redeploy-together caveat.** The policy exists in two places: `server.ts` (authoritative) and the vhost templates (fallback). Any CSP change must be applied to both and shipped in the same release — the infra workflow re-applies the vhosts after every deploy, so a normal pipeline run keeps them in sync, but a manual edit of only one side will drift.

---

## Security headers

| Header | SSR / Apache (site) | API (middleware in `Program.cs`) |
|---|---|---|
| `Content-Security-Policy` | Nonce CSP (SSR) / fallback (Apache) | `default-src 'none'; frame-ancestors 'none'` — the API serves JSON and media, never an active document |
| `X-Content-Type-Options` | `nosniff` | `nosniff` |
| `X-Frame-Options` | `DENY` | `DENY` |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | `no-referrer` (stricter — API URLs can contain identifiers) |
| `Strict-Transport-Security` | 1 year, `includeSubDomains; preload` | 1 year, `includeSubDomains` (Production only) |
| `X-XSS-Protection` | `0` (legacy auditor off, per current guidance) | — |
| `X-Robots-Tag` | `noindex, nofollow` on private paths (admin, messaging, editors…) | — |

CORS on the API is pinned to the configured front origin (`App:BaseUrl`) with explicit methods and headers (`WithMethods`/`WithHeaders`, no `AllowAny*`) and `AllowCredentials` for the cookie flow.

---

## Authentication

- **Tokens in HttpOnly cookies only.** Access and refresh tokens are set as `HttpOnly`, `Secure` (outside dev), `SameSite=Strict` in production (`Lax` in dev for the cross-port local setup), `Path=/`. Nothing auth-related touches `localStorage` — XSS cannot read the tokens. Emission and deletion share identical cookie attributes (otherwise the delete `Set-Cookie` would not match).
- **Short-lived access token** — HS256 JWT, **5 minutes**, carrying user id, email, role, slug, and language claims; 30 s clock skew. The JWT bearer handler reads it from the cookie (`OnMessageReceived`); it is also accepted as a Bearer token for SignalR negotiation.
- **Rotating refresh token** — 7 days, 256 bits from `RandomNumberGenerator`; only its **SHA-256 hash** is stored in the database (a DB leak does not yield usable tokens). A unique index enforces a single active refresh token per user; each refresh deletes the old row and issues a new pair.
- **Race tolerance** — concurrent refreshes/logins of the same user are expected (multiple tabs):
  - a concurrent delete of the same token row surfaces as `DbUpdateConcurrencyException`; since the target state ("token gone") is already reached, the entry is detached and the flow continues;
  - a concurrent insert hitting the unique index (`DbUpdateException`) triggers a purge-and-retry-once — last login wins, exactly one active token remains.
  - On the client, the Angular `authInterceptor` funnels all concurrent 401s through a **single shared refresh** and replays the queued requests, so the rotation is never raced from the same browser.
- **Passwords** — BCrypt hashing. The password policy (CNIL-aligned) requires 12+ characters with all four character classes, and **rejects any password over 72 UTF-8 bytes**: BCrypt silently truncates input beyond 72 bytes, so the cap turns a silent weakening into an explicit validation error. The hash column itself is capped at 72 chars as a data-integrity guard.
- **Account lifecycle** — email verification and password reset use hashed, expiring one-time tokens; email change requires re-verification; freezing swaps the role to `BANNED` while retaining `PreviousRole`, `FrozenAt`, `FrozenReason` for restoration and audit.

---

## Authorization

- **Ranked roles**: `BANNED (0)` < `USER (1)` < `MODDEUR (2)` < `MODERATEUR (3)` < `ADMIN (4)` < `SUPER_ADMIN (5)`, enforced through policies (`ModdeurPolicy`, `ModerationPolicy`, `AdminPolicy`).
- **Strict outranking** — `Roles.CanActOn(actor, target)` requires the actor to **strictly outrank** the target. A moderator can mask a user's content but not another moderator's; an admin cannot freeze a peer admin. This kills lateral privilege abuse inside the staff tiers.
- Role changes themselves go through the same hierarchy checks, and every admin/moderation action is individually audit-logged.

---

## Rate limiting

- **Mechanism** — a declarative `[RateLimit(maxRequests, minutes)]` attribute per endpoint resolves to an action filter keyed on `rl:{uid:<id>|ip:<addr>}:{path}`. Authenticated traffic is bucketed by **user id** (IP rotation does not reset the budget); anonymous traffic by IP (made accurate by the forwarded-headers setup below). Counters live in `IMemoryCache` with fixed window expiration; over-limit requests get **429**.
- In Development the limits are multiplied by 10 so E2E suites can hammer endpoints without touching production values.
- **Representative limits** (window unit is **minutes**):

| Endpoint class | Limit |
|---|---|
| Login | 10 / min |
| Sensitive email flows (password reset request, account deletion request…) | 3 / hour |
| Session probe / current-user reads | 200 / min |
| Hot reads (notifications, messages, search, progress) | 120–240 / min |
| Writes (messages, comments, uploads) | 5–30 / min |

---

## Input / output safety

| Surface | Measure |
|---|---|
| Request bodies | DTO model validation (data annotations + policy checks) before any service call |
| SQL | EF Core only — every query is parameterized; no raw SQL string concatenation |
| Rendered markdown | markdown-it output passes through **DOMPurify** before insertion (forum posts, lessons, comments) |
| Image uploads | Validation (size/type) then **re-encoding via ImageSharp** — resize, compress, and **EXIF strip**; a re-encoded image cannot carry polyglot payloads or GPS metadata |
| Public media | Only whitelisted upload categories are served statically (`forum`, `lesson`, `avatar` under `uploads/users/{id}/…`); default-deny on everything else |
| Private message media | **Never served statically** — fetched through an auth-gated controller endpoint that checks conversation membership |
| Donations | Amounts bounded server-side (`MinAmountCents`/`MaxAmountCents`) |

---

## Proxy trust

Kestrel sits behind Apache, so the client address arrives in `X-Forwarded-For`. The API only honors forwarded headers when the direct peer is **loopback** (`KnownProxies = 127.0.0.1, ::1`) with **`ForwardLimit = 1`** — exactly one hop is unwrapped. A client cannot spoof its IP (and thereby evade IP-based rate limits or pollute the audit log) by sending its own `X-Forwarded-For`: Apache's value, set via `RemoteIPHeader`/`RemoteIPTrustedProxy`, is the only one trusted. `UseForwardedHeaders()` runs before authentication so `RemoteIpAddress` is correct everywhere downstream.

---

## Error handling

- A single `GlobalExceptionHandler` converts all unhandled exceptions to **RFC 7807 `ProblemDetails`**.
- 4xx responses may carry a domain message (validation, not-found, unauthorized); **5xx responses are generic** — no exception message, stack trace, or EF details ever reach a client. Details go to server-side logs only.

> [!NOTE]
> Operational gotcha: EF queries that are valid in-memory but untranslatable to SQL surface as a misleading 400/500 through this handler — see [Testing](testing.md) for the InMemory-provider caveat.

---

## Audit logging

- `AuditLogMiddleware` records **every non-GET request** with the authenticated user id (SignalR hub traffic and the Stripe webhook are excluded). Writes go through an async, file-based logger (daily rolling) so auditing never blocks the request path.
- Admin and moderation actions (role changes, freezes, maskings, report resolutions) are logged individually with their target and reason.
- Logs are readable and downloadable from the admin back-office (`AdminAuditLog` / `AdminLogs` controllers) — themselves admin-gated and audited.

---

## Stripe webhook security

The `/api/donation/webhook` endpoint is the only unauthenticated write surface, and it is hardened accordingly:

1. **Bounded payload** — requests with a declared `Content-Length` over 64 KiB are rejected before any read; the body is then read into a capped buffer so a missing/lying `Content-Length` still cannot cause unbounded memory growth (DoS guard).
2. **Signature validation** — the `Stripe-Signature` header is required and verified against the webhook secret; a missing or invalid signature yields 400/401 without processing.
3. **Idempotency** — processed event ids are persisted in a `ProcessedStripeEvent` table; Stripe's at-least-once delivery (and replay attempts) cannot double-apply a donation.

---

## Known limitations & scaling notes

| Limitation | Impact | Path forward |
|---|---|---|
| **In-memory rate limiter** (`IMemoryCache`) | Counters are per-process: limits reset on restart and would be per-instance behind a load balancer | Move buckets to Redis when scaling horizontally |
| **In-memory presence tracker** (SignalR) | Online status and `LastSeenAt` semantics assume a single API instance | Redis backplane for SignalR + shared presence store (explicitly noted in `Program.cs` as the scale-out follow-up) |
| `style-src 'unsafe-inline'` | Inline style injection remains possible in theory | Acceptable until Angular/Material support nonce'd styles end-to-end |
| Fixed-window rate limiting | Burst at window boundaries can briefly exceed the nominal rate (up to 2x) | Sliding-window algorithm if abuse patterns warrant it |
| HS256 (symmetric) JWT | Signing key must stay server-side only (it does — cookie-based, single issuer/audience) | Asymmetric keys only become necessary with multiple token consumers |

---

[Documentation Hub](README.md) · See also: [Deployment](deployment.md) · [Backend](backend.md)
