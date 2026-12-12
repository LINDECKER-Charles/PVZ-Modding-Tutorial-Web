[Documentation](../README.md) › Testing

# Testing Handbook

*For all contributors. ~15 min read. Companion to the French execution guide, [Exécution des tests](execution-des-tests.md), and to the [performance](performance.md) page.*

How testing works in this monorepo: a test pyramid from in-memory unit tests to the real Docker stack, one root runner (`test.ps1`) that replays every CI gate locally, and a fail-closed 85% coverage gate.

---

## Test pyramid

Each layer catches what the one below cannot. Lower layers are fast and run on every change; upper layers are fewer, slower and exercise real infrastructure.

| Layer | What it proves | Tooling | Volume | CI job |
|---|---|---|---|---|
| Contract guards | i18n catalogs (8 languages = `SupportedLanguages.cs`, same keys, same `{{placeholders}}`, no emoji), token/CSS contrast in both themes, sprite registry, dotenv templates × compose (`env-contract.mjs`), ESLint, workflow lint | Node scripts, ESLint, actionlint | seconds | `_quality` |
| Unit, backend | Business rules, authorization branches, services in isolation | xUnit + EF Core **InMemory** + coverlet | ~1700 tests | `_tests` |
| Unit, frontend | Components, services, signals (zoneless) | Karma + Jasmine, ChromeHeadless | ~1580 specs | `_tests` |
| Integration, backend | What InMemory cannot: Npgsql SQL translation, CHECK/unique constraints, the backup role really connecting, draft visibility, SEO inventory, ILIKE search, MCP over HTTP, module import/export rollback, HTTP authorization per role | xUnit + **Testcontainers PostgreSQL 18** + `WebApplicationFactory` | ~70 tests, ~20 s | `_integration` |
| Migrations | No model change without a migration; every migration applies from zero; upgrade from the **production release schema with data** loses no rows | `IMigrator` + introspective seeder | 3 tests | `_integration` |
| Stack E2E | The production images (`api`, `web-ssr`, `nginx`) wired by compose: migrations by the one-shot `migrate`, SSR, nginx routing, journeys, axe a11y, contrast, responsive, both themes, desktop + mobile | Playwright against `docker compose` | ~360 tests, ~4 min (2 workers) | `_stack` |
| Image security | HIGH/CRITICAL fixable CVEs in the images, CycloneDX SBOM | trivy | 3 images | `_stack` |
| Performance budgets | Lighthouse budgets (owned by the performance page) | LHCI | 4 URLs | `_stack` |

The 85% coverage gate applies to unit tests only (backend + frontend lines); integration coverage is uploaded as an informative artifact.

---

## Philosophy

- **One entry point.** `test.ps1` (with a `test.cmd` shim) orchestrates every suite — backend xUnit, frontend Karma, lint, Playwright (E2E, a11y, responsive, contrast), Lighthouse CI and k6 — and prints a unified recap table plus an aggregated coverage summary.
- **Fast by default.** With no flags, only the fast, dependency-free suites run: backend + frontend unit tests (with coverage) and the smart-quotes lint. Ideal as a pre-commit loop. Heavy suites (browsers, running servers, the k6 binary) are opt-in via flags.
- **Local mirror of CI.** Every CI gate runs locally with the same command (`node scripts/ci/*.mjs`, the same npm scripts, the same pinned Docker images for actionlint, gitleaks and trivy). `.\test.ps1 -Ci` replays the pull-request pipeline.
- **Graceful skip, strict on demand.** A suite whose tooling is absent is marked `SKIP`; `-Strict` (implied by `-Ci`) turns every `SKIP` into a `FAIL`, as in CI where nothing may be skipped silently.
- **Fail-closed coverage gate.** `coverage-summary.ps1` merges back + front Cobertura reports; with `-FailUnder` (or `-CoverageThreshold` on the runner), a missing report counts as a failure — CI enforces **85%** on aggregated line coverage and cannot pass silently if coverage data disappears.

```powershell
.\test.ps1                       # default: unit back + unit front + quote lint + contracts
.\test.ps1 -Ci                   # mirror of the pull-request pipeline (strict, coverage 85%)
.\test.ps1 -Integration -Stack   # real PostgreSQL + the Docker stack
.\test.ps1 -All                  # every suite
.\test.ps1 -E2e -A11y            # pick suites a la carte
.\test.ps1 -CoverageThreshold 85 # make the coverage summary a blocking gate
.\test-e2e.ps1                   # shortcut: -E2e -A11y -Lighthouse
.\test-e2e.ps1 -Full             # adds -Responsive -Contrast
```

`test.cmd` / `test-e2e.cmd` are thin shims so the runners work from `cmd` too.

```mermaid
flowchart TB
    R[".\\test.ps1 [flags]"] --> SEL{"flags?"}
    SEL -- "none" --> FAST["unit:back + unit:front<br/>+ lint:quotes + contracts"]
    SEL -- "-All / explicit" --> SUITES["selected suites<br/>(missing tooling = SKIP)"]
    FAST --> RECAP["unified recap table<br/>PASS / FAIL / SKIP + duration"]
    SUITES --> RECAP
    RECAP --> COV{"unit suites ran?"}
    COV -- "yes" --> SUM["coverage-summary.ps1<br/>back + front Cobertura merge"]
    SUM --> GATE{"-CoverageThreshold > 0?"}
    GATE -- "yes, below threshold<br/>or report missing" --> X1["exit 1"]
    GATE -- "ok" --> X0["exit 0 if no suite FAILed"]
    COV -- "no" --> X0
```

---

## `test.ps1` flag reference

| Flag | Suite(s) | External requirements |
|---|---|---|
| *(none)* | `unit:back`, `unit:front`, `lint:quotes`, `contract:*` | .NET SDK, npm + `node_modules`, Chrome |
| `-Ci` | mirror of the blocking PR gates: `-Lint -Contracts -Workflows -Unit -Integration -Security -Stack`, coverage gate 85%, strict | all of the below |
| `-All` | everything below | all of the below |
| `-Unit` | `unit:back` (xUnit + coverlet) and `unit:front` (`npm run test:ci`) | .NET SDK, Chrome |
| `-Lint` | `lint:quotes` **plus** `lint:eslint` (ESLint runs only with `-Lint`/`-Ci`/`-All`) | `node_modules` |
| `-Contracts` | `contract:i18n` (`npm run check:i18n`), `contract:contrast` (`audit:contrast`), `contract:sprites` (`check:sprites`), `contract:dotenv` (`env-contract.mjs`), `contract:ci-scripts` (`node --test scripts/ci/*.test.mjs`) | Node, `node_modules` |
| `-Workflows` | `workflows` — actionlint + shellcheck on `.github/workflows` (`scan.mjs actionlint`) | Docker |
| `-Integration` | `integration` — Testcontainers PostgreSQL + migration guard, baseline = last migration of `origin/main` | .NET SDK, Docker |
| `-Security` | `security:secrets` (gitleaks, whole history) and `security:deps` (trivy on npm + .NET) | Docker, .NET SDK |
| `-Stack` | `stack:e2e` — builds the 3 images, `docker compose` on port **8230** (project `pvzf-ci`), Playwright + gate, trivy images + SBOM, then removes stack, volumes and `:ci` images | Docker, Playwright Chromium |
| `-E2e` | `e2e` — Playwright `smoke.spec.ts` + `journeys.spec.ts` | Playwright browsers; dev server auto-started; backend optional |
| `-A11y` | `a11y` — axe-core audit (`a11y.spec.ts`) | Playwright browsers |
| `-Responsive` | `responsive` — viewport matrix (`responsive.spec.ts`) | Playwright browsers |
| `-Contrast` | `contrast:tokens` (Node script, no browser) + `contrast:axe` (Playwright) | `node_modules`; Playwright for the axe half |
| `-Lighthouse` | `lighthouse` — `npm run test:lighthouse` (lighthouse build + `lhci autorun`) | `@lhci/cli` (in `node_modules`) |
| `-Load` | `load:k6` — `k6 run load-tests/smoke.js` | k6 binary on PATH **and** backend reachable on `localhost:5050` (skips otherwise) |
| `-CoverageThreshold <int>` | blocking coverage gate in % (0 = informative only, the default; 85 with `-Ci`) | unit suites must have run |
| `-Strict` | every `SKIP` counts as `FAIL` (implied by `-Ci`) | — |
| `-Help` | detailed help (`Get-Help`) | — |

Notes verified against the script:

- Backend tests run in **Release** (`dotnet test -c Release`) — this also sidesteps the locked-`bin/Debug` problem when a dev instance of the API is running.
- Playwright artifacts (`playwright-report/`, `test-results/`) are archived per suite under `.test-artifacts/<suite>/` because consecutive Playwright suites would otherwise overwrite each other.
- `test-e2e.ps1` is a thin wrapper that delegates to `test.ps1 -E2e -A11y -Lighthouse` (plus `-Responsive -Contrast` with `-Full`). If `PVZF_E2E_EMAIL`/`PVZF_E2E_PASSWORD` are unset and the backend answers on `:5050`, it injects the Development-seeded E2E account so authenticated journeys run with zero configuration.

<details>
<summary>Underlying npm scripts (run a suite directly from <code>front-pvzf-modding/</code>)</summary>

| Runner suite | npm script |
|---|---|
| `unit:front` | `npm run test:ci` (same command as CI) |
| `lint:quotes` / `lint:eslint` | `npm run lint:quotes` / `npm run lint:eslint` |
| `contract:i18n` / `contract:sprites` | `npm run check:i18n` / `npm run check:sprites` |
| `e2e` | `npm run e2e` (smoke + journeys); `npm run test:e2e` runs **every** Playwright spec |
| `a11y` | `npm run test:a11y` |
| `responsive` | `npm run test:responsive` |
| `contrast:tokens` / `contrast:axe` | `npm run audit:contrast` / `npm run test:contrast` |
| `lighthouse` | `npm run test:lighthouse` (= `build:lighthouse` + `lhci autorun`) |

</details>

---

## The suites

### Backend unit — xUnit + coverlet

- ~111 test files in `back-pvzf-modding.Tests/`, organized by domain (`Forum/`, `Tutorial/`, `Users/`, `Payments/`, ...).
- Each domain has a shared base class (e.g. `ForumTestBase`) providing an isolated **EF Core InMemory** context (`UseInMemoryDatabase` with a per-test GUID name), pre-seeded users per role, recording doubles for audit/notifications, and a no-op upload service.
- Coverage is collected via `--collect:"XPlat Code Coverage"` with `coverlet.runsettings`, output as Cobertura under `.coverage/back/`.

> [!WARNING]
> **InMemory does not validate SQL translatability.** Queries using constructs Npgsql cannot translate (e.g. `Concat`/`UNION` shapes, `Substring` inside set operations) pass green in unit tests yet throw at runtime on PostgreSQL — surfacing as a misleading 400 via the `GlobalExceptionHandler`. Any non-trivial EF query change gets an **integration test** (below), which runs it on real PostgreSQL.

### Backend integration — Testcontainers PostgreSQL (`back-pvzf-modding.IntegrationTests/`)

- One `postgres:18-alpine` container per test run (same image as compose, `fsync=off` for speed); a template database is migrated once, then every test gets its own copy (`CREATE DATABASE ... TEMPLATE`, dropped at the end). Tests are isolated and run in parallel.
- `DatabaseTest` (fresh migrated database per test, `Db` / `NewContext()`), `Seed` builders (never an explicit id), `AppServices` (real services wired on one context, doubles only for side effects outside the database), `ApiFactory` (`WebApplicationFactory<Program>` on the test database, `ClientFor(user)` signs a session cookie).
- Coverage: draft visibility matrix, SEO inventory, ILIKE search and popular tags, admin content and moderation dashboard, MCP JSON-RPC with tokens, backup role provisioning (connects as the role) and `backup_run` CHECK constraints, module import/export with rollback, `/api/admin/*` authorization per role.
- **Migration guard** (`Migrations/MigrationTests.cs`): `HasPendingModelChanges()` is false; every migration applies from an empty database; the schema at `PVZF_IT_BASELINE_MIGRATION` (CI: last migration on `origin/main`, i.e. production) is seeded by `SchemaSeeder` — introspective, 3 rows per table honoring FKs, CHECKs and uniques — then migrated to head without losing rows. A migration that drops data on purpose must be listed in `IntendedDataLoss`.
- A real bug found by these tests is quarantined with `[Fact(Skip = "QUARANTAINE: <cause, file:line>")]` until fixed, never deleted.

```powershell
.\test.ps1 -Integration          # or, directly:
dotnet test back-pvzf-modding.IntegrationTests -c Release
```

### Frontend unit — Karma + Jasmine (zoneless)

- Headless Chrome (`ng test --watch=false --code-coverage --browsers=ChromeHeadless`), Cobertura output at `front-pvzf-modding/coverage/cobertura-coverage.xml`.
- The app runs **zoneless**, but the Karma test target still declares `"polyfills": ["zone.js", "zone.js/testing"]` in `angular.json` — required by the TestBed infrastructure. Do not remove them.
- Component/service specs that exercise change detection must provide `provideZonelessChangeDetection()` in the TestBed; anything touching HTTP needs `provideHttpClient()` + `provideHttpClientTesting()` (scaffolded specs from `ng generate` lack both and fail until you add them).
- Shared helpers live in `src/testing/test-setup.ts`: `commonTestProviders()` with a no-op translate loader (i18n keys render as-is, no HTTP call to `/assets/i18n/`), and an `activatedRouteStub`; `src/testing/message.mock.ts` mocks the message service.

### E2E — Playwright (`front-pvzf-modding/e2e/`)

- `smoke.spec.ts` — backend-free journeys (home, navigation, language switching).
- `journeys.spec.ts` — critical paths (forum, tutorial, authenticated flows), replayed in at least 2 languages.
- `select.spec.ts` — backend-free journey of the shared `app-select` dropdown (language switcher): keyboard, pointer, touch, and an axe scan with the panel open. Not part of `npm run e2e`; run it with `npx playwright test e2e/select.spec.ts`.
- `helpers.ts`, `auth.ts`, `contrast-probes.ts` — shared helpers (readiness, theme forcing, axe wrapper, login, pixel and focus probes).
- The Playwright `webServer` starts the Angular dev server on `:4200` automatically — nothing to launch on the frontend side.
- The backend is **optional**: API-dependent journeys are skipped (not failed) when `localhost:5050` is unreachable. Authenticated journeys need `PVZF_E2E_EMAIL` / `PVZF_E2E_PASSWORD` (see [Configuration](../demarrage/configuration.md)); `PVZF_E2E_API` overrides the API URL.

### Stack E2E — Playwright against the Docker stack (`scripts/ci/stack-e2e.mjs`)

The same Playwright suite, pointed (`PVZF_E2E_BASE_URL`) at the production images instead of the dev server:

1. Writes a throwaway dotenv outside the artifacts (Development for the seeded E2E account, random `POSTGRES_PASSWORD`/`JWT_KEY`, `MCP_ENABLED=true`), validated by `env-contract.mjs`.
2. `docker compose -p pvzf-ci --env-file <tmp> -f compose.yaml -f compose.override.yaml up --wait` on port 8230: never the developer's stack or `.env`.
3. Preflight: `/healthz` (nginx → SSR), `/api/auth` (nginx → API), seeded account login.
4. `npx playwright test --grep-invert @quarantine` (2 workers on the production build), then the gate below.
5. Archives report, traces, videos and `compose.log` in `.test-artifacts/stack/`, then `down -v` (each cleanup step isolated, so a failing one never leaves the stack up).

In CI the images are built in the job (pull requests) or pulled from GHCR as `:<sha>` (push on `dev`): the stack that passes is exactly the one that gets deployed.

### Anti-flaky policy

- **Measured retries**: 1 retry in CI (`playwright.config.ts`); a test that passes on retry is *flaky*. `playwright-gate.mjs` lists every flaky test as a warning and fails the run above `--max-flaky` (3).
- **No silent skip**: on the stack every dependency is present, so a skip for "not reachable", "redirected by a guard" or missing member credentials fails the gate. Only explicit content-absence and admin-credential skips are tolerated, and they are counted in the report.
- **Explicit quarantine**: tag a test `@quarantine` in its title to exclude it from the blocking run, with a linked issue and an owner. Quarantine is temporary; a quarantined test is fixed or deleted.
- **Evidence**: on the retry of a failing test, Playwright records a trace and a video; screenshots on failure; everything is uploaded as the `stack-*` artifact (14 days).

### Accessibility — axe-core (`a11y.spec.ts`)

- WCAG A/AA audit via `@axe-core/playwright` (tags `wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) on the key pages (home, about, forum, tutorial, legal). Policy: **zero critical/serious violations**.

### Responsive (`responsive.spec.ts`)

- Viewport matrix **360x640 / 768x1024 / 1280x800 / 1920x1080**, horizontal-overflow detection on key pages.

### Contrast — both themes

Two halves, run together by `-Contrast`:

- `contrast:tokens` — `npm run audit:contrast` (`scripts/audit-token-contrast.mjs` with `scripts/contrast/`): WCAG AA contrast of the text/background token pairs in `src/styles/tokens.css` for **light and dark** themes, plus a static audit of CSS rules (focus rings declared outside `@layer`, disabled-state floor), without a browser.
- `contrast:axe` — `npm run test:contrast` (`contrast.spec.ts`): axe `color-contrast` on rendered pages in both themes, completed by pixel probes for text on gradients or images and for focus indicators (`contrast-probes.ts`), on public and signed-in pages (`PVZF_E2E_ADMIN_*` for the back-office).

Details, geometry of the probes and known limits: [Exécution des tests](execution-des-tests.md).

### Performance — Lighthouse CI

- `npm run test:lighthouse` builds with the **lighthouse** configuration (production optimizations, API on `:5050`, which must be running) and runs `lhci autorun` against `/en`, `/en/about`, `/en/forum`, `/en/tutorial`, `/en/mentions-legales`, browser pinned to `en-US`, median of 3 runs.
- Budgets (`.lighthouserc.json`, explained in `.lighthouserc.README.md`): performance **error at >= 0.90**, accessibility, best-practices and SEO **error at 1**, LCP, CLS and transferred bytes per resource type as errors, TBT as a warning. The full-site campaign on the Docker stack is described on the [performance](performance.md) page.

### Load — k6 (`load-tests/`)

| Script | Scenario |
|---|---|
| `smoke.js` | sanity check — the only script run by `test.ps1 -Load` |
| `forum-read.js` | read-path ramp-up on the forum |
| `signalr-notifications.js` | authorized hub: negotiation + WebSocket handshake (token via `__ENV.TOKEN`) |

Requires the k6 binary and the backend running on `:5050`. Starting SLOs live in `load-tests/lib/config.js`; run the non-smoke scenarios manually with `k6 run load-tests/<script>.js`.

---

## Coverage aggregation

`coverage-summary.ps1` merges both Cobertura reports into one table:

- **Back**: most recent `coverage.cobertura.xml` found recursively under `.coverage/back/` (coverlet writes into a GUID subfolder).
- **Front**: `front-pvzf-modding/coverage/cobertura-coverage.xml` (Karma cobertura reporter, fixed path).
- Metric: line rate (`lines-covered / lines-valid` from the Cobertura root), per module and totaled.
- `-FailUnder <percent>` makes it blocking: exit 1 below the threshold, **and exit 1 when no report is found at all** (fail-closed). `0` (default) is informative only.

```powershell
.\coverage-summary.ps1 -BackCovDir .coverage\back -FrontCovFile front-pvzf-modding\coverage\cobertura-coverage.xml -FailUnder 85
```

Output is a per-module table plus a `TOTAL` row; the gate applies to the **total**, not to each module individually. Reference figures as of December 2026: 1705 backend tests, 1584 frontend specs, 92.7% aggregated line coverage — keep new code from dragging the total toward the 85% floor.

---

## Exit codes and recap

- Each suite ends as `PASS`, `FAIL` or `SKIP` in the recap table (`Suite | Statut | Duree | Detail`), followed by the coverage table when unit suites ran.
- Exit code **0**: no suite failed and the coverage gate (if requested) passed. Exit code **1**: at least one `FAIL`, or aggregated coverage below `-CoverageThreshold`. `SKIP` never affects the exit code.

> [!WARNING]
> Do not pipe the runner (or `ng build` / `dotnet build`) into `tail`/`grep`/`Select-Object` and trust the visible outcome — the pipeline can mask the real exit code. Run the command directly and check `$LASTEXITCODE`, or redirect output to a file.

---

## CI vs local

Every gate runs on pull requests to `dev`/`main` and on pushes to `dev` (pushes to `main` only promote images already tested). Details: [CI/CD](../exploitation/ci-cd.md).

| Gate | Local | CI (reusable workflow) |
|---|---|---|
| Quote lint, ESLint | `-Lint` | `_quality` |
| i18n, contrast audit, sprites, dotenv contract, CI script tests | `-Contracts` (default run) | `_quality` |
| actionlint + shellcheck | `-Workflows` | `_quality` |
| Unit back + front, **85% coverage** (fail-closed) | `-Unit -CoverageThreshold 85` | `_tests` |
| PostgreSQL integration + migration guard | `-Integration` | `_integration` |
| gitleaks (history), trivy (dependencies) | `-Security` | `_security` (+ CodeQL C#/JS-TS and dependency-review, GitHub only) |
| Stack E2E + a11y + contrast + responsive, trivy images + SBOM | `-Stack` | `_stack` |
| Lighthouse budgets | `-Lighthouse` | `_stack`, pull requests only, informative (not a required check) |
| Dev-server Playwright (`-E2e`, `-A11y`, `-Responsive`, `-Contrast`), k6 | flags / `test-e2e.ps1` | not in CI (fast local diagnosis; the stack run covers the same specs) |

Artifacts locally: `.test-artifacts/<suite>/` (Playwright per suite), `.test-artifacts/stack/` (stack report, traces, videos, `compose.log`), `.test-artifacts/security/` (SBOMs) and `front-pvzf-modding/.lighthouseci/`.

---

## Writing a new test

### Backend (xUnit + InMemory base class)

Place the file in the matching domain folder of `back-pvzf-modding.Tests/` and inherit the domain base class (e.g. `ForumTestBase`) — it gives you an isolated `AppDbContext` (`Db`), seeded users per role (`UserId`, `ModderId`, `AdminId`, ...) and recording doubles (`Audit`, `Notifications`, `Uploads`). The established pattern is a private `NewService()` factory per test class that composes the service under test from those primitives, and assertions on `ServiceResult<T>`:

```csharp
namespace BoilerplateJWT.Tests.Forum
{
    public class TopicArchivingTests : ForumTestBase
    {
        private TopicService NewService() =>
            new(Db, new SlugService(Db), Audit, Uploads, /* collaborators wired from base fields */);

        [Fact]
        public async Task Create_TutorialByModder_Succeeds()
        {
            ServiceResult<string> result = await NewService()
                .Create(ModderId, Roles.Moddeur, CreateReq(type: TopicType.Tutorial));

            Assert.True(result.Success);
            Topic topic = await Db.Topics.SingleAsync(t => t.Slug == result.Data);
            Assert.Equal(TopicType.Tutorial, topic.Type);
        }
    }
}
```

Keep the InMemory caveat in mind: if your test covers a new EF query shape, verify it once against local PostgreSQL.

### Frontend (Jasmine, zoneless TestBed)

Co-locate the `.spec.ts` next to the unit under test. Always provide zoneless change detection; add HTTP testing providers when the unit injects `HttpClient`:

```typescript
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';

import { ForumService } from './forum.service';

describe('ForumService', () => {
  let service: ForumService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ForumService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads topics into the signal', async () => {
    const pending = service.loadTopics('en');
    http.expectOne((r) => r.url.endsWith('/api/topics')).flush({ items: [], total: 0 });
    await pending;
    expect(service.topics()).toEqual([]);
  });
});
```

Zoneless discipline applies to tests too: assert on **signals**, await the async work explicitly, and never rely on zone-driven stabilization.

Run `.\test.ps1` before pushing — the same suites gate the pipeline at 85% aggregated coverage.

---

*Last verified against the `ci/pipeline-robuste` branch (December 2026).*

[Documentation](../README.md) · [Getting Started](../demarrage/installation.md) · [CI/CD](../exploitation/ci-cd.md)
