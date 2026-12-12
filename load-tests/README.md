# Load tests (k6) — feature 13

k6 scenarios for the .NET 10 backend (`back-pvzf-modding`). They cover the public
read surface (REST) and the SignalR notification/messaging hub (WebSocket), per
[`docs/archive/features/13-test-charge.md`](../docs/archive/features/13-test-charge.md).

## Prerequisites

- k6 installed (`C:\Program Files\k6\k6.exe`, or `k6` on PATH).
- The backend running on a **representative, non-production** environment with a
  realistic dataset. Never point these at prod.
- Default target: `http://localhost:5050` (the `http` dev profile in
  `back-pvzf-modding/Properties/launchSettings.json`). Override with `BASE_URL`.

Run the backend locally:

```powershell
dotnet run --project back-pvzf-modding --launch-profile http
```

## Layout

| File                       | Purpose                                                            |
| -------------------------- | ----------------------------------------------------------------- |
| `lib/config.js`            | Shared BASE_URL, endpoints, thresholds (SLO), helpers.            |
| `smoke.js`                 | 1 VU sanity check — run this first, before any load run.          |
| `forum-read.js`            | Read load (ramp to ~50 VUs) on forum/tutorial/search GETs.        |
| `signalr-notifications.js` | SignalR connection load on `/api/hubs/notification` (needs JWT).  |

## How to run

Always start with the smoke test to confirm the target is reachable and the
"public" endpoints really answer anonymously:

```powershell
k6 run load-tests/smoke.js
# against another env:
k6 run -e BASE_URL=https://staging.example.com load-tests/smoke.js
```

Read load (tune peak VUs / durations via env):

```powershell
k6 run load-tests/forum-read.js
k6 run -e BASE_URL=https://staging.example.com -e MAX_VUS=80 -e HOLD=5m load-tests/forum-read.js
```

SignalR hub. The hub is `[Authorize]`, so a JWT is required to get past
`negotiate`. Without `TOKEN` the script logs a `negotiate_unauthorized` count and
skips the WebSocket phase (it does not fail loudly):

```powershell
# skeleton run, no auth — verifies negotiate is correctly gated
k6 run load-tests/signalr-notifications.js
# real hub load — supply a valid access token
k6 run -e TOKEN=eyJ... -e CONNECTIONS=200 -e HOLD_SECONDS=30 load-tests/signalr-notifications.js
```

Get a token from a logged-in session: the backend sets it in the `access_token`
cookie on login; copy that value into `TOKEN`. The script sends it both as a
bearer header on `negotiate` and as the `?access_token=` query param on the WS URL
(the SignalR-standard way to authenticate a browser WebSocket).

## Endpoints under test (verified public GETs)

- `GET /api/i18n/languages` — cheapest anonymous probe (no DB hit); used as the
  reachability check in place of a dedicated `/health` (none exists).
- `GET /api/forum-categories`, `GET /api/forum-categories/tags`
- `GET /api/topics?limit=&offset=&sort=` — paginated, `sort` ∈ recent / popular /
  most_commented / hot / top / unanswered.
- `GET /api/tutorial/modules` — full curriculum.
- `GET /api/search?q=&limit=`

No write scenario is included by design (no credentials, and writes are all
`[Authorize]`).

## Starting SLO (calibrate against a real baseline)

Defined in `lib/config.js`, intentionally conservative departure values:

- `http_req_failed` < 1%
- `http_req_duration` p(95) < 500 ms
- SignalR handshake p(95) < 1000 ms, `ws_errors` = 0

These are not contractual targets. Establish a baseline on the representative env,
then tighten / relax and freeze them as non-regression thresholds.

## Reading the output

k6 prints a summary per run. Focus on:

- `http_req_duration` — `avg`, `p(95)`, `p(99)`. The per-endpoint Trends
  (`topics_list_duration`, `search_duration`, `tutorial_modules_duration`) isolate
  which surface is slow.
- `http_req_failed` — should stay under the threshold; a spike under load points
  at saturation (DB pool, CPU).
- `checks` — share of passed assertions (status 2xx, handshake accepted).
- A `THRESHOLD ... breached` line + non-zero exit code means an SLO was missed.

## What to watch for under load (cf. fiche 13)

- **N+1 EF Core**: deep `offset` on `/api/topics` and the unpaginated
  `/api/tutorial/modules` curriculum are the prime suspects for lazy-loading
  fan-out. Watch latency growth as offset / dataset size increases; profile with
  EF logging / a DB profiler, fix with `AsNoTracking` + projection + indexes.
- **DB connection pool**: tail latency that climbs sharply at peak VUs while CPU is
  idle usually means pool exhaustion or lock contention, not raw query cost.
- **Sharp (image upload, feature 02) is CPU-bound**: not exercised here (writes are
  authenticated). If/when a write scenario is added, isolate upload load — Sharp
  processing can saturate CPU and must stay async/queued.
- **SignalR memory per connection**: ramp `CONNECTIONS` and watch server memory /
  handle count and reconnection behavior. Single-instance presence is in-memory
  (no Redis backplane yet), so scale-out is a separate concern.
