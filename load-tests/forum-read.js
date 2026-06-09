// Read load test - realistic browsing of the public forum + tutorial surface.
//
// Models an anonymous visitor mix: listing topics (varied pagination + sort),
// reading categories/tags, browsing the tutorial curriculum, and searching.
// Stages ramp up to ~50 concurrent VUs, hold, then ramp down. All requests are
// read-only and unauthenticated (no write scenario, by design - no credentials).
//
//   k6 run load-tests/forum-read.js
//   k6 run -e BASE_URL=https://staging.example.com -e MAX_VUS=80 load-tests/forum-read.js
//
// Tuning via env:
//   MAX_VUS   peak concurrent VUs (default 50)
//   RAMP      ramp-up / ramp-down duration (default 30s)
//   HOLD      steady-state plateau duration (default 2m)

import http from 'k6/http';
import { check, group } from 'k6';
import { Trend } from 'k6/metrics';
import {
  ENDPOINTS,
  SLO_THRESHOLDS,
  SEARCH_TERMS,
  TOPIC_SORTS,
  jsonHeaders,
  pickRandom,
  url,
} from './lib/config.js';

const MAX_VUS = parseInt(__ENV.MAX_VUS || '50', 10);
const RAMP = __ENV.RAMP || '30s';
const HOLD = __ENV.HOLD || '2m';

// Per-endpoint latency trends, so the report breaks down which surface is slow
// (a forum list N+1 vs. an unpaginated tutorial curriculum vs. search).
const topicsListTrend = new Trend('topics_list_duration', true);
const searchTrend = new Trend('search_duration', true);
const tutorialTrend = new Trend('tutorial_modules_duration', true);

export const options = {
  scenarios: {
    forum_read: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: RAMP, target: MAX_VUS },
        { duration: HOLD, target: MAX_VUS },
        { duration: RAMP, target: 0 },
      ],
      gracefulRampDown: '15s',
    },
  },
  thresholds: SLO_THRESHOLDS,
};

const PAGE_SIZE = 20;
// Spread offset across the first ~20 pages so pagination is exercised without
// assuming a specific dataset size. Deep offsets are the classic place where a
// missing index or non-paginated query shows up.
const MAX_PAGE = 20;

function get(name, fullUrl, trend) {
  const res = http.get(fullUrl, { headers: jsonHeaders(), tags: { endpoint: name } });
  if (trend) trend.add(res.timings.duration);
  check(res, {
    [`${name} -> 2xx`]: (r) => r.status >= 200 && r.status < 300,
  });
  return res;
}

export default function () {
  group('forum topic listing', () => {
    const page = Math.floor(Math.random() * MAX_PAGE);
    get(
      'topics_list',
      url(ENDPOINTS.topics, {
        limit: PAGE_SIZE,
        offset: page * PAGE_SIZE,
        sort: pickRandom(TOPIC_SORTS),
      }),
      topicsListTrend,
    );
  });

  group('forum taxonomy', () => {
    get('forum_categories', url(ENDPOINTS.forumCategories));
    get('forum_tags', url(ENDPOINTS.forumTags));
  });

  group('tutorial curriculum', () => {
    get('tutorial_modules', url(ENDPOINTS.tutorialModules), tutorialTrend);
  });

  group('search', () => {
    get(
      'search',
      url(ENDPOINTS.search, { q: pickRandom(SEARCH_TERMS), limit: PAGE_SIZE }),
      searchTrend,
    );
  });
}
