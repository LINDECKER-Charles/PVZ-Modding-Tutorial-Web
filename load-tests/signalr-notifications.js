// SignalR connection load test - notification / messaging hub (/api/hubs/notification).
//
// AUTHENTICATION NOTE
// -------------------
// NotificationHub is decorated with [Authorize] (see
// back-pvzf-modding/API Layer/Hubs/NotificationHb.cs). The SignalR negotiate
// step (POST /api/hubs/notification/negotiate) and the WebSocket upgrade therefore
// require a valid JWT. The backend reads the token from the `access_token` cookie
// (JwtBearerEvents.OnMessageReceived) and, for WebSocket transports, SignalR also
// accepts it as the `access_token` query-string parameter.
//
// Provide one of:
//   -e TOKEN=<jwt>           bearer token (sent as Authorization header on negotiate
//                            AND as ?access_token= on the WS URL, the SignalR-standard
//                            way to authenticate a browser WebSocket).
//
// Without a token, negotiate returns 401: the script does NOT fail loudly. It logs,
// increments the `negotiate_unauthorized` counter, and skips the WS phase. In that
// mode it still serves as a functional, parameterizable skeleton and as a probe that
// the negotiate endpoint is correctly gated. Supply TOKEN to actually load the hub.
//
//   k6 run load-tests/signalr-notifications.js
//   k6 run -e BASE_URL=https://staging.example.com -e TOKEN=eyJ... -e CONNECTIONS=200 load-tests/signalr-notifications.js
//
// Tuning via env:
//   CONNECTIONS   simultaneous connections to hold (default 50)
//   HOLD_SECONDS  how long each connection stays open (default 10)
//   RAMP          ramp duration to reach CONNECTIONS (default 20s)

import http from 'k6/http';
import { check } from 'k6';
import { Trend, Counter } from 'k6/metrics';
import { WebSocket } from 'k6/websockets';
import { BASE_URL, jsonHeaders, url } from './lib/config.js';

const TOKEN = __ENV.TOKEN || '';
const CONNECTIONS = parseInt(__ENV.CONNECTIONS || '50', 10);
const HOLD_SECONDS = parseInt(__ENV.HOLD_SECONDS || '10', 10);
const RAMP = __ENV.RAMP || '20s';

const HUB_PATH = '/api/hubs/notification';

// SignalR JSON protocol uses 0x1E (record separator) to terminate each message.
const RS = String.fromCharCode(0x1e);

const negotiateTrend = new Trend('signalr_negotiate_duration', true);
const handshakeTrend = new Trend('signalr_handshake_duration', true);
const negotiateUnauthorized = new Counter('negotiate_unauthorized');
const negotiateFailed = new Counter('negotiate_failed');
const wsConnected = new Counter('ws_connected');
const wsErrors = new Counter('ws_errors');
const handshakeOk = new Counter('handshake_ok');

export const options = {
  scenarios: {
    signalr_connections: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: RAMP, target: CONNECTIONS },
        { duration: `${HOLD_SECONDS * 2}s`, target: CONNECTIONS },
        { duration: '10s', target: 0 },
      ],
      gracefulRampDown: `${HOLD_SECONDS + 5}s`,
    },
  },
  thresholds: {
    // Hub-level SLO: connections should not error, handshake should be fast.
    ws_errors: ['count<1'],
    signalr_handshake_duration: ['p(95)<1000'],
  },
};

// SignalR HTTP negotiate. Returns { connectionToken, connectionId, ... } on success.
function negotiate() {
  const headers = jsonHeaders({ 'Content-Type': 'text/plain;charset=UTF-8' });
  if (TOKEN) headers.Authorization = `Bearer ${TOKEN}`;

  const res = http.post(url(`${HUB_PATH}/negotiate`, { negotiateVersion: 1 }), null, {
    headers,
    tags: { endpoint: 'signalr_negotiate' },
  });
  negotiateTrend.add(res.timings.duration);

  if (res.status === 401 || res.status === 403) {
    negotiateUnauthorized.add(1);
    return null;
  }
  if (res.status !== 200) {
    negotiateFailed.add(1);
    return null;
  }

  let body;
  try {
    body = res.json();
  } catch (e) {
    negotiateFailed.add(1);
    return null;
  }
  return body; // { connectionToken, connectionId, negotiateVersion, availableTransports }
}

function buildWsUrl(connectionToken) {
  const wsBase = BASE_URL.replace(/^http/, 'ws');
  const params = [];
  if (connectionToken) params.push(`id=${encodeURIComponent(connectionToken)}`);
  // SignalR-standard browser WebSocket auth: token on the query string.
  if (TOKEN) params.push(`access_token=${encodeURIComponent(TOKEN)}`);
  const qs = params.length ? `?${params.join('&')}` : '';
  return `${wsBase}${HUB_PATH}${qs}`;
}

export default function () {
  const neg = negotiate();
  if (!neg) {
    // Unauthorized or failed negotiate: documented, non-fatal. Skip WS phase.
    return;
  }

  const wsUrl = buildWsUrl(neg.connectionToken);
  const handshakeStart = Date.now();
  let handshakeDone = false;

  const socket = new WebSocket(wsUrl);

  socket.onopen = () => {
    wsConnected.add(1);
    // SignalR handshake: client announces protocol/version, terminated by 0x1E.
    socket.send(JSON.stringify({ protocol: 'json', version: 1 }) + RS);
  };

  socket.onmessage = (e) => {
    if (!handshakeDone) {
      // First frame after the handshake request is the handshake response
      // ({} on success, or { error: ... }). Subsequent frames are hub messages
      // / pings (type 6) which we simply tolerate to keep the connection alive.
      handshakeDone = true;
      handshakeTrend.add(Date.now() - handshakeStart);
      const payload = String(e.data).split(RS)[0];
      let ok = true;
      try {
        const parsed = payload ? JSON.parse(payload) : {};
        ok = !parsed.error;
      } catch (_) {
        ok = false;
      }
      check(null, { 'signalr handshake accepted': () => ok });
      if (ok) handshakeOk.add(1);

      // Hold the connection open to measure server-side tenue (memory / handles
      // per connection), then close cleanly.
      socket.setTimeout(() => socket.close(), HOLD_SECONDS * 1000);
    }
  };

  socket.onerror = (e) => {
    wsErrors.add(1);
    // Keep noise low: a single line per error, not a stack.
    console.warn(`ws error: ${e && e.error ? e.error : 'unknown'}`);
  };
}
