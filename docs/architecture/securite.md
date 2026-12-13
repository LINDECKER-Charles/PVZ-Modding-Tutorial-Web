[Documentation](../README.md) › Security Architecture

# Security Architecture

*For developers and security reviewers. ~15 min read.*

---

## Layered model

Defense-in-depth across four layers; each one assumes the layer above it can be misconfigured or bypassed.

```mermaid
flowchart TB
    subgraph L1["Layer 1 — Transport (Caddy edge, infra-vps)"]
        TLS["TLS (ACME certificates)"] --- RED["HTTP → HTTPS"]
    end
    subgraph L2["Layer 2 — Stack entry point (nginx)"]
        HSTS["HSTS (https only)"] --- XFO["X-Frame-Options DENY"] --- NOSNIFF["nosniff, Referrer-Policy, Permissions-Policy"] --- BODY["1 MB body cap, redacted access log"]
    end
    subgraph L3["Layer 3 — SSR server (Node)"]
        NONCE["Per-request CSP nonce"] --- ROBOTS["X-Robots-Tag on private paths"] --- RO["read-only container, no X-Powered-By"]
    end
    subgraph L4["Layer 4 — API (ASP.NET Core)"]
        FH["Forwarded headers: trusted networks only"] --> SH["API security headers"]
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

- TLS is terminated by the Caddy edge owned by the infra-vps platform (automatic ACME certificates, HTTP → HTTPS redirect); the application stack holds no certificate.
- nginx (the stack's single entry point) sends `Strict-Transport-Security: max-age=31536000; includeSubDomains` **only when the forwarded protocol is `https`**. The API also sets its own HSTS header in Production as a belt-and-suspenders measure for any path that might bypass the proxy.
- No application port is published on the host in staging/production: the edge reaches nginx over the private `edge` Docker network, and `api`, `web-ssr` and `postgres` are only reachable inside the stack network.

---

## Content Security Policy

### Per-request nonce (SSR server)

Angular's SSR output (hydration bootstrap, event replay) includes inline scripts, which are incompatible with a bare `script-src 'self'`. Instead of `'unsafe-inline'`, `front-pvzf-modding/src/server.ts`:

1. Generates a fresh nonce per HTML response: `randomBytes(16).toString('base64')`.
2. Replaces the `ngCspNonce` placeholder (`NG_CSP_NONCE` in `index.html`) throughout the rendered HTML, so Angular stamps the nonce on every inline script it emits.
3. Sets the `Content-Security-Policy` header itself on the HTML response.

The CSP only travels with **HTML** responses; static assets pass through `express.static` untouched.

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

### No proxy-level CSP

The nginx entry point sets no CSP: `server.ts` is the single source of truth for the CSP on HTML responses, so there is no second copy to keep in sync. nginx only adds `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` and `Permissions-Policy` on pages.

---

## Security headers

| Header | SSR / nginx (site) | API (middleware in `Program.cs`) |
|---|---|---|
| `Content-Security-Policy` | Nonce CSP (SSR) | `default-src 'none'; frame-ancestors 'none'` — the API serves JSON and media, never an active document |
| `X-Content-Type-Options` | `nosniff` | `nosniff` |
| `X-Frame-Options` | `DENY` | `DENY` |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | `no-referrer` (stricter — API URLs can contain identifiers) |
| `Strict-Transport-Security` | 1 year, `includeSubDomains` (nginx, https only) | 1 year, `includeSubDomains` (Production only) |
| `Permissions-Policy` | `camera=(), microphone=(), geolocation=(), usb=(), browsing-topics=()` (nginx, pages) | — |
| `X-Powered-By` | never sent (`proxy_hide_header` in nginx, `x-powered-by` disabled in Express) | not sent by Kestrel |
| `X-Robots-Tag` | SSR: mirrors the page's robots meta (`noindex, nofollow` on private pages, 404s and client-rendered shells); **every** response outside production (`PVZF_SEO_INDEXABLE` not `true`). See [SEO](../domaines/seo.md) | nginx adds `noindex` on `/api/` (JSON is never indexed) |

In the API, the security headers middleware runs after `UseForwardedHeaders()` and before CORS/authentication. CORS on the API is pinned to the configured front origin (`App:BaseUrl`) with explicit methods and headers (`WithMethods`/`WithHeaders`, no `AllowAny*`) and `AllowCredentials` for the cookie flow.

### Search-engine indexing outside production

Staging and local stacks must never be indexed. Unless `SEO_INDEXABLE=true` (mapped to `PVZF_SEO_INDEXABLE` on `web-ssr`, set only in the production dotenv), the SSR server adds `X-Robots-Tag: noindex, nofollow` to every response, pages render `<meta name="robots" content="noindex">` and `robots.txt` is `Disallow: /`. Forgetting the variable in production de-indexes the whole site; the default is deliberately fail-closed.

---

## Authentication

- **Tokens in HttpOnly cookies only.** Access and refresh tokens are set as `HttpOnly`, `Secure` (outside dev), `SameSite=Strict` in production (`Lax` in dev for the cross-port local setup), `Path=/`. Outside Development they carry the `__Host-` prefix (`__Host-access_token`, `__Host-refresh_token`): the browser then refuses any version set without `Secure`, with a `Domain` or on a sub-path, so a sibling sub-domain cannot plant or shadow a session cookie. Nothing auth-related touches `localStorage` — XSS cannot read the tokens. Emission and deletion share identical cookie attributes (otherwise the delete `Set-Cookie` would not match).
- **Short-lived access token** — HS256 JWT, **5 minutes**, carrying user id, email, role, slug, and language claims; 30 s clock skew. The JWT bearer handler reads it from the cookie (`OnMessageReceived`); it is also accepted as a Bearer token for SignalR negotiation.
- **Role re-read on every request** — `OnTokenValidated` (`JwtAccountStateValidator`) replaces the role claim with the account's current role read from the database (`AccountStateCache`, 15 s, evicted on every role or freeze change). A demoted, frozen or deleted account loses its rights on its next request, not when its 5-minute token expires.
- **Rotating refresh token** — 7 days, 256 bits from `RandomNumberGenerator`; only its **SHA-256 hash** is stored in the database (a DB leak does not yield usable tokens). A unique index enforces a single active refresh token per user; each refresh deletes the old row and issues a new pair. Rotation never extends the session past its **absolute lifetime** (30 days from login, `Auth:SessionMaxAgeDays`, stored as `SessionExpiresAt`).
- **Session revocation** — a password change or reset, a freeze, a demotion and an admin change of the account's e-mail or password delete every refresh token **and** revoke every MCP token of the account (`IAccountSessionRevoker`, audited as `USER_SESSIONS_REVOKED`).
- **CSRF** — a request authenticated by the session cookie that mutates state (or opens the SignalR hub) must come from the site: its `Origin`, or failing that its `Referer`, must be one of the CORS origins, else `403` (`SessionOriginGuardMiddleware`). `SameSite=Strict` stays the first line; the check covers browsers and paths where it does not apply. Hub connections close when the JWT expires (`CloseOnAuthenticationExpiration`) and the client reopens them after a refresh.
- **Race tolerance** — concurrent refreshes/logins of the same user are expected (multiple tabs):
  - a concurrent delete of the same token row surfaces as `DbUpdateConcurrencyException`; since the target state ("token gone") is already reached, the entry is detached and the flow continues;
  - a concurrent insert hitting the unique index (`DbUpdateException`) triggers a purge-and-retry-once — last login wins, exactly one active token remains.
  - On the client, the Angular `authInterceptor` funnels all concurrent 401s through a **single shared refresh** and replays the queued requests, so the rotation is never raced from the same browser.
- **Passwords** — BCrypt hashing. The password policy (CNIL-aligned) requires 12+ characters with all four character classes, and **rejects any password over 72 UTF-8 bytes**: BCrypt silently truncates input beyond 72 bytes, so the cap turns a silent weakening into an explicit validation error. The hash column itself is capped at 72 chars as a data-integrity guard. The same `PasswordPolicy` applies at **registration**, reset and password change. Login is anti-enumeration: an unknown, banned or wrong-password account returns the same message and costs the same BCrypt verification (a precomputed dummy hash is verified when the account does not exist), so neither the body nor the timing reveals whether an account exists.
- **Account lifecycle** — email verification and password reset use hashed, expiring one-time tokens, carried in the link's URL fragment (`#token=`) so they never reach a server log or a `Referer`; changing one's e-mail or password requires the current password; email change requires re-verification; freezing swaps the role to `BANNED` while retaining `PreviousRole`, `FrozenAt`, `FrozenReason` for restoration and audit.

---

## Authorization

- **Ranked roles**: `BANNED (0)` < `USER (1)` < `MODDEUR (2)` < `MODERATEUR (3)` < `ADMIN (4)` < `SUPER_ADMIN (5)`, enforced through policies (`ModdeurPolicy`, `ModerationPolicy`, `AdminPolicy`).
- **Strict outranking** — `Roles.CanActOn(actor, target)` requires the actor to **strictly outrank** the target. A moderator can mask a user's content but not another moderator's; an admin cannot freeze a peer admin. This kills lateral privilege abuse inside the staff tiers.
- Role changes themselves go through the same hierarchy checks, and every admin/moderation action is individually audit-logged.

---

## MCP gateway (AI connections)

Administrators can connect an AI client to `POST /api/mcp`. Full design, scopes and configuration: [MCP](../MCP.md) (French). Security properties in short:

- **Off by default** (`MCP_ENABLED=false`): the endpoint answers 404.
- **Dedicated gateway** (`UsePvzfMcpGateway`), registered **before CORS and the site's authentication**: kill switch (404), `Origin` check (403), body size (413), token authentication (401 + `WWW-Authenticate: Bearer`), per-IP authentication-failure throttling and per-token rate limiting (429 + `Retry-After`). CORS is disabled on the endpoint and the site's session cookie is never read there.
- **Bearer tokens only** (`pvzfmcp_` prefix, 32 random bytes, shown once, only the SHA-256 hash stored, constant-time comparison); mandatory expiry (`MCP_MAX_TOKEN_LIFETIME_DAYS`, 90 by default), optional read-only mode and IP/CIDR restriction, immediate revocation.
- **Scopes capped by the owner's current role**: a token never exceeds what its ADMIN+ owner can do today; a demoted owner makes the token inert. Tools go through the same application services as the UI (same validation, visibility and audit); there is no delete tool.
- nginx routes `/api/mcp` unbuffered with a 13 MB body cap, one notch above the API limit (see [Deployment](../exploitation/deploiement.md)).

---

## Content visibility (drafts)

A single rule, `ContentVisibility`, governs modules, lessons and forum topics: **published content is visible to everyone; unpublished content (draft, archived) is visible, listable, editable and transferable only by its author and by ADMIN and above**; a soft-deleted topic (`IsDeleted`) is visible to ADMIN and above only, its author included. A lesson additionally requires its module to be visible. The predicates are translatable EF expressions applied at query level, never in memory after loading, and every service goes through them whatever the entry channel (HTTP or MCP). Content created through MCP is a draft by default; publishing requires the matching `*:publish` scope.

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
| Search | Free text goes through `LikePattern.Contains`: `%`, `_` and `\` are escaped (the term is searched literally, a trailing `\` no longer breaks the query) and the term is capped at 100 characters; `limit` is clamped to 1-50 |
| Rendered markdown | markdown-it output passes through **DOMPurify** before insertion (forum posts, lessons, comments) |
| Image uploads | Size, extension, magic number and MIME checks, then the header is read **before anything is written**: over 40 Mpx (animation frames summed) or unreadable, the upload is refused and nothing is stored (decompression bombs). An image carrying private metadata (EXIF including GPS, XMP, IPTC, PNG text, GIF comments) is re-encoded in its own format without it, EXIF orientation applied, ICC profile kept; WebP derivatives are written without metadata too. At most 2 images are decoded at once (`ImageDecodeGuard`, sized for the 768 MB api container) |
| Module import | Same rules as the editor: an existing lesson is revised in place (same id, author kept, previous state versioned, `LESSON_UPDATED`), new lessons belong to the importer, a lesson missing from the archive is deleted only by an ADMIN+ (otherwise kept and reported), and blocks pass the editor's validation (media hosts, video providers...) |
| Logs | No token or e-mail travels in a URL (link fragments, request bodies). Production application logs drop request URLs (`LogRedaction`); nginx logs the path without query string, e-mail path segments masked |
| Public media | Only whitelisted upload categories are served statically (`forum`, `lesson`, `avatar` under `uploads/users/{id}/…`); default-deny on everything else |
| Private message media | **Never served statically** — fetched through an auth-gated controller endpoint that checks conversation membership |
| Donations | Amounts bounded server-side (`MinAmountCents`/`MaxAmountCents`) |

---

## Proxy trust

Kestrel sits behind nginx (itself behind the Caddy edge), so the client address arrives in `X-Forwarded-For`. nginx restores the real client IP (`real_ip`, recursive, from the private ranges) and forwards a single `X-Forwarded-For` value. The API only honors forwarded headers when the direct peer is loopback or inside the CIDR ranges configured in `ForwardedHeaders:KnownNetworks` (the private Docker ranges in `compose.yaml`), with **`ForwardLimit = 1`** — exactly one hop is unwrapped. A client cannot spoof its IP (and thereby evade IP-based rate limits or pollute the audit log) by sending its own `X-Forwarded-For`: only the value set by nginx is trusted. `UseForwardedHeaders()` runs before authentication so `RemoteIpAddress` is correct everywhere downstream.

---

## Email transport

The mailer never falls back to cleartext. Port 465 uses implicit TLS (`SslOnConnect`, and `SMTP_USE_SSL=true` is mandatory on that port: startup validation rejects the mismatch); any other port requires STARTTLS. `SMTP_HOST` empty disables sending. The `From` address must belong to the authenticated mailbox; a visitor's address from the contact form goes to `Reply-To`, never `From`. See [E-mails](../domaines/e-mails.md).

---

## Backups

Off-host backups are production-only. Application archives (media, on-demand snapshots) and pre-migration dumps are **age-encrypted with the public key only on the host**: the API can encrypt but not decrypt, and the admin UI offers neither download nor restore, so a stolen admin account can neither read nor overwrite data through it. Nightly database dumps are taken by infra-vps through a dedicated read-only role (`pg_read_all_data`, limited connections) created by the `migrate` step. Details: [Backups](../SAUVEGARDES.md) (French).

---

## Container hardening

In staging and production every service runs with `no-new-privileges` and memory/PID limits; all but `postgres` drop every Linux capability (`cap_drop: [ALL]`). `web-ssr` additionally runs with a read-only root filesystem (16 MB `tmpfs` on `/tmp`): rendering is stateless. nginx caps request bodies at 1 MB by default and raises the limit only on `/api/` (55 MB) and `/api/mcp` (13 MB). All images run as non-root users, and only nginx joins the shared `edge` network. See [Deployment](../exploitation/deploiement.md).

---

## Error handling

- A single `GlobalExceptionHandler` converts all unhandled exceptions to **RFC 7807 `ProblemDetails`**.
- 4xx responses carry a message only when it was **raised by the application** (`IsRaisedByApplication`, fail-closed); the message of a framework exception (e.g. EF echoing the LINQ tree of an untranslatable query) is never relayed, nor are **5xx** details: no stack trace or EF details reach a client. Details go to server-side logs only. A missing Stripe setting answers 503, with the setting name logged but not returned.

> [!NOTE]
> Operational gotcha: EF queries that are valid in-memory but untranslatable to SQL surface as a generic 500 through this handler — see [Testing](../qualite/tests.md) for the InMemory-provider caveat.

---

## Audit logging

- `AuditLogMiddleware` records **every non-GET request** with the authenticated user id (SignalR hub traffic and the Stripe webhook are excluded). Writes go through an async, file-based logger (daily rolling) so auditing never blocks the request path.
- Admin and moderation actions (role changes, freezes, maskings, report resolutions) are logged individually with their target and reason.
- Logs are readable and downloadable from the admin back-office (`AdminAuditLog` / `AdminLogs` controllers) — themselves admin-gated and audited.

---

## Stripe webhook security

The `/api/donation/webhook` endpoint is the only unauthenticated write surface, and it is hardened accordingly:

1. **Bounded payload** — requests with a declared `Content-Length` over 64 KiB are rejected before any read; the body is then read into a capped buffer so a missing/lying `Content-Length` still cannot cause unbounded memory growth (DoS guard).
2. **Signature validation** — the `Stripe-Signature` header is required (400 when absent) and verified by `StripeWebhookVerifier` (HMAC-SHA256, 5-minute replay window); an invalid or stale signature yields 401 without processing. An empty webhook secret is never used as an HMAC key: the endpoint answers 503 instead.
3. **Idempotency** — processed event ids are persisted in a `ProcessedStripeEvent` table (unique index), committed in the same transaction as the donation changes; Stripe's at-least-once delivery, replays and concurrent duplicates cannot double-apply a donation.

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

## Changelog

Last verified against commit `d9c40d6`.

---

[Documentation](../README.md) · See also: [Deployment](../exploitation/deploiement.md) · [Backend](backend.md)
