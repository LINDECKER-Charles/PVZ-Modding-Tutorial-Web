#!/usr/bin/env node
/**
 * Smoke E2E sur la pile Docker RÉELLE (postgres, migrate, api, web-ssr, nginx) : build de prod,
 * SSR, migrations par le one-shot `migrate`, routage nginx. Même script en CI et en local
 * (test.ps1 -Stack) : la CI le lance sur les images qu'elle vient de construire ou de pousser.
 *
 *   node scripts/ci/stack-e2e.mjs [options]
 *     --build                 construit les images (défaut en local)
 *     --no-build              images déjà présentes (CI : chargées par buildx) ou --pull
 *     --pull                  tire REGISTRY/IMAGE_TAG du registre (CI, chemin dev)
 *     --registry <r>          défaut pvzf-modding (images locales)
 *     --tag <t>               défaut ci
 *     --port <p>              défaut 8230 (port hôte de nginx)
 *     --project <p>           projet compose, défaut pvzf-ci (jamais celui d'une pile existante)
 *     --specs <a,b>           fichiers e2e/*.spec.ts, défaut : tous
 *     --pw-project <p>        projet Playwright (chromium, "Mobile Chrome"), défaut : tous
 *     --max-flaky <n>         plafond de tests instables, défaut 3
 *     --workers <n>           workers Playwright, défaut 2 (build de prod, pas de serveur de dev)
 *     --keep                  laisse la pile en place (diagnostic)
 *     --remove-images         supprime les images <registry>/<svc>:<tag> en fin de run
 *
 * Le compte E2E est semé par l'API en Development (DevelopmentSeeder) : la pile de test tourne
 * donc en Development, avec des secrets aléatoires propres au run (rien n'est lu dans .env).
 * Code de sortie : 0 si la pile démarre, répond et que la porte Playwright est verte.
 */
import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { closeSync, cpSync, existsSync, mkdirSync, mkdtempSync, openSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { evaluate } from './playwright-gate.mjs';
import { validate } from './env-contract.mjs';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const FRONT = join(ROOT, 'front-pvzf-modding');
const ARTIFACTS = join(ROOT, '.test-artifacts', 'stack');
const SERVICES = ['api', 'web-ssr', 'nginx'];
const E2E_EMAIL = 'e2e@local.test';
const E2E_PASSWORD = 'E2e!Local-Passw0rd';
const WIN = process.platform === 'win32';

function options(argv) {
  const value = (name, fallback) => {
    const i = argv.indexOf(name);
    return i >= 0 ? argv[i + 1] : fallback;
  };
  return {
    build: !argv.includes('--no-build') && !argv.includes('--pull'),
    pull: argv.includes('--pull'),
    registry: value('--registry', 'pvzf-modding'),
    tag: value('--tag', 'ci'),
    port: Number(value('--port', '8230')),
    project: value('--project', 'pvzf-ci'),
    specs: value('--specs', '')
      .split(',')
      .filter(Boolean)
      .map((s) => `e2e/${s.replace(/^e2e\//, '').replace(/(\.spec\.ts)?$/, '.spec.ts')}`),
    pwProject: value('--pw-project', ''),
    maxFlaky: Number(value('--max-flaky', '3')),
    workers: value('--workers', '2'),
    keep: argv.includes('--keep'),
    removeImages: argv.includes('--remove-images'),
  };
}

function run(cmd, args, { cwd = ROOT, env = process.env } = {}) {
  // Windows : npx est un .cmd, lancé par le shell (arguments sans espace ni métacaractère).
  const useShell = WIN && cmd === 'npx';
  const res = spawnSync(useShell ? 'npx.cmd' : cmd, args, {
    cwd,
    env,
    shell: useShell,
    stdio: 'inherit',
  });
  if (res.error) throw res.error;
  return res;
}

function gitRevision() {
  const res = spawnSync('git', ['rev-parse', 'HEAD'], { cwd: ROOT, encoding: 'utf8' });
  return res.status === 0 ? res.stdout.trim() : 'local';
}

function writeEnvFile(o) {
  const text = [
    '# Généré par scripts/ci/stack-e2e.mjs : pile de test jetable, secrets aléatoires du run.',
    'ASPNETCORE_ENVIRONMENT=Development',
    `PVZF_HTTP_PORT=${o.port}`,
    `PUBLIC_SITE_URL=http://localhost:${o.port}`,
    'SEO_INDEXABLE=false',
    'POSTGRES_DB=pvzf_modding',
    'POSTGRES_USER=pvzf_modding',
    `POSTGRES_PASSWORD=${randomBytes(18).toString('base64url')}`,
    `JWT_KEY=${randomBytes(48).toString('base64url')}`,
    'JWT_ISSUER=pvzf-modding-ci',
    'JWT_AUDIENCE=pvzf-modding-ci',
    'MCP_ENABLED=true',
    'MCP_MAX_TOKEN_LIFETIME_DAYS=90',
    `REGISTRY=${o.registry}`,
    `IMAGE_TAG=${o.tag}`,
    `APP_REVISION=${gitRevision()}`,
    '',
  ].join('\n');

  // La pile de test respecte le même contrat que .env.example (hors clés propres au run).
  const contract = validate('local', text.replace(/^(REGISTRY|IMAGE_TAG|APP_REVISION)=.*$/gm, ''));
  if (contract.errors.length) throw new Error(`dotenv de test hors contrat : ${contract.errors.join('; ')}`);

  // Hors de .test-artifacts : ce dossier est publié comme artefact de CI.
  const file = join(mkdtempSync(join(tmpdir(), 'pvzf-stack-')), 'stack.env');
  writeFileSync(file, text, { mode: 0o600 });
  return file;
}

async function waitFor(label, probe, timeoutMs = 120_000) {
  const deadline = Date.now() + timeoutMs;
  let last = '';
  while (Date.now() < deadline) {
    try {
      const outcome = await probe();
      if (outcome === true) return;
      last = String(outcome);
    } catch (e) {
      last = e.message;
    }
    await new Promise((r) => setTimeout(r, 2_000));
  }
  throw new Error(`${label} : délai dépassé (${last})`);
}

async function preflight(base) {
  await waitFor('GET /healthz (nginx -> SSR)', async () => (await fetch(`${base}/healthz`)).status === 200 || 'statut != 200');
  await waitFor('GET /api/auth (nginx -> API)', async () => {
    const status = (await fetch(`${base}/api/auth`)).status;
    return status < 500 || `statut ${status}`;
  });
  await waitFor('connexion du compte E2E semé', async () => {
    const res = await fetch(`${base}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: E2E_EMAIL, password: E2E_PASSWORD }),
    });
    return res.status === 200 || `statut ${res.status}`;
  }, 60_000);
  console.log('[stack] pile prête : SSR, API et compte E2E répondent');
}

function playwright(o, base) {
  for (const dir of ['playwright-report', 'test-results']) rmSync(join(FRONT, dir), { recursive: true, force: true });
  const args = ['playwright', 'test', ...o.specs, '--grep-invert', '@quarantine'];
  if (o.pwProject) args.push(`--project=${o.pwProject}`);
  const env = {
    ...process.env,
    CI: '1',
    PVZF_E2E_BASE_URL: base,
    PVZF_E2E_API: base,
    PVZF_E2E_EMAIL: E2E_EMAIL,
    PVZF_E2E_PASSWORD: E2E_PASSWORD,
    PVZF_E2E_WORKERS: o.workers,
  };
  const res = run('npx', args.map((a) => (WIN && /\s/.test(a) ? `"${a}"` : a)), { cwd: FRONT, env });
  const reportFile = join(FRONT, 'playwright-report', 'results.json');
  if (!existsSync(reportFile)) {
    console.error('[stack] rapport Playwright absent');
    return false;
  }
  const report = JSON.parse(readFileSync(reportFile, 'utf8'));
  const gate = evaluate(report, { maxFlaky: o.maxFlaky });
  for (const name of gate.flaky) console.log(`  [flaky] ${name}`);
  for (const p of gate.problems) console.error(`  [FAIL] ${p}`);
  console.log(`[stack] Playwright exit=${res.status} ; ${gate.executed} exécutés, ${gate.skipped} ignorés, ${gate.flaky.length} instables`);
  return res.status === 0 && gate.problems.length === 0;
}

function archive() {
  for (const dir of ['playwright-report', 'test-results']) {
    const src = join(FRONT, dir);
    if (existsSync(src)) {
      rmSync(join(ARTIFACTS, dir), { recursive: true, force: true });
      cpSync(src, join(ARTIFACTS, dir), { recursive: true });
    }
  }
}

async function main() {
  const o = options(process.argv.slice(2));
  const base = `http://localhost:${o.port}`;
  const envFile = writeEnvFile(o);
  // Toujours -p ET --env-file explicites : jamais la pile ni le .env du poste.
  const composeArgs = ['-p', o.project, '--env-file', envFile, '-f', 'compose.yaml', '-f', 'compose.override.yaml'];
  const compose = (...args) => run('docker', ['compose', ...composeArgs, ...args]);

  let ok = false;
  try {
    compose('down', '-v', '--remove-orphans');
    if (o.pull && compose('pull', '--quiet').status !== 0) throw new Error('docker compose pull a échoué');
    const up = compose('up', '-d', o.build ? '--build' : '--no-build', '--wait', '--wait-timeout', '300');
    if (up.status !== 0) throw new Error('docker compose up --wait a échoué');
    await preflight(base);
    ok = playwright(o, base);
  } catch (e) {
    console.error(`[stack] ${e.message}`);
    ok = false;
  } finally {
    // Chaque étape du nettoyage est isolée : un échec de l'une ne laisse jamais la pile debout.
    const step = (label, fn) => {
      try {
        fn();
      } catch (e) {
        console.error(`[stack] nettoyage, ${label} : ${e.message}`);
      }
    };
    step('archives Playwright', archive);
    step('journaux compose', () => {
      // Journaux écrits directement dans le fichier : aucun tampon mémoire à saturer.
      mkdirSync(ARTIFACTS, { recursive: true });
      const fd = openSync(join(ARTIFACTS, 'compose.log'), 'w');
      try {
        spawnSync('docker', ['compose', ...composeArgs, 'logs', '--no-color', '--timestamps'], { cwd: ROOT, stdio: ['ignore', fd, fd] });
      } finally {
        closeSync(fd);
      }
    });
    if (!o.keep) {
      step('arrêt de la pile', () => compose('down', '-v', '--remove-orphans'));
      if (o.removeImages) step('suppression des images', () => run('docker', ['image', 'rm', ...SERVICES.map((s) => `${o.registry}/${s}:${o.tag}`)]));
      step('dotenv du run', () => rmSync(dirname(envFile), { recursive: true, force: true }));
    } else {
      console.log(`[stack] pile conservée (--keep) : docker compose ${composeArgs.join(' ')} down -v`);
    }
  }
  console.log(ok ? '[stack] PASS' : `[stack] FAIL (artefacts : ${ARTIFACTS})`);
  return ok ? 0 : 1;
}

process.exit(await main());
