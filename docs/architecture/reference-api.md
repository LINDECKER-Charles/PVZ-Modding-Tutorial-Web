[Documentation Hub](../README.md) › API Reference

# API Reference

*For API consumers and backend developers. ~10 min read.*

A curated overview of the HTTP API exposed by `back-pvzf-modding/` — conventions first, then one table per feature area. This page is **not** an exhaustive endpoint-by-endpoint contract; for exact request/response shapes, read the controller and its DTOs (`back-pvzf-modding/API Layer/Controllers/...` and `API Layer/Dtos/...`).

> [!NOTE]
> `Swashbuckle.AspNetCore` (Swagger) and `Scalar.AspNetCore` are referenced by the project for interactive API docs in development, but no documentation endpoint is currently mapped in `back-pvzf-modding/Program.cs`. Until that wiring lands, the controllers and DTOs are the authoritative contract.

## Conventions

### Base path and transport

- Every endpoint lives under **`/api`** (controllers use `[Route("api/...")]`). In deployed environments nginx routes `/api` to the .NET service, `/api/hubs` over a WebSocket upgrade, and `/uploads` to the same service. A `/health/live` endpoint (outside `/api`, used by container healthchecks) reports process liveness.
- Request/response bodies are JSON. **Enums serialize as `snake_case` strings** (`JsonStringEnumConverter` with `SnakeCaseLower` in `Program.cs`).
- Uploads use `multipart/form-data` (`IFormFile`); gated media downloads return the raw file (`PhysicalFile`).

### Authentication

- Auth is **cookie-based**: `access_token` (JWT, 5 min) and `refresh_token` (7 days), both `HttpOnly`. Clients must send credentials (`withCredentials` / `credentials: "include"`); there is no `Authorization: Bearer` flow for the SPA, although the JWT bearer handler would accept one.
- On `401`, call `POST /api/auth/refresh` (rotates both cookies) and replay. The Angular interceptor centralizes this; any other client must implement the same single-shared-refresh discipline.
- Three authorization levels appear in the tables below:
  - **anonymous** — no cookie required;
  - **user** — `[Authorize]`, any authenticated non-banned account;
  - **policy** — `[Authorize(Roles = ...)]` with `ModdeurPolicy` (MODDEUR/ADMIN/SUPER_ADMIN), `ModerationPolicy` (MODERATEUR/ADMIN/SUPER_ADMIN) or `AdminPolicy` (ADMIN/SUPER_ADMIN). Hierarchy-sensitive mutations additionally enforce `Roles.CanActOn` (strict outrank) in the service layer.

### Errors

- Unhandled/business exceptions are normalized to **RFC 7807 `ProblemDetails`** by `GlobalExceptionHandler`: `401` for auth failures, `400` for validation (`detail` carries the business message), `500` with a generic message (never internals). `instance` echoes the request path.
- Some early-return paths (notably auth endpoints) respond with a plain `{ "message": "..." }` body instead of `ProblemDetails` — treat both shapes as possible on 4xx.
- Validation failures from `[ApiController]` model binding return the standard ASP.NET `ValidationProblemDetails`.

### Rate limiting

- Endpoints are budgeted with `[RateLimit(max, minutes)]` — keyed per **user id** when authenticated, per **IP** otherwise, scoped to the path. Exceeding the budget returns an **empty `429`** with no `Retry-After` header; back off and retry.
- Typical budgets: hot reads 120/min, writes 10–30/min, login 10/min, register 3/hour, Stripe checkout/portal 10/hour. Development relaxes all caps ×10.

### Pagination

List endpoints use `limit` / `offset` query parameters and return a `PagedResult<T>` (`API Layer/Dtos/PagedResult.cs`):

```json
{
  "items": [],
  "total": 123,
  "limit": 20,
  "offset": 0
}
```

### Language

- The effective request language is resolved as: `?lang=` query param → `lang` cookie → JWT `lang` claim → `Accept-Language` → `en`. It drives localized server output (e.g. notification text keys).
- Content endpoints that filter by content language take an explicit parameter instead (e.g. `language` on `/api/search`); topics and lessons are mono-language entities.
- `GET /api/i18n/languages` lists the 8 supported codes; `GET /api/i18n/detect` returns the resolved language for the current request.

## Feature areas

### Users and authentication

| Controller (`API Layer/Controllers/Users/`) | Route group | Auth | Purpose |
|---|---|---|---|
| `AuthController` | `/api/auth` | anonymous (`GET /` me: user) | `login`, `refresh`, `logout`, `register`; sets/rotates/clears the cookie pair |
| `UserController` | `/api/user` | user (public profile endpoints: anonymous) | Own profile CRUD (`PATCH` identity/`slug`/`visibility`/`language`), avatar upload + derivatives (`pdp`), email verification, account deletion, `GET /public/{slug}` + `/public/{slug}/pdp` |
| `SecurityController` | `/api/security` | anonymous (password change: user) | Password reset request/confirm, email availability check |
| `FriendController` | `/api/friend` | user | Friend requests (send/accept/decline/block), friend list |
| `MessagingController` | `/api/messages` | user | Conversations, 1:1 messages, unread state, media upload, **auth-gated media download** (`GET /media/{ownerId}/{convId}/{file}` — membership-checked, never static) |
| `NotificationController` | `/api/notifications` | user | List, mark-read, delete persisted notifications (live push via SignalR) |

### Tutorial

| Controller (`API Layer/Controllers/Tutorial/`) | Route group | Auth | Purpose |
|---|---|---|---|
| `ModuleController` | `/api/tutorial/modules` | read: anonymous–user / write: `ModdeurPolicy` (delete: `AdminPolicy`) | Module CRUD, ordering, publication workflow |
| `LessonController` | `/api/tutorial` | read: anonymous–user / write: `ModdeurPolicy` (delete: `AdminPolicy`) | Lesson CRUD with ordered content blocks, draft/publish/archive, version history + restore |
| `ProgressController` | `/api/tutorial` | user | Per-user lesson progress (seen/done) and curriculum aggregates |
| `ModuleTransferController` | `/api/tutorial/modules` | `ModdeurPolicy` | Module JSON export/import and duplication |

### Forum

| Controller (`API Layer/Controllers/Forum/`) | Route group | Auth | Purpose |
|---|---|---|---|
| `TopicController` | `/api/topics` | read: anonymous / write: user / pin-lock: `AdminPolicy` | Topic CRUD, publish, vote, accept-answer, save, report, translation-group linking |
| `CommentController` | `/api/topics/{id}/comments`, `/api/comments` | read: anonymous / write: user | Threaded comments (create/edit/soft-delete), per-comment report |
| `ReactionController` | `/api/reactions` | user | Add/remove reactions on topics and comments |
| `ForumCategoryController` | `/api/forum-categories` | read: anonymous / manage: `AdminPolicy` | Category listing and administration |
| `ForumMediaController` | `/api/forum` | user | Image upload for markdown embedding (WebP derivatives generated at upload) |

### Admin

All admin controllers live in `API Layer/Controllers/Admin/` and require `AdminPolicy` unless noted.

| Controller | Route group | Auth | Purpose |
|---|---|---|---|
| `AdminController` | `/api/admin` | `AdminPolicy` (user-content inspection endpoints: `ModerationPolicy`) | User search/detail/edit, role changes (`CanActOn`-guarded), account deletion, per-user content/messages/media/conversations inspection |
| `AdminStatsController` | `/api/admin/stats` | `AdminPolicy` | KPIs and traffic analytics (60 s internal cache) |
| `AdminStorageController` | `/api/admin/storage` | `AdminPolicy` (upload migration: `SUPER_ADMIN`) | Storage explorer, orphaned-upload garbage collection, one-shot per-user upload migration |
| `AdminLogsController` | `/api/admin/logs` | `AdminPolicy` | System log archive download |
| `AdminAuditLogController` | `/api/admin/audit-logs` | `AdminPolicy` | Query the JSONL audit trail |
| `AdminContactController` | `/api/admin/contact` | `AdminPolicy` | Contact-form inbox triage |
| `AdminReportsController` | `/api/admin/reports` | `ModerationPolicy` | Report queue (open → resolved/rejected) for topics, comments, messages |

### Moderation

| Controller | Route group | Auth | Purpose |
|---|---|---|---|
| `ModerationController` (`API Layer/Controllers/Moderation/`) | `/api/moderation` | `ModerationPolicy` | Content masking (`topics/{id}/hide|unhide`, `comments/{id}/hide|unhide`) and account freeze/unfreeze (`users/{id}/freeze`) — distinct from deletion and from admin user management; all actions `CanActOn`-guarded |

### Payments

| Controller | Route group | Auth | Purpose |
|---|---|---|---|
| `DonationController` (`API Layer/Controllers/Payments/`) | `/api/donation` | mixed | `POST /checkout` (anonymous or user, amount-bounded), `POST /webhook` (Stripe signature-verified, 64 KB cap, idempotent via `ProcessedStripeEvents`), `GET /my-donations` (user, paged), `GET /supporter-status` (user), `POST /portal` (user, Stripe billing portal) |

### Search, i18n, contact, SEO

| Controller | Route group | Auth | Purpose |
|---|---|---|---|
| `SearchController` (`.../Search/`) | `/api/search` | anonymous | Unified full-text search over topics, lessons, users — `q`, `scope`, `language`, `limit` query params; drafts/archived/deleted excluded for the public |
| `I18nController` (`.../I18n/`) | `/api/i18n` | anonymous | `GET /languages` (supported-language registry), `GET /detect` (resolved language for this request) |
| `ContactController` (`.../Support/`) | `/api/contact` | anonymous | Public contact-form submission (admin notification email queued in background) |
| `SeoController` (`.../Seo/`) | `/api/seo` | anonymous | Published-content inventory (slugs, languages, translation groups) consumed by the SSR server to build `/sitemap.xml` |

## Real-time (SignalR)

Not REST, but part of the API surface: the single hub at **`/api/hubs/notification`** (`API Layer/Hubs/NotificationHb.cs`), authenticated via the same `access_token` cookie. Server-to-client events: `notification_received`, `message_received`, `presence_changed`. See [backend.md](backend.md#signalr-hub-and-presence) for presence semantics.

## Static media

Public uploads are served directly (no `/api` prefix): `/uploads/forum-media/...`, `/uploads/lesson-media/...`, `/uploads/profile-pictures/...` and `/uploads/users/{id}/(forum|lesson|avatar)/...`. Private message media is **never** static — use the gated `MessagingController` endpoints above.

---

[Documentation Hub](../README.md) · [Backend Architecture](backend.md) · [Security](securite.md)
