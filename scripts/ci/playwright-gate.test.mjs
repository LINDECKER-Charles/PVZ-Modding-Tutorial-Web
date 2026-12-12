// Porte Playwright sur des rapports JSON synthétiques. node --test "scripts/ci/*.test.mjs"
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { evaluate } from './playwright-gate.mjs';

const run = (status, skipReason) => ({
  projectName: 'chromium',
  status,
  annotations: skipReason ? [{ type: 'skip', description: skipReason }] : [],
});

const report = (...tests) => ({
  suites: [{ title: 'a11y.spec.ts', specs: tests.map((t, i) => ({ title: `t${i}`, tests: [t] })), suites: [] }],
});

test('suite verte sans skip : OK', () => {
  assert.deepEqual(evaluate(report(run('expected'), run('expected'))).problems, []);
});

test('API injoignable : SKIP transformé en échec', () => {
  const { problems } = evaluate(report(run('expected'), run('skipped', 'backend API is not reachable')));
  assert.equal(problems.length, 1);
  assert.match(problems[0], /not reachable/);
});

test('identifiants membre absents : échec ; admin : toléré sauf --no-admin-skip', () => {
  assert.equal(evaluate(report(run('expected'), run('skipped', 'credentials for member pages not provided'))).problems.length, 1);
  const admin = report(run('expected'), run('skipped', 'credentials for admin pages not provided'));
  assert.deepEqual(evaluate(admin).problems, []);
  assert.equal(evaluate(admin, { allowAdminSkip: false }).problems.length, 1);
});

test('SKIP de contenu ou de projet : permis', () => {
  const r = report(run('expected'), run('skipped', 'no forum topic available to scan'), run('skipped', 'parcours tactile'));
  assert.deepEqual(evaluate(r).problems, []);
});

test('instables comptés, au-delà du plafond : échec', () => {
  const r = report(run('flaky'), run('flaky'), run('expected'));
  assert.equal(evaluate(r, { maxFlaky: 2 }).problems.length, 0);
  assert.equal(evaluate(r, { maxFlaky: 1 }).problems.length, 1);
  assert.equal(evaluate(r).flaky.length, 2);
});

test('aucun test exécuté : échec', () => {
  assert.match(evaluate(report(run('skipped', 'parcours souris'))).problems.join(), /aucun test/);
});
