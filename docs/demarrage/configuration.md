[Documentation Hub](../README.md) › Configuration

# Configuration Reference

*For developers and operators. ~10 min read.*

Everything configurable in the project: backend `appsettings` keys, per-environment injection (dotenv → environment variables), the container stack variables, frontend build configurations, and ports.

> [!IMPORTANT]
> **Never commit secrets.** Only `appsettings.template.json` (placeholder values) is versioned. `appsettings.Development.json` is local-only and git-ignored; staging and production have **no `appsettings` file at all**: the container images exclude every `appsettings*.json` and the API is configured purely by environment variables, fed from the host `.env` written at deploy time from the `ENV_STAGING` / `ENV_PROD` GitHub secrets. If a secret ever lands in a commit, rotate it — removing the commit is not enough.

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
├── Password
├── FromName
├── FromAddress
└── TimeoutSeconds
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
| `EmailSettings:Host` | string | optional | SMTP host (`smtp.hostinger.com`). Empty = sending disabled: each send logs `SMTP non configuré` and returns `false`, nothing fails at startup |
| `EmailSettings:Port` | int | optional | SMTP port (code default `465`) |
| `EmailSettings:UseSSL` | bool | optional | `true` (default): implicit TLS on 465, mandatory STARTTLS on any other port. `false`: mandatory STARTTLS (rejected on 465). No mode ever falls back to cleartext |
| `EmailSettings:Username` | string | required if `Host` set | Full mailbox address used to authenticate |
| `EmailSettings:Password` | string | required if `Host` set | Mailbox password — secret |
| `EmailSettings:FromName` | string | optional | Sender display name; falls back to `App:Name` |
| `EmailSettings:FromAddress` | string | optional | Sender address; falls back to `Username`. Must belong to the authenticated mailbox (Hostinger) |
| `EmailSettings:TimeoutSeconds` | int | optional | Upper bound of one complete send, 5–300 (code default `30`) |
| `Contact:AdminEmails` | string[] | optional | Recipients of contact-form notifications (the visitor address goes to `Reply-To`, never `From`) |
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

### Per-environment configuration and how it is injected

| Environment | Source | Where it lives | How it gets there |
|---|---|---|---|
| Development (native) | `appsettings.Development.json` | your machine only (git-ignored) | you create it from `appsettings.template.json` |
| Development (Docker) | `.env` | your machine only (git-ignored) | `cp .env.example .env` |
| Staging | host `.env` | VPS project directory | GitHub secret `ENV_STAGING` (template `.env.staging.example`), written by `_deploy.yml` |
| Production | host `.env` | VPS project directory | GitHub secret `ENV_PROD` (template `.env.prod.example`), written by `_deploy.yml` |

In the container stack, `compose.yaml` maps the dotenv variables to ASP.NET Core environment variables (`__` section separator) in a shared `x-api-environment` block used by both `api` and `migrate`.

#### Container stack environment variables

Names only; see the `.env*.example` templates for the full list per target.

| Variable | Maps to | Notes |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `ASPNETCORE_ENVIRONMENT` | Default `Production`; `.env.example` sets `Development` (auto-migrate + seeded E2E account) |
| `PUBLIC_SITE_URL` | `App__BaseUrl`, `PVZF_SITE_URL` (SSR) | **Required**; public origin of the environment |
| `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` | Postgres init + `ConnectionStrings__DefaultConnection` | Password **required**; restricted to `[A-Za-z0-9_-]` (embedded in the connection string) |
| `JWT_KEY` / `JWT_ISSUER` / `JWT_AUDIENCE` | `App__JWTKey` / `App__JWTIssuer` / `App__JWTAudience` | Key **required**; distinct per environment |
| `APP_NAME` | `App__Name` | Optional |
| `SMTP_HOST` / `SMTP_PORT` / `SMTP_USE_SSL` / `SMTP_USERNAME` / `SMTP_PASSWORD` | `EmailSettings__*` | Optional; compose defaults `465` / `true` (Hostinger, implicit TLS) |
| `SMTP_FROM_NAME` / `SMTP_FROM_ADDRESS` | `EmailSettings__FromName` / `EmailSettings__FromAddress` | Optional; empty = `APP_NAME` / `SMTP_USERNAME` |
| `CONTACT_ADMIN_EMAIL` | `Contact__AdminEmails__0` | Optional; without it contact notifications are skipped (logged) |
| `STRIPE_SECRET_KEY` / `STRIPE_WEBHOOK_SECRET` / `STRIPE_SUCCESS_URL` / `STRIPE_CANCEL_URL` | `Stripe__*` | Optional; only the donation flow needs them |
| `ForwardedHeaders__KnownNetworks__0..n` | `ForwardedHeaders:KnownNetworks` | CIDR list of trusted proxy networks; set in `compose.yaml` to the private ranges nginx lives in |
| `CADDY_DOMAINS` | Caddy label | Staging/prod only; first domain is used by the post-deploy `/healthz` check |
| `REGISTRY`, `IMAGE_TAG`, `COMPOSE_FILE` | Compose | Forced by the pipeline on staging/prod |
| `BACKUP_AGE_RECIPIENT` | deploy script | Optional; enables the age-encrypted pre-migration dump |
| `PVZF_HTTP_PORT` | `compose.override.yaml` | Local only; host port for nginx (default `8080`) |

Secret handling and value constraints: [`docs/DEVOPS-SECRETS.md`](../DEVOPS-SECRETS.md).

For native runs, the active file is selected by `ASPNETCORE_ENVIRONMENT` at process start. Two gotchas:

- When the variable is **unset**, .NET resolves the environment to **Production** — including for `dotnet ef` CLI commands. Force `Development` locally.
- The `http` and `https` launch profiles in `Properties/launchSettings.json` set `ASPNETCORE_ENVIRONMENT=Development` for `dotnet run`; published binaries and `dotnet run --no-launch-profile` do not.

### Configuration precedence

Standard ASP.NET Core layering applies, last wins:

1. `appsettings.json` (not used for secrets here — the template is the reference)
2. `appsettings.{Environment}.json` (native runs only; absent from the images)
3. **Environment variables** with `__` as section separator — the only source in the containers; the PR E2E workflow also overrides the database with `ConnectionStrings__DefaultConnection` without touching any file
4. Command-line arguments

### Launch profiles (`Properties/launchSettings.json`)

| Profile | URL(s) | Environment |
|---|---|---|
| `http` (default for `dotnet run`) | `http://localhost:5050` | `Development` |
| `https` | `https://localhost:7243` + `http://localhost:5067` | `Development` |

### Backend startup switches

- `migrate` command-line argument (`dotnet back-boiler-auth.dll migrate`): applies EF migrations and exits. Used by the `migrate` one-shot service.
- `ForwardedHeaders:KnownNetworks` (CIDR strings): networks whose `X-Forwarded-*` headers are trusted, in addition to loopback.
- In Production, Serilog also writes to the console so the container runtime can collect logs.

---

## Frontend configuration (`front-pvzf-modding/src/environments/`)

Frontend settings are **compiled in at build time** via file replacement — there are no runtime secrets on the frontend (the `docker` configuration additionally resolves the origin at runtime, see below). Each `environment*.ts` exposes the same shape: `appName`, `production`, `apiUrl`, `siteUrl`.

| File | Build configuration | API target | Site URL | Use |
|---|---|---|---|---|
| `environment.ts` | `development` (used by `npm start`) | `http://localhost:5050` | `http://localhost:4200` | local dev server |
| `environment.test.ts` | `test` | `https://test.modding.pvzf-almanac.com` | same | staging deploys |
| `environment.prod.ts` | `production` (default for `ng build`) | `https://modding.pvzf-almanac.com` | same | production deploys |
| `environment.docker.ts` | `docker` (`npm run build:docker`) | internal API origin during SSR (`PVZF_API_ORIGIN`), same-origin in the browser | resolved at runtime (`PVZF_SITE_URL` on the SSR server, document origin in the browser) | Docker images, staging and production: **no origin baked in**, so one image is promoted unchanged from staging to production |
| `environment.lighthouse.ts` | `lighthouse` (`npm run build:lighthouse`) | `http://localhost:5050` | `http://localhost:4000` | production-optimized build measured locally against the dev backend |

Selecting a configuration:

```powershell
npm start                                  # ng serve, development configuration
ng build --configuration test              # staging bundle
npm run build                              # production bundle (default)
npm run build:lighthouse                   # lighthouse bundle (perf-measurable local build)
npm run build:docker                       # container bundle (origin resolved at runtime)
```

During SSR in the container stack, API calls go to the internal API (`PVZF_API_ORIGIN`, via `src/app/core/interceptors/ssr-api-origin.interceptor.ts`) while `HTTP_TRANSFER_CACHE_ORIGIN_MAP` keeps the transfer-cache keys on the public origin. The `test` and `production` configurations remain for the legacy hosting and standalone builds.

---

## Ports

| Context | Port | What |
|---|---|---|
| Container (internal) | `8080` | `nginx` (entry point) and `api` — never published on the host in staging/prod |
| Container (internal) | `4000` | `web-ssr` (Express SSR) |
| Container (internal) | `5432` | `postgres` |
| Local Docker | `8080` | nginx published by `compose.override.yaml` (override with `PVZF_HTTP_PORT`) |
| Native dev | `4200` / `5050` | Angular dev server / API (`dotnet run`) |
| Native | `4000` | Express SSR server (`npm run serve:ssr`, lighthouse builds) |
| Native | `7243` / `5067` | Backend `https` launch profile (HTTPS + companion HTTP) |

In staging and production nothing is published on the host: the Caddy edge reaches nginx over the external `edge` network (port 8080) using the compose labels.

> [!NOTE]
> **Legacy host topology.** `boiler-auth.config.json` still records the former loopback ports of the Apache + systemd hosting (test `4420/5065`, prod `4421/5066`). It is historical and no longer drives deployment.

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

[Documentation Hub](../README.md) · [Getting Started](installation.md) · [Deployment](../exploitation/deploiement.md)
