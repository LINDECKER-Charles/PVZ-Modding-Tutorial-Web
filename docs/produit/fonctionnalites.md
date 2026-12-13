[Documentation](../README.md) › Feature Tour

# Feature Tour — by User Role

*For everyone — described in user terms, with optional technical notes for developers. ~10 min read.*

---

This page walks through what the platform offers, organized by **who you are**. Each role inherits everything from the roles before it: a Member can do everything a Visitor can, a MODDEUR everything a Member can, and so on.

If a term is unfamiliar, check the [Glossary](glossaire.md).

---

## Role capability matrix

| Capability | Visitor | Member (USER) | MODDEUR | Moderator | Admin | Super Admin |
|---|---|---|---|---|---|---|
| Read published tutorials & forum | x | x | x | x | x | x |
| Create topics/comments, message, donate | | x | x | x | x | x |
| Keep forum topics as private drafts | | x | x | x | x | x |
| Author tutorials (modules & lessons), incl. private drafts | | | x | | x | x |
| Mask content, freeze accounts, handle reports | | | | x (lower ranks) | x (lower ranks) | x |
| User management, audit logs, storage, analytics | | | | | x | x |
| Connect an AI assistant (MCP tokens) | | | | | x | x |
| Encrypted backups tab | | | | | | x |

> [!IMPORTANT]
> The hierarchy is strict: an actor can only moderate people **ranked below** them. A moderator cannot freeze an admin, and an admin cannot freeze another admin. A frozen account keeps a record of its previous role so it can be restored exactly as it was.

---

## Visitor (no account)

Anyone can use the public side of the site, in any of the 8 supported languages.

| What you can do | Details |
|---|---|
| Browse the tutorial curriculum | All published modules and lessons, with text, code, videos, images |
| Read the forum | Topics, threaded comments, reactions, accepted answers |
| Search | One search box covering tutorials, forum topics, and public profiles |
| Switch language and theme | 8 languages, light/dark mode |
| Contact the team | A contact form that reaches the administrators (it also sends them an email notification when a mailbox is configured) |
| Register | Email-verified sign-up to become a Member |

Drafts, archived content, and deleted posts are invisible to visitors — only published content shows up in pages and search results. A page that does not exist (or is not public) really answers "not found" rather than showing an empty shell.

<details>
<summary>Technical notes</summary>

- Public, indexable pages (home, forum, curriculum, lessons, search) are server-rendered (SSR) with per-language SEO metadata: canonical URLs, `hreflang`, Open Graph, JSON-LD, and a dynamic `/sitemap.xml` index pointing to per-language sitemaps under `/sitemaps/`.
- Indexing is a per-environment switch (`SEO_INDEXABLE` in compose, `PVZF_SEO_INDEXABLE` on the SSR server): only production sets it. Elsewhere every response carries `X-Robots-Tag: noindex`, pages render `<meta name="robots" content="noindex">` and `robots.txt` disallows everything. See [SEO](../domaines/seo.md).
- Endpoints: `GET /api/topics`, `GET /api/modules`, `GET /api/lessons/...`, `GET /api/search`, `GET /api/i18n/languages|detect`, `POST /api/contact`.
- Registration flow: `POST /auth/register` → hashed, expiring `VerificationToken` → email via the queued MailKit sender.

</details>

---

## Member (USER role)

A registered account with a verified email address unlocks the social and interactive layer.

### Participate in the forum

- Create topics — either a **tutorial** (sharing knowledge) or a **question** (asking for help), with categories, tags, code snippets, and embedded images.
- Save a topic as a **private draft** first: only you and the administrators can see it until you publish it.
- Reply in **threaded comments** (replies to replies), react to posts, and vote on topics.
- On your own questions, mark one reply as the **accepted answer**.
- **Report** any topic, comment, or private message that breaks the rules — reports go straight to the moderation queue.

### Learn at your own pace

- Mark lessons as *seen* or *done*; the curriculum shows per-module progress bars that follow you across devices.

### Connect with others

| Feature | Details |
|---|---|
| Profile | Username, custom profile address (slug), avatar, public/private toggle, preferred language |
| Friends | Send, accept, or block friend requests |
| Private messages | 1:1 conversations with picture attachments, unread counters, "last seen" presence |
| Notifications | Live alerts for replies, votes, friend requests, messages, and moderation actions — delivered instantly when online, stored for later when offline |

### Manage your account

- Change password, change email (with re-verification), delete your account.
- Review active sessions from the security page.

### Support the project

- Donate via Stripe checkout (amount within configured bounds), earn **supporter** status, view donation history, and manage billing through a self-service portal.

<details>
<summary>Technical notes</summary>

- Auth: JWT (HS256) in HTTP-only cookies, ~5 min access token + ~7 day rotating refresh token; the Angular `authInterceptor` queues concurrent 401s behind a single refresh.
- Entities: `User`, `FriendRequest`, `Conversation`/`Message`, `Notification`, `LessonProgress`, `Report` (polymorphic over topic/comment/message), `Donation` + `ProcessedStripeEvent` (webhook idempotency).
- Real-time: single SignalR `NotificationHub` at `/api/hubs/notification` — events `notification_received`, `message_received`, `presence_changed`; in-memory presence tracker persists `LastSeenAt` on disconnect.
- Private message media is never served statically; it flows through an auth-gated endpoint.
- Controllers: `Auth`, `User`, `Security`, `Friend`, `Messaging`, `Notification`, `Topic`, `Comment`, `Reaction`, `Progress`, `Donation`.

</details>

---

## Content Creator (MODDEUR role)

MODDEUR (French for "modder") is the trusted-contributor role — the only role displayed publicly on profiles. MODDEURs author the tutorial curriculum.

### Write lessons with building blocks

A lesson is assembled from ordered **content blocks** in a visual editor with a block palette and live preview:

| Block | What it shows |
|---|---|
| Markdown | Formatted text — headings, lists, links, bold/italic |
| Code | Syntax-highlighted code with language and filename labels |
| Video | YouTube or Vimeo embeds (privacy-friendly, no tracking cookies) |
| Callout | Highlighted boxes: objectives, tips, warnings |
| Image / Gallery | Single images or browsable galleries |
| Compare | Before/after slider — ideal for showing a mod's effect |

### Manage the curriculum

- Organize content as **modules → lessons**, each in a single language.
- Work through a **draft → published → archived** lifecycle: drafts are private (visible to their author and to administrators only) until ready.
- Every published edit creates a **version**; any previous version can be restored.
- **Duplicate** a module (for example, to start a translation) or **export/import** modules as files to move content between environments. An import never fails on a slug already taken (any language, or earlier in the same archive): the new module or lesson gets a suffixed slug (`-2`, `-3`...).

<details>
<summary>Technical notes</summary>

- Authoring is gated by `ModdeurPolicy` (role rank ≥ MODDEUR) on the API and `isModdeurGuard` on the editor routes.
- Entities: `Module` → `Lesson` → `ContentBlock` (ordered), `LessonVersion` (history). `TranslationGroupId` links translated variants.
- Controllers: `Module`, `Lesson`, `ModuleTransfer` (duplication + JSON import/export). Media via `ITutorialMediaUploadService` (ImageSharp resize/compress/EXIF strip).
- Rendering pipeline shared with the forum: markdown-it + Prism + DOMPurify (`BlockRenderer`, `CodeBlock`, `VideoEmbed`, `Callout`, gallery/compare).

</details>

---

## Moderator (MODERATEUR role)

Moderators keep the community healthy. Their tools are deliberately **separate from deletion** — moderation hides content while preserving conversations.

| Tool | What it does |
|---|---|
| **Masking** | Hide a topic, comment, or message from the public, with a recorded reason and the moderator's identity. The thread structure stays intact, and the action is reversible |
| **Account freeze** | Temporarily lock an account (with a reason). The user's previous role is remembered so unfreezing restores them exactly |
| **Report queue** | Triage community reports: open → resolved or rejected |
| **Forum housekeeping** | Pin important topics, lock heated threads, unpublish content |

Moderators can only act on users **ranked below them**, and every action is recorded in the audit log.

<details>
<summary>Technical notes</summary>

- Gated by `ModerationPolicy` and `Roles.CanActOn(actor, target)` (strict outranking).
- Masking = `HiddenByUserId` + reason on the entity — a distinct mechanism from soft delete.
- Freeze = role swapped to `BANNED` with `PreviousRole`, `FrozenAt`, `FrozenReason` retained.
- Controllers: `Moderation`, `AdminReports`. Frontend: `isModeratorGuard` on the moderation routes.

</details>

---

## Admin & Super Admin

Admins run the platform through a dedicated back-office, with everything moderators have plus:

### People

- Paginated user search; per-user detail panels to edit identity, change roles (hierarchy-checked), freeze/unfreeze.

### Oversight

| Area | What it shows |
|---|---|
| Dashboard | Key numbers and traffic analytics |
| Audit log | Every admin/moderation action, daily files, downloadable |
| System logs | Application log access for diagnostics |
| Contact inbox | Messages from the public contact form |

### Housekeeping

- **Storage explorer**: see what uploaded files weigh, and garbage-collect orphaned uploads (files no longer referenced by any content).
- **i18n diagnostic**: spot missing or inconsistent translations across the 8 languages.

### AI connections (MCP)

The **"Connexions IA (MCP)"** section of the admin area lets an administrator connect an AI assistant (Claude Code or any MCP client) to the site:

- Create an **access token** with a name, an expiry date (mandatory), and the **scopes** it may use (for example "read-only", or "write tutorials but not publish"). The secret is shown once.
- The AI acts **as the administrator who issued the token**, never beyond that administrator's current role and the chosen scopes. Demote the administrator and the token loses power immediately.
- Everything the AI creates is a **private draft** until a human publishes it; its actions land in the audit log.
- Tokens can be revoked at any time (by their owner, or by a Super Admin).
- The feature is **off by default** (kill switch); when off, the endpoint answers 404.

Full guide: [MCP](../MCP.md).

### Super Admin only

**Super Admin** is the top rank — the only role that can act on admins. It also owns the **"Sauvegardes"** (Backups) tab: status of the nightly database backup, of the encrypted media archive, and an on-demand snapshot of database and media sent to external storage (encrypted with age, so the server itself cannot decrypt it). There is deliberately no download or restore button in the interface. See [Backups](../SAUVEGARDES.md).

<details>
<summary>Technical notes</summary>

- Gated by `AdminPolicy` (rank ≥ ADMIN) and `isAdminGuard` on the admin routes; admin area is client-rendered only (never SSR'd or indexed).
- Controllers: `Admin`, `AdminStats`, `AdminStorage`, `AdminLogs`, `AdminAuditLog`, `AdminContact`, `AdminReports`, `AdminMcp` (`api/admin/mcp`, ADMIN+), `AdminBackups` (SUPER_ADMIN, `isSuperAdminGuard` on `/admin/backups`).
- MCP: Streamable HTTP endpoint `POST /api/mcp`, bearer token `pvzfmcp_...` only (the site cookie is never read there), stateless, rate-limited per token; options in the `Mcp` config section.
- Audit logging: custom async file-based logger, daily rolling; all non-GET API requests are audit-logged with user id (webhooks/hubs excluded).
- Orphan cleanup: `UploadReferenceScanner` scans `wwwroot/uploads/users/{id}/...` against database references.

</details>

---

## Cross-cutting features (everyone benefits)

- **8 languages** with automatic detection and language-prefixed URLs — see [i18n](../domaines/i18n.md).
- **Real-time everywhere**: notifications, messages, and presence are pushed live.
- **Dark and light themes**, honoring the user's system preference and reduced-motion settings.
- **Accessibility**: text and control contrasts meet WCAG 2.2 AA in both themes, and the test suite includes automated WCAG audits on both themes and four screen sizes — see [Testing](../qualite/tests.md).
- **Consistent controls**: dropdowns use a designed, keyboard-accessible select (`app-select`) instead of the browser default — see [Design System](../architecture/design-system.md).
- **Transactional emails** (verification, password reset, contact notifications) via the configured SMTP mailbox — see [Emails](../domaines/e-mails.md).
- **Security-first**: email verification, HTTP-only auth cookies, rate limiting, content sanitization — see [Security](../architecture/securite.md).

---

[Documentation](../README.md) · Previous: [Overview](presentation.md) · Next: [FAQ](faq.md)
