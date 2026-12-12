[Documentation](../README.md) › Getting Started

# Getting Started

*For new developers joining the project. ~10 min read; ~5 min to a running stack with Docker, ~30-45 min natively.*

Two ways to get a working local stack — Angular SSR frontend, .NET API, PostgreSQL:

| Path | Best for | Needs |
|---|---|---|
| [A. Docker](#a-docker-fastest) | Trying the site, reviewing a change, running the MCP server | Docker + Compose plugin |
| [B. Native (no Docker)](#b-native-without-docker) | Hot reload, debugger, day-to-day development | .NET 10, Node, PostgreSQL |

---

## A. Docker (fastest)

Prerequisites: Docker with the Compose plugin, and Git. Nothing else (PostgreSQL 18, API, SSR server and nginx all run in containers).

```bash
git clone <repository-url> PVZ-Modding-Tutorial-Web
cd PVZ-Modding-Tutorial-Web
cp .env.example .env
docker compose up -d --build
# -> http://localhost:8080
```

What you get:

- **Site and API on `http://localhost:8080`** (nginx entry point, published by `compose.override.yaml`; change it with `PVZF_HTTP_PORT` in `.env`). Nothing else is published on the host.
- `.env.example` sets `ASPNETCORE_ENVIRONMENT=Development`: migrations are applied at startup and a **seeded, email-verified E2E account** is created (`e2e@local.test`, role USER; the default password is in `back-pvzf-modding/Infrastructure/Data/DevelopmentSeeder.cs`).
- **MCP server enabled** (`MCP_ENABLED=true`): sign in with an ADMIN or SUPER_ADMIN account, open "Connexions IA (MCP)" in the admin area and create a token to connect an AI client at `http://localhost:8080/api/mcp`. The seeded account is a plain USER, so it cannot create tokens until you promote it (below; see [MCP](../MCP.md)).
- Search engines are kept out (`SEO_INDEXABLE=false`); no email leaves the machine unless you provide `SMTP_*` values; the donation flow is unavailable without `STRIPE_*`.
- The `.env.example` values are disposable and local-only: never reuse them on a served environment.

Useful commands:

```bash
docker compose logs -f api        # API logs (also: web-ssr, nginx, postgres, migrate)
docker compose down               # stop (data kept in the pgdata volume)
docker compose down -v            # stop and wipe the database
```

To try the administration area (moderation, AI connections, backups tab) locally, promote the seeded account in the throwaway database, then sign out and in again so the session carries the new role:

```bash
docker compose exec postgres psql -U pvzf_modding -d pvzf_modding \
  -c "UPDATE \"Users\" SET \"Role\" = 'SUPER_ADMIN' WHERE \"Email\" = 'e2e@local.test';"
```

The full variable reference lives in [Environment Variables](variables-environnement.md); how the stack reaches staging and production is in [Deployment](../exploitation/deploiement.md).

> **Checkpoint** — `http://localhost:8080` redirects to a language-prefixed URL (`/en/...`) and renders the home page; you can log in with the seeded account.

---

## B. Native (without Docker)

```mermaid
flowchart TD
    P["1. Install prerequisites"] --> C["2. Clone the repository"]
    C --> BC["3. Backend configuration<br/>appsettings.Development.json"]
    BC --> DB["4. Create database<br/>+ apply migrations"]
    DB --> BR["5. Run the backend<br/>:5050"]
    BR --> FI["6. Frontend install<br/>npm install"]
    FI --> FR["7. Run the frontend<br/>:4200"]
    FR --> V["8. Verify end-to-end"]
    V --> T["9. Run the test suite<br/>.\\test.ps1"]
```

### 1. Prerequisites

The repo is developed on Windows and deployed on Linux; commands below are PowerShell.

| Tool | Version | Download |
|---|---|---|
| .NET SDK | **10.x** (`net10.0`) | <https://dotnet.microsoft.com/download/dotnet/10.0> |
| Node.js + npm | **22.22.3+, 24.15+ or 26+** (the `engines` range declared by Angular 22; CI and the Docker image use Node 24) | <https://nodejs.org/en/download> |
| PostgreSQL | **16+** — the Docker stack and the CI (integration tests, stack E2E) run `postgres:18` | <https://www.postgresql.org/download/> |
| Git | any recent | <https://git-scm.com/downloads> |
| PowerShell | 5.1 (built-in) or PowerShell 7 | <https://learn.microsoft.com/powershell/scripting/install/installing-powershell> |

`front-pvzf-modding/package.json` declares no `engines` field itself and there is no `.nvmrc`: the Node range comes from Angular's own package.

Optional, for the heavier test suites:

| Tool | Needed for | Download |
|---|---|---|
| Playwright browsers | E2E / a11y / responsive / contrast suites | `npx playwright install` (after step 6) |
| k6 | Load tests (`-Load`) | <https://k6.io/docs/get-started/installation/> |
| Chrome | Karma unit tests (ChromeHeadless) | usually already installed |

You also need the **EF Core CLI tools** for migrations:

```powershell
dotnet tool install --global dotnet-ef
```

> **Checkpoint** — these commands all print a version:
>
> ```powershell
> dotnet --version    # 10.x
> node --version      # v22.22.3+, v24.15+ or v26+
> psql --version      # PostgreSQL client
> dotnet ef --version
> ```

### 2. Clone the repository

```powershell
git clone <repository-url> PVZ-Modding-Tutorial-Web
cd PVZ-Modding-Tutorial-Web
```

> **Checkpoint** — you see `front-pvzf-modding/`, `back-pvzf-modding/`, `back-pvzf-modding.Tests/`, `docs/`, `compose.yaml` and `test.ps1` at the root.

### 3. Backend configuration

Secrets are **never committed**. The backend reads `appsettings.{Environment}.json`; the committed `back-pvzf-modding/appsettings.template.json` lists the keys with placeholder values (it exists and is the reference). For local work, `back-pvzf-modding/appsettings.Development.json` is **tracked** in the repository with throwaway local values: adjust the connection string and keys to your machine, and never commit a real secret into it. If it is missing (for instance after you deleted it), recreate it from the template:

```powershell
Copy-Item back-pvzf-modding\appsettings.template.json back-pvzf-modding\appsettings.Development.json
```

Then provide:

1. `ConnectionStrings:DefaultConnection` — your local PostgreSQL (host, port, database, user, password).
2. `App:JWTKey` — a long random string (32+ chars), plus `App:JWTIssuer` / `App:JWTAudience`.
3. `App:BaseUrl` — `http://localhost:4200` (drives CORS and the links in emails).
4. `EmailSettings:*` — optional in dev; without `Host`, nothing is sent and the API logs `SMTP non configuré`.
5. `Stripe:*`, `E2e:TestUser:*`, `Mcp:*`, `Backup:*` — optional sections, not in the template; see [Configuration](configuration.md).

> [!IMPORTANT]
> Never commit real connection strings, SMTP credentials, JWT keys or Stripe keys. `appsettings.json` is git-ignored; check `git status` before each commit.

> **Checkpoint** — `back-pvzf-modding\appsettings.Development.json` contains your PostgreSQL connection string and a JWT key.

### 4. Create the database and apply migrations

Create an empty database matching your connection string:

```powershell
psql -U postgres -c "CREATE DATABASE pvzf_modding_dev;"
```

Apply the EF Core migrations:

```powershell
cd back-pvzf-modding
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update
```

> [!WARNING]
> With `ASPNETCORE_ENVIRONMENT` unset, .NET resolves **Production**: `dotnet ef` would look for `appsettings.Production.json` (absent locally) instead of your dev configuration. Always set it to `Development` in the shell first.

> [!NOTE]
> In `Development` the API also applies pending migrations at startup and runs `DevelopmentSeeder` (base forum categories and the verified E2E account). This step therefore happens automatically on first run; doing it explicitly just surfaces connection problems earlier.

> **Checkpoint** — `dotnet ef database update` completes; the database has tables like `Users`, `Topics`, `Modules`.

### 5. Run the backend

```powershell
cd back-pvzf-modding
dotnet restore
dotnet run --project back-boiler-auth.csproj
```

The `http` launch profile binds the API to **`http://localhost:5050`** and sets `ASPNETCORE_ENVIRONMENT=Development`. An `https` profile exists on `https://localhost:7243`.

> **Checkpoint** — the console shows the app listening on `http://localhost:5050`. `http://localhost:5050/health/live` answers `Healthy`. There is no interactive OpenAPI page: endpoints are listed in the [API Reference](../architecture/reference-api.md).

### 6. Frontend install

```powershell
cd front-pvzf-modding
npm install
npx playwright install   # only if you plan to run E2E suites
```

> **Checkpoint** — `npm install` finishes without errors and `node_modules/` exists.

### 7. Run the frontend

```powershell
cd front-pvzf-modding
npm start
```

This runs `ng serve` on **`http://localhost:4200`** with `src/environments/environment.ts` (API at `http://localhost:5050`).

For a production-like SSR run:

```powershell
npm run build          # browser + server bundles (production configuration)
npm run serve:ssr      # Express SSR server on http://localhost:4000
```

The production bundle targets the production API origin; to measure locally against your dev backend use `npm run build:lighthouse` instead (see [Configuration](configuration.md)).

> **Checkpoint** — `http://localhost:4200` redirects to `/en` (or your detected language) and renders the home page.

### 8. Verify end-to-end

1. Open `http://localhost:4200` — you land on a language-prefixed URL.
2. Browse the **Forum** and **Tutorial** sections.
3. Register, or log in with the seeded account (`e2e@local.test`; password default in `Infrastructure/Data/DevelopmentSeeder.cs`, overridable via `E2e:TestUser:*`).
4. Toggle the theme and switch languages.

> **Checkpoint** — you can log in, the header shows your account, and no SignalR errors appear in the browser console.

### 9. Run the default test suite

From the repository root:

```powershell
.\test.ps1
```

The default run executes the backend xUnit tests, the frontend Karma/Jasmine tests (both with coverage) and the smart-quotes lint, then prints a unified recap and an aggregated coverage table. Suites whose tooling is missing are `SKIP`, never `FAIL`.

> **Checkpoint** — `unit:back`, `unit:front` and `lint:front` are **PASS**; aggregated coverage meets the 85% gate; exit code 0.

All flags and heavier suites: [Execution of the tests](../qualite/execution-des-tests.md) and [Testing](../qualite/tests.md).

---

## Troubleshooting

| Symptom | Cause | Fix |
|---|---|---|
| `docker compose up` fails with `POSTGRES_PASSWORD is required` (or `JWT_KEY`, `PUBLIC_SITE_URL`) | No `.env` next to `compose.yaml` | `cp .env.example .env` |
| Docker: port 8080 already in use | Another service holds it | Set `PVZF_HTTP_PORT` in `.env` |
| Docker: database credentials changed but login to Postgres fails | The `pgdata` volume keeps the first password | `docker compose down -v` (wipes local data) |
| Docker: SSR page shows an old build | Image not rebuilt | `docker compose up -d --build` |
| MCP endpoint answers 404 | `MCP_ENABLED` / `Mcp:Enabled` is false (default outside `.env.example`) | Enable it and restart the API |
| `dotnet ef` cannot find the connection string or targets the wrong DB | `ASPNETCORE_ENVIRONMENT` defaults to **Production** when unset | `$env:ASPNETCORE_ENVIRONMENT = 'Development'` before `dotnet ef` / `dotnet run --no-launch-profile` |
| `dotnet build` fails with file-in-use errors on `bin/Debug` | A running API locks the Debug output | Stop it, or build/test in Release (`dotnet build -c Release`; the test runner already does) |
| `&&` is a parser error | Windows PowerShell 5.1 has no chain operators | Use `;` or `if ($?) { ... }`, or PowerShell 7 |
| Files written from PS 5.1 break Node tooling (UTF-16 / BOM) | PS 5.1 default encoding | `-Encoding utf8` on `Out-File` / `Set-Content`, or edit with your IDE |
| Frontend API calls fail with CORS errors | `App:BaseUrl` differs from the frontend origin | Set `App:BaseUrl` to `http://localhost:4200` |
| API exits at startup with a connection error | PostgreSQL down or wrong credentials | Check with `psql`, fix `ConnectionStrings:DefaultConnection` |
| `npm install` / `ng` refuses your Node version | Angular 22 requires Node 22.22.3+, 24.15+ or 26+ | Upgrade Node |
| `unit:front` cannot launch a browser | Karma needs Chrome (ChromeHeadless) | Install Chrome, or set `CHROME_BIN` |
| E2E suites report Playwright missing | Browsers not installed | `npx playwright install` in `front-pvzf-modding/` |
| Port 4200 or 5050 already in use | Another instance holds the dev port | Stop it (the Docker stack only uses `8080`) |
| `test.ps1` marks suites as `SKIP` | Tooling absent (by design, not a failure) | Install what the skip message names |

> [!TIP]
> A backend behavior that looks wrong only on PostgreSQL while unit tests are green: the unit tests use the EF **InMemory** provider, which does not validate SQL translatability. See the caveat in [Testing](../qualite/tests.md).

---

## Where to go next

- [Configuration reference](configuration.md) and [Environment Variables](variables-environnement.md) — every key and variable, ports.
- [Testing](../qualite/tests.md) — all suites, flags, coverage gate.
- [Project Overview](../produit/presentation.md) — what the platform does.
- [Contribution rules](../../CONTRIBUTING.md) — no emoji in UI, zoneless discipline, commit format.

---

[Documentation](../README.md) · [Configuration](configuration.md) · [Testing](../qualite/tests.md)
