[Documentation Hub](../README.md) › Backend

# Backend Architecture

*For backend developers working on the ASP.NET Core API. ~20 min read.*

The backend is a single-deployable **ASP.NET Core (.NET 10)** API — a modular monolith organized along clean-architecture lines — backed by **PostgreSQL** via EF Core 10 / Npgsql. This page documents the runtime composition: layers, the exact middleware pipeline, authentication and authorization, rate limiting, error handling, logging/audit, background work, email, file storage, SignalR, Stripe, and server-side i18n.

> [!NOTE]
> Historical naming: the project file is `back-pvzf-modding/back-boiler-auth.csproj` and the root namespace is `BoilerplateJWT` — the API grew out of a JWT auth boilerplate. The folder name (`back-pvzf-modding/`) is the canonical reference used everywhere else.

## Table of contents

- [Solution and projects](#solution-and-projects)
- [Clean-architecture layers](#clean-architecture-layers)
- [Startup and dependency injection](#startup-and-dependency-injection)
- [Middleware pipeline (exact order)](#middleware-pipeline-exact-order)
- [Authentication and authorization](#authentication-and-authorization)
- [Rate limiting](#rate-limiting)
- [Global exception handling (RFC 7807)](#global-exception-handling-rfc-7807)
- [Logging and audit logging](#logging-and-audit-logging)
- [Background task queue](#background-task-queue)
- [Email (MailKit)](#email-mailkit)
- [File uploads and storage layout](#file-uploads-and-storage-layout)
- [SignalR hub and presence](#signalr-hub-and-presence)
- [Stripe integration](#stripe-integration)
- [Backend i18n resolution](#backend-i18n-resolution)

## Solution and projects

| Project | Path | Role |
|---|---|---|
| API | `back-pvzf-modding/back-boiler-auth.csproj` | The whole backend: API layer, domain, infrastructure, EF migrations |
| Tests | `back-pvzf-modding.Tests/` | xUnit suite (EF Core InMemory provider), organized by domain |

Key packages (see the `.csproj`): `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `BCrypt.Net-Next`, `MailKit`, `Stripe.net`, `SixLabors.ImageSharp`, `Serilog.AspNetCore` + `Serilog.Sinks.File`, `Swashbuckle.AspNetCore`, `Scalar.AspNetCore`.

## Clean-architecture layers

Three folders inside the single project, with dependencies flowing inward to `Domain`:

```mermaid
flowchart TB
    subgraph API["API Layer (back-pvzf-modding/API Layer)"]
        C["Controllers/<br/>(Admin, Forum, I18n, Moderation,<br/>Payments, Search, Seo, Support,<br/>Tutorial, Users)"]
        D["Dtos/"]
        H["Hubs/<br/>NotificationHub + presence core"]
        MW["Middleware/<br/>AuditLogMiddleware"]
        ERR["Errors/<br/>GlobalExceptionHandler, ApiError"]
    end

    subgraph DOM["Domain (back-pvzf-modding/Domain)"]
        ENT["Entities/ (Users, Forum,<br/>Tutorial, Payments, AuthTokens...)"]
        AUTHZ["Authorization/<br/>Roles, ClaimsPrincipalExtensions"]
        EN["Enums/ · Factories/ · Registry/"]
    end

    subgraph INF["Infrastructure (back-pvzf-modding/Infrastructure)"]
        DATA["Data/<br/>AppDbContext + Fluent configurations"]
        REPO["Repositories/"]
        SVCA["Services/Application/<br/>(Admin, Forum, Friends, I18n, Messaging,<br/>Moderation, Payments, Search, Seo,<br/>Support, Tutorial, Users)"]
        SVCE["Services/External/<br/>(Email, Logger, Notification,<br/>Upload, Worker)"]
        SVCS["Services/Security/<br/>(Auth, Email, Password,<br/>RateLimiting, Token)"]
    end

    C --> D
    C --> SVCA
    C --> SVCS
    SVCA --> REPO
    SVCA --> DATA
    SVCA --> SVCE
    REPO --> DATA
    DATA --> ENT
    SVCA --> ENT
    C -.-> AUTHZ
    SVCA -.-> AUTHZ
```

Conventions that hold across the codebase:

- **Controllers are thin** — validation attributes plus a single service call; EF access lives in `Infrastructure/Services/Application/*` (the DI registrations in `Program.cs` are explicit about this extraction).
- **Domain holds the rules** — `Domain/Authorization/Roles.cs` is the single source of truth for role ranks and the `CanActOn` hierarchy rule; entities carry invariants, not persistence concerns.
- **Infrastructure is split three ways** — `Application` (use cases), `External` (I/O: email, files, hub pushes, audit files, background worker), `Security` (JWT, refresh tokens, hashing, rate limiting).

## Startup and dependency injection

Everything is composed in `back-pvzf-modding/Program.cs` (no extension-method indirection — the file reads top to bottom):

- **JSON contract** — `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)`: all enums serialize as `snake_case` strings.
- **EF Core** — `AddDbContext<AppDbContext>` on `ConnectionStrings:DefaultConnection` (Npgsql).
- **JWT** — `App:JWTKey` / `App:JWTIssuer` / `App:JWTAudience` are mandatory (startup throws if missing); `JwtService` is registered as a singleton.
- **Lifetimes worth knowing** — `IPresenceTracker`, `IPresenceService`, `IRateLimiter`, `IBackgroundTaskQueue`, audit loggers, `ILanguageResolver`, `IStorageStatsService`, `ILogArchiveService` are singletons; everything touching `AppDbContext` is scoped. `PresenceService` is a singleton that creates its own DI scopes per operation rather than capturing a connection scope.
- **CORS** — a single `AllowAngular` policy: origin = `App:BaseUrl` (plus `http://localhost:4000` in Development for Lighthouse runs against the SSR build), explicit method/header lists, `AllowCredentials()` (required for cookie auth).
- **Development only** — pending EF migrations are applied at startup (`MigrateAsync`) and `DevelopmentSeeder` seeds a pre-verified E2E account. In Test/Production, migrations are run by CI (`dotnet ef database update`), never at startup.

> [!WARNING]
> `Swashbuckle.AspNetCore` and `Scalar.AspNetCore` are referenced in the `.csproj`, but `Program.cs` currently maps **no** OpenAPI/Swagger/Scalar endpoint. There is no live API-docs UI today; the packages are staged for it. See [api-reference.md](reference-api.md) for the curated surface.

## Middleware pipeline (exact order)

Order matters and is deliberate; each step below maps to a line in `Program.cs`:

1. `UseExceptionHandler()` — first, so *everything* downstream is normalized by `GlobalExceptionHandler`.
2. `UseForwardedHeaders()` — `X-Forwarded-For`/`X-Forwarded-Proto` accepted **from trusted proxies only** (`KnownProxies` = IPv4+IPv6 loopback, plus the CIDR ranges listed in `ForwardedHeaders:KnownNetworks`, `ForwardLimit = 1`), because the stack's nginx fronts Kestrel. Must run before anything that reads `Connection.RemoteIpAddress` (rate limiting, audit log).
3. **Inline security-headers middleware** — `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, an API-grade CSP (`default-src 'none'; frame-ancestors 'none'`), and HSTS (1 year, `includeSubDomains`) in Production only.
4. **Static files, strictly scoped** — three `UseStaticFiles` branches for the legacy public folders (`/uploads/forum-media`, `/uploads/lesson-media`, `/uploads/profile-pictures`) plus a `UseWhen` branch gated by the compiled regex `^/uploads/users/\d+/(?:forum|lesson|avatar)/` for the per-user scheme. **`uploads/users/{id}/messages` is deliberately not matched** — private message media never leaves through static files (see [storage](#file-uploads-and-storage-layout)).
5. `UseCors("AllowAngular")`.
6. `MapHub<NotificationHub>("/api/hubs/notification")`.
7. `UseAuthentication()` — JWT bearer, with `OnMessageReceived` reading the token from the `access_token` cookie.
8. `UseAuthorization()`.
9. `UseRequestLocalization(...)` — placed **after** authentication so the `lang` JWT claim is available to `ResolvedLanguageCultureProvider` (inserted at position 0 of the providers).
10. `UseMiddleware<AuditLogMiddleware>()` — logs mutating requests after the response.
11. `MapControllers()` — per-action `[RateLimit]` filters then run inside MVC.

```mermaid
sequenceDiagram
    autonumber
    participant Cl as Client (via edge + nginx)
    participant EH as ExceptionHandler
    participant FH as ForwardedHeaders
    participant SH as Security headers
    participant SF as Static files (scoped)
    participant CO as CORS
    participant AU as AuthN / AuthZ
    participant LO as RequestLocalization
    participant AL as AuditLogMiddleware
    participant RL as RateLimitFilter (MVC)
    participant CT as Controller / Service / EF

    Cl->>EH: HTTPS request (cookies)
    EH->>FH: restore client IP / scheme (trusted proxy only)
    FH->>SH: add nosniff, DENY, CSP, HSTS(prod)
    SH->>SF: /uploads/* public whitelist? serve and stop
    SF->>CO: CORS policy AllowAngular
    CO->>AU: JWT from access_token cookie -> ClaimsPrincipal
    AU->>LO: resolve CurrentUICulture (query/cookie -> claim -> Accept-Language)
    LO->>AL: continue
    AL->>RL: [RateLimit(max, minutes)] per uid/IP + path
    RL->>CT: dispatch action
    CT-->>Cl: 200 JSON (snake_case enums)
    Note over EH,Cl: any unhandled exception -> RFC 7807 ProblemDetails<br/>(4xx: message exposed, 5xx: generic)
    Note over AL: after response: non-GET requests appended<br/>to the JSONL audit log
```

## Authentication and authorization

### Token model

Implemented in `Infrastructure/Services/Security/Auth/` (`JwtService`, `RefreshService`, `AuthCookieNames`, `AuthCookieOptionsFactory`) and `API Layer/Controllers/Users/AuthController.cs`.

| Token | Cookie | Lifetime | Contents / storage |
|---|---|---|---|
| Access | `access_token` | 5 min (`ClockSkew` 30 s) | HS256 JWT: user id, email, role, `slug`, `lang` claims |
| Refresh | `refresh_token` | 7 days | 256-bit random hex (`HexaToken`); only its **SHA-256 hash** is stored (`TokenHasher`), one active token per user (unique index) |

Cookie attributes come from `AuthCookieOptionsFactory`: `HttpOnly`, `Path=/`, `Secure` outside Development, `SameSite=Strict` in production (`Lax` in dev). Tokens are **never** exposed to JavaScript; the JWT bearer handler reads the cookie via `JwtBearerEvents.OnMessageReceived`, which also makes the cookie work for SignalR connections. Issue and delete options must match exactly — `AuthController.Logout` uses the same factory so browsers actually drop the cookies.

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant A as AuthController
    participant S as AuthService
    participant R as RefreshService
    participant DB as PostgreSQL

    B->>A: POST /api/auth/login {email, password}
    A->>S: LoginAsync
    S->>DB: load user + refresh token nav
    Note over S: normalized email; unified error for<br/>unknown / banned / wrong password (anti-enumeration)
    S->>S: BCrypt.Verify(password, hash)
    S->>R: rotate refresh token
    R->>DB: delete old RT, insert SHA-256(new RT)
    Note over R: unique-index race on concurrent login:<br/>purge + single retry (last login wins)
    S-->>A: AuthTokens (JWT + plain RT)
    A-->>B: Set-Cookie access_token (5 min) + refresh_token (7 d)<br/>body: { role }

    B->>A: POST /api/auth/refresh (refresh_token cookie)
    A->>S: RefreshAsync(cookie value)
    S->>DB: find user by SHA-256(token)
    Note over S: rejects missing / expired / banned<br/>with one unified message
    S->>R: rotate (delete-then-insert, race-tolerant:<br/>concurrent delete -> detach and continue)
    A-->>B: fresh cookie pair
```

`POST /api/auth/logout` revokes the presented refresh token and deletes both cookies; `RefreshService.RevokeAllForUserAsync` (bulk `ExecuteDelete`) backs the "log out everywhere" admin/security paths.

### Roles, policies, CanActOn

`Domain/Authorization/Roles.cs`:

| Role | Rank |
|---|---|
| `BANNED` | 0 |
| `USER` | 1 |
| `MODDEUR` | 2 |
| `MODERATEUR` | 3 |
| `ADMIN` | 4 |
| `SUPER_ADMIN` | 5 |

- **Policies** are comma-joined role lists used with `[Authorize(Roles = ...)]`: `ModdeurPolicy` (MODDEUR+ADMIN+SUPER_ADMIN — tutorial authoring), `ModerationPolicy` (MODERATEUR+ADMIN+SUPER_ADMIN), `AdminPolicy` (ADMIN+SUPER_ADMIN). One endpoint (`AdminStorageController` upload migration) is `SUPER_ADMIN` only.
- **`CanActOn(actor, target)`** — privileged mutation (role change, freeze, delete) requires the actor to **strictly outrank** the target: an ADMIN cannot act on another ADMIN. Enforced in admin/moderation services, not in attributes.
- **`PublicRole(role)`** — public profiles flatten every role except `MODDEUR` down to `USER`, so the privileged hierarchy is never disclosed to visitors.
- **Account freeze** — moderation swaps the role to `BANNED` while retaining `PreviousRole`, `FrozenAt`, `FrozenReason` for restoration and audit; banned users are rejected at both login and refresh with the same anti-enumeration message.

## Rate limiting

`Infrastructure/Services/Security/RateLimiting/` — attribute-based, per-endpoint:

- `[RateLimit(maxRequests, minutes)]` is a `TypeFilterAttribute` instantiating `RateLimitFilter` (an `IAsyncActionFilter`). **The window unit is minutes**, so `[RateLimit(10, 1)]` = 10/min and `[RateLimit(3, 60)]` = 3/hour.
- The bucket key is `rl:{uid:<userId>|ip:<ip>}:{path}` — authenticated traffic is keyed by **user id** (an attacker rotating IPs gains nothing), anonymous traffic by IP (real IP thanks to forwarded headers).
- `RateLimiter` keeps a counter in `IMemoryCache` under a per-key lock; the TTL is re-applied on each increment. Exceeding the limit short-circuits with an empty **429**.
- In Development the cap is multiplied by 10 (`RateLimitFilter.DevelopmentMultiplier`) so E2E suites don't trip it.

Representative budgets (from the controllers): login 10/min, register 3/hour, refresh 30/min, hot forum reads 120/min, forum writes 10–20/min, reports 5/min, Stripe checkout and billing portal 10/hour, admin log download 10/min, upload-migration 2/min.

> [!WARNING]
> The limiter is in-process (`IMemoryCache` + local locks). It is correct for the current single-instance deployment; horizontal scaling requires moving the counter to a distributed store (Redis `INCR`+`EXPIRE`), as noted in the source.

## Global exception handling (RFC 7807)

`API Layer/Errors/GlobalExceptionHandler.cs` implements `IExceptionHandler` (registered with `AddProblemDetails()` + `AddExceptionHandler<>` and activated by `UseExceptionHandler()` at the very top of the pipeline). It replaces scattered controller try/catch:

| Exception | Status | Detail exposed |
|---|---|---|
| `UnauthorizedAccessException` | 401 | generic "authentication required" |
| `ArgumentException`, `InvalidOperationException` | 400 | `ex.Message` (business message, safe by convention) |
| anything else | 500 | generic message — implementation details never leak |

Every handled exception is logged (`LogWarning` for 4xx, `LogError` for 5xx) with method and path. Application services therefore signal validation failures by throwing `ArgumentException`/`InvalidOperationException` with a user-facing message, and signal auth failures with `UnauthorizedAccessException` (e.g. the Stripe webhook signature check).

> [!TIP]
> Because EF InMemory does not validate SQL translatability, a query that throws only on PostgreSQL surfaces to clients as a misleading 400 via this handler when the underlying failure is wrapped in `InvalidOperationException`. Exercise suspicious EF changes against a real database.

## Logging and audit logging

Two independent channels:

**System logging** — console logging at `Debug` minimum everywhere; in **Production only**, Serilog writes daily-rolling files to `App:SystemLogsPath` (`builder.Host.UseSerilog()` in `Program.cs`). `AdminLogsController` (`/api/admin/logs`) exposes archive download via `LogArchiveService`.

**Audit logging** — `Infrastructure/Services/External/Logger/`:

- `FileAuditLogger` (`IAuditLogger`) appends one JSON line per event to `App:LogsPath`/`audit-YYYY-MM-DD.jsonl` (semaphore-serialized appends). Each `AuditLogEntry` captures timestamp, action, user id, method, path, status, client IP, truncated user agent, optional message.
- `AsyncAuditLogger` (`IAsyncAuditLogger`) captures HTTP metadata **synchronously** (while `HttpContext` is alive) and enqueues the file write on the background task queue — used by application services for business events (`LOGIN`, `REFRESH`, role changes, freezes...).
- `AuditLogMiddleware` (`API Layer/Middleware/AuditLogMiddleware.cs`) automatically logs **every non-GET/HEAD/OPTIONS request** after the response, as `HTTP_{METHOD}`. The user id is resolved from claims or from `HttpContext.Items["AuditUserId"]` (set by `AuthController` so login/register are attributed even though the JWT was not yet present). Audit failures never fail the request.
- `AuditLogReader` backs the admin UI at `/api/admin/audit-logs`.

> [!NOTE]
> The middleware's ignore list contains `/api/hubs/` and `/api/stripe/webhook` — but the actual Stripe webhook route is `/api/donation/webhook` (`DonationController` uses `[Route("api/[controller]")]`). In practice, Stripe webhook POSTs **are** audit-logged (anonymous). The hub exclusion works as intended.

## Background task queue

`Infrastructure/Services/External/Worker/`:

- `BackgroundTaskQueue` (`IBackgroundTaskQueue`, singleton) — `ConcurrentQueue<Func<CancellationToken, Task>>` paired with a `SemaphoreSlim` signal (one release per enqueue; the consumer re-awaits on a transient miss instead of spinning).
- `QueuedHostedService` (a `BackgroundService`) dequeues and executes work items sequentially. A failing item is logged and **never** brings the worker down; `OperationCanceledException` during shutdown exits the loop gracefully.

Producers create their own DI scope inside the work item (a queued item outlives the request scope). Current producers: `AsyncAuditLogger` (audit writes), `SecurityService` (password-reset emails), `UserAccountService` (verification emails), `ContactService` (contact-form notification emails).

## Email (MailKit)

`Infrastructure/Services/External/Email/`:

- `EmailSender` (`IMailSender`) — real SMTP via MailKit (Hostinger mailbox in staging/production), configured from the `EmailSettings` options (`Host`, `Port`, `UseSSL`, `Username`, `Password`, `FromName`, `FromAddress`, `TimeoutSeconds`). TLS is **always required**: implicit TLS on 465 when `UseSSL=true`, mandatory STARTTLS otherwise; a channel that is not encrypted is refused before authentication. The sender is fixed by configuration (`FromAddress`, defaulting to the authenticated `Username`; `FromName`, defaulting to `App:Name`). A send is bounded by `TimeoutSeconds` and honours the background queue's cancellation token; there is no retry (a failure after DATA may already be delivered). Failures — SMTP not configured, invalid configuration, rejected address, network or server error — are logged without any credential and reported as `false`, never thrown.
- `EmailMessageBuilder` composes the MIME message: bare-mailbox validation of every address (no display name, list or CR/LF), header text flattened against injection, `multipart/alternative` with a text part generated by `EmailPlainText` (links keep their URL), `Message-Id` on the sender's domain. `OutgoingEmail.ReplyTo` carries third-party addresses: the contact form puts the visitor there, never in `From`.
- `EmailFormateur` composes the HTML bodies (account verification, password reset, contact notifications) and is unit-tested independently of SMTP.
- Sends are dispatched from the [background queue](#background-task-queue), keeping SMTP latency out of the request path.

## File uploads and storage layout

`Infrastructure/Services/External/Upload/` provides a layered stack:

- **`FileUploadService`** (`IFileUploadService`) — common validation and IO: extension allowlist per call-site, **magic-number signature checks** per extension, MIME-family cross-check against the client `Content-Type`, GUID file names, and a path-containment guard (the resolved path must stay under `wwwroot/uploads`).
- **`ImageProcessingService`** — generates **WebP derivatives** synchronously at upload via ImageSharp: a full-size WebP (quality 80, becomes the primary served URL) plus capped responsive widths, never upscaling; animated GIFs keep the original (the WebP encoder would drop animation). Failure falls back to the original file.
- **Domain services** — `IUserUploadService` (avatars), `ITutorialMediaUploadService`, `IForumMediaUploadService`, `IMessageMediaService` apply per-domain rules on top.

Storage layout, all under `wwwroot/uploads` (centralized in `UserUploadPaths` — no hard-coded paths elsewhere):

```
wwwroot/uploads/
├── forum-media/          # legacy public folders (pre per-user migration)
├── lesson-media/
├── profile-pictures/
├── messages/{convId}/    # legacy private message media
└── users/{userId}/       # current scheme (feature 40)
    ├── avatar/           # public  (static, whitelisted by regex)
    ├── forum/            # public  (static, whitelisted by regex)
    ├── lesson/           # public  (static, whitelisted by regex)
    └── messages/{convId}/ # PRIVATE (never static)
```

Path construction is injection-proof by design: every segment is either a validated positive integer or a constant label (`UserUploadPaths` throws on anything else); `uploads/users/_orphans` quarantines files with no identifiable owner after migration.

**Private message media auth-gating** — the static-file regex in `Program.cs` whitelists only `forum|lesson|avatar`; message media is served exclusively through `MessagingController`:

- `GET /api/messages/media/{ownerId}/{conversationId}/{fileName}` (current scheme) and `GET /api/messages/media/{conversationId}/{fileName}` (legacy) — both `[Authorize]`.
- `MessageMediaService.ResolveMediaAsync` verifies that the **caller and the file owner are both members of the conversation**, rejects composed file names (`Path.GetFileName(fileName) != fileName` → anti path-traversal), re-checks path containment, then returns a `PhysicalFile` result. `MessageMediaPath` converts stored relative paths to these gated URLs for both schemes.

`UploadReferenceScanner` cross-references stored files against database references; `AdminStorageController` (`/api/admin/storage`) exposes storage stats and orphan garbage collection, plus the one-shot `UploadMigrationService` (SUPER_ADMIN) that moved legacy folders into the per-user tree.

## SignalR hub and presence

- Single hub: `API Layer/Hubs/NotificationHb.cs` → `NotificationHub`, mapped at **`/api/hubs/notification`**, `[Authorize]` (the JWT cookie is picked up by the same `OnMessageReceived` hook as REST calls). `CustomUserIdProvider` maps connections to the `NameIdentifier` claim so services can target `Clients.User(userId)`.
- **`PresenceTracker`** (`API Layer/Hubs/Core/`, singleton) — lock-free `ConcurrentDictionary<int,int>` reference-counting connections per user (multiple tabs/devices). `Connect` returns true only on the *first* connection, `Disconnect` only on the *last* (CAS loop), so presence transitions fire exactly once.
- **`PresenceService`** (`Infrastructure/Services/Application/Messaging/PresenceService.cs`) — on transitions, persists `LastSeenAt` (own DI scope; the service is a singleton) and broadcasts `presence_changed` to the user's conversation partners. Broadcast failures are logged but never break connection setup.
- Server-to-client events: `notification_received` (`NotificationService`), `message_received` (`MessagingService`), `presence_changed` (`PresenceService`). Services check `IPresenceTracker.IsOnline` to decide between a live push and a persisted notification for offline catch-up.

> [!WARNING]
> Presence is in-memory and single-instance by design. Scaling out requires a Redis backplane plus a shared presence store (documented as the follow-up in `Program.cs`).

## Stripe integration

`API Layer/Controllers/Payments/DonationController.cs` + `Infrastructure/Services/Application/Payments/{StripeService,DonationService}.cs`:

- **Checkout** — `POST /api/donation/checkout` (anonymous or authenticated, 10/hour). Amount is bounded by `Stripe:MinAmountCents`/`MaxAmountCents`. Email handling is hardened: for authenticated users the client-supplied email is **ignored** (the account email is used); for anonymous donors the email is format-validated and **rejected if it belongs to an existing account**, preventing inbox pollution and `StripeCustomerId` hijacking via the webhook.
- **Webhook** — `POST /api/donation/webhook`:
  1. Early reject if the declared `Content-Length` exceeds **64 KB**; the body read is capped at the bound + 1 even without a trustworthy length (no unbounded buffering).
  2. `Stripe-Signature` is mandatory; `EventUtility.ConstructEvent` verifies it against `Stripe:WebhookSecret` (invalid signature → `UnauthorizedAccessException` → 401 via the global handler).
  3. **Idempotency** — the event id is checked against the `ProcessedStripeEvents` table; replays are acknowledged and skipped. After handling, the event id/type is persisted in the same `SaveChanges`.
  4. Handled events: `checkout.session.completed` (marks the `Donation` completed, captures customer/payment-intent/subscription ids), `customer.subscription.deleted`, `charge.refunded`.
- **Self-service** — `GET /api/donation/my-donations` (paged), `GET /api/donation/supporter-status`, `POST /api/donation/portal` (Stripe billing portal), all `[Authorize]`.

## Backend i18n resolution

`Infrastructure/Services/Application/I18n/`:

- `SupportedLanguages` — static registry of the **8 supported BCP-47 codes** (`zh-Hans`, `en` default, `es`, `fr`, `vi`, `ja`, `ko`, `uk`) with native/English names and a `Canonical()` normalizer (case-insensitive → canonical casing before any persistence). Adding a language is a code change, not a migration.
- `LanguageResolver` — the single resolution chain: **explicit choice** (`?lang=` query param, then `lang` cookie) → **user preference** (the `lang` JWT claim) → **`Accept-Language` negotiation** (quality-ranked; exact/alias match first — every Chinese variant including `zh-TW`/`zh-Hant` folds to `zh-Hans` — then neutral-culture fallback `fr-CA` → `fr`) → `en`.
- `ResolvedLanguageCultureProvider` plugs that chain into `RequestLocalization` as the **first** culture provider, so `CultureInfo.CurrentUICulture` reflects the effective language for every request. The middleware is registered *after* authentication precisely so the JWT claim is available.
- Exposed endpoints: `GET /api/i18n/languages` (switcher data) and `GET /api/i18n/detect` (first-load detection for the frontend). Content entities (`Topic.Language`, `Module/Lesson.Language`) store validated codes; the frontend mirror of the language list must be kept in sync (see [i18n.md](../domaines/i18n.md)).

---

[Documentation Hub](../README.md) · [API Reference](reference-api.md) · [Data Model](modele-de-donnees.md) · [Security](securite.md)
