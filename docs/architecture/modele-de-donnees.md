[Documentation](../README.md) › Data Model

# Data Model

*Reference for backend developers working on entities, queries, or migrations. Reading time: about 15 minutes.*

The persistence layer is **PostgreSQL** accessed through **EF Core 10** (`Npgsql.EntityFrameworkCore.PostgreSQL`). All mapping lives in Fluent API configurations — one `IEntityTypeConfiguration<T>` class per entity under `back-pvzf-modding/Infrastructure/Data/Configurations/{Aggregate}/`, discovered via `ApplyConfigurationsFromAssembly` in `AppDbContext.OnModelCreating`. Entities themselves (in `back-pvzf-modding/Domain/Entities/{Aggregate}/`) carry only data annotations for lengths/required flags; relationships, indexes, check constraints, and enum conversions are Fluent-only.

Key conventions:

- **Enums are stored as strings** in `snake_case_lower` (e.g. `thumbs_down`, `subscription_monthly`) via `SnakeCaseLowerEnumConverter<TEnum>` (`Infrastructure/Data/Converters/`), matching the API's `JsonStringEnumConverter` with `SnakeCaseLower` naming. Columns are bounded `varchar(20)` (or `varchar(30)` for `DonationType`). Adding an enum value therefore requires **no schema migration**.
- **Exception to the enum convention** — `BackupRun` (below) is written by an external container and keeps its own snake_case column names and plain-text step values.
- **Migration strategy** — in `Development`, `Program.cs` runs `db.Database.MigrateAsync()` at startup followed by the `DevelopmentSeeder`. Outside Development the serving API never migrates itself: the Docker stack runs the **`migrate` one-shot** (`Program.cs` started with the `migrate` argument: `MigrateAsync`, then provisioning of the backup read role) before the new API version starts; a failure stops the deployment while the previous version keeps serving. See [Deployment](../exploitation/deploiement.md).
- **Seeding** — six base forum categories are seeded via `HasData` in `OnModelCreating` (so they travel with migrations). `DevelopmentSeeder` (Development only, idempotent) creates a pre-verified E2E test account from the `E2e:TestUser` configuration keys, through the same `UserFactory` path as real registration (bcrypt hash, unique slug).

The aggregates below mirror the folder layout: **Users** (incl. auth tokens, social, messaging, notifications), **Forum**, **Tutorial**, **Payments**, **Support**, **Mcp** and **Backups**. In total the model has 28 entity types: 27 `DbSet`s on `AppDbContext` (`McpAccessToken` included) plus `BackupRun`, which is picked up by the configuration scan and read through `Set<BackupRun>()` (no `DbSet`).

### Publication status (draft / published / archived)

Tutorial content and forum topics share the same lifecycle, stored as a string column:

| Entity | Enum | Values (stored) | Default |
|---|---|---|---|
| `Module`, `Lesson` | `ContentStatus` | `draft`, `published`, `archived` | `draft` |
| `Topic` | `TopicStatus` | `draft`, `published`, `archived` (`archived` = masked/moderated) | `published` |

Only `published` content is public. A `draft` or `archived` row is visible, listable and editable only by its **author** (`AuthorId`) and by ADMIN and above; a lesson additionally requires its module to be visible. The rule is a single set of EF-translatable predicates in `Domain/Authorization/ContentVisibility.cs` — see [Draft visibility rule](backend.md#draft-visibility-rule). Content created through the [MCP server](../MCP.md) starts as a draft. `Topic.IsDeleted` (soft delete) is independent of status.

---

## Users aggregate

```mermaid
erDiagram
    USER {
        int Id PK
        string Email UK "max 254, unique"
        string Username "max 100, nullable"
        string Slug UK "max 30, unique"
        string Password "bcrypt hash, max 72"
        string Role "max 50, default USER"
        string PreviousRole "max 50, set while frozen"
        datetime FrozenAt "nullable"
        string FrozenReason "max 500"
        string PreferredLanguage "BCP-47, max 10, default en"
        bool IsVerified
        bool IsPublic
        datetime LastSeenAt "nullable, presence"
        datetime SupporterSince "nullable"
        string StripeCustomerId "max 255"
        datetime CreatedAt
    }
    VERIFICATION_TOKEN {
        int Id PK
        string Token "SHA-256 hex, len 64"
        datetime ExpirationDate "30 min"
        int UserId FK
    }
    RESET_TOKEN {
        int Id PK
        string Token "SHA-256 hex, len 64"
        datetime ExpirationDate "15 min"
        int UserId FK
    }
    REFRESH_TOKEN {
        int Id PK
        string Token UK "SHA-256 hex, len 64, unique"
        datetime ExpiresAt
        int UserId FK
    }
    FRIEND_REQUEST {
        int RequestSenderId PK, FK
        int RequestGetterId PK, FK
        datetime CreatedAt
        bool IsAccepted "nullable: pending"
    }
    NOTIFICATION {
        int Id PK
        int UserId FK
        string Type "i18n key, max 50"
        string Message "EN fallback, max 255"
        string Link "max 255"
        string MetadataJson "max 1000"
        bool IsRead
        datetime CreatedAt
    }
    CONVERSATION {
        int Id PK
        int ParticipantAId FK "min(user ids)"
        int ParticipantBId FK "max(user ids)"
        datetime UpdatedAt "last activity"
    }
    MESSAGE {
        int Id PK
        int ConversationId FK
        int SenderId FK
        string Type "text or image"
        string Body "max 4000, empty for images"
        string ImageUrl "max 512, auth-gated path"
        string Srcset "max 4000"
        datetime ReadAt "nullable: unread"
    }

    USER ||--o| VERIFICATION_TOKEN : "1:1, cascade"
    USER ||--o| RESET_TOKEN : "1:1, cascade"
    USER ||--o| REFRESH_TOKEN : "1:1, cascade"
    USER ||--o{ FRIEND_REQUEST : "sends (restrict)"
    USER ||--o{ FRIEND_REQUEST : "receives (restrict)"
    USER ||--o{ NOTIFICATION : "cascade"
    USER ||--o{ CONVERSATION : "participant A/B (restrict)"
    CONVERSATION ||--o{ MESSAGE : "cascade"
    USER ||--o{ MESSAGE : "sender (restrict)"
```

### User

| Column | Notes |
|---|---|
| `Email` | max 254, **unique index**, normalized via `EmailNormalizer` |
| `Slug` | max 30, **unique index**, public profile URL; `SlugChangedAt` rate-limits renames |
| `Password` | bcrypt hash; max 72 deliberately matches `PasswordPolicy.MaxBcryptBytes` input cap |
| `Role` | string, default `USER`; ranked set `BANNED < USER < MODDEUR < MODERATEUR < ADMIN < SUPER_ADMIN` |
| `PreviousRole` / `FrozenAt` / `FrozenReason` | account-freeze triple: freezing swaps `Role` to `BANNED` and keeps the prior role for restoration; all null when not frozen |
| `PreferredLanguage` | BCP-47 code validated against `SupportedLanguages`, default `en`, detected from `Accept-Language` at registration |
| `PdpPath` | avatar path, defaults to a placeholder asset |
| `LastSeenAt` | persisted on final SignalR disconnect (presence tracking) |
| `SupporterSince` / `StripeCustomerId` | donation/supporter linkage |
| `NextDaily` / `NextWeekly` | per-user scheduling timestamps |

### Auth tokens

Three separate tables, each **1:1 with User** (`HasOne/WithOne`, cascade delete configured in `UserConfiguration`):

| Entity | Lifetime | Notes |
|---|---|---|
| `VerificationToken` | 30 min | email verification |
| `ResetToken` | 15 min | password reset; exposes `IsExpired()` |
| `RefreshToken` | 7 days, rotated; capped by `SessionExpiresAt` (login + 30 days, kept across rotations) | **unique index on `Token`** — login/refresh lookup key |

All three store the **SHA-256 hex digest** (`StringLength(64)`) of the raw token, never the token itself — see [Cross-cutting patterns](#cross-cutting-patterns).

> [!NOTE]
> The 1:1 `User → RefreshToken` relationship means there is **one active session per user**: a new login rotates/replaces the existing refresh token rather than appending to a session list.

### Social, notifications, messaging

| Entity | Keys and constraints |
|---|---|
| `FriendRequest` | **Composite PK** `(RequestSenderId, RequestGetterId)`; both FKs `Restrict`; CHECK `CK_FriendRequest_NoSelfRequest` (`sender <> getter`); `IsAccepted` is tri-state (`null` = pending, `true` = friends, `false` = refused/blocked) |
| `Notification` | FK to User (cascade); `Type` is an i18n key and `MetadataJson` carries interpolation params — the stored `Message` is only a neutral EN fallback. Indexes: `(UserId, CreatedAt DESC)` for listing, `(UserId, IsRead)` for the unread badge |
| `Conversation` | 1:1 DM channel; the participant pair is stored **ordered** (`ParticipantAId = min(id)`, `ParticipantBId = max(id)`) with a **unique index** `(ParticipantAId, ParticipantBId)` plus CHECK `CK_Conversation_OrderedDistinctPair` (`A < B`) — exactly one conversation per user pair. Both FKs `Restrict` |
| `Message` | `MessageType` enum: `text`, `image` (column default `text`). Conversation FK cascade; `Sender` FK `Restrict` (history survives account removal). Image messages have empty `Body`, a relative `ImageUrl` (never served statically — auth-gated endpoint) and a `Srcset` of WebP variants. Index `(ConversationId, CreatedAt)` for thread paging; `ReadAt = null` means unread |

---

## Forum aggregate

```mermaid
erDiagram
    CATEGORY {
        int Id PK
        string Slug UK "max 60, unique, seeded"
        string Name "max 60"
        int Order
    }
    TOPIC {
        int Id PK
        string Slug UK "max 80, unique"
        string Title "max 200"
        string Type "tutorial or question"
        string Status "draft, published, archived"
        string Language "BCP-47, max 10"
        guid TranslationGroupId "nullable, indexed"
        text BodyMarkdown
        string Excerpt "max 280"
        int AuthorId FK "cascade"
        int CategoryId FK "nullable, set null"
        bool IsPinned
        bool IsLocked
        int ViewCount "denormalized"
        int Score "denormalized vote sum"
        bool IsDeleted "soft delete"
        int HiddenByUserId FK "moderation mask, set null"
        int AcceptedAnswerId "comment id, no FK"
        datetime LastActivityAt "drives Recent and Hot"
    }
    COMMENT {
        int Id PK
        int TopicId FK "cascade"
        int AuthorId FK "restrict"
        int ParentCommentId FK "self-ref, restrict"
        text BodyMarkdown
        bool IsDeleted "soft delete"
        int HiddenByUserId FK "set null"
    }
    REACTION {
        int Id PK
        int UserId FK "cascade"
        int TopicId FK "nullable, cascade"
        int CommentId FK "nullable, cascade"
        string Type "7 values, max 20"
    }
    VOTE {
        int Id PK
        int UserId FK "cascade"
        int TopicId FK "cascade"
        smallint Value "CHECK: -1 or 1"
    }
    TAG {
        int Id PK
        string Slug UK "max 40, unique"
        string Name "max 40"
    }
    TOPIC_TAG {
        int TopicId PK, FK
        int TagId PK, FK
    }
    TOPIC_BOOKMARK {
        int Id PK
        int UserId FK
        int TopicId FK
    }
    CODE_SNIPPET {
        int Id PK
        int TopicId FK "cascade"
        string Language "max 30"
        text Code
        int Order
    }
    REPORT {
        int Id PK
        int ReporterUserId FK "cascade"
        string TargetType "topic, comment, message"
        int TargetId "no relational FK"
        string Reason "max 1000"
        string Status "open, resolved, rejected"
        int ResolvedByUserId FK "set null"
    }

    CATEGORY ||--o{ TOPIC : "set null on delete"
    TOPIC ||--o{ COMMENT : "cascade"
    COMMENT ||--o{ COMMENT : "replies"
    TOPIC ||--o{ REACTION : "XOR target"
    COMMENT ||--o{ REACTION : "XOR target"
    TOPIC ||--o{ VOTE : ""
    TOPIC ||--o{ TOPIC_TAG : ""
    TAG ||--o{ TOPIC_TAG : ""
    TOPIC ||--o{ TOPIC_BOOKMARK : ""
    TOPIC ||--o{ CODE_SNIPPET : ""
```

### Topic

| Aspect | Detail |
|---|---|
| Enums | `TopicType`: `tutorial`, `question` (default). `TopicStatus`: `draft`, `published` (default), `archived` |
| Language | required BCP-47 code (defaults to the author's `PreferredLanguage`); `TranslationGroupId` (nullable `Guid`, indexed) links translated variants |
| Denormalized | `Score` = sum of vote values (maintained by `VoteService`), `ViewCount`, `LastActivityAt` (updated on comment/reaction; basis for "Recent" sort and "Hot" scoring) |
| Moderation | `IsDeleted` (soft delete) is distinct from masking (`HiddenByUserId` SetNull + `HiddenReason` max 500 + `HiddenAt`) |
| `AcceptedAnswerId` | plain nullable `int` pointing at a comment — intentionally **not** a relational FK |
| Indexes | unique `Slug`; `(Language, Status, Type, CreatedAt)` default listing; `(Status, LastActivityAt DESC)`; `(Status, Score DESC)` for "Top"; `TranslationGroupId` |
| Deletes | author cascade (account deletion removes topics), category `SetNull` |

### Comment

Self-referencing thread: `ParentCommentId` null = root comment, FK `Restrict` on both parent and author (account deletion is handled upstream); topic FK cascades. Same soft-delete + masking pair as Topic. Index `(TopicId, CreatedAt)`.

### Reaction (polymorphic, XOR target)

`ReactionType`: `thumbs_up`, `heart`, `tada`, `rocket`, `eyes`, `bug`, `thumbs_down` (comment downvote, mutually exclusive with `thumbs_up` at service level). One table for both targets:

- CHECK `CK_Reaction_OneTarget`: exactly one of `TopicId` / `CommentId` is non-null.
- Filtered unique indexes `(UserId, TopicId, Type) WHERE TopicId IS NOT NULL` and `(UserId, CommentId, Type) WHERE CommentId IS NOT NULL` — one reaction of a given type per user per target.

### Vote, Tag, TopicTag, TopicBookmark, CodeSnippet, Report

| Entity | Constraints |
|---|---|
| `Vote` | unique `(UserId, TopicId)` (upsert/toggle target); CHECK `CK_Vote_Value` (`Value IN (-1, 1)`, `smallint`); cumulated into `Topic.Score` |
| `Tag` / `TopicTag` | unique `Tag.Slug`; `TopicTag` has composite PK `(TopicId, TagId)`, cascade both sides |
| `TopicBookmark` | unique `(UserId, TopicId)`; toggle inserts/deletes the row; cascade both sides |
| `CodeSnippet` | ordered snippets attached to a topic (cascade); `Code` is an unbounded `text` column |
| `Report` | polymorphic: `(TargetType, TargetId)` designates a `Topic`, `Comment`, or `Message` with **no relational FK** — resolved at read time. `ReportStatus`: `open` (default), `resolved`, `rejected`. Anti-duplicate **filtered unique index** `(ReporterUserId, TargetType, TargetId) WHERE "Status" = 'open'`. Moderation listing index `(Status, CreatedAt DESC)`. Reporter cascade, `ResolvedByUser` SetNull; `Reason` max 1000, `ResolutionNote` max 500 |

`Category` rows are seeded (`annonces`, `tutoriels`, `entraide`, `showcase`, `outils-ressources`, `discussions`) with unique `Slug`.

---

## Tutorial aggregate

```mermaid
erDiagram
    MODULE {
        int Id PK
        string Slug UK "max 80, unique"
        string Title "max 150"
        string Summary "max 500"
        int Order "position in curriculum"
        string Status "draft, published, archived"
        string Language "max 10, authoritative"
        int AuthorId FK "restrict"
    }
    LESSON {
        int Id PK
        int ModuleId FK "cascade"
        string Slug UK "max 90, unique"
        string Title "max 160"
        string Summary "max 300"
        string Language "max 10, inherited from module"
        text BodyMarkdown "deprecated legacy body"
        int Order
        string Status "draft, published, archived"
        int ReadingMinutes "nullable, computed"
        int Difficulty "nullable, 1 to 3"
        int DiscussionTopicId FK "nullable, set null"
        int AuthorId FK "restrict"
    }
    CONTENT_BLOCK {
        int Id PK
        int LessonId FK "cascade"
        int Order "0..n-1, normalized"
        string Type "7 block types"
        text Markdown "type markdown or callout"
        text Code "type code"
        string VideoProvider "youtube or vimeo"
        string VideoId "max 64"
        text ImagesJson "type image or gallery"
        string CompareBeforeUrl "type compare, max 500"
        string CompareAfterUrl "max 500"
    }
    LESSON_VERSION {
        int Id PK
        int LessonId FK "cascade"
        int VersionNumber "unique per lesson"
        string Title "max 160"
        text BlocksJson "frozen snapshot"
        int EditorId FK "restrict"
    }
    LESSON_PROGRESS {
        int Id PK
        int UserId FK "cascade"
        int LessonId FK "cascade"
        string State "seen or done"
        datetime UpdatedAt
    }

    MODULE ||--o{ LESSON : "cascade"
    LESSON ||--o{ CONTENT_BLOCK : "ordered blocks"
    LESSON ||--o{ LESSON_VERSION : "history"
    LESSON ||--o{ LESSON_PROGRESS : "per user"
```

There is no "curriculum" entity: the curriculum is the ordered list of published modules. `ContentStatus` (`draft` default, `published`, `archived`) applies to both Module and Lesson.

### Module and Lesson

| Aspect | Detail |
|---|---|
| Language model | a module has **one** authoritative `Language`; its lessons inherit it. Offering the same content in another language means **duplicating the module** — unlike forum topics, there is no `TranslationGroupId` here |
| Authors | `Restrict` on both Module and Lesson authors — the curriculum survives author departure |
| `Lesson.BodyMarkdown` | **deprecated** legacy single-field body, kept non-null for schema compatibility after data migration to content blocks; the API no longer reads/writes it |
| `Lesson.DiscussionTopicId` | optional FK to a forum `Topic` (`SetNull` on topic deletion), created on demand, one per lesson |
| Indexes | unique slugs on both; Module `(Language, Status, Order)`; Lesson `(ModuleId, Status, Order)` and `(ModuleId, Language, Status, Order)` |

### ContentBlock

One row per ordered block; `ContentBlockType`: `markdown`, `code`, `video`, `callout`, `image`, `gallery`, `compare`. Type-specific columns are nullable and only the set matching `Type` is populated:

<details>
<summary>Columns per block type</summary>

| Type | Columns used |
|---|---|
| `markdown` | `Markdown` |
| `callout` | `Markdown` (body), `CalloutVariant` (max 40), `Heading` (max 200) |
| `code` | `Code`, `Language` (max 30), `FileName` (max 200) |
| `video` | `VideoProvider` (`youtube`/`vimeo`), `VideoUrl` (max 500), `VideoId` (max 64), `VideoTitle` (max 200, required for a11y) |
| `image` / `gallery` | `ImagesJson` — JSON array of `{ url, caption, alt }` (1 entry for image, 1–12 for gallery) |
| `compare` | `CompareBeforeUrl`/`CompareAfterUrl` (max 500), `CompareBeforeLabel`/`CompareAfterLabel` (max 120), `CompareBeforeAlt`/`CompareAfterAlt` (max 300, required at publication) |

</details>

Index `(LessonId, Order)`; cascade from Lesson.

### LessonVersion and LessonProgress

| Entity | Detail |
|---|---|
| `LessonVersion` | immutable snapshot captured by `LessonService.Update` *before* applying changes; blocks serialized into `BlocksJson` (decoupled from the live `ContentBlock` table). Unique `(LessonId, VersionNumber)`; editor FK `Restrict` |
| `LessonProgress` | `LessonProgressState`: `seen` (default), `done` (`done` implies `seen`). Unique `(UserId, LessonId)` — upsert target; cascade on both user and lesson deletion |

---

## Payments aggregate

```mermaid
erDiagram
    USER ||--o{ DONATION : "nullable FK, set null"
    DONATION {
        int Id PK
        int UserId FK "nullable, set null"
        string Email "max 254"
        int AmountCents
        string Currency "max 3, default EUR"
        string Type "oneshot, subscription_monthly, subscription_yearly"
        string StripeSessionId UK "max 255, unique"
        string StripePaymentIntentId "max 255"
        string StripeSubscriptionId "max 255"
        string StripeCustomerId "max 255"
        string Status "5 values"
        datetime CompletedAt "nullable"
    }
    PROCESSED_STRIPE_EVENT {
        int Id PK
        string EventId UK "max 255, unique"
        string EventType "max 100"
        datetime ProcessedAt
    }
```

| Entity | Detail |
|---|---|
| `Donation` | `UserId` is **nullable** (anonymous/guest donations) with `SetNull` on account deletion — donation history outlives accounts. `DonationType`: `oneshot`, `subscription_monthly`, `subscription_yearly` (varchar(30)). `DonationStatus`: `pending` (default), `completed`, `failed`, `refunded`, `cancelled`. **Unique index on `StripeSessionId`** ties one row to one Checkout session; payment-intent/subscription/customer ids are filled by webhook events |
| `ProcessedStripeEvent` | idempotency ledger for the webhook — **unique `EventId`**; an event already present is skipped, making redeliveries safe. No FK to `Donation` (it is a standalone dedup table, not a relation) |

---

## Support aggregate

```mermaid
erDiagram
    USER ||--o{ CONTACT_REQUEST : "nullable FK, set null"
    CONTACT_REQUEST {
        int Id PK
        string Type "problem or feedback"
        string Email "max 255, reply-to"
        string Subject "max 150"
        string Message "max 4000"
        int UserId FK "nullable, set null"
        string Status "new or processed"
        datetime CreatedAt
    }
```

`ContactRequest` backs the public contact form. `ContactRequestType`: `problem`, `feedback`; `ContactRequestStatus`: `new` (default), `processed`. The row is persisted **before** the admin email notification is attempted, so an SMTP failure never loses a request. `UserId` is set when the visitor was logged in (`SetNull` if the account is later deleted). Admin inbox index: `(Status, CreatedAt DESC)`.

---

## Mcp aggregate

```mermaid
erDiagram
    USER ||--o{ MCP_ACCESS_TOKEN : "owner, cascade"
    MCP_ACCESS_TOKEN {
        int Id PK
        int OwnerId FK "administrator, cascade"
        string Name "max 100"
        string DisplayPrefix "max 32, public start of the secret"
        string TokenHash UK "SHA-256 hex, len 64, unique"
        string Scopes "max 1000, space-separated"
        bool ReadOnly "neutralizes every write scope"
        string AllowedIps "max 500, nullable, IPs or CIDR"
        datetime CreatedAt
        datetime ExpiresAt "mandatory"
        datetime RevokedAt "nullable"
        int RevokedById "nullable, audit only, no FK"
        datetime LastUsedAt "nullable"
        string LastUsedIp "max 45, nullable"
        long UseCount
    }
```

`McpAccessToken` backs the [MCP server](../MCP.md): an administrator issues a token so that an AI client acts under their identity. The secret (`pvzfmcp_...`) is shown once at creation and **never stored** — only its SHA-256 hex digest (`TokenHash`, unique index, the sole lookup key on each MCP request) and a recognizable `DisplayPrefix`. `Scopes` holds the granted scopes (OAuth-style space-separated list; catalogue in `Domain/Authorization/McpScopes.cs`); the effective rights are recomputed on every request from the owner's **current** role, so demotion, freeze or deletion of the owner makes the token inert. `OwnerId` cascades on account deletion; `RevokedById` is informational (no FK). Index `(OwnerId, CreatedAt DESC)` serves the admin listing. Expiry is mandatory and capped by `Mcp:MaxTokenLifetimeDays`.

---

## Backups aggregate

```mermaid
erDiagram
    BACKUP_RUN {
        long id PK "identity"
        string base "nullable, max 63, lowercase alnum"
        string step "backup, retention, restore, check"
        timestamptz started_at
        timestamptz finished_at
        bool succeeded
        long bytes_read "nullable"
        long bytes_added "nullable"
        long repository_bytes "nullable"
        string detail "nullable, max 500"
        timestamptz recorded_at "server default now()"
    }
```

`BackupRun` (table `public.backup_run`) is the **journal of the nightly infra-vps backup** (`pg_dump | restic`): one row per step of a pass, inserted by the backup container at the end of the step, successful or not. It follows an external contract, so its mapping departs from the rest of the model: snake_case table and column names, `BackupStep` stored as lowercase text (`backup`, `retention`, `restore`, `check`) through a dedicated converter, and CHECK constraints that protect the table from a writer outside the API (`ck_backup_run_step`, `ck_backup_run_base` — a database name is present exactly for `backup`/`restore` steps —, `ck_backup_run_period` `finished_at >= started_at`, `ck_backup_run_bytes` non-negative sizes). Index `ix_backup_run_started_at` serves the history view. The container writes under a dedicated role that has only `INSERT` on nine columns and read access to the data; that role is provisioned by the `migrate` one-shot (`BackupRoleProvisioner`), never by an EF migration. The API only **reads** this table (last 30 rows in the SUPER_ADMIN "Backups" tab). See [Backups](../SAUVEGARDES.md).

---

## Cross-cutting patterns

- **Soft delete vs moderation masking** — two independent mechanisms on `Topic` and `Comment`. `IsDeleted = true` keeps the row (thread structure, references) but removes the content from public reads. *Masking* (`HiddenByUserId` + `HiddenReason` + `HiddenAt`) keeps the item visible in lists while hiding its body from non-staff; the masking moderator FK is `SetNull` so the audit survives staff departure. Tutorial content uses neither: it has an `archived` status instead.
- **Denormalized counters** — `Topic.Score` (vote sum maintained by `VoteService`), `Topic.ViewCount`, and `Topic.LastActivityAt` allow "Top"/"Recent"/"Hot" sorting directly on indexed columns without read-time aggregation. Treat the `Vote` table as the source of truth; `Score` is a cache.
- **Per-language content** — `Topic`, `Module`, and `Lesson` are mono-language rows (required BCP-47 `Language`, max 10, validated against `SupportedLanguages`). Forum topics can be linked across languages via `Topic.TranslationGroupId` (indexed nullable `Guid`); tutorial modules are instead duplicated per language (no translation group).
- **Token entities and hashing** — `VerificationToken`, `ResetToken`, and `RefreshToken` store the **SHA-256 hex digest** (64 chars) of CSPRNG-generated tokens (`TokenHasher`, with fixed-time comparison). No salt/bcrypt is needed because the input is already 128+ bits of randomness. Each is 1:1 with `User` and cascade-deleted. `McpAccessToken.TokenHash` follows the same pattern but is 1:N (an administrator may hold several tokens).
- **Draft visibility** — `Module`, `Lesson` and `Topic` rows carry a publication status and an `AuthorId`; visibility is computed by one predicate set (`ContentVisibility`), never stored. See [Publication status](#publication-status-draft--published--archived).
- **Polymorphic targets without FKs** — `Report.(TargetType, TargetId)` and `Topic.AcceptedAnswerId` reference rows without relational FKs; integrity is enforced at the service layer. `Reaction` is the constrained alternative: two nullable FKs plus a CHECK guaranteeing exactly one target.
- **Stripe idempotency** — `ProcessedStripeEvent` (unique `EventId`) deduplicates webhook deliveries; combined with the unique `Donation.StripeSessionId`, a replayed event can never double-apply a donation.
- **Delete behaviors** — the recurring scheme: *cascade* for owned children (messages, comments, blocks, votes, reactions, progress), *restrict* for authorship that must survive (comment/lesson/module authors, message senders, conversation participants), *SetNull* for informational links (category, moderator, resolver, donation/contact user).

---

## Working with migrations

Migrations live in `back-pvzf-modding/Migrations/` (30 migrations from `20260412144533_Init` to `20261212194650_BackupRuns`, plus the model snapshot). The most recent ones: `DropModuleLessonTranslationGroups` (tutorial content is duplicated per language, not linked), `AddMcpAccessTokens` (MCP aggregate), `BackupRuns` (backup journal table and constraints). All commands run from `back-pvzf-modding/`:

```powershell
# add a migration after changing entities/configurations
dotnet ef migrations add MyChange

# apply to the database pointed at by the current environment
dotnet ef database update
```

> [!NOTE]
> The default environment resolves to Production — set `ASPNETCORE_ENVIRONMENT=Development` to target the dev database. In Development the API also auto-applies pending migrations at startup, so simply running the backend after a pull brings the schema up to date. Test/prod schemas are only ever migrated by the `migrate` one-shot of the Docker stack (see [Deployment](../exploitation/deploiement.md)).

> [!WARNING]
> **InMemory vs Npgsql translation trap.** The unit-test suite uses the EF Core InMemory provider, which executes LINQ in memory and never validates SQL translatability. Query shapes that Npgsql cannot translate — e.g. certain `Concat`/`UNION` combinations, or `Substring` inside set operations — pass green in tests yet throw at runtime on PostgreSQL, surfacing as a generic 500 via the `GlobalExceptionHandler` (the framework message is logged, never returned). Any non-trivial query change (projections across unions, string manipulation in set operations, grouping shapes) should be exercised against a real PostgreSQL database before merging.

---

[Documentation](../README.md) · [Backend Architecture](backend.md) · [API Reference](reference-api.md) · [Security](securite.md)
