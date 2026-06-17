[Documentation Hub](README.md) › Deployment

# Deployment & Infrastructure

*For operators and developers touching the VPS or the devops templates. ~12 min read.*

---

## Target topology

One Linux VPS hosts both environments (staging and production) side by side. Apache 2.4 terminates TLS and reverse-proxies to two loopback-bound systemd services per environment: the Node SSR server and the .NET API.

```mermaid
flowchart LR
    B[Browser] -- "HTTPS / HTTP2" --> A["Apache 2.4<br/>TLS termination, security headers,<br/>www → apex, HTTP → HTTPS"]

    subgraph VPS["Linux VPS (per environment)"]
        A -- "/ → http://127.0.0.1:&lt;front-port&gt;" --> N["systemd: pvzf-modding-front-*<br/>node server.mjs (Angular SSR)"]
        A -- "/api → http://127.0.0.1:&lt;back-port&gt;" --> API["systemd: pvzf-modding-back-*<br/>dotnet back-boiler-auth.dll"]
        A -- "/api/hubs → ws://127.0.0.1:&lt;back-port&gt;<br/>(mod_proxy_wstunnel)" --> API
        N -- "SSR-time API calls,<br/>sitemap inventory" --> API
        API --> PG[(PostgreSQL)]
        API --> UP["&lt;deploy-dir&gt;/wwwroot/uploads<br/>user media (preserved across deploys)"]
    end
```

Everything except Apache listens on **loopback only** (`ASPNETCORE_URLS=http://127.0.0.1:<port>`, `PORT=<port>`); nothing application-level is reachable from the network directly.

---

## Environments

These values are committed in `boiler-auth.config.json` and `devops-pvzf-modding/GITHUB_SECRETS.md` (no credentials, no server IPs):

| Environment | Domain | SSR port | API port | Deploy dir | Database |
|---|---|---|---|---|---|
| Development (local) | `http://localhost:4200` | 4200 | 5050 | — | local Postgres |
| Test (staging) | `https://test.modding.pvzf-almanac.com` | 4420 | 5065 | `/var/www/pvzf-modding-test` | `pvzf_modding_test` |
| Production | `https://modding.pvzf-almanac.com` | 4421 | 5066 | `/var/www/pvzf-modding` | `pvzf_modding_prod` |

The deployed artifact is a single `dotnet publish` output: CI copies the Angular `dist/` into the backend's `wwwroot/` before publishing, so one directory carries both apps. The SSR server lives at `<deploy-dir>/wwwroot/pvzf-modding/server/server.mjs`.

---

## systemd service anatomy

Templates live in `devops-pvzf-modding/service/` and are rendered by the reusable infra workflow (see [CI/CD](ci-cd.md)) with the per-environment port and deploy-dir values. Four units exist: `pvzf-modding-{back,front}-{test,prod}.service`.

### Backend (`pvzf-modding-back-*.service`)

| Directive | Value | Why |
|---|---|---|
| `WorkingDirectory` | `<deploy-dir>` | `appsettings.*.json`, `wwwroot/`, logs are resolved relative to it |
| `ExecStart` | `/usr/bin/dotnet <deploy-dir>/back-boiler-auth.dll` | Framework-dependent publish |
| `Environment` | `ASPNETCORE_URLS=http://127.0.0.1:<back-port>` | Loopback bind — only Apache can reach it |
| `Environment` | `ASPNETCORE_ENVIRONMENT=Test` / `Production` | Selects `appsettings.{Test,Production}.json` (injected by CI from secrets) |
| `Restart=always`, `RestartSec=5` | | Crash recovery |
| `KillSignal=SIGINT` | | Graceful ASP.NET Core shutdown (drains requests, flushes Serilog) |
| `SyslogIdentifier` | `pvzf-modding-back-<env>` | stdout/stderr go to **journald** under this tag |

### Frontend SSR (`pvzf-modding-front-*.service`)

| Directive | Value | Why |
|---|---|---|
| `WorkingDirectory` | `<deploy-dir>/wwwroot/pvzf-modding/server` | Where the Angular SSR bundle lands |
| `ExecStart` | `/usr/bin/node server.mjs` | Express SSR server |
| `Environment` | `NODE_ENV=production`, `PORT=<front-port>` | `server.ts` reads `PORT` |
| `User=www-data` | | The Node process runs unprivileged |
| `StandardOutput` / `StandardError` | `append:/var/log/pvzf-modding-front-<env>[-error].log` | **File logs**, not journald (unlike the backend) |

> [!NOTE]
> Application-level logs differ per service: the backend logs to journald (`journalctl -u`) plus Serilog rolling files and the audit log under the deploy dir; the front logs to flat files in `/var/log/`.

---

## Apache vhost anatomy

Templates live in `devops-pvzf-modding/apache/` — two per environment: an HTTP vhost (`pvzf-modding-<env>.conf`) and an HTTPS vhost (`pvzf-modding-<env>-le-ssl.conf`).

### Port 80 vhost

Pure redirect layer: `www.<domain>` → apex (301), then HTTP → HTTPS (permanent). No proxying happens over plain HTTP.

### Port 443 vhost

```apache
Protocols h2 http/1.1
ProxyPreserveHost On
RemoteIPHeader X-Forwarded-For
RemoteIPTrustedProxy 127.0.0.1

# WebSocket tunnel for SignalR (requires proxy_wstunnel + rewrite)
RewriteCond %{HTTP:Upgrade} =websocket [NC]
RewriteRule ^/api/hubs/(.*)$ ws://127.0.0.1:<back-port>/api/hubs/$1 [P,L]
ProxyPass        /api/hubs/ ws://127.0.0.1:<back-port>/api/hubs/
ProxyPass        /api       http://127.0.0.1:<back-port>/api
ProxyPass        /uploads   http://127.0.0.1:<back-port>/uploads
ProxyPass        /          http://127.0.0.1:<front-port>/
```

Routing precedence: WebSocket upgrades on `/api/hubs/*` are tunneled (`mod_proxy_wstunnel`); other `/api` traffic goes to Kestrel; uploaded public media under `/uploads/*` (forum + lessons, served statically by Kestrel) also goes to the backend — it MUST precede the `/` catch-all, otherwise it falls through to the Node SSR server and 404s; everything else goes to the Node SSR server.

Headers set on every response (`mod_headers`):

| Header | Mode | Value (summary) |
|---|---|---|
| `Content-Security-Policy` | **`setifempty`** | Static fallback CSP, applied **only if the upstream did not set one** — the SSR server normally sets a per-request nonce CSP (see [Security](security.md)) |
| `Strict-Transport-Security` | `always set` | `max-age=31536000; includeSubDomains; preload` |
| `X-Content-Type-Options` | `always set` | `nosniff` |
| `X-Frame-Options` | `always set` | `DENY` |
| `X-XSS-Protection` | `always set` | `0` (legacy auditor disabled) |
| `Referrer-Policy` | `always set` | `strict-origin-when-cross-origin` |
| `Access-Control-Allow-*` | `always set` | Same-origin CORS surface pinned to the environment's own domain |

TLS material points to `/etc/letsencrypt/live/<domain>/` and includes certbot's `options-ssl-apache.conf`.

> [!WARNING]
> The fallback CSP duplicates the SSR policy minus the nonce. If you change the CSP in `front-pvzf-modding/src/server.ts`, update the vhost template **and redeploy both together**, otherwise clients that hit the Apache fallback (front service down, non-HTML responses) get an out-of-date policy.

---

## TLS / certbot

- Certificates are issued by **Let's Encrypt** via `certbot --apache` (HTTP-01), bootstrapped once per domain (`boiler-auth cert`), **after DNS propagation**.
- Certificates cover the apex subdomain only (no `www.` by default — add `-d www.…` and the DNS record if needed).
- Renewal is automatic via the standard `certbot.timer` systemd timer.
- The infra workflow **defers the `-le-ssl` vhost** when the certificate files are missing (fresh server), so a first deploy cannot brick Apache; the HTTPS vhost is applied on the next infra run after the cert exists.

---

## First-time provisioning

Full checklist in [`MANUAL_SETUP.md`](../../MANUAL_SETUP.md). Summary:

1. **GitHub secrets** — SSH material, both `APPSETTINGS_*_JSON` payloads, the eight `APACHE_PVZF_MODDING_*` infra values (see [CI/CD](ci-cd.md#github-secrets)).
2. **DNS** — A records for both domains pointing at the VPS, propagated before any certbot run.
3. **Packages** — `apache2 certbot python3-certbot-apache postgresql nodejs` + the .NET runtime/SDK; enable Apache modules: `proxy proxy_http proxy_wstunnel rewrite headers ssl remoteip`.
4. **Databases** — create `pvzf_modding_test` and `pvzf_modding_prod`.
5. **Deploy dirs** — create `/var/www/pvzf-modding{,-test}` with the deploy user as owner.
6. **Bootstrap sequence** — `boiler-auth cert` (certificates first), `boiler-auth upload` (render + install vhosts and units), `boiler-auth restart`, then `systemctl enable --now` the four project services. After this, every CI run keeps the infra in sync automatically.

---

## What is preserved across deploys

The deploy jobs clean the remote directory with an exclusion list — these survive every release:

- `<deploy-dir>/uploads/` and `<deploy-dir>/wwwroot/uploads/` — **user media** (avatars, forum/lesson media, private message attachments). Losing these is not recoverable from the repo.
- `<deploy-dir>/logs/` — Serilog system logs and the audit log.

Everything else (binaries, `wwwroot` front bundle, config) is replaced atomically enough for this scale; the services are restarted by the infra job at the end of the pipeline.

There is also a `<deploy-dir>-raw/` sibling directory holding the backend **sources**, used only by the migration job (`dotnet ef database update` needs the project, not the publish output).

---

## Manual operations

All commands run on the VPS over SSH. Replace `<env>` with `test` or `prod`.

<details>
<summary>Restart / inspect services</summary>

```bash
sudo systemctl restart pvzf-modding-back-<env> pvzf-modding-front-<env>
sudo systemctl status  pvzf-modding-back-<env> pvzf-modding-front-<env> apache2
```
</details>

<details>
<summary>Check logs</summary>

```bash
# Backend (journald)
journalctl -u pvzf-modding-back-<env> -n 200 -f

# Backend application logs (Serilog + audit), under the deploy dir
ls /var/www/pvzf-modding-test/logs/

# Frontend SSR
tail -f /var/log/pvzf-modding-front-<env>.log /var/log/pvzf-modding-front-<env>-error.log

# Apache
tail -f /var/log/apache2/pvzf-modding-<env>-error.log /var/log/apache2/pvzf-modding-<env>-access.log
```
</details>

<details>
<summary>Run an EF migration manually</summary>

Mirrors exactly what the `migrate-*` CI job does:

```bash
export PATH="$PATH:$HOME/.dotnet/tools"
cd /var/www/pvzf-modding-test-raw          # or /var/www/pvzf-modding-raw
export ASPNETCORE_ENVIRONMENT=Test         # or Production
dotnet restore && dotnet build -c Release
dotnet ef database update
```

> [!IMPORTANT]
> Migrations are applied **before** the new binaries are deployed by CI. If you run one manually, make sure the running binary is compatible with the new schema, or restart the service right after.
</details>

<details>
<summary>Re-apply infra without a code deploy</summary>

Either trigger `Deploy infra - pvzf-modding` via `workflow_dispatch` in GitHub Actions (choose env + sites), or use the manual path: `boiler-auth upload` then `boiler-auth restart`.
</details>

<details>
<summary>Certificate check</summary>

```bash
sudo certbot certificates
curl -I https://modding.pvzf-almanac.com
```
</details>

---

[Documentation Hub](README.md) · Previous: [CI/CD](ci-cd.md) · See also: [Security](security.md)
