/**
 * Campagne Lighthouse de performance : chaque page en mobile (throttling Lighthouse par
 * défaut, Moto G Power / 4G lente simulée) et en desktop, N passes par profil, médiane
 * retenue par l'heuristique officielle de Lighthouse (`computeMedianRun` : passe la plus
 * proche de la médiane FCP + TTI). Les quatre catégories sont auditées pour détecter
 * toute régression a11y / bonnes pratiques / SEO.
 *
 * Usage (pile Docker de mesure, cf. docs/qualite/performance.md) :
 *   node scripts/perf/lighthouse-perf.mjs --base http://localhost:8260 --pages pages.json \
 *     [--runs 3] [--out .lighthouse-perf/<label>] [--only mobile|desktop] [--lang en-US]
 *
 * `pages.json` : objet { nom: chemin } (sortie de seed-content.mjs). Sans --pages, seules
 * les pages sans contenu dynamique (accueil, hub, forum, légal) sont mesurées.
 * Sortie : tableau Markdown sur stdout, `summary.json` et le rapport JSON médian de chaque
 * page/profil dans --out.
 */
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import * as chromeLauncher from 'chrome-launcher';
import lighthouse from 'lighthouse';
import desktopConfig from 'lighthouse/core/config/desktop-config.js';
import { computeMedianRun } from 'lighthouse/core/lib/median-run.js';

const args = Object.fromEntries(
  process.argv
    .slice(2)
    .reduce((pairs, token, i, all) => (token.startsWith('--') ? [...pairs, [token.slice(2), all[i + 1]]] : pairs), []),
);
const BASE = (args.base ?? 'http://localhost:8260').replace(/\/$/, '');
const RUNS = Number(args.runs ?? 3);
const OUT = path.resolve(args.out ?? '.lighthouse-perf/latest');
const PROFILES = args.only ? [args.only] : ['mobile', 'desktop'];
// Langue du navigateur figée : le contenu par défaut (filtres de langue du hub et du forum)
// dépend de navigator.languages, donc de la locale du poste sans ce réglage.
const BROWSER_LANG = args.lang ?? 'en-US';

const DEFAULT_PAGES = {
  home: '/en',
  tutorialHub: '/en/tutorial',
  forum: '/en/forum',
  legal: '/en/mentions-legales',
};
const pages = args.pages ? JSON.parse(await readFile(args.pages, 'utf8')) : DEFAULT_PAGES;

const CATEGORIES = ['performance', 'accessibility', 'best-practices', 'seo'];

async function runOnce(url, profile) {
  const chrome = await chromeLauncher.launch({
    chromeFlags: ['--headless=new', '--no-sandbox', '--disable-gpu', `--lang=${BROWSER_LANG}`],
  });
  try {
    const flags = { port: chrome.port, output: 'json', logLevel: 'error', onlyCategories: CATEGORIES };
    const result = await lighthouse(url, flags, profile === 'desktop' ? desktopConfig : undefined);
    return result.lhr;
  } finally {
    await chrome.kill();
  }
}

const metric = (lhr, id) => lhr.audits[id]?.numericValue ?? null;
const score = (lhr, id) => Math.round((lhr.categories[id]?.score ?? 0) * 100);

function summarize(lhr) {
  return {
    performance: score(lhr, 'performance'),
    accessibility: score(lhr, 'accessibility'),
    bestPractices: score(lhr, 'best-practices'),
    seo: score(lhr, 'seo'),
    fcpMs: Math.round(metric(lhr, 'first-contentful-paint')),
    lcpMs: Math.round(metric(lhr, 'largest-contentful-paint')),
    tbtMs: Math.round(metric(lhr, 'total-blocking-time')),
    cls: Number((metric(lhr, 'cumulative-layout-shift') ?? 0).toFixed(3)),
    siMs: Math.round(metric(lhr, 'speed-index')),
    transferKb: Math.round((metric(lhr, 'total-byte-weight') ?? 0) / 1024),
    requests: lhr.audits['network-requests']?.details?.items?.length ?? null,
    lcpElement: lhr.audits['largest-contentful-paint-element']?.details?.items?.[0]?.items?.[0]?.node?.snippet ?? null,
  };
}

await mkdir(OUT, { recursive: true });
const summary = {};
for (const [name, pathname] of Object.entries(pages)) {
  for (const profile of PROFILES) {
    const runs = [];
    for (let i = 0; i < RUNS; i++) {
      runs.push(await runOnce(`${BASE}${pathname}`, profile));
    }
    const median = computeMedianRun(runs);
    const scores = runs.map((lhr) => score(lhr, 'performance'));
    summary[`${name}:${profile}`] = { path: pathname, profile, runs: scores, ...summarize(median) };
    await writeFile(path.join(OUT, `${name}.${profile}.json`), JSON.stringify(median));
    process.stderr.write(`${name} ${profile}: perf ${scores.join('/')}\n`);
  }
}
await writeFile(path.join(OUT, 'summary.json'), JSON.stringify(summary, null, 2));

const rows = Object.values(summary).map(
  (s) =>
    `| ${s.path} | ${s.profile} | ${s.performance} (${s.runs.join('/')}) | ${s.accessibility}/${s.bestPractices}/${s.seo} | ` +
    `${s.fcpMs} | ${s.lcpMs} | ${s.tbtMs} | ${s.cls} | ${s.transferKb} | ${s.requests} |`,
);
process.stdout.write(
  [
    '| Page | Profil | Perf (passes) | A11y/BP/SEO | FCP ms | LCP ms | TBT ms | CLS | Ko transférés | Requêtes |',
    '|---|---|---|---|---|---|---|---|---|---|',
    ...rows,
  ].join('\n') + '\n',
);
