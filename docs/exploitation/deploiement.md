[Documentation Hub](README.md) › Deployment

# Deployment & Infrastructure

*For operators and developers touching the VPS or the Docker stack. ~12 min read.*

---

## Target topology

Each environment (staging, production) is a Docker Compose project running on a shared VPS platform, **infra-vps**, which lives in a separate repository. infra-vps owns:

- the **TLS edge** (caddy-docker-proxy: certificates, HTTP → HTTPS, routing driven by container labels);
- the shared Docker networks `edge`, `observability` and `sauvegardes`;
- observability (metrics, logs, alerts) and off-host Postgres backups;
- the nightly auto-sleep of idle staging stacks.

This repository only declares **compose labels** on the nginx service; it never configures the edge itself.

```mermaid
flowchart LR
    B[Browser] -- "HTTPS" --> E["Caddy edge (infra-vps)<br/>TLS, labels-driven routing"]

    subgraph Stack["Compose project pvzf-modding-&lt;env&gt;"]
        E -- "network edge → :8080" --> X["nginx<br/>single entry point"]
        X -- "/ → :4000" --> N["web-ssr<br/>Node / Express (Angular SSR)"]
        X -- "/api, /uploads → :8080" --> API["api<br/>ASP.NET Core (.NET 10)"]
        X -- "/api/hubs (WebSocket) → :8080" --> API
        N -- "SSR-time API calls (PVZF_API_ORIGIN)" --> API
        MIG["migrate (one-shot)"] -. "EF migrations, then exits" .-> PG
        API --> PG[("postgres 18<br/>volume pgdata")]
        API --> UP["volume uploads<br/>user media"]
    end
```

---

## Services (`compose.yaml`)

| Service | Image / build | Port | Role |
|---|---|---|---|
| `postgres` | `postgres:18-alpine`, volume `pgdata` | 5432 (internal) | Database |
| `migrate` | API image run with the `migrate` argument, `restart: "no"` | — | One-shot: applies EF migrations then exits. `api` waits for `service_completed_successfully` |
| `api` | `docker/api/Dockerfile` | 8080 | ASP.NET Core 10; volumes `uploads` and `logs`; health endpoint `/health/live` |
| `web-ssr` | `docker/web-ssr/Dockerfile` | 4000 | Angular SSR on Express; health endpoint `/healthz` |
| `nginx` | `docker/nginx/Dockerfile` | 8080 | Single entry point with path routing |

Every service has a bounded `json-file` log driver; long-running services use `restart: unless-stopped` (the infra-vps auto-sleep restarts them, and never replays the one-shot). Services are reachable by prefixed network aliases (`pvzf-modding-postgres`, `pvzf-modding-api`, `pvzf-modding-web-ssr`) so they never clash on a shared network.

### nginx routing

| Path | Upstream | Notes |
|---|---|---|
| `/api/hubs/` | `api` | WebSocket upgrade (SignalR) |
| `/api/` | `api` | REST |
| `/uploads/` | `api` | Public media served statically by Kestrel |
| `/` | `web-ssr` | Angular SSR |

Other nginx behavior: the real client IP is restored via `real_ip`; `Strict-Transport-Security` is sent only when the forwarded protocol is `https`; `X-Content-Type-Options`, `X-Frame-Options` and `Referrer-Policy` are added on pages; `client_max_body_size` is 55 MB (media uploads). The CSP stays the responsibility of the SSR server (nonce per request, see [Security](security.md)).

### Images

The root `.dockerignore` keeps every `appsettings*.json` out of the images: **the API is configured only through environment variables** (see [Configuration](configuration.md#container-stack-environment-variables)). One image per service is built once by CI and promoted unchanged from staging to production; nothing environment-specific is baked in (the front's `docker` build configuration resolves the public origin at runtime).

---

## Compose overlays

| File | Used by | Adds |
|---|---|---|
| `compose.yaml` | all targets | The base stack described above; no host port |
| `compose.override.yaml` | local only (loaded automatically by `docker compose`) | Publishes nginx on `${PVZF_HTTP_PORT:-8080}` |
| `compose.deploy.yaml` | staging, prod (`COMPOSE_FILE`) | Images from GHCR (`ghcr.io/<owner>/pvzf-modding/{api,web-ssr,nginx}`, no build), no host port, nginx joins the external network `edge` with the labels `caddy: ${CADDY_DOMAINS}` and `caddy.reverse_proxy: {{upstreams 8080}}`, per-service memory limits |
| `compose.sauvegarde.yaml` | prod only | `postgres` joins the `sauvegardes` network (alias `pvzf-modding-prod-postgres`) so infra-vps can take off-host backups |

The CI pipeline forces `COMPOSE_FILE` and `IMAGE_TAG` in the host `.env` (see [CI/CD](ci-cd.md)); the rest of the dotenv comes from the `ENV_STAGING` / `ENV_PROD` secret.

---

## Environments

| Environment | URL | Compose project | Image tag | Config source |
|---|---|---|---|---|
| Local (Docker) | `http://localhost:8080` | `pvzf-modding` | `local` (built) | `.env` from `.env.example` |
| Local (native) | `http://localhost:4200` (front), `:5050` (API) | — | — | `appsettings.Development.json` |
| Staging | `https://test.modding.pvzf-almanac.com` | `pvzf-modding-staging` | `staging` | `ENV_STAGING` → host `.env` |
| Production | `https://modding.pvzf-almanac.com` | `pvzf-modding-prod` | `prod` | `ENV_PROD` → host `.env` |

---

## TLS

Certificates are issued and renewed by Caddy on the infra-vps edge (ACME). Prerequisites for a new domain: DNS A/AAAA records pointing at the VPS **before** the first deploy. The application stack holds no certificate and exposes no host port.

---

## First-time provisioning

Secrets and host prerequisites are detailed in [`docs/DEVOPS-SECRETS.md`](../DEVOPS-SECRETS.md); migrating an environment from the former Apache + systemd hosting is the manual runbook [`docs/BASCULE-INFRA-VPS.md`](../BASCULE-INFRA-VPS.md). Summary:

1. **infra-vps** deployed on the host: networks `edge` (and `sauvegardes` for prod) exist and Caddy runs. The deploy asserts this and fails otherwise; it never creates them.
2. **Host**: Docker with Compose >= 2.24, `git`, and `age` if pre-migration backups are wanted (`BACKUP_AGE_RECIPIENT`).
3. **GitHub secrets**: `ENV_STAGING` / `ENV_PROD` and the per-target SSH secrets (see [CI/CD](ci-cd.md#github-secrets)).
4. **DNS** for the domains, then push `dev` (staging) or merge `test` into `main` (production). The first deploy creates the project and applies migrations on an empty database.

---

## What is persisted

State lives in named Docker volumes and survives deploys (`docker compose up` only recreates containers):

- `uploads` — **user media** (avatars, forum/lesson media, private message attachments), mounted at `/app/wwwroot/uploads`. Losing it is not recoverable from the repo.
- `logs` — Serilog system logs and the audit log, mounted at `/app/logs`.
- `pgdata` — the PostgreSQL data directory.

Off-host Postgres backups (production) are taken by infra-vps through the `sauvegardes` network. An optional age-encrypted `pg_dump` can additionally be taken before each migration during deploy.

---

## Manual operations

All commands run on the VPS over SSH, from the project directory (`STAGING_PATH` / `PROD_PATH`, where the host `.env` sets `COMPOSE_FILE`). Replace `<service>` with `api`, `web-ssr`, `nginx` or `postgres`.

<details>
<summary>Inspect / restart services</summary>

```bash
docker compose ps
docker compose restart <service>
docker compose up -d --wait        # re-converge the stack (runs migrate first)
```
</details>

<details>
<summary>Check logs</summary>

```bash
# Container stdout/stderr (the API's Production Serilog sink also writes to the console)
docker compose logs -f --tail 200 <service>

# Serilog files and audit log inside the logs volume
docker compose exec api ls /app/logs
```

Metrics, centralized logs and alerts are provided by the infra-vps observability stack.
</details>

<details>
<summary>Run EF migrations manually</summary>

```bash
docker compose run --rm migrate
```

> [!IMPORTANT]
> Deploys already run `migrate` before the new API starts; if it fails, the previous API keeps serving. A manual run is only needed to retry or investigate. Make sure the running API version is compatible with the schema.
</details>

<details>
<summary>Health checks</summary>

```bash
curl -fsS https://modding.pvzf-almanac.com/healthz     # via the edge (SSR)
docker compose ps                                       # healthcheck status per service
```
</details>

---

## Legacy hosting (historical)

Before the Docker migration, each environment ran behind Apache 2.4 with two loopback-bound systemd services (Node SSR, .NET API), a host PostgreSQL and `wwwroot/uploads` on disk, deployed by dedicated workflows and rendered vhost/unit templates. That topology, its `devops-pvzf-modding/` folder and its workflows are removed; `boiler-auth.config.json` still lists its slugs and ports for historical reasons only.

---

[Documentation Hub](README.md) · Previous: [CI/CD](ci-cd.md) · See also: [Security](security.md)
