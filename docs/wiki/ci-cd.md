[Documentation Hub](README.md) › CI/CD

# Continuous Integration & Delivery

*For developers and release operators. ~12 min read.*

---

## Branch strategy

| Branch | Role | What happens on push |
|---|---|---|
| `dev` | Integration branch | Unit tests + coverage gate → merge `dev` into `test` → build the 3 images once → deploy to **staging** → retag as validated |
| `test` | Mirror of what is deployed on staging | Written to **only by CI** (the merge job); never push to it manually. A push on `test` triggers nothing |
| `main` | Release branch | Reached only by a **manual `test` → `main` merge**; promotes the already-validated images to production (no rebuild) and deploys |
| Pull requests → `dev` / `main` | Review gate | Playwright E2E + a11y suite (`e2e-pvzf-modding.yml`) |

> [!IMPORTANT]
> The quality gates (unit tests + fail-closed 85% coverage) run on pushes to `dev`, before anything is built. Production never rebuilds: the `main` pipeline only retags the image that already passed staging. Never push directly to `main`.

---

## Pipeline at a glance

```mermaid
flowchart TB
    subgraph PR["Pull request → dev / main"]
        PRE["e2e workflow<br/>Postgres service + live API<br/>Playwright journeys + axe-core a11y"]
    end

    subgraph DevPipe["push on dev → staging"]
        T["tests (_tests.yml)<br/>unit tests + 85% coverage gate"]
        MT["merge-to-test<br/>bot merge dev into test"]
        BU["build (_build.yml)<br/>api / web-ssr / nginx images<br/>tags :sha and :staging"]
        DS["deploy-staging (_deploy.yml)<br/>SSH, compose up --wait, /healthz"]
        SV["staging-validated (_promote.yml)<br/>retag :staging-validated"]
        T --> MT --> BU --> DS --> SV
    end

    subgraph MainPipe["push on main (manual test → main merge) → production"]
        PR2["promote (_promote.yml)<br/>:staging-validated → :prod, :latest<br/>no rebuild"]
        DP["deploy-prod (_deploy.yml)<br/>SSH, compose up --wait, /healthz"]
        PR2 --> DP
    end
```

---

## Workflow reference

All workflows live in `.github/workflows/`. `ci.yml` is the only entry point of the delivery pipeline; the underscore-prefixed files are reusable workflows (`workflow_call`). Node 24 is used in CI.

### `ci.yml` — "CI/CD"

**Triggers:** push on `dev` or `main`. A `concurrency` group per ref (`cancel-in-progress: false`) serializes runs.

| Path | Job | Reusable workflow | What it does |
|---|---|---|---|
| `dev` | `tests` | `_tests.yml` | Back and front unit tests with coverage, then the **fail-closed 85% aggregated coverage gate** |
| `dev` | `merge-to-test` | — | The GitHub Actions bot merges `dev` into the `test` branch so it always reflects what staging runs |
| `dev` | `build` | `_build.yml` | Builds the three images (`api`, `web-ssr`, `nginx`) **once**, pushes them to GHCR (`ghcr.io/<owner>/pvzf-modding/{api,web-ssr,nginx}`) tagged `:<sha>` and `:staging`. The front is built with the `docker` Angular configuration (no origin baked in) |
| `dev` | `deploy-staging` | `_deploy.yml` | Deploys to the staging host (see below) |
| `dev` | `staging-validated` | `_promote.yml` | After a successful staging deploy, retags the images `:staging-validated` |
| `main` | `promote` | `_promote.yml` | Retags `:staging-validated` as `:prod` and `:latest` — **no rebuild** |
| `main` | `deploy-prod` | `_deploy.yml` | Deploys to the production host |

Because staging and production run the same image digests, the front resolves its public origin at runtime (`PVZF_SITE_URL` on the SSR server, the document origin in the browser) rather than at build time.

### `_deploy.yml` — SSH deploy (reusable)

Inputs: `target` (`staging` | `prod`) and `branch`; secrets are the per-target SSH material, the deploy path and the dotenv content (`ENV_STAGING` / `ENV_PROD`). Steps, in order:

1. **Write the host `.env`** from the dotenv secret. The pipeline strips any `COMPOSE_FILE` / `IMAGE_TAG` line and forces its own: `compose.yaml:compose.deploy.yaml` + `IMAGE_TAG=staging` for staging, `compose.yaml:compose.deploy.yaml:compose.sauvegarde.yaml` + `IMAGE_TAG=prod` for production.
2. **Git-reset the host checkout** to the tracked branch (`test` for staging, `main` for production) (compose files and nginx config come from the repo; the app itself comes from the images).
3. **Assert the infra-vps networks exist** (`edge`, plus `sauvegardes` for prod). The deploy never creates them: it fails instead.
4. **Pull images** from GHCR with retries (ephemeral `docker login` using `GITHUB_TOKEN`).
5. **Optional pre-migration backup** — an age-encrypted `pg_dump` when `BACKUP_AGE_RECIPIENT` is set.
6. **`docker compose up -d --wait`** — the one-shot `migrate` service applies EF migrations first; if it fails, the previous API keeps serving.
7. **Public health check** — `https://<first CADDY_DOMAINS entry>/healthz`, with a self-heal that restarts the Caddy edge once if the domain is unreachable.

Compose projects are named `pvzf-modding-staging` and `pvzf-modding-prod`. The reusable workflow targets GitHub environments `staging` and `production` (approval rules can be added there).

### `e2e-pvzf-modding.yml` — "E2E - Playwright + a11y"

**Triggers:** pull requests targeting `dev` or `main`; manual `workflow_dispatch`.

Single `e2e` job with a **PostgreSQL 16 service container**:

1. Builds the backend and starts it in `Development` on `:5050` with the connection string overridden to the job-local Postgres (`--no-launch-profile` so `launchSettings.json` cannot interfere). In Development the API applies EF migrations at startup and seeds a pre-verified E2E account (`DevelopmentSeeder`).
2. Polls the API up to 90 s, then **verifies the seeded account can actually log in** (HTTP 200) before spending time on browsers.
3. Installs Playwright Chromium and runs the **E2E journeys** (`npm run e2e` — the Angular dev server on `:4200` is started by Playwright's `webServer`).
4. Runs the **a11y gate** (`npm run test:a11y`, axe-core) only if the journeys passed, so a journey failure uploads *its* artifacts before a11y could overwrite them.
5. On failure, uploads the Playwright report/test-results and the backend log as artifacts (7-day retention).

The E2E credentials in the workflow file are local to the job's ephemeral database — nothing sensitive.

---

## Quality gates summary

| Gate | Where | Fail behavior |
|---|---|---|
| Back unit tests (xUnit + coverlet) | `_tests.yml` (push on `dev`) | Blocks the pipeline: nothing is built or deployed |
| Front unit tests (Karma, `test:ci`) | `_tests.yml` | Blocks |
| **Aggregated coverage ≥ 85%** (`coverage-summary.ps1 -FailUnder 85`) | `_tests.yml` | **Fail-closed**: missing or unparsable coverage reports fail the job, not just low numbers |
| E2E journeys + axe-core a11y | `e2e` workflow on PRs | Blocks merge |
| `docker compose up --wait` (healthchecks, `migrate` exit code) | `_deploy.yml` | Job fails; a failed migration leaves the previous API serving |
| Public `/healthz` through the edge | `_deploy.yml` | One Caddy restart self-heal, then job failure |

---

## GitHub secrets

Names only. The authoritative reference (full table, constraints on values, how to set them, host prerequisites) is [`docs/DEVOPS-SECRETS.md`](../DEVOPS-SECRETS.md); the one-time migration from the former Apache/systemd hosting is in [`docs/BASCULE-INFRA-VPS.md`](../BASCULE-INFRA-VPS.md). **No secret value is ever committed.**

| Secret | Purpose |
|---|---|
| `ENV_STAGING` / `ENV_PROD` | Entire dotenv of the target (template: `.env.staging.example` / `.env.prod.example`), written to the host `.env` at deploy time |
| `STAGING_SSH_KEY` / `PROD_SSH_KEY` | Deploy SSH private key |
| `STAGING_HOST` / `PROD_HOST` | VPS address |
| `STAGING_PATH` / `PROD_PATH` | Project directory on the host |
| `*_SSH_USER`, `*_SSH_KNOWN_HOSTS` | Optional SSH user (default `root`) and pinned host keys |

`GITHUB_TOKEN` (automatic) pushes and retags the images on GHCR. The source of truth for the dotenv values is the secrets vault; `scripts/setup-secrets.sh` derives the GitHub secrets from the local `.env.staging` / `.env.prod` files.

---

[Documentation Hub](README.md) · Next: [Deployment](deployment.md) · See also: [Testing](testing.md)
