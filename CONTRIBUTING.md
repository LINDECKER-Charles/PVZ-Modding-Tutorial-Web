[Documentation Hub](docs/README.md) › Conventions

# Engineering Conventions & Contribution Guide

*For contributors — developers submitting code to this repository. ~10 min read.*

---

These conventions are enforced in code review and, where possible, by tooling. When in doubt, match the surrounding code — the codebase is the living style guide.

## Code style

### Backend (`back-pvzf-modding/`)

- **Clean architecture boundaries** — dependencies flow inward only: `API Layer` → `Infrastructure` → `Domain`. Controllers never touch `AppDbContext` directly; they call application services. Domain entities never reference EF or ASP.NET types beyond annotations.
- **One service per domain concern** — application services live under `Infrastructure/Services/Application/<Domain>/` (Forum, Tutorial, Users, I18n, Search, …), each behind an interface registered in `Program.cs`. External integrations (email, Stripe, files) sit in `Services/External/`; auth/rate-limiting in `Services/Security/`.
- **Async end to end** — all I/O paths are `async`/`await` with `CancellationToken` propagation; no `.Result`/`.Wait()`. Long work leaves the request path via `IBackgroundTaskQueue` + `QueuedHostedService`.
- **Validation and errors** — DTO validation at the API boundary; failures surface as RFC 7807 `ProblemDetails` through `GlobalExceptionHandler` (4xx messages exposed, 5xx generic).
- **EF Core discipline** — `AsNoTracking()` on read paths, `AsSplitQuery()` when multiple collection includes risk cartesian explosion. Beware: the InMemory test provider does not validate SQL translatability — exercise suspicious query shapes (`Concat`/`UNION`, set-op projections) against real PostgreSQL.

### Frontend (`front-pvzf-modding/`)

The app runs **zoneless** (`provideZonelessChangeDetection()`); change detection fires only from explicit sources. This makes the following **mandatory**, not stylistic:

- **Standalone components only** — no NgModules.
- **Signal-first + `OnPush`** — every new component declares `changeDetection: ChangeDetectionStrategy.OnPush`; state lives in signals (`signal`/`computed`), templates read signals or use the async pipe.
- **Never mutate plain fields from async callbacks** — an HTTP subscription or `setTimeout` writing `this.someField = x` will silently not render under zoneless. Land async results in signals.
- **Signal-store pattern** — injectable services with a private writable `signal`, a public `asReadonly()`, and `computed()` projections (see `MessagingStoreService`, `NotificationStoreService`).
- **HTTP services per domain** — under `services/request/{forum,tutorial,user,admin,search,payment}`, extending the shared abstract base (URL building, error normalization). No ad-hoc `HttpClient` calls in components.
- **SSR-safety** — guard browser-only APIs (`localStorage`, `navigator`, GSAP) behind `isPlatformBrowser`; never fetch over relative HTTP during SSR (see [i18n](docs/domaines/i18n.md) for the canonical example).

## Iconography — the strict no-emoji rule

> [!IMPORTANT]
> **Emoji are never used in the UI** — not in templates, not in any text rendered to the user. This is checked at every UI addition and review.

Allowed iconography, exclusively:

- **Inline SVG** with `stroke="currentColor"` (theme-aware in light/dark; `aria-hidden="true"` when decorative) — via the shared `<app-icon>` component.
- **PvZ sprites** from `assets/pvzf/*.png` via the typed `<app-pvzf-sprite>` component (`alt=""` + `aria-hidden` when decorative). The sprite registry (`src/app/components/shared/pvzf-sprite/pvzf-sprites.ts`) is the single source of truth and is validated by `npm run check:sprites`.

Tolerated: neutral monochrome geometric glyphs (`▲ ▾ ✕ ← →`) for micro-UI, because they follow `currentColor`. Any icon **text** (labels, tooltips, ARIA) must go through i18n catalogs — never hardcoded.

## Animation — fail-open principle

Reveal/scroll animations (`appReveal`, lazy-loaded GSAP) must **fail open**: if GSAP cannot load, content stays fully visible. Never ship a pattern where content starts at `opacity: 0` and depends on a script to appear — a CDN hiccup must not blank the page. Animations also run outside the change-detection cycle and honor `prefers-reduced-motion`.

## Data handling — soft delete and audit

For anything user-facing:

- **Soft delete, not hard delete** — forum content is soft-deleted so thread structure survives; moderation *masking* (`HiddenByUserId` + reason) is a separate mechanism from deletion. New user-facing entities should follow the same pattern.
- **Audit everything mutating** — all non-GET requests are audit-logged with the user id (middleware); admin/moderation actions are individually logged to the rolling audit log. New admin capabilities must write audit entries.
- **Reversible moderation** — account freezing preserves `PreviousRole`, `FrozenAt`, `FrozenReason` for restoration; follow this precedent for new destructive-looking actions.

## Testing expectations

- **Coverage gate: 85%, fail-closed** — CI aggregates back (xUnit + coverlet) and front (Karma) Cobertura reports via `coverage-summary.ps1`; below 85% the pipeline fails. New code ships with tests.
- **Unit tests** accompany every service/component change. Frontend specs use the shared test setup (`src/testing/test-setup.ts`) with a fake translate loader; the Karma target must keep its zone.js testing polyfills.
- **Add an E2E journey** (Playwright, `front-pvzf-modding/e2e/`) when a change introduces or alters a *user-visible flow* spanning multiple pages (auth, posting, messaging, checkout) — not for pure refactors covered by units.
- **Run locally before pushing** via the unified root runner:

```powershell
.\test.ps1                       # back unit + front unit + quote lint + coverage
.\test.ps1 -Unit -Lint           # + ESLint
.\test-e2e.ps1                   # E2E + a11y + Lighthouse (dev servers required)
.\test.ps1 -CoverageThreshold 85 # the exact CI gate
```

> [!NOTE]
> Capture exit codes properly: piping `ng build`/`dotnet build` into `tail`/`grep` can mask failures with a misleading exit 0. Redirect output and check the exit code explicitly.

## Git workflow

| Branch | Role |
|---|---|
| `dev` | Integration branch — every push deploys to the **test** environment, then auto-merges into `test` |
| `test` | Mirror of what is deployed on staging (written by CI, not by hand) |
| `main` | Production — pushes deploy to **prod** |

- Work on feature branches off `dev`; PRs target `dev` (or `main` for releases) and trigger the Playwright E2E workflow.
- **Commit format**: `type(scope): description` — e.g. `feat(front/forum): ...`, `refactor(back/i18n): ...`. Types follow Conventional Commits (`feat`, `fix`, `refactor`, `test`, `docs`, `chore`, …); scope identifies the app and domain.

> [!NOTE]
> Commit messages and internal docs (`docs/`) are written in **French** (working language of the team). No emoji in commit messages either. The public wiki (`docs/wiki/`) is in English.

## Quality tooling

| Command | What it checks | When |
|---|---|---|
| `graphify update .` | Refreshes the knowledge graph in `graphify-out/` (AST-only) | After any code change |
| `npm run check:sprites` | Sprite registry vs files on disk + derivative manifest (sources exist, intrinsic dimensions match, AVIF/WebP width variants present) | After touching sprites/registry |
| `npm run lint:quotes` | Smart-quote lint (no typographic quotes in source) | Part of default `test.ps1` |
| `npm run lint:eslint` | ESLint 9 + angular-eslint on `src/**/*.{ts,html}` | Before PR |
| `npm run assets:images` | Regenerates WebP/AVIF derivatives (idempotent via SHA-256 manifest); derivatives are committed | After adding raster assets |

Use `graphify query "<question>"` for architecture questions before grepping — it returns a scoped subgraph.

## Documentation expectations

- **Update `docs/wiki/` when behavior changes** — a PR that alters an API contract, a flow, a convention, or configuration must update the matching wiki page (e.g. [api-reference.md](docs/architecture/reference-api.md), [i18n.md](docs/domaines/i18n.md), [configuration.md](docs/demarrage/configuration.md)) in the same PR.
- Implementation plans and feature specs live in `docs/` (French); the wiki (`docs/wiki/`, English) documents the *current* state, not history.
- Never commit secret values anywhere — config docs list key **names** only (see [Configuration](docs/demarrage/configuration.md) and [Security](docs/architecture/securite.md)).

## PR checklist

- [ ] Branch off `dev`; commits follow `type(scope): description` (French, no emoji)
- [ ] Backend: clean-architecture boundaries respected; services behind interfaces; async + `CancellationToken` on I/O paths
- [ ] Frontend: standalone, signal-first, `OnPush`; no plain-field mutation in async callbacks; SSR-safe browser API usage
- [ ] **No emoji introduced anywhere in the UI**; icons are inline SVG (`currentColor`) or registered PvZ sprites; icon text goes through i18n
- [ ] New/changed UI strings exist in all 8 catalogs (`public/assets/i18n/*.json`)
- [ ] Animations fail open; `prefers-reduced-motion` honored
- [ ] User-facing data: soft delete preserved; mutating/admin actions audit-logged
- [ ] Unit tests added/updated; E2E journey added if a user-visible flow changed
- [ ] `.\test.ps1` green locally; coverage stays at or above the 85% gate
- [ ] `npm run lint:eslint`, `lint:quotes`, and `check:sprites` (if sprites touched) pass
- [ ] `graphify update .` run after code changes
- [ ] `docs/wiki/` updated if behavior, API, config, or conventions changed
- [ ] No secrets in code, config, tests, or docs

---

[Documentation Hub](docs/README.md) · Related: [Testing](docs/qualite/tests.md) · [CI/CD](docs/exploitation/ci-cd.md)
