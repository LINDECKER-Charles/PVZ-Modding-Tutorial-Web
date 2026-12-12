# PVZ-Modding-Tutorial-Web

> A full-stack community platform for **Plants vs. Zombies Fusion (PvZF) modding** — learn through a structured multilingual curriculum, discuss on a moderated forum, and connect through real-time messaging.

**Angular 22 (SSR, zoneless)** · **ASP.NET Core (.NET 10)** · **PostgreSQL** · **SignalR** · **8 languages**

| | |
|---|---|
| Production | `https://modding.pvzf-almanac.com` |
| Staging | `https://test.modding.pvzf-almanac.com` |
| Frontend | Angular 22.3, standalone, zoneless, signal-first, Express SSR |
| Backend | .NET 10, clean architecture, EF Core 10 + Npgsql, JWT cookie auth |
| Quality | Unified test runner, 85% fail-closed coverage gate, e2e/a11y/contrast/Lighthouse/k6 |
| Delivery | GitHub Actions → build-once Docker images (GHCR) → Docker Compose stack on the shared infra-vps platform (Caddy edge), staging & prod environments |

---

## Documentation

The full documentation lives in **[`docs/wiki/`](docs/README.md)** — split by topic and tagged by audience (including pages written for non-technical readers). This README is the condensed single-page view.

| If you want to… | Read |
|---|---|
| Understand the product without a tech background | [Overview](docs/produit/presentation.md) · [Feature Tour](docs/produit/fonctionnalites.md) · [FAQ](docs/produit/faq.md) · [Glossary](docs/produit/glossaire.md) |
| Set up and run the project | [Getting Started](docs/demarrage/installation.md) · [Configuration](docs/demarrage/configuration.md) |
| Work on the backend | [Backend Architecture](docs/architecture/backend.md) · [API Reference](docs/architecture/reference-api.md) · [Data Model](docs/architecture/modele-de-donnees.md) |
| Work on the frontend | [Frontend Architecture](docs/architecture/frontend.md) · [Design System](docs/architecture/design-system.md) · [i18n](docs/domaines/i18n.md) |
| Test, ship, operate | [Testing](docs/qualite/tests.md) · [CI/CD](docs/exploitation/ci-cd.md) · [Deployment](docs/exploitation/deploiement.md) · [Security](docs/architecture/securite.md) |
| Contribute | [Conventions & Contribution Guide](CONTRIBUTING.md) |

---

## What the platform does

1. **Learn** — a versioned, block-based tutorial curriculum (modules → lessons → content blocks: markdown, code, video, callouts, galleries, before/after compares) with per-user progress tracking, authored by trusted contributors (`MODDEUR` role).
2. **Discuss** — a moderated forum: topics with categories, tags, threaded comments, reactions, votes, accepted answers; per-language content with translation groups; soft delete and staff-only masking.
3. **Connect** — accounts with profiles and avatars, friends, 1:1 private messaging, and real-time notifications and presence over SignalR.

Plus: a complete admin/moderation back-office (user management with strict role hierarchy, report triage, audit logs, storage and traffic analytics), Stripe donations (idempotent webhooks), unified full-text search, and full SEO treatment (SSR, hreflang, JSON-LD, dynamic sitemap).

---

## System architecture

```mermaid
flowchart LR
    subgraph Client
        B[Browser]
    end

    subgraph VPS["Linux VPS (infra-vps)"]
        E["Caddy edge (caddy-docker-proxy)<br/>TLS, routing via compose labels"]
        subgraph Stack["Docker Compose stack (pvzf-modding-*)"]
            X["nginx<br/>single entry point, path routing"]
            N["web-ssr (Node / Express)<br/>Angular SSR<br/>CSP nonce per request"]
            API["api (ASP.NET Core, .NET 10)"]
            HUB["SignalR hub<br/>/api/hubs/*"]
            PG[(PostgreSQL 18)]
            FS["uploads volume<br/>media storage"]
        end
    end

    subgraph External
        SMTP["SMTP (MailKit)"]
        STRIPE["Stripe"]
    end

    B -- HTTPS --> E
    E -- "network edge" --> X
    X -- "/ → SSR" --> N
    X -- "/api, /uploads → REST" --> API
    X -- "/api/hubs → WebSocket" --> HUB
    N -- "API calls during SSR" --> API
    API --> PG
    API --> FS
    API --> SMTP
    API <--> STRIPE
    HUB -- "notifications, messages, presence" --> B
```

Each environment (staging, prod) runs the same Compose stack, one project per environment (`pvzf-modding-staging` / `pvzf-modding-prod`). The TLS edge, shared networks, observability and off-host backups belong to the separate **infra-vps** platform; this repo only declares Caddy labels on the nginx service. Locally, the stack is published on `http://localhost:8080`; the native dev workflow keeps `4200` (front) / `5050` (API). Details: [Deployment](docs/exploitation/deploiement.md).

**Backend** — clean architecture (API Layer → Domain ← Infrastructure), 28 controllers / ~144 endpoints across users/auth, tutorial, forum, admin, moderation, payments, search and i18n. JWT (HS256) in HTTP-only cookies with a short-lived access token and a rotating, race-tolerant refresh token; ranked roles (`USER` < `MODDEUR` < `MODERATEUR` < `ADMIN` < `SUPER_ADMIN`) with a strict actor-outranks-target rule. Per-endpoint rate limiting (minute-based windows, keyed by user id, IP fallback), RFC 7807 errors, Serilog + file-based audit logging, background task queue for email and file work. Details: [Backend](docs/architecture/backend.md) · [Data Model](docs/architecture/modele-de-donnees.md).

**Frontend** — fully standalone and **zoneless** (signal-first + OnPush everywhere), lazy language-prefixed routes (`/:lang/…`) with hybrid rendering: public pages SSR for SEO, private areas client-only. Signal stores (messaging, notifications, theme, language, filters), a 401 → shared-refresh → replay interceptor, ngx-translate with a filesystem loader during SSR, and a strict design system (Material 3 tokens + Tailwind 4, dark/light themes, **no emoji — inline SVG and typed PvZ sprites only**). Details: [Frontend](docs/architecture/frontend.md) · [Design System](docs/architecture/design-system.md).

---

## Repository layout

```
PVZ-Modding-Tutorial-Web/
├── front-pvzf-modding/         # Angular SSR app (src/app, src/server.ts, e2e/, scripts/)
├── back-pvzf-modding/          # .NET 10 API — API Layer / Domain / Infrastructure / Migrations
├── back-pvzf-modding.Tests/    # xUnit suite (organized by domain)
├── docker/                     # Dockerfiles: api/, web-ssr/, nginx/ (+ nginx conf)
├── compose.yaml                # base stack: postgres, migrate, api, web-ssr, nginx
├── compose.override.yaml       # local only: publishes nginx on ${PVZF_HTTP_PORT:-8080}
├── compose.deploy.yaml         # staging/prod: GHCR images, Caddy labels, memory limits
├── compose.sauvegarde.yaml     # prod only: Postgres joins the `sauvegardes` network
├── .env*.example               # variable names per target (local / staging / prod)
├── scripts/                    # setup-secrets.sh (GitHub secrets from the dotenv files)
├── .github/workflows/          # CI/CD: ci.yml + reusable _tests/_build/_promote/_deploy, e2e
├── load-tests/                 # k6 scenarios (smoke, forum read, SignalR)
├── docs/wiki/                  # ← the documentation suite (start at README.md)
├── docs/                       # internal working notes (French), incl. DEVOPS-SECRETS.md and BASCULE-INFRA-VPS.md
├── graphify-out/               # generated codebase knowledge graph
├── test.ps1 / test-e2e.ps1     # unified test runners
└── boiler-auth.config.json     # legacy deployment topology (slugs, ports, URLs)
```

---

## Quickstart

Full walkthrough with checkpoints and troubleshooting: **[Getting Started](docs/demarrage/installation.md)**.

**With Docker** (full stack: Postgres, API, SSR, nginx):

```bash
cp .env.example .env
docker compose up -d --build
# → http://localhost:8080
```

`.env.example` sets `ASPNETCORE_ENVIRONMENT=Development`, so migrations are applied at startup and the E2E account is seeded. The API is configured by environment variables only (no `appsettings*.json` in the images).

**Native** (hot reload):

```powershell
# Backend — http://localhost:5050  (configure appsettings from the template first)
cd back-pvzf-modding
dotnet restore
dotnet ef database update
dotnet run --project back-boiler-auth.csproj

# Frontend — http://localhost:4200
cd front-pvzf-modding
npm install
npm start
```

> [!IMPORTANT]
> Secrets are never committed. Configuration is documented by key name only — see [Configuration](docs/demarrage/configuration.md). On Windows, force `ASPNETCORE_ENVIRONMENT=Development` so the API targets the dev database (the default resolves to Production).

---

## Testing

One runner orchestrates every suite for both apps — full reference: [Testing Handbook](docs/qualite/tests.md).

```powershell
.\test.ps1                    # default: back + front unit tests + quote lint, aggregated coverage
.\test.ps1 -All               # unit, lint, e2e, a11y, responsive, contrast, lighthouse, load
.\test.ps1 -CoverageThreshold 85   # fail-closed coverage gate (also enforced in CI)
.\test-e2e.ps1                # e2e + a11y + lighthouse (Playwright auto-starts the dev server)
```

Suites: xUnit (EF InMemory), Karma/Jasmine (zoneless), Playwright journeys, axe-core a11y, multi-viewport responsive, dual-theme contrast, Lighthouse budgets, k6 load.

---

## CI/CD & deployment

- **`dev`** → unit tests + **85% fail-closed coverage gate** → merge `dev` into `test` → build the three images (`api`, `web-ssr`, `nginx`) once, tagged `:<sha>` and `:staging` → SSH deploy to **staging** → retag `:staging-validated`.
- **`main`** (manual `test` → `main` merge) → retag `:staging-validated` as `:prod` / `:latest` (**no rebuild**: the image tested on staging is the one promoted) → SSH deploy to **production**.
- **PRs** run the Playwright e2e workflow against a seeded PostgreSQL.
- Deploy: the host `.env` is written from the `ENV_STAGING` / `ENV_PROD` secret, images are pulled from GHCR, then `docker compose up -d --wait` (the one-shot `migrate` service runs first; if it fails the previous API keeps serving) and a public `/healthz` check closes the job. `uploads` and `logs` live in named volumes. Secrets: [`docs/DEVOPS-SECRETS.md`](docs/DEVOPS-SECRETS.md); migration runbook from the former Apache/systemd hosting: [`docs/BASCULE-INFRA-VPS.md`](docs/exploitation/bascule-infra-vps.md).

Details: [CI/CD](docs/exploitation/ci-cd.md) · [Deployment](docs/exploitation/deploiement.md) · [Security](docs/architecture/securite.md).

---

## Project conventions (the short version)

- **No emoji in the UI** — inline SVG (`currentColor`) or typed PvZ sprites only; icon text goes through i18n.
- **Zoneless discipline** — new components are signal-first + `OnPush`; never mutate plain fields from async callbacks.
- **Fail-open animations** — content must stay visible if GSAP cannot load.
- **Coverage ≥ 85%**, soft-delete + audit for anything user-facing, `graphify update .` after code changes.
- Commits: `type(scope): description` (French), branches `dev` → `test` → `main`.

Full guide: [Conventions & Contribution](CONTRIBUTING.md).
