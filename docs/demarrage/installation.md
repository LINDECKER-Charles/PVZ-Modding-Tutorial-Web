[Documentation Hub](../README.md) › Getting Started

# Getting Started

*For new developers joining the project. ~15 min read, ~30-45 min to a fully running stack.*

Welcome! This guide takes you from a fresh machine to a working local stack — Angular SSR frontend, .NET API, PostgreSQL database — with the test suite green. Follow the steps in order; each one ends with a checkpoint so you know you are on track.

> [!TIP]
> **Fastest path: Docker.** With Docker and the Compose plugin installed, the whole stack (PostgreSQL 18, API, SSR, nginx) runs without any of the steps below:
>
> ```bash
> cp .env.example .env
> docker compose up -d --build
> # → http://localhost:8080
> ```
>
> `.env.example` sets `ASPNETCORE_ENVIRONMENT=Development`, so migrations are applied at startup and the E2E account is seeded. The API reads its configuration from environment variables only (see [Configuration](configuration.md)). The native workflow below (API on `:5050`, `npm start` on `:4200`) remains the way to get hot reload and debugging, and is unchanged. For how the stack is deployed, see [Deployment](../exploitation/deploiement.md).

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

---

## 1. Prerequisites

Install the following (the repo is developed on Windows and deployed on Linux — commands below are PowerShell):

| Tool | Version | Download |
|---|---|---|
| .NET SDK | **10.x** | <https://dotnet.microsoft.com/download/dotnet/10.0> |
| Node.js + npm | **22.22+ or 24.15+** (Angular 22) | <https://nodejs.org/en/download> |
| PostgreSQL | recent (16+ recommended, CI uses 16) | <https://www.postgresql.org/download/> |
| Git | any recent | <https://git-scm.com/downloads> |
| PowerShell | 5.1 (built-in) or PowerShell 7 | <https://learn.microsoft.com/powershell/scripting/install/installing-powershell> |

Optional, for the heavier test suites:

| Tool | Needed for | Download |
|---|---|---|
| Playwright browsers | E2E / a11y / responsive / contrast suites | `npx playwright install` (after step 6) |
| k6 | Load tests (`-Load`) | <https://k6.io/docs/get-started/installation/> |
| Chrome | Karma unit tests (ChromeHeadless) | usually already installed |

You will also need the **EF Core CLI tools** for migrations:

```powershell
dotnet tool install --global dotnet-ef
```

> **Checkpoint** — these commands all print a version:
>
> ```powershell
> dotnet --version    # 10.x
> node --version      # v22.22+ or v24.15+
> psql --version      # PostgreSQL client
> dotnet ef --version
> ```

---

## 2. Clone the repository

```powershell
git clone <repository-url> PVZ-Modding-Tutorial-Web
cd PVZ-Modding-Tutorial-Web
```

> **Checkpoint** — you should now see `front-pvzf-modding/`, `back-pvzf-modding/`, `back-pvzf-modding.Tests/`, `test.ps1` and `boiler-auth.config.json` at the root.

---

## 3. Backend configuration

Secrets are **never committed**. The backend reads `appsettings.{Environment}.json`; for local work that file is `appsettings.Development.json`, which you create from the committed template:

```powershell
Copy-Item back-pvzf-modding\appsettings.template.json back-pvzf-modding\appsettings.Development.json
```

Then edit `appsettings.Development.json` and provide your own values:

1. `ConnectionStrings:DefaultConnection` — point at your local PostgreSQL (host, port, database name, user, password).
2. `App:JWTKey` — generate a long random string (at least 32 chars), plus `App:JWTIssuer` / `App:JWTAudience`.
3. `App:BaseUrl` — set to `http://localhost:4200` for local development (used for CORS and links in emails).
4. `EmailSettings:*` — optional in dev; email-dependent flows no-op or fail gracefully without a real SMTP server.
5. `Stripe:*` and `E2e:TestUser:*` — optional sections (not in the template); see [Configuration](configuration.md) for the full key reference.

> [!IMPORTANT]
> `appsettings.Development.json` is git-ignored and must stay that way. Never commit a file containing real connection strings, SMTP credentials, JWT keys, or Stripe keys.

> **Checkpoint** — `back-pvzf-modding\appsettings.Development.json` exists and contains your PostgreSQL connection string and a JWT key.

---

## 4. Create the database and apply migrations

Create an empty database matching the name in your connection string (via pgAdmin or `psql`):

```powershell
psql -U postgres -c "CREATE DATABASE pvzf_modding_dev;"
```

Then apply the EF Core migrations:

```powershell
cd back-pvzf-modding
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update
```

> [!WARNING]
> When `ASPNETCORE_ENVIRONMENT` is not set, .NET resolves it to **Production** — `dotnet ef` would then look for `appsettings.Production.json` (which you do not have locally) instead of your dev configuration. Always set it to `Development` in the shell session before running EF commands.

> [!NOTE]
> In `Development`, the API also auto-applies pending migrations at startup (`MigrateAsync`) and runs `DevelopmentSeeder`, which seeds base forum categories and a verified E2E test account. So strictly speaking this step happens automatically on first run — doing it explicitly just surfaces connection-string problems earlier.

> **Checkpoint** — `dotnet ef database update` completes without errors; your database now contains tables like `Users`, `Topics`, `Modules`.

---

## 5. Run the backend

```powershell
cd back-pvzf-modding
dotnet restore
dotnet run --project back-boiler-auth.csproj
```

The `http` launch profile (from `Properties/launchSettings.json`) binds the API to **`http://localhost:5050`** and sets `ASPNETCORE_ENVIRONMENT=Development` for you. There is also an `https` profile on `https://localhost:7243`.

> **Checkpoint** — the console shows the app listening on `http://localhost:5050`, migrations applied, and the dev seeder ran. Open `http://localhost:5050/swagger` — the Swagger UI lists the API endpoints (Scalar docs are also available in development).

---

## 6. Frontend install

```powershell
cd front-pvzf-modding
npm install
```

If you plan to run E2E suites later, also install the Playwright browsers now:

```powershell
npx playwright install
```

> **Checkpoint** — `npm install` finishes without errors and `node_modules/` exists.

---

## 7. Run the frontend

```powershell
cd front-pvzf-modding
npm start
```

This runs `ng serve` on **`http://localhost:4200`**, using `src/environments/environment.ts` (API at `http://localhost:5050`).

For a production-like SSR run instead:

```powershell
npm run build          # browser + server bundles
npm run serve:ssr      # Express SSR server on http://localhost:4000
```

> **Checkpoint** — `http://localhost:4200` redirects to `http://localhost:4200/en` (or your detected language) and renders the home page with PvZ sprites and theme toggle.

---

## 8. Verify the stack end-to-end

1. Open `http://localhost:4200` — you are redirected to a language-prefixed URL (`/en/...`).
2. Browse to the **Forum** and **Tutorial** sections — content loads from the API (the dev seeder created base forum categories).
3. Register a new account, or log in with the seeded E2E test account (`e2e@local.test`; the password default lives in `Infrastructure/Data/DevelopmentSeeder.cs` and can be overridden via `E2e:TestUser:*` keys).
4. Toggle dark/light theme and switch languages — both should work without reload glitches.

> **Checkpoint** — you can log in, the header shows your account, and real-time notifications connect (no SignalR errors in the browser console).

---

## 9. Run the default test suite

From the repository root:

```powershell
.\test.ps1
```

The default run executes the fast, dependency-free suites: backend xUnit tests, frontend Karma/Jasmine tests (both with coverage) and the smart-quotes lint, then prints a unified recap and an aggregated coverage table. Suites whose tooling is missing are marked `SKIP`, never `FAIL`.

> **Checkpoint** — the recap shows `unit:back`, `unit:front` and `lint:front` as **PASS**, followed by the coverage summary (target is 85%+ aggregated). Exit code is 0.

See the [Testing handbook](../qualite/tests.md) for all flags and the heavier suites.

---

## Troubleshooting first-run problems

| Symptom | Cause | Fix |
|---|---|---|
| `dotnet ef` cannot find your connection string, or targets the wrong DB | `ASPNETCORE_ENVIRONMENT` defaults to **Production** when unset; only `dotnet run` with a launch profile sets it for you | `$env:ASPNETCORE_ENVIRONMENT = 'Development'` in the session before `dotnet ef` / `dotnet run --no-launch-profile` |
| `dotnet build` fails with file-in-use errors on `bin/Debug` | A running API instance locks the Debug output | Stop the running instance, or build/test in Release: `dotnet build -c Release` (the test runner already uses `-c Release` for this reason) |
| `&&` is a parser error in the terminal | Windows PowerShell 5.1 has no pipeline chain operators | Use `;` or `if ($?) { ... }`, or run PowerShell 7 |
| Files written from PS 5.1 come out as UTF-16 / with BOM and break Node tooling | PS 5.1 default encoding is UTF-16 LE with BOM | Pass `-Encoding utf8` to `Out-File`/`Set-Content`, or edit with your IDE |
| Backend starts but frontend API calls fail with CORS errors | `App:BaseUrl` does not match the frontend origin | Set `App:BaseUrl` to `http://localhost:4200` in `appsettings.Development.json` |
| API exits at startup with a connection error | PostgreSQL not running, or wrong credentials in `ConnectionStrings:DefaultConnection` | Verify with `psql`, fix the connection string |
| `unit:front` fails to launch a browser | Karma needs Chrome for ChromeHeadless | Install Chrome, or set `CHROME_BIN` to a Chromium binary |
| E2E suites report Playwright missing | Browsers not installed | `npx playwright install` in `front-pvzf-modding/` |
| Port 4200 or 5050 already in use | Another instance (or app) holds the dev port | Stop it, or free the port. (If the Docker stack is up, it only uses `8080`; `boiler-auth.config.json` records the legacy host ports and is historical) |
| `test.ps1` marks suites as `SKIP` | Tooling for that suite is absent (by design, skips are not failures) | Install the listed prerequisite (the skip message says which one) |

> [!TIP]
> When a backend behavior looks wrong only on PostgreSQL but unit tests are green: the tests use the EF **InMemory** provider, which does not validate SQL translatability. See the caveat in the [Testing handbook](../qualite/tests.md).

---

## Where to go next

- [Configuration reference](configuration.md) — every config key, environment files, ports.
- [Testing handbook](../qualite/tests.md) — all suites, flags, coverage gate, writing tests.
- [Architecture overview](../produit/presentation.md) — what the platform does and how it is put together.
- [Conventions](../../CONTRIBUTING.md) — project rules (no emoji in UI, zoneless discipline, commit format).

---

[Documentation Hub](../README.md) · [Configuration](configuration.md) · [Testing](../qualite/tests.md)
