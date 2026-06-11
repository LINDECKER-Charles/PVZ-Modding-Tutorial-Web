[Documentation Hub](README.md) › CI/CD

# Continuous Integration & Delivery

*For developers and release operators. ~12 min read.*

---

## Branch strategy

| Branch | Role | What happens on push |
|---|---|---|
| `dev` | Integration branch | Full test pipeline: quality gates → build → DB migration → deploy to **staging** → auto-merge `dev` into `test` → infra apply |
| `test` | Mirror of what is deployed on staging | Written to **only by CI** (the auto-merge job); never push to it manually |
| `main` | Release branch | Production pipeline: build → DB migration → deploy to **production** → infra apply |
| Pull requests → `dev` / `main` | Review gate | Quality gates (lint, unit tests, 85% coverage) **and** the full Playwright E2E + a11y suite |

> [!IMPORTANT]
> The quality gates (unit tests + fail-closed 85% coverage) run on pushes to `dev` and on PRs. The production workflow does **not** re-run them — it relies on `main` only receiving code that already passed them on `dev`. Never push directly to `main`.

---

## Pipeline at a glance

```mermaid
flowchart TB
    subgraph PR["Pull request → dev / main"]
        PRG["build-guardrails<br/>quote lint + builds + unit tests<br/>+ 85% coverage gate"]
        PRE["e2e workflow<br/>Postgres service + live API<br/>Playwright journeys + axe-core a11y"]
    end

    subgraph TestPipe["push on dev → staging"]
        G1["build-guardrails"]
        B1["build-test<br/>ESLint + Angular (test config)<br/>+ dotnet publish + tests"]
        M1["migrate-test<br/>dotnet ef database update on VPS"]
        D1["deploy-test<br/>SCP publish (uploads/logs preserved)"]
        MM["merge-dev-to-test<br/>bot merge --no-ff"]
        I1["apply-infra-test"]
        G1 --> B1 --> M1 --> D1 --> MM
        D1 --> I1
    end

    subgraph ProdPipe["push on main → production"]
        B2["build-prod<br/>ESLint + Angular (production config)<br/>+ dotnet publish + tests"]
        M2["migrate-prod"]
        D2["deploy-prod"]
        I2["apply-infra-prod"]
        B2 --> M2 --> D2 --> I2
    end

    subgraph Infra["deploy-infra (reusable, idempotent)"]
        T1["render templates (envsubst allowlist)"]
        T2["SCP to staging dir on VPS"]
        T3["backup → apply → apache2ctl configtest<br/>+ systemd-analyze verify<br/>rollback on failure"]
        T4["defer -le-ssl vhost if cert missing"]
        T1 --> T2 --> T3 --> T4
    end

    I1 -. workflow_call .-> Infra
    I2 -. workflow_call .-> Infra
```

---

## Workflow reference

All workflows live in `.github/workflows/`.

### `ci-cd-pvzf-modding-test.yml` — "CI/CD - Test"

**Triggers:** push on `dev`; pull requests targeting `dev`, `test`, or `main`; manual `workflow_dispatch`.

| # | Job | Runs on PRs? | What it does |
|---|---|---|---|
| 1 | `build-guardrails` | Yes | Smart-quote lint (`npm run lint:quotes`), front build, back build, **back unit tests with coverage** (coverlet, `coverlet.runsettings`), **front unit tests with coverage** (`npm run test:ci`), then `coverage-summary.ps1 -FailUnder 85` — the **fail-closed 85% aggregated coverage gate** |
| 2 | `build-test` | No (`if: github.event_name != 'pull_request'`) | ESLint (`npm run lint`), Angular build with `--configuration=test`, copies the front `dist/` into `back-pvzf-modding/wwwroot/`, writes `appsettings.Test.json` from the `APPSETTINGS_TEST_JSON` secret, `dotnet publish -c Release`, re-runs back tests, uploads the `back-publish-test` artifact |
| 3 | `migrate-test` | No (transitively skipped) | SCPs the backend **sources** to `<deploy-dir>-raw` on the VPS, then runs `dotnet ef database update` there with `ASPNETCORE_ENVIRONMENT=Test` — migrations are applied **before** the new binaries go live |
| 4 | `deploy-test` | No | Cleans the remote deploy dir while **preserving `uploads/`, `wwwroot/uploads/` and `logs/`**, then SCPs the published artifact into `/var/www/pvzf-modding-test` |
| 5 | `merge-dev-to-test` | No (push on `dev` only) | The GitHub Actions bot merges `origin/dev` into the `test` branch with `--no-ff` and pushes it — the `test` branch always reflects what staging is running |
| 6 | `apply-infra-test` | No | Calls the reusable `deploy-infra-pvzf-modding.yml` with `env: test` and the two test vhosts |

> [!NOTE]
> On a pull request, only `build-guardrails` runs from this workflow (every other job is gated or depends on a skipped job). The deployment chain is strictly sequential: a failed gate, build, or migration stops the release.

### `ci-cd-pvzf-modding-prod.yml` — "CI/CD - Production"

**Triggers:** push on `main`; manual `workflow_dispatch`.

| # | Job | What it does |
|---|---|---|
| 1 | `build-prod` | Same shape as `build-test` but with `--configuration=production` and `APPSETTINGS_PRODUCTION_JSON`; ESLint + `dotnet publish` + back test run gate the build |
| 2 | `migrate-prod` | Identical mechanism to `migrate-test`, against the production database (`ASPNETCORE_ENVIRONMENT=Production`, deploy dir `/var/www/pvzf-modding`) |
| 3 | `deploy-prod` | Clean (uploads/logs preserved) + SCP of the published artifact |
| 4 | `apply-infra-prod` | Calls the reusable infra workflow with `env: prod` and the two prod vhosts |

### `e2e-pvzf-modding.yml` — "E2E - Playwright + a11y"

**Triggers:** pull requests targeting `dev` or `main`; manual `workflow_dispatch`.

Single `e2e` job with a **PostgreSQL 16 service container**:

1. Builds the backend and starts it in `Development` on `:5050` with the connection string overridden to the job-local Postgres (`--no-launch-profile` so `launchSettings.json` cannot interfere). In Development the API applies EF migrations at startup and seeds a pre-verified E2E account (`DevelopmentSeeder`).
2. Polls the API up to 90 s, then **verifies the seeded account can actually log in** (HTTP 200) before spending time on browsers.
3. Installs Playwright Chromium and runs the **E2E journeys** (`npm run e2e` — the Angular dev server on `:4200` is started by Playwright's `webServer`).
4. Runs the **a11y gate** (`npm run test:a11y`, axe-core) only if the journeys passed, so a journey failure uploads *its* artifacts before a11y could overwrite them.
5. On failure, uploads the Playwright report/test-results and the backend log as artifacts (7-day retention).

The E2E credentials in the workflow file are local to the job's ephemeral database — nothing sensitive.

### `deploy-infra-pvzf-modding.yml` — "Deploy infra" (reusable)

**Triggers:** `workflow_call` (from both pipelines, with `secrets: inherit`) and manual `workflow_dispatch`. Inputs: `env` (`test`|`prod`) and `sites` (space-separated Apache vhost base names).

A `concurrency` group (`deploy-infra-pvzf-modding`, `cancel-in-progress: false`) serializes infra applies for this project.

```mermaid
flowchart LR
    R["Render templates<br/>envsubst with explicit allowlist"] --> S["SCP rendered configs<br/>to ~/infra-staging-pvzf-modding"]
    S --> A["Apply on VPS"]
    A --> B["Backup sites-enabled<br/>to /tmp/infra-backup-TS"]
    B --> C{"-le-ssl vhost and<br/>cert file missing?"}
    C -- yes --> D["SKIP + purge stale vhost<br/>(deferred until certbot bootstrap)"]
    C -- no --> E["copy vhost"]
    D --> F["apache2ctl configtest"]
    E --> F
    F -- fail --> G["restore backup<br/>re-run configtest, exit 1"]
    F -- ok --> H["copy systemd units<br/>systemd-analyze verify each"]
    H -- fail --> I["rollback that unit, exit 1"]
    H -- ok --> J["daemon-reload, reload apache,<br/>enable + restart project units"]
```

Key behaviors:

- **Template rendering** — `envsubst` with an **explicit variable allowlist** (the eight `APACHE_PVZF_MODDING_*` secrets). `${APACHE_LOG_DIR}` is deliberately *not* in the allowlist: it must survive rendering because Apache resolves it at runtime.
- **Apache safety** — the previous `sites-enabled/` is backed up; after copying, `apache2ctl configtest` must pass or the directory is emptied and restored from the backup (additive `cp -a` alone would let a newly added bad file survive).
- **Deferred HTTPS vhost** — on a fresh server the `-le-ssl` vhost references a Let's Encrypt cert that does not exist yet, which would hard-fail `configtest`. The script extracts `SSLCertificateFile` from the rendered vhost and, if the file is missing, **skips that vhost** (and purges any stale copy) instead of failing. It is applied automatically on the next run, once `certbot` has bootstrapped the certificate (see [Deployment](deployment.md)).
- **systemd safety** — each unit is validated with `systemd-analyze verify`; a failing unit is rolled back individually (previous file restored, or removed if it is new). On success: `daemon-reload`, `systemctl reload apache2`, then `enable` + `restart` of the project's back/front services.
- Backups are kept under `/tmp/infra-backup-<timestamp>` for post-mortem.

---

## Quality gates summary

| Gate | Where | Fail behavior |
|---|---|---|
| Smart-quote lint (`lint:quotes`) | `build-guardrails` | Blocks dev push / PR |
| ESLint (`npm run lint`) | `build-test` / `build-prod` | Blocks deployment build |
| Back unit tests (xUnit + coverlet) | `build-guardrails`, re-run in build jobs | Blocks |
| Front unit tests (Karma, `test:ci`) | `build-guardrails` | Blocks |
| **Aggregated coverage ≥ 85%** (`coverage-summary.ps1 -FailUnder 85`) | `build-guardrails` | **Fail-closed**: missing or unparsable coverage reports fail the job, not just low numbers |
| E2E journeys + axe-core a11y | `e2e` workflow on PRs | Blocks merge |
| `apache2ctl configtest` / `systemd-analyze verify` | `deploy-infra` | Automatic rollback + job failure |

---

## GitHub secrets

Names only — values are provisioned per the checklist in `MANUAL_SETUP.md` and `devops-pvzf-modding/GITHUB_SECRETS.md`. **No secret value is ever committed.**

| Secret | Purpose |
|---|---|
| `VPS_IP` | SSH/SCP target host for all deploy and infra jobs |
| `VPS_USER` | SSH user on the VPS |
| `SSH_PRIVATE_KEY` | Private key matching an authorized key on the VPS |
| `APPSETTINGS_TEST_JSON` | Full content of `appsettings.Test.json` (connection string, JWT material, SMTP, Stripe…) written at build time |
| `APPSETTINGS_PRODUCTION_JSON` | Same, for production |
| `APACHE_PVZF_MODDING_TEST_DOMAIN` | Staging domain, substituted into vhost templates |
| `APACHE_PVZF_MODDING_TEST_FRONT_PORT` | Staging SSR loopback port |
| `APACHE_PVZF_MODDING_TEST_BACK_PORT` | Staging API loopback port |
| `APACHE_PVZF_MODDING_TEST_DEPLOY_DIR` | Staging deploy directory |
| `APACHE_PVZF_MODDING_PROD_DOMAIN` | Production domain |
| `APACHE_PVZF_MODDING_PROD_FRONT_PORT` | Production SSR loopback port |
| `APACHE_PVZF_MODDING_PROD_BACK_PORT` | Production API loopback port |
| `APACHE_PVZF_MODDING_PROD_DEPLOY_DIR` | Production deploy directory |

> [!NOTE]
> Domain / port / deploy-dir *values* are not sensitive per se (they are also committed in `boiler-auth.config.json`), but they are injected as secrets so the vhost and systemd templates stay generic and the rendering pipeline has a single source.

---

[Documentation Hub](README.md) · Next: [Deployment](deployment.md) · See also: [Testing](testing.md)
