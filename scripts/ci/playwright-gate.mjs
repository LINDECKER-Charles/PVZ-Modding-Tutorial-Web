#!/usr/bin/env node
/**
 * Garde d'un rapport Playwright JSON (playwright-report/results.json) au-delà du code de sortie :
 *
 *   - un SKIP d'environnement (API injoignable, compte de test absent, garde de route) est un
 *     ÉCHEC : sinon la suite passe au vert en n'ayant rien testé ;
 *   - les tests instables (verts au retry) sont annoncés un par un, et au-delà de --max-flaky
 *     la porte échoue : le retry absorbe un aléa, pas une dérive ;
 *   - zéro test exécuté est un échec (filtre ou config cassés).
 *
 * Les SKIP « de contenu » (aucun sujet à scanner…) et de projet (parcours souris / tactile)
 * restent permis : ils ne dépendent pas de l'environnement.
 *
 *   node scripts/ci/playwright-gate.mjs <results.json> [--max-flaky N] [--allow-admin-skip]
 */
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

/** Raisons de SKIP qui trahissent un environnement de test incomplet. */
export const ENVIRONMENT_SKIPS = [
  /not reachable/i,
  /redirected by a guard/i,
  /credentials for member/i,
  /credentials for .* not provided/i,
];

/** Back-office : aucun compte admin n'est semé (DevelopmentSeeder ne crée qu'un USER). */
export const ADMIN_SKIP = /credentials for admin pages not provided/i;

function* walk(suites, titles = []) {
  for (const suite of suites ?? []) {
    const path = suite.title ? [...titles, suite.title] : titles;
    for (const spec of suite.specs ?? []) {
      for (const t of spec.tests ?? []) yield { title: [...path, spec.title].join(' > '), project: t.projectName, test: t };
    }
    yield* walk(suite.suites, path);
  }
}

export function evaluate(report, { maxFlaky = 3, allowAdminSkip = true } = {}) {
  const problems = [];
  const flaky = [];
  let executed = 0;
  let skipped = 0;

  for (const { title, project, test } of walk(report.suites)) {
    const name = `[${project}] ${title}`;
    if (test.status === 'skipped') {
      skipped++;
      const reasons = (test.annotations ?? []).filter((a) => a.type === 'skip').map((a) => a.description ?? '');
      const bad = reasons.find((r) => ENVIRONMENT_SKIPS.some((re) => re.test(r)) && !(allowAdminSkip && ADMIN_SKIP.test(r)));
      if (bad !== undefined) problems.push(`SKIP d'environnement : ${name} (${bad})`);
      continue;
    }
    executed++;
    if (test.status === 'flaky') flaky.push(name);
  }

  if (executed === 0) problems.push('aucun test exécuté');
  if (flaky.length > maxFlaky) problems.push(`${flaky.length} tests instables (> ${maxFlaky})`);
  return { executed, skipped, flaky, problems };
}

function main(argv) {
  const file = argv.find((a) => !a.startsWith('--'));
  if (!file) {
    console.error('Usage : playwright-gate.mjs <results.json> [--max-flaky N] [--no-admin-skip]');
    return 2;
  }
  const maxIdx = argv.indexOf('--max-flaky');
  const maxFlaky = maxIdx >= 0 ? Number(argv[maxIdx + 1]) : 3;
  const report = JSON.parse(readFileSync(file, 'utf8'));
  const { executed, skipped, flaky, problems } = evaluate(report, {
    maxFlaky,
    allowAdminSkip: !argv.includes('--no-admin-skip'),
  });

  const annotate = !!process.env.GITHUB_ACTIONS;
  for (const name of flaky) console.log(annotate ? `::warning title=Test instable::${name}` : `  [flaky] ${name}`);
  for (const p of problems) console.error(annotate ? `::error title=Porte Playwright::${p}` : `  [FAIL] ${p}`);
  console.log(`playwright-gate : ${executed} exécutés, ${skipped} ignorés, ${flaky.length} instables, ${problems.length} problème(s)`);
  return problems.length === 0 ? 0 : 1;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  process.exit(main(process.argv.slice(2)));
}
