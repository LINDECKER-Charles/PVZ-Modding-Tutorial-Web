// Smoke test - validates the target is reachable and healthy before any real load.
//
// 1 VU, a handful of iterations, strict thresholds. Hits every public read endpoint
// once per iteration and asserts a 2xx + JSON content type. If this fails, do NOT
// run forum-read.js: the target is not ready (down, wrong BASE_URL, cold start, or
// auth misconfiguration on a supposedly public route).
//
//   k6 run load-tests/smoke.js
//   k6 run -e BASE_URL=https://staging.example.com load-tests/smoke.js

import http from 'k6/http';
import { check, group } from 'k6';
import { ENDPOINTS, SMOKE_THRESHOLDS, jsonHeaders, url } from './lib/config.js';

export const options = {
  vus: 1,
  iterations: 5,
  thresholds: SMOKE_THRESHOLDS,
};

function getOk(name, fullUrl) {
  const res = http.get(fullUrl, { headers: jsonHeaders(), tags: { endpoint: name } });
  check(res, {
    [`${name} -> 2xx`]: (r) => r.status >= 200 && r.status < 300,
    [`${name} -> JSON body`]: (r) =>
      (r.headers['Content-Type'] || '').indexOf('application/json') !== -1,
  });
  return res;
}

export default function () {
  group('reachability', () => {
    getOk('i18n_languages', url(ENDPOINTS.i18nLanguages));
  });

  group('forum reads', () => {
    getOk('forum_categories', url(ENDPOINTS.forumCategories));
    getOk('forum_tags', url(ENDPOINTS.forumTags));
    getOk('topics_first_page', url(ENDPOINTS.topics, { limit: 20, offset: 0, sort: 'recent' }));
  });

  group('tutorial reads', () => {
    getOk('tutorial_modules', url(ENDPOINTS.tutorialModules));
  });

  group('search', () => {
    getOk('search', url(ENDPOINTS.search, { q: 'plant', limit: 20 }));
  });
}
