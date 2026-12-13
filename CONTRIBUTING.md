# Contributing to Fusion Docs

Thanks for helping the Plants vs. Zombies Fusion modding community. This guide covers the workflow, the commit and branch conventions, the tests to run and the house rules that reviewers enforce. When in doubt, match the surrounding code: the codebase is the living style guide.

> [!NOTE]
> The working language of the maintainers is **French**: commit messages and most of the [documentation](docs/README.md) are in French. Issues and pull requests are welcome in English or French.

- [Before you start](#before-you-start)
- [Workflow](#workflow)
- [Branches](#branches)
- [Commits](#commits)
- [Tests to run](#tests-to-run)
- [House rules](#house-rules)
- [Code style](#code-style)
- [Documentation](#documentation)
- [Pull request checklist](#pull-request-checklist)

---

## Before you start

- **Security issues are not filed as issues.** Follow [SECURITY.md](SECURITY.md).
- For a bug or a feature idea, open an issue first with the matching template, so the approach can be agreed before you write code.
- Set up the project with the [installation guide](docs/demarrage/installation.md): Docker (`cp .env.example .env` then `docker compose up -d --build`) or native (.NET 10, Node, PostgreSQL).
- The project license has not been chosen yet (see the [README](README.md#license)).

## Workflow

```mermaid
flowchart LR
    F["type/short-description<br/>your branch"] -- "pull request" --> D["dev<br/>integration"]
    D -- "CI merges after green tests" --> T["test<br/>staging"]
    T -- "manual merge" --> M["main<br/>production"]
```

| Branch | Role |
|---|---|
| `dev` | Integration branch. A push runs the tests, then merges into `test` and deploys **staging**. |
| `test` | What staging serves. Written by CI, never by hand. |
| `main` | Production. Reached only by a manual `test` → `main` merge, which promotes the images already validated on staging. |

Pull requests target `dev` and run every CI check (lint and contracts, unit tests with the 85% coverage gate, PostgreSQL integration, security scans, E2E on the Docker stack). Replay them locally with `.\test.ps1 -Ci`. Details: [CI/CD](docs/exploitation/ci-cd.md).

## Branches

```text
type/short-description
```

- **type**: one of the commit types below, always in the short form (`feat/`, never `feature/`).
- **description**: `kebab-case`, no accents, 2 to 5 words saying what the branch is about.
- Examples: `feat/forum-bookmarks`, `fix/sitemap-lastmod`, `docs/readme-visuel`.
- **One branch = one topic.** Branch off `dev` and come back to it through a pull request.

## Commits

[Conventional Commits](https://www.conventionalcommits.org/), with the description **in French**:

```text
type(scope): description
```

- Description in the **infinitive**, lowercase first letter, no final period. Subject **72 characters max**.
  Example: `fix(back): accepter les domaines punycode dans les adresses e-mail`.
- Optional body, reserved for the *why*. Breaking changes carry a `BREAKING CHANGE:` footer.
- **One commit = one coherent change.** Never mix two topics in one commit.
- No emoji in commit messages.

| Type | Use |
|---|---|
| `feat` | new feature |
| `fix` | bug fix |
| `docs` | documentation only |
| `refactor` | restructuring without behavior change |
| `perf` | performance improvement |
| `test` | adding or fixing tests |
| `style` | formatting, no change in meaning |
| `build` | dependencies, build tooling |
| `ci` | pipelines and continuous integration |
| `chore` | maintenance that fits no other type |
| `revert` | reverting a previous commit |

**Scope**: the app, optionally followed by the domain. Scopes in use: `back`, `front`, `front/forum`, `front/tutorial`, `front/admin`, `front/shared`, `front/a11y`, `front/e2e`, `back/service`, `back/security`, `infra`, `mcp`, `seo`, `admin`, `contact`; for documentation, the section (`docs(readme)`, `docs(demarrage)`, `docs(architecture)`, `docs(domaines)`, `docs(exploitation)`, `docs(qualite)`, `docs(archive)`).

## Tests to run

One runner drives every suite for both apps (`test.cmd` is a shim for `test.ps1`). Before pushing:

```powershell
.\test.ps1                        # back + front unit tests (coverage) + quote lint
.\test.ps1 -CoverageThreshold 85  # the exact CI gate: fails under 85 % aggregated coverage
.\test.ps1 -Unit -Lint            # unit suites + quote lint + ESLint
.\test-e2e.ps1                    # Playwright journeys + a11y + Lighthouse
```

| You changed | Also run |
|---|---|
| A user-visible flow spanning several pages | Add or update a Playwright journey in `front-pvzf-modding/e2e/`, then run `.\test-e2e.ps1` |
| Styles, tokens, colors, focus states | `.\test.ps1 -Contrast` (both themes) and `-Responsive` |
| Sprites or the sprite registry | `npm run check:sprites` (in `front-pvzf-modding/`) |
| UI strings | `node scripts/check-i18n.mjs` (in `front-pvzf-modding/`): every key must exist in the 8 catalogs |
| A database query with an unusual shape | Add an integration test (`back-pvzf-modding.IntegrationTests/`, Testcontainers PostgreSQL) and run `.\test.ps1 -Integration`: unit tests use EF InMemory, which does not validate SQL translation |
| Performance-sensitive code | `.\test.ps1 -Lighthouse` and, for the API, `-Load` (k6) |

Suites skip gracefully when their tooling is missing; a `SKIP` is not a failure. Reference: [Testing handbook](docs/qualite/tests.md) and [running the tests](docs/qualite/execution-des-tests.md).

> [!NOTE]
> Capture exit codes properly: piping `ng build` or `dotnet build` into `tail` or `grep` can mask a failure behind a misleading exit code 0.

## House rules

### Zero emoji

> [!IMPORTANT]
> **Emoji are never used**: not in templates, not in text rendered to users, not in documentation, not in commit messages. Every UI change and every review checks it.

Allowed iconography, exclusively:

- **Inline SVG** with `stroke="currentColor"` (follows the light and dark themes; `aria-hidden="true"` when decorative), through the shared `<app-icon>` component.
- **PvZ sprites** from `front-pvzf-modding/public/assets/pvzf/*.png` through the typed `<app-pvzf-sprite>` component (`alt=""` and `aria-hidden` when decorative). The sprite registry (`src/app/components/shared/pvzf-sprite/pvzf-sprites.ts`) is the single source of truth, validated by `npm run check:sprites`.

Tolerated: neutral monochrome geometric glyphs (`▲ ▾ ✕ ← →`) for micro-UI, because they follow `currentColor`. Any icon **text** (labels, tooltips, ARIA) goes through the i18n catalogs, never hardcoded. In documentation, use [shields.io](https://shields.io) badges, repository images and Mermaid diagrams instead.

### Animations fail open

Reveal and scroll animations (`appReveal`, lazily loaded GSAP) must **fail open**: if GSAP cannot load, the content stays visible. Never ship content that starts at `opacity: 0` and depends on a script to appear. Animations run outside change detection and honor `prefers-reduced-motion`.

### Soft delete, drafts and audit

- **Soft delete, not hard delete**: forum content is soft-deleted so threads keep their structure; moderation *masking* (`HiddenByUserId` + reason) is a separate mechanism. New user-facing entities follow the same pattern.
- **Drafts stay private**: a draft is visible to its author and to administrators only, everywhere (lists, search, sitemaps, MCP). Reuse the central rule described in [Backend](docs/architecture/backend.md) instead of re-implementing it.
- **Audit everything that mutates**: non-GET requests are audit-logged with the user id (middleware); admin and moderation actions are logged individually. New admin capabilities must write audit entries.
- **Reversible moderation**: freezing an account keeps `PreviousRole`, `FrozenAt` and `FrozenReason` for restoration; follow this precedent for destructive-looking actions.

### No secrets, anywhere

Configuration is documented by key **name** only. Never commit a value from a `.env`, a connection string, a key or a token, not even in tests or docs. See [Environment variables](docs/demarrage/variables-environnement.md).

## Code style

### Backend (`back-pvzf-modding/`)

- **Clean architecture boundaries**: dependencies flow inward only (`API Layer` → `Infrastructure` → `Domain`). Controllers never touch `AppDbContext`; they call application services. Domain entities never reference EF or ASP.NET types beyond annotations.
- **One service per domain concern**: application services live under `Infrastructure/Services/Application/<Domain>/`, each behind an interface registered at startup. External integrations (email, Stripe, files) sit in `Services/External/`; auth and rate limiting in `Services/Security/`.
- **Async end to end**: every I/O path is `async`/`await` with `CancellationToken` propagation; no `.Result` or `.Wait()`. Long work leaves the request path through `IBackgroundTaskQueue` and `QueuedHostedService`.
- **Validation and errors**: DTO validation at the API boundary; failures surface as RFC 7807 `ProblemDetails` through `GlobalExceptionHandler` (4xx messages exposed, 5xx generic).
- **EF Core discipline**: `AsNoTracking()` on read paths, `AsSplitQuery()` when several collection includes risk a cartesian explosion.

### Frontend (`front-pvzf-modding/`)

The app runs **zoneless** (`provideZonelessChangeDetection()`): change detection fires only from explicit sources. The following rules are therefore **mandatory**, not stylistic:

- **Standalone components only**, no NgModules.
- **Signal-first and `OnPush`**: every component declares `changeDetection: ChangeDetectionStrategy.OnPush`; state lives in signals (`signal`, `computed`).
- **Never mutate plain fields from async callbacks**: an HTTP subscription or a `setTimeout` writing `this.someField = x` silently does not render. Land async results in signals and update them immutably.
- **Read required inputs in `ngOnInit`** or an input setter, never from constructor timing (`queueMicrotask`).
- **Signal-store pattern**: injectable services with a private writable signal, a public `asReadonly()` and `computed()` projections.
- **HTTP services per domain** under `services/request/…`, extending the shared base. No ad-hoc `HttpClient` calls in components.
- **SSR safety**: guard browser-only APIs (`localStorage`, `navigator`, GSAP) behind `isPlatformBrowser`; resolve server-side file paths relative to the bundle, never to the working directory.
- **Shared components first**: `app-select` instead of a native `<select>`, `<app-icon>` and `<app-pvzf-sprite>` for icons, and the theme-aware tokens of `src/styles/tokens.css` instead of hardcoded colors. See [Design system](docs/architecture/design-system.md).

### Tooling

| Command | What it checks | When |
|---|---|---|
| `npm run lint:quotes` | No typographic quotes in source | Part of the default `test.ps1` |
| `npm run lint:eslint` | ESLint 9 + angular-eslint on `src/**/*.{ts,html}` | Before a pull request |
| `npm run check:sprites` | Sprite registry against files on disk and derivative manifest | After touching sprites |
| `npm run assets:images` | Regenerates the committed WebP and AVIF derivatives (idempotent) | After adding raster assets |

## Documentation

- A pull request that changes an API contract, a flow, a convention or the configuration updates the matching page in the same pull request. The [documentation index](docs/README.md) maps every topic to its page.
- Each topic has **one owner page**; other pages link to it instead of repeating it.
- Keep each page in its current language. Pages describe the **current** state; history goes to [`docs/archive/`](docs/archive/README.md).
- Relative links must resolve, Mermaid diagrams must render, and the zero-emoji rule applies.

## Pull request checklist

The [pull request template](.github/pull_request_template.md) repeats this list.

- [ ] Branch `type/short-description` off `dev`; commits follow `type(scope): description` in French, without emoji
- [ ] Backend: clean-architecture boundaries respected; services behind interfaces; async and `CancellationToken` on I/O paths
- [ ] Frontend: standalone, signal-first, `OnPush`; no plain-field mutation in async callbacks; SSR-safe browser API usage
- [ ] **No emoji introduced anywhere**; icons are inline SVG (`currentColor`) or registered PvZ sprites; icon text goes through i18n
- [ ] New or changed UI strings exist in all 8 catalogs (`public/assets/i18n/*.json`)
- [ ] Animations fail open; `prefers-reduced-motion` honored
- [ ] User-facing data: soft delete preserved, drafts stay private, mutating and admin actions audit-logged
- [ ] Unit tests added or updated; E2E journey added if a user-visible flow changed
- [ ] `.\test.ps1 -CoverageThreshold 85` green locally
- [ ] `npm run lint:eslint`, `lint:quotes` and, if sprites changed, `check:sprites` pass
- [ ] Documentation updated if behavior, API, configuration or conventions changed
- [ ] No secrets in code, configuration, tests or docs
