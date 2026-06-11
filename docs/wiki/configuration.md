[Documentation Hub](README.md) › Configuration

# Configuration Reference

*For developers and operators. ~10 min read.*

Everything configurable in the project: backend `appsettings` keys, per-environment injection, frontend build-time environments, and the port topology.

> [!IMPORTANT]
> **Never commit secrets.** Only `appsettings.template.json` (placeholder values) is versioned. `appsettings.Development.json` is local-only and git-ignored; `appsettings.Test.json` and `appsettings.Production.json` exist **only** as GitHub Actions secrets and are written on the runner at deploy time. If a secret ever lands in a commit, rotate it — removing the commit is not enough.

---

## Backend configuration (`back-pvzf-modding/appsettings.{Environment}.json`)

Start from `appsettings.template.json` and supply your own values. Key names only — bring your own values.

### Key tree

```text
Logging
└── LogLevel
    ├── Default
    └── Microsoft.AspNetCore
AllowedHosts
ConnectionStrings
└── DefaultConnection
App
├── BaseUrl
├── Name
├── SystemLogsPath
├── LogsPath
├── JWTKey
├── JWTIssuer
└── JWTAudience
EmailSettings
├── Host
├── Port
├── UseSSL
├── Username
└── Password
Contact
└── AdminEmails            (array)
Stripe                      (not in the template — add when needed)
├── SecretKey
├── WebhookSecret
├── SuccessUrl
├── CancelUrl
├── MinAmountCents
└── MaxAmountCents
E2e                         (Development only — read by DevelopmentSeeder)
└── TestUser
    ├── Email
    └── Password
```

### Key reference

| Key | Type | Required | Purpose |
|---|---|---|---|
| `Logging:LogLevel:Default` | string | optional | Base log level (template default: `Information`) |
| `Logging:LogLevel:Microsoft.AspNetCore` | string | optional | Framework log level (template default: `Warning`) |
| `AllowedHosts` | string | optional | Host filtering (`*` behind the reverse proxy) |
| `ConnectionStrings:DefaultConnection` | string | **required** | PostgreSQL connection string (host, port, database, username, password) |
| `App:BaseUrl` | string | **required** | Public frontend origin — drives CORS and links in transactional emails |
| `App:Name` | string | **required** | Application display name (emails, logs) |
| `App:SystemLogsPath` | string | **required** | Serilog rolling-file path pattern for system logs |
| `App:LogsPath` | string | **required** | Directory for the custom async audit logger (daily rolling) |
| `App:JWTKey` | string | **required** | HS256 signing key — long random secret (32+ chars) |
| `App:JWTIssuer` | string | **required** | JWT `iss` claim |
| `App:JWTAudience` | string | **required** | JWT `aud` claim |
| `EmailSettings:Host` | string | optional | SMTP host (email flows no-op/fail gracefully without it in dev) |
| `EmailSettings:Port` | int | optional | SMTP port |
| `EmailSettings:UseSSL` | bool | optional | SMTP TLS mode |
| `EmailSettings:Username` | string | optional | SMTP account |
| `EmailSettings:Password` | string | optional | SMTP password — secret |
| `Contact:AdminEmails` | string[] | optional | Recipients of contact-form notifications |
| `Stripe:SecretKey` | string | optional* | Stripe API key — use **test** keys locally; secret |
| `Stripe:WebhookSecret` | string | optional* | Stripe webhook signature secret |
| `Stripe:SuccessUrl` | string | optional* | Checkout success redirect URL |
| `Stripe:CancelUrl` | string | optional* | Checkout cancel redirect URL (also derives the billing-portal return URL) |
| `Stripe:MinAmountCents` | int | optional | Donation lower bound (code default: 100) |
| `Stripe:MaxAmountCents` | int | optional | Donation upper bound (code default: 50000) |
| `E2e:TestUser:Email` | string | optional | Development-only seeded E2E account email (code default: `e2e@local.test`) |
| `E2e:TestUser:Password` | string | optional | Development-only seeded E2E account password (code default in `DevelopmentSeeder.cs` — local-only, intentionally not a secret) |

> [!NOTE]
> *The `Stripe`, `E2e` and `Contact` sections are **not present in `appsettings.template.json`** — add them as needed. The donation flow throws a clear `InvalidOperationException` if `Stripe:SecretKey`, `Stripe:WebhookSecret`, `Stripe:SuccessUrl` or `Stripe:CancelUrl` is missing when the flow is exercised; the rest of the app works without them. The `E2e:TestUser` section is read only by `DevelopmentSeeder` (Development environment only).

### Per-environment files and how they are injected

| Environment | File | Where it lives | How it gets there |
|---|---|---|---|
| Development | `appsettings.Development.json` | your machine only (git-ignored) | you create it from `appsettings.template.json` |
| Test (staging) | `appsettings.Test.json` | CI runner → VPS | GitHub secret `APPSETTINGS_TEST_JSON` (full file content), written by `ci-cd-pvzf-modding-test.yml` before `dotnet publish` |
| Production | `appsettings.Production.json` | CI runner → VPS | GitHub secret `APPSETTINGS_PRODUCTION_JSON` (full file content), written by `ci-cd-pvzf-modding-prod.yml` before `dotnet publish` |

The active file is selected by `ASPNETCORE_ENVIRONMENT` at process start. Two gotchas:

- When the variable is **unset**, .NET resolves the environment to **Production** — including for `dotnet ef` CLI commands. Force `Development` locally.
- The `http` and `https` launch profiles in `Properties/launchSettings.json` set `ASPNETCORE_ENVIRONMENT=Development` for `dotnet run`; published binaries and `dotnet run --no-launch-profile` do not.

### Configuration precedence

Standard ASP.NET Core layering applies, last wins:

1. `appsettings.json` (not used for secrets here — the template is the reference)
2. `appsettings.{Environment}.json`
3. **Environment variables** with `__` as section separator — e.g. the PR E2E workflow overrides the database with `ConnectionStrings__DefaultConnection` without touching any file
4. Command-line arguments

### Launch profiles (`Properties/launchSettings.json`)

| Profile | URL(s) | Environment |
|---|---|---|
| `http` (default for `dotnet run`) | `http://localhost:5050` | `Development` |
| `https` | `https://localhost:7243` + `http://localhost:5067` | `Development` |

See `devops-pvzf-modding/GITHUB_SECRETS.md` and `MANUAL_SETUP.md` for the full secret-provisioning checklist (SSH material, domains, deploy directories).

---

## Frontend configuration (`front-pvzf-modding/src/environments/`)

Frontend settings are **compiled in at build time** via file replacement — there are no runtime secrets on the frontend. Each `environment*.ts` exposes the same shape: `appName`, `production`, `apiUrl`, `siteUrl`.

| File | Build configuration | API target | Site URL | Use |
|---|---|---|---|---|
| `environment.ts` | `development` (used by `npm start`) | `http://localhost:5050` | `http://localhost:4200` | local dev server |
| `environment.test.ts` | `test` | `https://test.modding.pvzf-almanac.com` | same | staging deploys |
| `environment.prod.ts` | `production` (default for `ng build`) | `https://modding.pvzf-almanac.com` | same | production deploys |
| `environment.lighthouse.ts` | `lighthouse` (`npm run build:lighthouse`) | `http://localhost:5050` | `http://localhost:4000` | production-optimized build measured locally against the dev backend |

Selecting a configuration:

```powershell
npm start                                  # ng serve, development configuration
ng build --configuration test              # staging bundle
npm run build                              # production bundle (default)
npm run build:lighthouse                   # lighthouse bundle (perf-measurable local build)
```

---

## Ports (committed topology — `boiler-auth.config.json`)

The deployment topology (slugs, URLs, deploy directories, loopback ports) is committed at the repo root. Ports per environment:

| Environment | Frontend (SSR) | Backend (API) | Public URL |
|---|---|---|---|
| Development | `4200` | `5050` | `http://localhost:4200` |
| Test | `4420` | `5065` | `https://test.modding.pvzf-almanac.com` |
| Production | `4421` | `5066` | `https://modding.pvzf-almanac.com` |

Additional local ports:

| Port | What |
|---|---|
| `4000` | Express SSR server (`npm run serve:ssr`, lighthouse builds) |
| `7243` / `5067` | Backend `https` launch profile (HTTPS + companion HTTP) |

Test and production frontends/backends bind to **loopback only**; Apache terminates TLS and reverse-proxies `/`, `/api` and `/api/hubs` (WebSocket) to them.

---

## E2E test credentials (environment variables)

The Playwright authenticated journeys read credentials from the environment, not from files:

| Variable | Purpose |
|---|---|
| `PVZF_E2E_EMAIL` | Email of a pre-verified test account (journeys are skipped when absent) |
| `PVZF_E2E_PASSWORD` | Password of that account |
| `PVZF_E2E_API` | Override of the API URL (default `http://localhost:5050`) |

Convenience behavior: when both credential variables are absent **and** the backend responds on `:5050`, `test-e2e.ps1` injects the Development-seeded account (`e2e@local.test`, matching the `E2e:TestUser:*` defaults) automatically. Any value already present in the environment wins.

---

[Documentation Hub](README.md) · [Getting Started](getting-started.md) · [Deployment](deployment.md)
