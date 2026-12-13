[Documentation](../README.md) › Backend Architecture

# Backend Architecture

*For backend developers working on the ASP.NET Core API. ~20 min read.*

The backend is a single-deployable **ASP.NET Core (.NET 10)** API — a modular monolith organized along clean-architecture lines — backed by **PostgreSQL** via EF Core 10 / Npgsql. This page documents the runtime composition: layers, the exact middleware pipeline, authentication and authorization (including the draft visibility rule), rate limiting, error handling, logging/audit, background work, file storage, SignalR, the MCP gateway, backups, and server-side i18n. Email and Stripe are summarized here and detailed in their own pages.

> [!NOTE]
> Historical naming: the project file is `back-pvzf-modding/back-boiler-auth.csproj` and the root namespace is `BoilerplateJWT` — the API grew out of a JWT auth boilerplate. The folder name (`back-pvzf-modding/`) is the canonical reference used everywhere else.

## Table of contents

- [Solution and projects](#solution-and-projects)
- [Clean-architecture layers](#clean-architecture-layers)
- [Startup and dependency injection](#startup-and-dependency-injection)
- [Middleware pipeline (exact order)](#middleware-pipeline-exact-order)
- [Authentication and authorization](#authentication-and-authorization)
- [Draft visibility rule](#draft-visibility-rule)
- [Rate limiting](#rate-limiting)
- [Global exception handling (RFC 7807)](#global-exception-handling-rfc-7807)
- [Logging and audit logging](#logging-and-audit-logging)
- [Background task queue and hosted services](#background-task-queue-and-hosted-services)
- [Email](#email)
- [File uploads and storage layout](#file-uploads-and-storage-layout)
- [SignalR hub and presence](#signalr-hub-and-presence)
- [Stripe integration](#stripe-integration)
- [MCP server](#mcp-server)
- [Backups](#backups)
- [Backend i18n resolution](#backend-i18n-resolution)

## Solution and projects

| Project | Path | Role |
|---|---|---|
| API | `back-pvzf-modding/back-boiler-auth.csproj` | The whole backend: API layer, domain, infrastructure, EF migrations |
| Tests | `back-pvzf-modding.Tests/` | xUnit suite (EF Core InMemory provider), organized by domain — see [Tests](../qualite/tests.md) |

Key packages (see the `.csproj`): `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `BCrypt.Net-Next`, `MailKit`, `Stripe.net`, `SixLabors.ImageSharp`, `Serilog.AspNetCore` + `Serilog.Sinks.File`, `ModelContextProtocol.AspNetCore` (MCP server), `AWSSDK.S3` (backup bucket client).

## Clean-architecture layers

Three folders inside the single project, with dependencies flowing inward to `Domain`:

```mermaid
flowchart TB
    subgraph API["API Layer (back-pvzf-modding/API Layer)"]
        C["Controllers/<br/>(Admin, Forum, I18n, Moderation,<br/>Payments, Search, Seo, Support,<br/>Tutorial, Users)"]
        MCP["Mcp/<br/>gateway, token auth,<br/>tools, resources"]
        D["Dtos/"]
        H["Hubs/<br/>NotificationHub + presence core"]
        MW["Middleware/<br/>AuditLogMiddleware"]
        ERR["Errors/<br/>GlobalExceptionHandler, ApiError"]
    end

    subgraph DOM["Domain (back-pvzf-modding/Domain)"]
        ENT["Entities/ (Users, Forum, Tutorial,<br/>Payments, Support, AuthTokens,<br/>Mcp, Backups)"]
        AUTHZ["Authorization/<br/>Roles, ContentVisibility, ContentViewer,<br/>McpScopes, ClaimsPrincipalExtensions"]
        EN["Factories/ · Registry/"]
    end

    subgraph INF["Infrastructure (back-pvzf-modding/Infrastructure)"]
        DATA["Data/<br/>AppDbContext, Fluent configurations,<br/>enum converters, backup role provisioner"]
        REPO["Repositories/"]
        SVCA["Services/Application/<br/>(Admin incl. Backups, Forum, Friends, I18n,<br/>Mcp, Messaging, Moderation, Payments,<br/>Search, Seo, Support, Tutorial, Users)"]
        SVCE["Services/External/<br/>(Backup, Email, Logger, Notification,<br/>Upload, Worker)"]
        SVCS["Services/Security/<br/>(Auth, Email, Password,<br/>RateLimiting, Token)"]
    end

    C --> D
    C --> SVCA
    C --> SVCS
    MCP --> SVCA
    SVCA --> REPO
    SVCA --> DATA
    SVCA --> SVCE
    REPO --> DATA
    DATA --> ENT
    SVCA --> ENT
    C -.-> AUTHZ
    MCP -.-> AUTHZ
    SVCA -.-> AUTHZ
```

Conventions that hold across the codebase:

- **Controllers are thin** — validation attributes plus a single service call; EF access lives in `Infrastructure/Services/Application/*` (the DI registrations in `Program.cs` are explicit about this extraction). Business failures cross the boundary as `ServiceResult` / `ServiceResult<T>` (`API Layer/Dtos/ServiceRecord.cs`), mapped to HTTP codes by `ServiceResultHttpExtensions`: generic failure 400, `RateLimited` 429, `NotFound` 404 (also used for "exists but invisible to you", see [Draft visibility rule](#draft-visibility-rule)).
- **Domain holds the rules** — `Domain/Authorization/Roles.cs` is the single source of truth for role ranks and the `CanActOn` hierarchy rule; `ContentVisibility` is the single source of truth for draft visibility; `McpScopes` defines the MCP scope catalogue. Entities carry invariants, not persistence concerns.
- **Infrastructure is split three ways** — `Application` (use cases), `External` (I/O: email, files, hub pushes, audit files, background worker, backup archiving and S3 store), `Security` (JWT, refresh tokens, hashing, rate limiting).
- **One rule, many entry points** — services never read `HttpContext` to decide visibility: the entry layer (controller, MCP tool, job) builds a `ContentViewer` and passes it down. The MCP tools call the same application services as the controllers; none writes through `DbContext` directly.

## Startup and dependency injection

Everything is composed in `back-pvzf-modding/Program.cs` (the file reads top to bottom; the MCP and backup subsystems each expose one registration extension, `AddPvzfMcp` and `AddBackups`):

- **JSON contract** — `JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)`: all enums serialize as `snake_case` strings.
- **EF Core** — `AddDbContext<AppDbContext>` on `ConnectionStrings:DefaultConnection` (Npgsql).
- **JWT** — `App:JWTKey` / `App:JWTIssuer` / `App:JWTAudience` are mandatory, as is `App:LogsPath` (startup throws if missing); `JwtService` is registered as a singleton.
- **Lifetimes worth knowing** — `IPresenceTracker`, `IPresenceService`, `IRateLimiter`, `IBackgroundTaskQueue`, audit loggers, `ILanguageResolver`, `IStorageStatsService`, `ILogArchiveService`, `McpToolCatalog`, `McpResponder` and the backup services (`IBackupStore`, `IBackupArchiver`, `IBackupService`) are singletons; everything touching `AppDbContext` is scoped (including `IBackupStatusService`, `IMcpTokenService` and `McpContentReader`). `PresenceService` is a singleton that creates its own DI scopes per operation rather than capturing a connection scope.
- **Forwarded headers** — loopback is always trusted; additional proxy CIDR ranges come from `ForwardedHeaders:KnownNetworks` (the nginx of the Docker stack), `ForwardLimit = 1`.
- **CORS** — a single `AllowAngular` policy: origin = `App:BaseUrl` (default `http://localhost:4200`; plus `http://localhost:4000` in Development for Lighthouse runs against the SSR build), explicit method/header lists, `AllowCredentials()` (required for cookie auth).
- **Health** — `AddHealthChecks()` with no registered check: `/health/live` only proves the process answers (a database outage must not trigger restart loops).
- **`migrate` one-shot** — `dotnet ... migrate` (the `migrate` compose service) applies EF migrations, then `BackupRoleProvisioner.EnsureAsync` (read-only role for the infra-vps nightly backup, only when its password is configured), then exits before serving anything. See [Deployment](../exploitation/deploiement.md).
- **Development only** — pending EF migrations are applied at startup (`MigrateAsync`) and `DevelopmentSeeder` seeds a pre-verified E2E account. In Test/Production, migrations are run by the `migrate` one-shot / CI, never by the serving API.

> [!NOTE]
> The API publishes no interactive documentation: no OpenAPI/Swagger/Scalar package is referenced and no such endpoint is mapped. See [API Reference](reference-api.md) for the curated surface.

## Middleware pipeline (exact order)

Order matters and is deliberate; each step maps to a statement in `Program.cs`. Implicit routing is added by `WebApplication` ahead of everything below.

1. `UseExceptionHandler()` — first, so *everything* downstream is normalized by `GlobalExceptionHandler`.
2. `UseForwardedHeaders()` — `X-Forwarded-For`/`X-Forwarded-Proto` accepted **from trusted proxies only**, because the stack's nginx fronts Kestrel. Must run before anything that reads `Connection.RemoteIpAddress` (rate limiting, audit log, MCP gateway).
3. **Inline security-headers middleware** — `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, an API-grade CSP (`default-src 'none'; frame-ancestors 'none'`), and HSTS (1 year, `includeSubDomains`) in Production only.
4. **Static files, strictly scoped** — three `UseStaticFiles` branches for the legacy public folders (`/uploads/forum-media`, `/uploads/lesson-media`, `/uploads/profile-pictures`) plus a `UseWhen` branch gated by the compiled regex `^/uploads/users/\d+/(?:forum|lesson|avatar)/` for the per-user scheme. **`uploads/users/{id}/messages` is deliberately not matched** — private message media never leaves through static files (see [storage](#file-uploads-and-storage-layout)).
5. **MCP gateway** (`UsePvzfMcpGateway`, a `UseWhen` on `/api/mcp`) — kill switch, `Origin` check, body cap, MCP-token authentication and per-token rate limit, **before** CORS and the site's own auth (see [MCP server](#mcp-server)).
6. `UseCors("AllowAngular")`, then `SessionOriginGuardMiddleware` — a cookie-authenticated mutating request (or a hub request) whose `Origin`/`Referer` is not a site origin gets `403` (CSRF).
7. `MapHealthChecks("/health/live").ShortCircuit()` — the liveness probe is answered at routing time: no CORS, authentication or audit on probe traffic.
8. `MapHub<NotificationHub>("/api/hubs/notification")`, with `CloseOnAuthenticationExpiration`.
9. `UseAuthentication()` — JWT bearer, with `OnMessageReceived` reading the token from the access cookie and `OnTokenValidated` re-reading the account's role and frozen state from the database (15 s cache).
10. `UseAuthorization()`.
11. `UseRequestLocalization(...)` — placed **after** authentication so the `lang` JWT claim is available to `ResolvedLanguageCultureProvider` (inserted at position 0 of the providers).
12. `UseMiddleware<AuditLogMiddleware>()` — logs mutating requests after the response.
13. `MapControllers()` — per-action `[RateLimit]` filters then run inside MVC.
14. `MapPvzfMcp()` — the MCP endpoint at `/api/mcp`, `RequireAuthorization("McpToken")` and CORS disabled for it.

```mermaid
sequenceDiagram
    autonumber
    participant Cl as Client (via edge + nginx)
    participant EH as ExceptionHandler
    participant FH as ForwardedHeaders
    participant SH as Security headers
    participant SF as Static files (scoped)
    participant GW as MCP gateway (/api/mcp only)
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
    SF->>GW: /api/mcp: kill switch, Origin, size, token, rate
    GW->>CO: CORS policy AllowAngular
    CO->>AU: JWT from access cookie -> ClaimsPrincipal (role re-read)
    AU->>LO: resolve CurrentUICulture (query/cookie -> claim -> Accept-Language)
    LO->>AL: continue
    AL->>RL: [RateLimit(max, minutes)] per uid/IP + path
    RL->>CT: dispatch action
    CT-->>Cl: 200 JSON (snake_case enums)
    Note over EH,Cl: any unhandled exception -> RFC 7807 ProblemDetails<br/>(4xx: application message only, 5xx: generic)
    Note over AL: after response: non-GET requests appended<br/>to the JSONL audit log
```

## Authentication and authorization

### Token model

Implemented in `Infrastructure/Services/Security/Auth/` (`JwtService`, `RefreshService`, `AuthCookieNames`, `AuthCookieOptionsFactory`) and `API Layer/Controllers/Users/AuthController.cs`.

| Token | Cookie | Lifetime | Contents / storage |
|---|---|---|---|
| Access | `__Host-access_token` (`access_token` in Development) | 5 min (`ClockSkew` 30 s) | HS256 JWT: user id, email, role, `slug`, `lang` claims; the role is replaced on each request by the current one from the database |
| Refresh | `__Host-refresh_token` (`refresh_token` in Development) | 7 days, rotated, within an absolute session lifetime of 30 days (`Auth:SessionMaxAgeDays`) | 256-bit random hex (`HexaToken`); only its **SHA-256 hash** is stored (`TokenHasher`), one active token per user (unique index) |

Cookie names come from `AuthCookieNames`, attributes from `AuthCookieOptionsFactory`: `HttpOnly`, `Path=/`, `Secure` and the `__Host-` prefix outside Development, `SameSite=Strict` in production (`Lax` in dev). Tokens are **never** exposed to JavaScript; the JWT bearer handler reads the cookie via `JwtBearerEvents.OnMessageReceived`, which also makes the cookie work for SignalR connections. Issue and delete options must match exactly — `AuthController.Logout` uses the same factory so browsers actually drop the cookies.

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
    Note over S: normalized email, unified error for<br/>unknown / banned / wrong password (anti-enumeration)
    S->>S: BCrypt.Verify(password, hash)
    S->>R: rotate refresh token
    R->>DB: delete old RT, insert SHA-256(new RT)
    Note over R: unique-index race on concurrent login:<br/>purge + single retry (last login wins)
    S-->>A: AuthTokens (JWT + plain RT)
    A-->>B: Set-Cookie __Host-access_token (5 min) + __Host-refresh_token (7 d)<br/>body: { role }

    B->>A: POST /api/auth/refresh (__Host-refresh_token cookie)
    A->>S: RefreshAsync(cookie value)
    S->>DB: find user by SHA-256(token)
    Note over S: rejects missing / expired / banned<br/>with one unified message
    S->>R: rotate (delete-then-insert, race-tolerant:<br/>concurrent delete -> detach and continue)
    A-->>B: fresh cookie pair
```

`POST /api/auth/logout` revokes the presented refresh token and deletes both cookies; `RefreshService.RevokeAllForUserAsync` (bulk `ExecuteDelete`) backs the "log out everywhere" admin/security paths.

A second, separate authentication scheme exists only for the MCP endpoint (`McpToken`, bearer `pvzfmcp_...` tokens): the session cookie is never read on `/api/mcp`. See [MCP server](#mcp-server).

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

- **Policies** are comma-joined role lists used with `[Authorize(Roles = ...)]`: `ModdeurPolicy` (MODDEUR+ADMIN+SUPER_ADMIN — tutorial authoring; MODERATEUR is not included), `ModerationPolicy` (MODERATEUR+ADMIN+SUPER_ADMIN), `AdminPolicy` (ADMIN+SUPER_ADMIN). Two endpoint groups are `SUPER_ADMIN` only: the upload migration (`AdminStorageController`) and the whole backups controller.
- **`CanActOn(actor, target)`** — privileged mutation (role change, freeze, delete) requires the actor to **strictly outrank** the target: an ADMIN cannot act on another ADMIN. Enforced in admin/moderation services, not in attributes.
- **`PublicRole(role)`** — public profiles flatten every role except `MODDEUR` down to `USER`, so the privileged hierarchy is never disclosed to visitors.
- **Account freeze** — moderation swaps the role to `BANNED` while retaining `PreviousRole`, `FrozenAt`, `FrozenReason` for restoration and audit; banned users are rejected at both login and refresh with the same anti-enumeration message.
- **Audit-log scoping** — `AuditLogVisibility` (shared by the admin API and the MCP server): a non-SUPER_ADMIN never reads a SUPER_ADMIN's trail (filtered out, or refused when requested explicitly).

> [!WARNING]
> `[Authorize]` attributes are **cumulative** in ASP.NET Core. `AdminController` carries `[Authorize(Roles = Roles.AdminPolicy)]` at class level, so the method-level `ModerationPolicy` attributes on its user-content inspection actions (`users/{id}/messages`, `/media`, `/media/file`, `/conversations`...) do not widen access: the effective requirement is ADMIN+ (both must pass). MODERATEUR accounts reach moderation through `ModerationController` and `AdminReportsController`, whose class-level policy is `ModerationPolicy`.

## Draft visibility rule

Modules, lessons (tutorials) and forum topics have a status (`ContentStatus` / `TopicStatus`: `draft`, `published`, `archived`). One rule, implemented once in `Domain/Authorization/ContentVisibility.cs`, governs who can see, list, edit, export or duplicate non-published content.

| Viewer | Sees |
|---|---|
| Anonymous | published content only |
| Authenticated user (any role below ADMIN, including MODDEUR and MODERATEUR) | published content + **their own** non-published content (`AuthorId == userId`) |
| ADMIN / SUPER_ADMIN (`ContentViewer.IsAdmin`) | everything |

Details:

- **Lessons inherit module visibility** — a lesson is visible only if the lesson *and* its module are visible to the viewer (a published lesson inside someone else's draft module stays hidden).
- **Archived is treated like draft** — only the author and ADMIN+ see it.
- **Soft-deleted topics** — the topic predicates also require `!IsDeleted` for every non-admin viewer, author included: a topic removed by moderation stays reachable only by ADMIN+ (otherwise its comments, reactions, votes and translation links would stay reachable by id).
- **Invisible = nonexistent** — a draft of a third party yields `ServiceResult.NotFound` (HTTP 404, or `null` mapped to 404), never 403, so existence is not disclosed. Draft views are not counted (`TopicController.GetBySlug` skips `IncrementView` unless the topic is published).
- **Where it lives** — `ContentVisibility.Modules / Lessons / Topics(ContentViewer)` return EF-translatable `Expression<Func<T,bool>>` predicates (column comparisons only), applied with `Where(...)` on the source query, never in memory. `ContentViewer` (`UserId?`, `Role`) is built by the entry layer (`ContentViewer.From(User)`, `ContentViewer.Of(id, role)`, `ContentViewer.Anonymous`); services never read `HttpContext` for this.
- **Opt-in drafts on read endpoints** — `includeDrafts=true` on `GET /api/tutorial/modules`, `/modules/{slug}` and `/lessons/{slug}` adds the viewer's *visible* non-published items; without it the response is the public view even for the author. `GET /api/topics?mine=true` lists the caller's own topics, drafts included (optionally filtered by `status`).
- **Always the public view, whatever the caller** — surfaces meant for everyone use `ContentViewer.Anonymous` regardless of who asks: the topic list without `mine`, `ListByAuthor` (public profile), `SearchService` (lessons and topics), `SeoInventoryService` (sitemap inventory), report-target resolution, topic translation links on the public side, and lesson/draft counters.

Coverage (every access path funnels through the same predicates):

| Path | Mechanism |
|---|---|
| Tutorial controllers (list, detail, versions, restore, reorder, export/import, duplicate, progress) | `ModuleService`, `LessonService`, `LessonVersioningService`, `ModuleExportService`, `ModuleImportService`, `ModuleDuplicationService`, `ProgressService` apply `ContentVisibility` |
| Forum (topics, comments, reactions, votes, reports, translations, pin/lock/publish) | `TopicQueryService`, `TopicService`, `TopicControlService`, `TopicTranslationService`, `CommentService`, `ReactionService`, `VoteService`, `ReportService` |
| Moderation (hide/unhide) | `ModerationService`: a MODERATEUR cannot reach a third party's draft (404) |
| Admin dashboards and inspection | `AdminModerationService` (viewer-scoped); the `teamDrafts` queue in `AdminContentService` is ADMIN+ only |
| Search, sitemap inventory | anonymous predicates |
| MCP tools | `McpContentReader` passes the **token owner's** identity to the same services; the AI therefore sees exactly what its administrator sees |

## Rate limiting

`Infrastructure/Services/Security/RateLimiting/` — attribute-based, per-endpoint:

- `[RateLimit(maxRequests, minutes)]` is a `TypeFilterAttribute` instantiating `RateLimitFilter` (an `IAsyncActionFilter`). **The window unit is minutes**, so `[RateLimit(10, 1)]` = 10/min and `[RateLimit(3, 60)]` = 3/hour. It can be declared on the class or on the action.
- The bucket key is `rl:{uid:<userId>|ip:<ip>}:{path}` — authenticated traffic is keyed by **user id** (an attacker rotating IPs gains nothing), anonymous traffic by IP (real IP thanks to forwarded headers).
- `RateLimiter` keeps a counter in `IMemoryCache` under a per-key lock; the TTL is re-applied on each increment. Exceeding the limit short-circuits with an empty **429** (no `Retry-After`).
- In Development the cap is multiplied by 10 (`RateLimitFilter.DevelopmentMultiplier`) so E2E suites don't trip it.
- The same `IRateLimiter` also backs the MCP gateway (per-token request budget, per-IP authentication-failure budget), which answers 429 with `Retry-After: 60`.

Representative budgets (from the controllers): login 10/min, register 3/hour, refresh 30/min, hot reads 120/min, forum writes 10–20/min, reports 5/min, contact form 5/hour, Stripe checkout and billing portal 10/hour, admin log download 10/min, upload-migration 2/min, manual backup trigger 4/hour. Per-endpoint budgets are listed in the [API Reference](reference-api.md).

> [!WARNING]
> The limiter is in-process (`IMemoryCache` + local locks). It is correct for the current single-instance deployment; horizontal scaling requires moving the counter to a distributed store (Redis `INCR`+`EXPIRE`), as noted in the source.

## Global exception handling (RFC 7807)

`API Layer/Errors/GlobalExceptionHandler.cs` implements `IExceptionHandler` (registered with `AddProblemDetails()` + `AddExceptionHandler<>` and activated by `UseExceptionHandler()` at the very top of the pipeline). It replaces scattered controller try/catch:

| Exception | Status | Detail exposed |
|---|---|---|
| `BadHttpRequestException` | its own status (e.g. 413) | generic "invalid request" |
| `UnauthorizedAccessException` | 401 | generic "authentication required" |
| `PaymentsUnavailableException` | 503 | generic "donations temporarily unavailable" (the missing Stripe setting is logged, never returned) |
| `ArgumentException`, `InvalidOperationException` **raised by application code** | 400 | `ex.Message` (business message) |
| `ArgumentException` raised by the framework | 400 | generic "invalid request" |
| anything else (including a framework `InvalidOperationException`) | 500 | generic message — implementation details never leak |

Only a message raised by the application is relayed (`IsRaisedByApplication`, based on the exception's origin assembly; fail-closed): a framework exception message describes the implementation (EF copies the LINQ tree of an untranslatable query, entities and columns included) and signals a server bug, not invalid input.

Every handled exception is logged (`LogWarning` for 4xx, `LogError` for 5xx) with method and path. Application services therefore either return a `ServiceResult` for expected business outcomes, or signal validation failures by throwing `ArgumentException`/`InvalidOperationException` with a user-facing message, and auth failures with `UnauthorizedAccessException` (e.g. the Stripe webhook signature check).

> [!TIP]
> Because EF InMemory does not validate SQL translatability, a query that throws only on PostgreSQL surfaces as a generic 500 through this handler (the framework message is logged, never returned). Exercise suspicious EF changes against a real database.

## Logging and audit logging

Two independent channels:

**System logging** — console logging at `Debug` minimum in Development only (`Information` elsewhere); in **Production only**, Serilog writes to the console **and** to daily-rolling files at `App:SystemLogsPath` (`LogRedaction.ConfigureProduction`; in containers the console is the channel the host collector reads). Outside Development, the `Microsoft.AspNetCore` and `HttpClient` categories, which log request URLs, are raised to `Warning` (`LogRedaction.Apply`), and logged paths mask e-mail segments. `AdminLogsController` (`/api/admin/logs`) exposes archive download via `LogArchiveService`.

**Audit logging** — `Infrastructure/Services/External/Logger/`:

- `FileAuditLogger` (`IAuditLogger`) appends one JSON line per event to `App:LogsPath`/`audit-YYYY-MM-DD.jsonl` (semaphore-serialized appends). Each `AuditLogEntry` captures timestamp, action, user id, method, path, status, client IP, truncated user agent, optional message.
- `AsyncAuditLogger` (`IAsyncAuditLogger`) captures HTTP metadata **synchronously** (while `HttpContext` is alive) and enqueues the file write on the background task queue — used by application services for business events (`LOGIN`, `REFRESH`, role changes, freezes...).
- `AuditLogMiddleware` (`API Layer/Middleware/AuditLogMiddleware.cs`) automatically logs **every non-GET/HEAD/OPTIONS request** after the response, as `HTTP_{METHOD}`. The user id is resolved from claims or from `HttpContext.Items["AuditUserId"]` (set by `AuthController` so login/register are attributed even though the JWT was not yet present). Audit failures never fail the request.
- MCP events (`McpAudit`: authentication failure, rate limit, tool calls with a token tag) and admin backup triggers (`ADMIN_BACKUP_TRIGGERED`) go through the same logger.
- `AuditLogReader` backs the admin UI at `/api/admin/audit-logs`, filtered by `AuditLogVisibility`.

> [!NOTE]
> The middleware ignores `/api/hubs/` and the Stripe webhook route `/api/donation/webhook`; webhook outcomes are recorded as business audit entries by `StripeService` (`DONATION_*`).

## Background task queue and hosted services

`Infrastructure/Services/External/Worker/`:

- `BackgroundTaskQueue` (`IBackgroundTaskQueue`, singleton) — `ConcurrentQueue<Func<CancellationToken, Task>>` paired with a `SemaphoreSlim` signal (one release per enqueue; the consumer re-awaits on a transient miss instead of spinning).
- `QueuedHostedService` (a `BackgroundService`) dequeues and executes work items sequentially. A failing item is logged and **never** brings the worker down; `OperationCanceledException` during shutdown exits the loop gracefully.

Producers create their own DI scope inside the work item (a queued item outlives the request scope). Current producers: `AsyncAuditLogger` (audit writes), `SecurityService` (password-reset emails), `UserAccountService` (verification emails), `ContactService` (contact-form notification emails).

Second hosted service: `BackupScheduler` (nightly application backup pass, see [Backups](#backups)). It exits immediately when `Backup:Enabled` is false or the configuration is incomplete; the API starts regardless.

## Email

Transactional email (account verification, password reset, contact-form notifications) is sent through MailKit by `EmailSender` (`IMailSender`), always from the background queue. SMTP is optional at startup and validated at send time; TLS is mandatory (implicit TLS on 465 or STARTTLS), the sender address is configurable, and internationalized domains are handled (punycode). Failures are logged without credentials and never thrown. Full design, configuration and templates: [E-mails](../domaines/e-mails.md). Variables: [Environment variables](../demarrage/variables-environnement.md).

## File uploads and storage layout

`Infrastructure/Services/External/Upload/` provides a layered stack:

- **`FileUploadService`** (`IFileUploadService`) — common validation and IO: extension allowlist per call-site, **magic-number signature checks** per extension, MIME-family cross-check against the client `Content-Type`, GUID file names, and a path-containment guard (the resolved path must stay under `wwwroot/uploads`). Images are identified from their header before any write (pixel budget of `ImageDecodeGuard`, refusal = nothing stored) and, when they carry private metadata, re-encoded in their own format by `ImageMetadataScrubber` (EXIF/GPS, XMP, IPTC, PNG text, GIF comments removed, orientation applied); written through a temporary file then moved.
- **`ImageProcessingService`** — generates **WebP derivatives** synchronously at upload via ImageSharp: a full-size WebP (quality 80, becomes the primary served URL) plus capped responsive widths, never upscaling; an animated image (GIF, WebP) is served exactly as uploaded, with no derivatives and no `srcset` (the WebP encoder is static and would keep only the first frame). Failure falls back to the original file. Derivatives are written without metadata; every decode waits for one of the 2 slots of the singleton `ImageDecodeGuard`.
- **Domain services** — `IUserUploadService` (avatars: each upload gets a versioned name `{id}_pdp_{guid}.<ext>`, so a replacement never overwrites the avatar being served; the previous file and its derivatives are deleted by the caller only once the new path is saved, best-effort), `ITutorialMediaUploadService`, `IForumMediaUploadService`, `IMessageMediaService` apply per-domain rules on top.

Storage layout, all under `wwwroot/uploads` (centralized in `UserUploadPaths` — no hard-coded paths elsewhere):

```
wwwroot/uploads/
├── forum-media/          # legacy public folders (pre per-user migration)
├── lesson-media/
├── profile-pictures/
├── messages/{convId}/    # legacy private message media
└── users/{userId}/       # current scheme
    ├── avatar/           # public  (static, whitelisted by regex)
    ├── forum/            # public  (static, whitelisted by regex)
    ├── lesson/           # public  (static, whitelisted by regex)
    └── messages/{convId}/ # PRIVATE (never static)
```

Path construction is injection-proof by design: every segment is either a validated positive integer or a constant label (`UserUploadPaths` throws on anything else); `uploads/users/_orphans` quarantines files with no identifiable owner after migration.

**Private message media auth-gating** — the static-file regex in `Program.cs` whitelists only `forum|lesson|avatar`; message media is served exclusively through `MessagingController`:

- `GET /api/messages/media/{ownerId}/{conversationId}/{fileName}` (current scheme) and `GET /api/messages/media/{conversationId}/{fileName}` (legacy) — both `[Authorize]`.
- `MessageMediaService.ResolveMediaAsync` verifies that the **caller and the file owner are both members of the conversation**, rejects composed file names (`Path.GetFileName(fileName) != fileName` → anti path-traversal), re-checks path containment, then returns a `PhysicalFile` result. `MessageMediaPath` converts stored relative paths to these gated URLs for both schemes.

`UploadReferenceScanner` cross-references stored files against database references; `AdminStorageController` (`/api/admin/storage`) exposes storage stats and orphan garbage collection, plus the one-shot `UploadMigrationService` (SUPER_ADMIN) that moved legacy folders into the per-user tree. In deployed environments nginx routes `/uploads` to Kestrel (see [Deployment](../exploitation/deploiement.md)).

## SignalR hub and presence

- Single hub: `API Layer/Hubs/NotificationHb.cs` → `NotificationHub`, mapped at **`/api/hubs/notification`**, `[Authorize]` (the JWT cookie is picked up by the same `OnMessageReceived` hook as REST calls). `CustomUserIdProvider` maps connections to the `NameIdentifier` claim so services can target `Clients.User(userId)`.
- **`PresenceTracker`** (`API Layer/Hubs/Core/`, singleton) — lock-free `ConcurrentDictionary<int,int>` reference-counting connections per user (multiple tabs/devices). `Connect` returns true only on the *first* connection, `Disconnect` only on the *last* (CAS loop), so presence transitions fire exactly once.
- **`PresenceService`** (`Infrastructure/Services/Application/Messaging/PresenceService.cs`) — on transitions, persists `LastSeenAt` (own DI scope; the service is a singleton) and broadcasts `presence_changed` to the user's conversation partners. Broadcast failures are logged but never break connection setup.
- Server-to-client events: `notification_received` (`NotificationService`), `message_received` (`MessagingService`), `presence_changed` (`PresenceService`). Services check `IPresenceTracker.IsOnline` to decide between a live push and a persisted notification for offline catch-up.

> [!WARNING]
> Presence is in-memory and single-instance by design. Scaling out requires a Redis backplane plus a shared presence store (documented as the follow-up in `Program.cs`).

## Stripe integration

Donations use Stripe Checkout, a signature-verified and idempotent webhook (`POST /api/donation/webhook`, 64 KB body cap, `ProcessedStripeEvents` ledger), the billing portal and supporter status. Code: `API Layer/Controllers/Payments/DonationController.cs` and `Infrastructure/Services/Application/Payments/{StripeService,DonationService}.cs`. Flow, hardening rules (email handling for anonymous donors), handled events and configuration keys: [Payments](../domaines/paiements.md).

## MCP server

Administrators can connect an AI client (any MCP client) to the site. The server uses the official C# SDK (`ModelContextProtocol.AspNetCore`) over **stateless Streamable HTTP** at `POST /api/mcp`; the AI acts as the administrator who issued the token. Code: `API Layer/Mcp/` (gateway, token authentication handler, tool classes, resources) and `Infrastructure/Services/Application/Mcp/` (`McpTokenService`, `McpOptions`, IP allow-list).

- **Disabled by default** — `Mcp:Enabled` (compose: `MCP_ENABLED`); when off, the endpoint answers 404 while token management in the admin UI stays available.
- **Gateway (`McpGatewayMiddleware`)**, before CORS and site authentication: kill switch (404) → `Origin` validation against `Mcp:AllowedOrigins` (403) → body-size cap (413) → MCP-token authentication only (401, failures budgeted per IP) → per-token rate limit (429, `Retry-After: 60`). The resulting principal replaces any cookie principal.
- **Tokens** — `McpAccessToken` entity (`pvzfmcp_...` secret shown once, only its SHA-256 hash stored, mandatory expiry, optional IP/CIDR allow-list, read-only flag, revocation, usage counters). Effective scopes (`McpScopes`: tutorial, media, forum, moderation, users, analytics, audit; read/write/publish) are recomputed on every request from the owner's **current** role: demotion, freeze or deletion makes a token inert.
- **Administration API** — `api/admin/mcp/*` (`AdminMcpController`, `AdminPolicy`): config, token list/create/revoke, per-token usage.
- **Safety** — tools go through the application services (same validation, audit and [draft visibility](#draft-visibility-rule) as the UI); content created by an AI is a draft until a publish tool/scope is used; tool results wrap site data in `<untrusted-data>` tags against prompt injection.

Full design, scopes, client setup and threat model: [MCP](../MCP.md).

## Backups

Two complementary mechanisms (details and restore runbook in [Backups](../SAUVEGARDES.md)):

- **infra-vps nightly backup** (outside the API): `pg_dump | restic` to off-host storage, journaled in the `backup_run` table (`BackupRun` entity, written by its container under a dedicated insert-only role; the API only reads it). The read-only role is provisioned by the `migrate` one-shot (`BackupRoleProvisioner`), never by an EF migration, and only when its password is configured.
- **Application archives** (`Infrastructure/Services/Application/Admin/Backups/` + `External/Backup/`): media (and, on demand or via `Backup:NightlyDatabase`, the database) archived, **encrypted client-side with `age`** to a public recipient (the decryption identity never lives on the host) and uploaded to an S3-compatible bucket (Scaleway). `BackupScheduler` runs the nightly pass at `Backup:ScheduleHourUtc` (default 3, after the infra-vps pass at 2 UTC); retention (`Backup:RetentionDays`, default 30) prunes old archives but always keeps the latest of each content. Everything is inert without bucket, key, age recipient and environment configuration.
- **Admin tab** — `AdminBackupsController` (`/api/admin/backups`, **SUPER_ADMIN only**): `GET` status (journal of the last 30 `backup_run` rows, bucket archives, in-memory pass state, lateness after `Backup:LateAfterHours`) and `POST run` (manual snapshot database + media in the background; 202, or 409 if busy or not configured; 4/hour; audited as `ADMIN_BACKUP_TRIGGERED`). No download or restore through the API.

## Backend i18n resolution

`Infrastructure/Services/Application/I18n/`:

- `SupportedLanguages` — static registry of the **8 supported BCP-47 codes** (`zh-Hans`, `en` default, `es`, `fr`, `vi`, `ja`, `ko`, `uk`) with native/English names and a `Canonical()` normalizer (case-insensitive → canonical casing before any persistence). Adding a language is a code change, not a migration.
- `LanguageResolver` — the single resolution chain: **explicit choice** (`?lang=` query param, then `lang` cookie) → **user preference** (the `lang` JWT claim) → **`Accept-Language` negotiation** (quality-ranked; exact/alias match first — every Chinese variant including `zh-TW`/`zh-Hant` folds to `zh-Hans` — then neutral-culture fallback `fr-CA` → `fr`) → `en`.
- `ResolvedLanguageCultureProvider` plugs that chain into `RequestLocalization` as the **first** culture provider, so `CultureInfo.CurrentUICulture` reflects the effective language for every request. The middleware is registered *after* authentication precisely so the JWT claim is available.
- Exposed endpoints: `GET /api/i18n/languages` (switcher data) and `GET /api/i18n/detect` (first-load detection for the frontend). Content entities (`Topic.Language`, `Module/Lesson.Language`) store validated codes; the frontend mirror of the language list must be kept in sync (see [i18n](../domaines/i18n.md)).

---

*Last verified against commit `d9c40d6`.*


[Documentation](../README.md) · [API Reference](reference-api.md) · [Data Model](modele-de-donnees.md) · [Security](securite.md) · [MCP](../MCP.md) · [Backups](../SAUVEGARDES.md)
