[Documentation](../README.md) › Testing

# Testing Handbook

*For all contributors. ~15 min read. Companion to the French execution guide, [Exécution des tests](execution-des-tests.md), and to the [performance](performance.md) page.*

How testing works in this monorepo: one unified runner at the root, eight suites across both apps, and a fail-closed 85% coverage gate.

---

## Philosophy

- **One entry point.** `test.ps1` (with a `test.cmd` shim) orchestrates every suite — backend xUnit, frontend Karma, lint, Playwright (E2E, a11y, responsive, contrast), Lighthouse CI and k6 — and prints a unified recap table plus an aggregated coverage summary.
- **Fast by default.** With no flags, only the fast, dependency-free suites run: backend + frontend unit tests (with coverage) and the smart-quotes lint. Ideal as a pre-commit loop. Heavy suites (browsers, running servers, the k6 binary) are opt-in via flags.
- **Graceful skip.** A suite whose tooling is absent is marked `SKIP`, never `FAIL`. Exit code is 1 only when a suite actually fails (or the coverage gate is breached). Skips never fail the run.
- **Fail-closed coverage gate.** `coverage-summary.ps1` merges back + front Cobertura reports; with `-FailUnder` (or `-CoverageThreshold` on the runner), a missing report counts as a failure — CI enforces **85%** on aggregated line coverage and cannot pass silently if coverage data disappears.

```powershell
.\test.ps1                       # default: unit back + unit front + quote lint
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
    SEL -- "none" --> FAST["unit:back + unit:front<br/>+ lint:front (quotes)"]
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
| *(none)* | `unit:back`, `unit:front`, `lint:front` (smart-quotes only) | .NET SDK, npm + `node_modules`, Chrome |
| `-All` | everything below | all of the below |
| `-Unit` | `unit:back` (xUnit + coverlet) and `unit:front` (Karma + coverage) | .NET SDK, Chrome |
| `-Lint` | `lint:front` — smart-quotes **plus ESLint** (ESLint runs only with `-Lint`/`-All`, not in the default run) | `node_modules` |
| `-E2e` | `e2e` — Playwright `smoke.spec.ts` + `journeys.spec.ts` | Playwright browsers; dev server auto-started; backend optional |
| `-A11y` | `a11y` — axe-core audit (`a11y.spec.ts`) | Playwright browsers |
| `-Responsive` | `responsive` — viewport matrix (`responsive.spec.ts`) | Playwright browsers |
| `-Contrast` | `contrast:tokens` (Node script, no browser) + `contrast:axe` (Playwright) | `node_modules`; Playwright for the axe half |
| `-Lighthouse` | `lighthouse` — `npm run test:lighthouse` (lighthouse build + `lhci autorun`) | `@lhci/cli` (in `node_modules`) |
| `-Load` | `load:k6` — `k6 run load-tests/smoke.js` | k6 binary on PATH **and** backend reachable on `localhost:5050` (skips otherwise) |
| `-CoverageThreshold <int>` | blocking coverage gate in % (0 = informative only, the default) | unit suites must have run |
| `-Help` | detailed help (`Get-Help`) | — |

Notes verified against the script:

- Backend tests run in **Release** (`dotnet test -c Release`) — this also sidesteps the locked-`bin/Debug` problem when a dev instance of the API is running.
- Playwright artifacts (`playwright-report/`, `test-results/`) are archived per suite under `.test-artifacts/<suite>/` because consecutive Playwright suites would otherwise overwrite each other.
- `test-e2e.ps1` is a thin wrapper that delegates to `test.ps1 -E2e -A11y -Lighthouse` (plus `-Responsive -Contrast` with `-Full`). If `PVZF_E2E_EMAIL`/`PVZF_E2E_PASSWORD` are unset and the backend answers on `:5050`, it injects the Development-seeded E2E account so authenticated journeys run with zero configuration.

<details>
<summary>Underlying npm scripts (run a suite directly from <code>front-pvzf-modding/</code>)</summary>

| Runner suite | npm script |
|---|---|
| `unit:front` | `npx ng test --watch=false --code-coverage --browsers=ChromeHeadless` (close to `test:ci`) |
| `lint:front` | `npm run lint:quotes` (+ `npm run lint:eslint` with `-Lint`/`-All`) |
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
> **InMemory does not validate SQL translatability.** Queries using constructs Npgsql cannot translate (e.g. `Concat`/`UNION` shapes, `Substring` inside set operations) pass green in unit tests yet throw at runtime on PostgreSQL — surfacing as a misleading 400 via the `GlobalExceptionHandler`. Any non-trivial EF query change must be exercised against a real PostgreSQL database (run the app locally and hit the endpoint) before merging.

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

Output is a per-module table plus a `TOTAL` row; the gate applies to the **total**, not to each module individually. Reference figures as of June 2026: ~1261 backend tests, ~1357 frontend specs, ~92.6% aggregated line coverage — keep new code from dragging the total toward the 85% floor.

---

## Exit codes and recap

- Each suite ends as `PASS`, `FAIL` or `SKIP` in the recap table (`Suite | Statut | Duree | Detail`), followed by the coverage table when unit suites ran.
- Exit code **0**: no suite failed and the coverage gate (if requested) passed. Exit code **1**: at least one `FAIL`, or aggregated coverage below `-CoverageThreshold`. `SKIP` never affects the exit code.

> [!WARNING]
> Do not pipe the runner (or `ng build` / `dotnet build`) into `tail`/`grep`/`Select-Object` and trust the visible outcome — the pipeline can mask the real exit code. Run the command directly and check `$LASTEXITCODE`, or redirect output to a file.

---

## CI vs local

| Suite | Local (opt-in flags) | CI |
|---|---|---|
| Backend + frontend unit + coverage | default run | reusable `_tests.yml`, called by `ci.yml` on every push to `dev` (pushes to `main` only promote images already tested) |
| Smart-quotes lint | default run | `_tests.yml` |
| 85% coverage gate | `-CoverageThreshold 85` | `coverage-summary.ps1 ... -FailUnder 85` in `_tests.yml` — blocks the merge into `test` and the staging deploy |
| E2E + a11y | `-E2e -A11y` / `test-e2e.ps1` | dedicated `e2e-pvzf-modding.yml` workflow on PRs to `dev`/`main` |
| Responsive, contrast, `select.spec.ts`, Lighthouse, k6 | flags / `test-e2e.ps1 -Full` | not in CI — run locally before significant UI or perf changes |

The PR E2E workflow spins up an ephemeral `postgres:16` service, boots the backend in `Development` (migrations + seeding happen at startup, the seeded login is verified before tests), installs Chromium, then runs `npm run e2e` and `npm run test:a11y` with the seeded `PVZF_E2E_*` credentials. On failure it uploads `playwright-report/`, `test-results/` and the backend log.

Artifacts locally: `.test-artifacts/<suite>/` (Playwright reports and traces per suite) and `front-pvzf-modding/.lighthouseci/` (Lighthouse reports per URL).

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

*Last verified against commit `cee2b8b`. A parallel branch is reworking the CI and test strategy; this page will be updated when it lands.*

[Documentation](../README.md) · [Getting Started](../demarrage/installation.md) · [CI/CD](../exploitation/ci-cd.md)
