[Documentation](../README.md) › Configuration Reference

# Configuration Reference

*For developers and operators. ~10 min read.*

Everything configurable in the project: backend `appsettings` keys, per-environment injection (dotenv → environment variables), frontend build configurations, and ports. The exhaustive table of container-stack (dotenv) variables lives in [Environment Variables](variables-environnement.md).

> [!IMPORTANT]
> **Never commit secrets.** `appsettings.template.json` (placeholder values) is the reference file; `appsettings.json` is git-ignored, and `appsettings.Development.json` is **tracked** (the local Development seeding relies on it) so it must only ever hold throwaway local values. Staging and production have **no `appsettings` file at all**: the container images exclude every `appsettings*.json` and the API is configured purely by environment variables, fed from the host `.env` written at deploy time from the `ENV_STAGING` / `ENV_PROD` GitHub secrets. If a secret ever lands in a commit, rotate it — removing the commit is not enough.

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
ForwardedHeaders            (not in the template — set by compose)
└── KnownNetworks          (array of CIDR)
Stripe                      (not in the template — add when needed)
├── SecretKey
├── WebhookSecret
├── MinAmountCents
└── MaxAmountCents
Mcp                         (not in the template — MCP server, off by default)
├── Enabled
├── MaxTokenLifetimeDays / DefaultTokenLifetimeDays / MaxActiveTokensPerOwner
├── RequestsPerMinute / WriteCallsPerMinute / AuthFailuresPerMinute
├── MaxRequestBodyBytes / MaxUploadBytes / MaxResultChars
└── AllowedOrigins         (array)
Backup                      (not in the template — encrypted backups, inert when empty)
├── Enabled / Environment / AgeRecipient
├── ScheduleHourUtc / NightlyDatabase / RetentionDays / LateAfterHours
├── JournalBase / PgDumpPath / AgePath / WorkDirectory
├── S3
│   └── ServiceUrl / Region / Bucket / AccessKeyId / SecretAccessKey
└── Role
    └── Name / Password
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
| `ForwardedHeaders:KnownNetworks` | string[] | optional | CIDR ranges whose `X-Forwarded-For` / `X-Forwarded-Proto` are trusted, in addition to loopback. Compose sets the three private ranges (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`) |
| `Mcp:Enabled` | bool | optional | Kill switch of the MCP server (`/api/mcp`); default `false` ⇒ endpoint answers 404, token management stays available |
| `Mcp:MaxTokenLifetimeDays` | int | optional | Maximum token lifetime (default `90`; expiry is mandatory) |
| `Mcp:DefaultTokenLifetimeDays` | int | optional | Lifetime proposed in the admin form (default `30`) |
| `Mcp:MaxActiveTokensPerOwner` | int | optional | Active tokens per administrator (default `10`) |
| `Mcp:RequestsPerMinute` / `Mcp:WriteCallsPerMinute` / `Mcp:AuthFailuresPerMinute` | int | optional | Rate limits per token (all requests, write tools) and per IP (authentication failures → 429); defaults `120` / `30` / `20` |
| `Mcp:MaxRequestBodyBytes` / `Mcp:MaxUploadBytes` / `Mcp:MaxResultChars` | long / long / int | optional | Request body cap (default 12 MiB), decoded media upload cap (8 MiB), tool result size cap (200 000 characters) |
| `Mcp:AllowedOrigins` | string[] | optional | Browser origins accepted (anti DNS-rebinding); empty by default since native MCP clients send no `Origin` |
| `Backup:Enabled` | bool | optional | Enables the nightly application pass (manual snapshots do not depend on it). Default `false` in code; `compose.sauvegarde.yaml` (production) sets `true` |
| `Backup:Environment` | string | required to back up | Object key prefix (`prod`, `local`…), `[a-z0-9-]`, 1–32 chars |
| `Backup:AgeRecipient` | string | required to back up | age **public** key (`age1…`); the API only encrypts, the private identity stays off the host |
| `Backup:S3:ServiceUrl` / `Region` / `Bucket` / `AccessKeyId` / `SecretAccessKey` | string | required to back up | S3-compatible bucket (Scaleway `fr-par` by default) and the application's write key — secret |
| `Backup:ScheduleHourUtc` / `NightlyDatabase` / `RetentionDays` / `LateAfterHours` | int / bool / int / int | optional | Nightly hour (default `3`), include the database in the nightly pass (default `false`: infra-vps already dumps it), retention (`30` days), lateness warning threshold (`26` h) |
| `Backup:JournalBase` / `PgDumpPath` / `AgePath` / `WorkDirectory` | string | optional | Database id in the infra-vps journal (`pvzf`), `pg_dump` and `age` binaries, scratch directory (default: system temp) |
| `Backup:Role:Name` / `Backup:Role:Password` | string | optional | Read role provisioned by `migrate` for the infra-vps journal (`pvzf_modding_sauvegarde`); without a password `migrate` does not touch it |
| `Stripe:SecretKey` | string | optional* | Stripe API key — use **test** keys locally; secret |
| `Stripe:WebhookSecret` | string | optional* | Stripe webhook signature secret |
| `Stripe:MinAmountCents` | int | optional | Donation lower bound (code default: 100) |
| `Stripe:MaxAmountCents` | int | optional | Donation upper bound (code default: 50000) |
| `E2e:TestUser:Email` | string | optional | Development-only seeded E2E account email (code default: `e2e@local.test`) |
| `E2e:TestUser:Password` | string | optional | Development-only seeded E2E account password (code default in `DevelopmentSeeder.cs` — local-only, intentionally not a secret) |

> [!NOTE]
> The `Mcp` and `Backup` sections are fully optional and inert when absent: MCP is off, and the "Sauvegardes" tab reports "not configured". Behaviour and operations: [MCP](../MCP.md), [Backups](../SAUVEGARDES.md).
>
> *The `Stripe` and `E2e` sections (and `Mcp`, `Backup`, `ForwardedHeaders`) are **not present in `appsettings.template.json`** — add them as needed (`Contact` and `EmailSettings` are). If `Stripe:SecretKey` or `Stripe:WebhookSecret` is empty, checkout, portal and webhook answer **503** (`PaymentsUnavailableException`; the missing setting is logged, never returned); donation history, supporter status and the rest of the app keep working. Checkout and billing-portal return URLs derive from `App:BaseUrl` and the donor's UI language (`/<lang>/donation/success|cancel|history`): nothing to configure per environment. Webhook endpoint and subscribed events: [Payments](../domaines/paiements.md#configuration). The `E2e:TestUser` section is read only by `DevelopmentSeeder` (Development environment only).

### Per-environment configuration and how it is injected

| Environment | Source | Where it lives | How it gets there |
|---|---|---|---|
| Development (native) | `appsettings.Development.json` | tracked in the repository, throwaway local values only | adjust it locally, never commit a real secret into it |
| Development (Docker) | `.env` | your machine only (git-ignored) | `cp .env.example .env` |
| Staging | host `.env` | VPS project directory | GitHub secret `ENV_STAGING` (template `.env.staging.example`), written by `_deploy.yml` |
| Production | host `.env` | VPS project directory | GitHub secret `ENV_PROD` (template `.env.prod.example`), written by `_deploy.yml` |

In the container stack, `compose.yaml` maps the dotenv variables to ASP.NET Core environment variables (`__` section separator) in a shared `x-api-environment` block used by both `api` and `migrate`.

#### Container stack environment variables

The dotenv variables of the stack (`POSTGRES_*`, `JWT_*`, `SMTP_*`, `STRIPE_*`, `MCP_*`, `BACKUP_*`, `SEO_INDEXABLE`, `CADDY_DOMAINS`, ...) and the `Section__Key` they map to are listed exhaustively, per target, in [Environment Variables](variables-environnement.md). Templates: `.env.example` (local), `.env.staging.example`, `.env.prod.example`. Secret handling and value constraints: [DevOps Secrets](../DEVOPS-SECRETS.md).

For native runs, the active file is selected by `ASPNETCORE_ENVIRONMENT` at process start. Two gotchas:

- When the variable is **unset**, .NET resolves the environment to **Production** — including for `dotnet ef` CLI commands. Force `Development` locally.
- The `http` and `https` launch profiles in `Properties/launchSettings.json` set `ASPNETCORE_ENVIRONMENT=Development` for `dotnet run`; published binaries and `dotnet run --no-launch-profile` do not.

### Configuration precedence

Standard ASP.NET Core layering applies, last wins:

1. `appsettings.json` (not used for secrets here — the template is the reference)
2. `appsettings.{Environment}.json` (native runs only; absent from the images)
3. **Environment variables** with `__` as section separator — the only source in the containers; the integration tests also override the database with the connection string of their throwaway PostgreSQL without touching any file
4. Command-line arguments

### Launch profiles (`Properties/launchSettings.json`)

| Profile | URL(s) | Environment |
|---|---|---|
| `http` (default for `dotnet run`) | `http://localhost:5050` | `Development` |
| `https` | `https://localhost:7243` + `http://localhost:5067` | `Development` |

### Backend startup switches

- `migrate` command-line argument (`dotnet back-boiler-auth.dll migrate`): applies EF migrations and exits. Used by the `migrate` one-shot service.
- `ForwardedHeaders:KnownNetworks` (CIDR strings): networks whose `X-Forwarded-*` headers are trusted, in addition to loopback (see the key reference above).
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

During SSR in the container stack, API calls go to the internal API (`PVZF_API_ORIGIN`, via `src/app/core/interceptors/ssr-api-origin.interceptor.ts`) while `HTTP_TRANSFER_CACHE_ORIGIN_MAP` keeps the transfer-cache keys on the public origin. The `test` and `production` configurations remain for the legacy hosting and standalone builds. On the SSR server, `PVZF_SEO_INDEXABLE` (`true`/`false`, fed by `SEO_INDEXABLE` in compose) decides whether the site is indexable: only production sets it (see [SEO](../domaines/seo.md)); `PVZF_SITE_URL` gives the public origin.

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
> **Legacy host topology.** A local `boiler-auth.config.json` (git-ignored, absent from a fresh clone) may record the former loopback ports of the Apache + systemd hosting (test `4420/5065`, prod `4421/5066`). It is historical and drives nothing.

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

[Documentation](../README.md) · [Getting Started](installation.md) · [Deployment](../exploitation/deploiement.md)
