# PVZ-Modding-Tutorial-Web

> A full-stack community platform for **Plants vs. Zombies Fusion (PvZF) modding** — learn through a structured multilingual curriculum, discuss on a moderated forum, and connect through real-time messaging.

**Angular 20 (SSR, zoneless)** · **ASP.NET Core (.NET 10)** · **PostgreSQL** · **SignalR** · **8 languages**

| | |
|---|---|
| Production | `https://modding.pvzf-almanac.com` |
| Staging | `https://test.modding.pvzf-almanac.com` |
| Frontend | Angular 20.3, standalone, zoneless, signal-first, Express SSR |
| Backend | .NET 10, clean architecture, EF Core 10 + Npgsql, JWT cookie auth |
| Quality | Unified test runner, 85% fail-closed coverage gate, e2e/a11y/contrast/Lighthouse/k6 |
| Delivery | GitHub Actions → Linux VPS (Apache reverse proxy + systemd), test & prod environments |

---

## Documentation

The full documentation lives in **[`docs/wiki/`](docs/wiki/README.md)** — split by topic and tagged by audience (including pages written for non-technical readers). This README is the condensed single-page view.

| If you want to… | Read |
|---|---|
| Understand the product without a tech background | [Overview](docs/wiki/overview.md) · [Feature Tour](docs/wiki/features.md) · [FAQ](docs/wiki/faq.md) · [Glossary](docs/wiki/glossary.md) |
| Set up and run the project | [Getting Started](docs/wiki/getting-started.md) · [Configuration](docs/wiki/configuration.md) |
| Work on the backend | [Backend Architecture](docs/wiki/backend.md) · [API Reference](docs/wiki/api-reference.md) · [Data Model](docs/wiki/data-model.md) |
| Work on the frontend | [Frontend Architecture](docs/wiki/frontend.md) · [Design System](docs/wiki/design-system.md) · [i18n](docs/wiki/i18n.md) |
| Test, ship, operate | [Testing](docs/wiki/testing.md) · [CI/CD](docs/wiki/ci-cd.md) · [Deployment](docs/wiki/deployment.md) · [Security](docs/wiki/security.md) |
| Contribute | [Conventions & Contribution Guide](docs/wiki/conventions.md) |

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

    subgraph VPS["Linux VPS"]
        A["Apache 2.4<br/>TLS + reverse proxy<br/>HTTP/2, security headers"]
        N["Node / Express<br/>Angular SSR<br/>CSP nonce per request"]
        API["ASP.NET Core API<br/>.NET 10"]
        HUB["SignalR hub<br/>/api/hubs/*"]
        PG[(PostgreSQL)]
        FS["wwwroot/uploads<br/>media storage"]
    end

    subgraph External
        SMTP["SMTP (MailKit)"]
        STRIPE["Stripe"]
    end

    B -- HTTPS --> A
    A -- "/ → SSR" --> N
    A -- "/api → REST" --> API
    A -- "/api/hubs → WebSocket" --> HUB
    N -- "API calls during SSR" --> API
    API --> PG
    API --> FS
    API --> SMTP
    API <--> STRIPE
    HUB -- "notifications, messages, presence" --> B
```

Each environment runs the same topology on dedicated loopback ports (committed in `boiler-auth.config.json`): dev `4200/5050`, test `4420/5065`, prod `4421/5066`.

**Backend** — clean architecture (API Layer → Domain ← Infrastructure), 28 controllers / ~144 endpoints across users/auth, tutorial, forum, admin, moderation, payments, search and i18n. JWT (HS256) in HTTP-only cookies with a short-lived access token and a rotating, race-tolerant refresh token; ranked roles (`USER` < `MODDEUR` < `MODERATEUR` < `ADMIN` < `SUPER_ADMIN`) with a strict actor-outranks-target rule. Per-endpoint rate limiting (minute-based windows, keyed by user id, IP fallback), RFC 7807 errors, Serilog + file-based audit logging, background task queue for email and file work. Details: [Backend](docs/wiki/backend.md) · [Data Model](docs/wiki/data-model.md).

**Frontend** — fully standalone and **zoneless** (signal-first + OnPush everywhere), lazy language-prefixed routes (`/:lang/…`) with hybrid rendering: public pages SSR for SEO, private areas client-only. Signal stores (messaging, notifications, theme, language, filters), a 401 → shared-refresh → replay interceptor, ngx-translate with a filesystem loader during SSR, and a strict design system (Material 3 tokens + Tailwind 4, dark/light themes, **no emoji — inline SVG and typed PvZ sprites only**). Details: [Frontend](docs/wiki/frontend.md) · [Design System](docs/wiki/design-system.md).

---

## Repository layout

```
PVZ-Modding-Tutorial-Web/
├── front-pvzf-modding/         # Angular 20 SSR app (src/app, src/server.ts, e2e/, scripts/)
├── back-pvzf-modding/          # .NET 10 API — API Layer / Domain / Infrastructure / Migrations
├── back-pvzf-modding.Tests/    # xUnit suite (organized by domain)
├── devops-pvzf-modding/        # Apache vhost + systemd templates (envsubst-rendered)
├── .github/workflows/          # CI/CD pipelines (test, prod, e2e, reusable infra)
├── load-tests/                 # k6 scenarios (smoke, forum read, SignalR)
├── docs/wiki/                  # ← the documentation suite (start at README.md)
├── docs/                       # internal working notes (French)
├── graphify-out/               # generated codebase knowledge graph
├── test.ps1 / test-e2e.ps1     # unified test runners
└── boiler-auth.config.json     # deployment topology (slugs, ports, URLs)
```

---

## Quickstart

Full walkthrough with checkpoints and troubleshooting: **[Getting Started](docs/wiki/getting-started.md)**.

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
> Secrets are never committed. Configuration is documented by key name only — see [Configuration](docs/wiki/configuration.md). On Windows, force `ASPNETCORE_ENVIRONMENT=Development` so the API targets the dev database (the default resolves to Production).

---

## Testing

One runner orchestrates every suite for both apps — full reference: [Testing Handbook](docs/wiki/testing.md).

```powershell
.\test.ps1                    # default: back + front unit tests + quote lint, aggregated coverage
.\test.ps1 -All               # unit, lint, e2e, a11y, responsive, contrast, lighthouse, load
.\test.ps1 -CoverageThreshold 85   # fail-closed coverage gate (also enforced in CI)
.\test-e2e.ps1                # e2e + a11y + lighthouse (Playwright auto-starts the dev server)
```

Suites: xUnit (EF InMemory), Karma/Jasmine (zoneless), Playwright journeys, axe-core a11y, multi-viewport responsive, dual-theme contrast, Lighthouse budgets, k6 load.

---

## CI/CD & deployment

- **`dev`** → guardrails (lint, unit tests, **85% fail-closed coverage gate**) → build → migrate → deploy to **test** → auto-merge into the `test` branch → idempotent infra apply (Apache configtest, backup, rollback).
- **`main`** → build (lint + tests) → migrate → deploy to **production**.
- **PRs** run the Playwright e2e workflow against a seeded PostgreSQL.
- Runtime: Apache terminates TLS and proxies to two templated systemd services (Node SSR, .NET API) on loopback ports; `uploads/` is preserved across deploys; secrets are injected exclusively through GitHub Actions secrets.

Details: [CI/CD](docs/wiki/ci-cd.md) · [Deployment](docs/wiki/deployment.md) · [Security](docs/wiki/security.md).

---

## Project conventions (the short version)

- **No emoji in the UI** — inline SVG (`currentColor`) or typed PvZ sprites only; icon text goes through i18n.
- **Zoneless discipline** — new components are signal-first + `OnPush`; never mutate plain fields from async callbacks.
- **Fail-open animations** — content must stay visible if GSAP cannot load.
- **Coverage ≥ 85%**, soft-delete + audit for anything user-facing, `graphify update .` after code changes.
- Commits: `type(scope): description` (French), branches `dev` → `test` → `main`.

Full guide: [Conventions & Contribution](docs/wiki/conventions.md).
