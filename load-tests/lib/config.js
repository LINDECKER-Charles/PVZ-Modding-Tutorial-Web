// Shared configuration for the k6 load-test suite (feature 13 - tests de charge).
//
// All values are overridable via environment variables so the same scripts run
// against local dev, a staging / iso-prod env, or CI without code changes.
//
//   k6 run -e BASE_URL=https://staging.example.com load-tests/smoke.js
//
// NEVER point these at production. Run against a representative env with a
// realistic dataset (cf. docs/feature/13-test-charge.md, "Points d'attention").

// Default HTTP dev port taken from back-pvzf-modding/Properties/launchSettings.json
// (profile "http": applicationUrl http://localhost:5050). Override with BASE_URL.
export const BASE_URL = (__ENV.BASE_URL || 'http://localhost:5050').replace(/\/+$/, '');

// Preferred content language. The backend resolves i18n from Accept-Language for
// anonymous requests (cf. I18nController.Detect / RequestLocalization).
export const ACCEPT_LANGUAGE = __ENV.ACCEPT_LANGUAGE || 'en';

// Starting SLO thresholds. These are DEPARTURE values to calibrate against a real
// baseline on a representative environment, not hard contractual targets.
//   - http_req_failed: share of failed requests must stay below 1%.
//   - http_req_duration p(95): 95th percentile latency below 500ms.
// Tighten / relax per scenario once a baseline exists.
export const SLO_THRESHOLDS = {
  http_req_failed: ['rate<0.01'],
  http_req_duration: ['p(95)<500'],
};

// Stricter thresholds for the smoke scenario: a single VU on a warm target should
// never fail and should respond fast. A breach here means the target is unhealthy
// and a full load run would be meaningless.
export const SMOKE_THRESHOLDS = {
  http_req_failed: ['rate<0.001'],
  http_req_duration: ['p(95)<800'],
  checks: ['rate>0.99'],
};

// Common headers for read-only public requests.
export function jsonHeaders(extra = {}) {
  return Object.assign(
    {
      Accept: 'application/json',
      'Accept-Language': ACCEPT_LANGUAGE,
    },
    extra,
  );
}

// Build an absolute URL from a path and an optional query object.
// url('/api/topics', { limit: 20, offset: 0 }) -> http://host/api/topics?limit=20&offset=0
export function url(path, query) {
  const base = BASE_URL + (path.startsWith('/') ? path : '/' + path);
  if (!query) return base;
  const qs = Object.keys(query)
    .filter((k) => query[k] !== undefined && query[k] !== null)
    .map((k) => encodeURIComponent(k) + '=' + encodeURIComponent(query[k]))
    .join('&');
  return qs ? base + '?' + qs : base;
}

// Confirmed public, read-only, unauthenticated GET endpoints (verified against the
// controllers in back-pvzf-modding). Use these as the safe surface for load.
export const ENDPOINTS = {
  // Lightweight reachability probe. No DB hit (in-memory supported-language list).
  // The backend exposes no dedicated /health endpoint, so this is the cheapest
  // anonymous GET available.
  i18nLanguages: '/api/i18n/languages',
  i18nDetect: '/api/i18n/detect',

  // Forum (TopicController / ForumCategoryController, [AllowAnonymous]).
  forumCategories: '/api/forum-categories',
  forumTags: '/api/forum-categories/tags',
  topics: '/api/topics', // paginated: ?limit=&offset=&sort=

  // Tutorials (ModuleController, [AllowAnonymous]). Returns the full curriculum.
  tutorialModules: '/api/tutorial/modules',

  // Cross-entity search (SearchController, [AllowAnonymous]). ?q=&scope=&limit=
  search: '/api/search',
};

// Valid sort values for GET /api/topics (TopicSort enum, snake_case on the wire).
export const TOPIC_SORTS = ['recent', 'popular', 'most_commented', 'hot', 'top', 'unanswered'];

// A few neutral search terms to vary the search load.
export const SEARCH_TERMS = ['plant', 'zombie', 'mod', 'level', 'tuto', 'reanim'];

export function pickRandom(arr) {
  return arr[Math.floor(Math.random() * arr.length)];
}
