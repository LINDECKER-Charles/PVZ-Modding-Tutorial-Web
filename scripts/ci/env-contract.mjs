#!/usr/bin/env node
/**
 * Contrat des dotenv de la pile Docker : UNE source de règles pour les modèles versionnés
 * (.env*.example) et pour le dotenv réel d'un hôte, validé par la CI AVANT tout envoi SSH.
 *
 *   node scripts/ci/env-contract.mjs                          modèles du dépôt (CI + test.ps1)
 *   node scripts/ci/env-contract.mjs --target prod --file f   dotenv réel d'une cible
 *
 * Contrôles :
 *   1. Toute clé est consommée par un fichier compose de la cible (ou par le déploiement) :
 *      une faute de frappe (SEO_INDEXEABLE) ne passe plus en silence.
 *   2. Toute variable `${X:?…}` des fichiers compose de la cible est présente (et non vide
 *      hors modèle) : l'échec arrive en CI, pas sur l'hôte après le remplacement du .env.
 *   3. Règles par clé et par cible (format, valeur imposée, cohérences entre clés).
 *
 * Les valeurs ne sont JAMAIS affichées : seuls les noms de clés et la règle violée.
 * Code de sortie : 0 = conforme, 1 = violation(s), 2 = usage.
 */
import { readFileSync } from 'node:fs';
import { join, dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');

const COMPOSE_FILES = {
  local: ['compose.yaml', 'compose.override.yaml'],
  staging: ['compose.yaml', 'compose.deploy.yaml'],
  prod: ['compose.yaml', 'compose.deploy.yaml', 'compose.sauvegarde.yaml'],
};

const TEMPLATES = { '.env.example': 'local', '.env.staging.example': 'staging', '.env.prod.example': 'prod' };

// Clés lues hors interpolation compose : projet compose, dump pré-migration de _deploy.yml.
const EXTRA_KEYS = { local: ['COMPOSE_PROJECT_NAME'], staging: ['COMPOSE_PROJECT_NAME', 'BACKUP_AGE_RECIPIENT'], prod: ['COMPOSE_PROJECT_NAME'] };

// Imposées par le pipeline (cf. _deploy.yml) : jamais dans le dotenv d'un hôte.
const PIPELINE_KEYS = ['COMPOSE_FILE', 'IMAGE_TAG'];

const PASSWORD = /^[A-Za-z0-9_-]{16,}$/;
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const HOST = /^(?=.{1,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$/;
const BOOL = /^(true|false)$/;
const AGE_RECIPIENT = /^age1[0-9a-z]{58}$/;

/** Règles par clé : `check(value, env, ctx)` renvoie un message d'erreur ou null. */
const RULES = {
  COMPOSE_PROJECT_NAME: { servers: true, check: (v, _e, c) => (v === `pvzf-modding-${c.target}` ? null : `doit valoir pvzf-modding-${c.target} (veille des stagings, isolation des piles)`) },
  REGISTRY: { servers: true, check: (v) => (/^ghcr\.io\/[a-z0-9-]+\/pvzf-modding$/.test(v) ? null : 'attendu ghcr.io/<owner en minuscules>/pvzf-modding') },
  CADDY_DOMAINS: { servers: true, check: (v) => (v.split(',').every((d) => HOST.test(d.trim())) ? null : 'liste de domaines séparés par des virgules') },
  PUBLIC_SITE_URL: {
    servers: true,
    check: (v, e, c) => {
      if (c.target === 'local') return /^http:\/\/localhost:\d+$/.test(v) ? null : 'attendu http://localhost:<port>';
      const first = (e.CADDY_DOMAINS ?? '').split(',')[0].trim();
      return v === `https://${first}` ? null : 'doit valoir https://<premier domaine de CADDY_DOMAINS>';
    },
  },
  SEO_INDEXABLE: {
    all: true,
    check: (v, _e, c) => {
      const expected = c.target === 'prod' ? 'true' : 'false';
      return v === expected ? null : `doit valoir ${expected} en ${c.target} (seule la prod est indexée ; l'oublier en prod désindexe le site)`;
    },
  },
  ASPNETCORE_ENVIRONMENT: {
    all: true,
    check: (v, _e, c) => {
      const expected = { local: 'Development', staging: 'Test', prod: 'Production' }[c.target];
      return v === expected ? null : `doit valoir ${expected} (Development sème un compte connu et désactive les cookies Secure)`;
    },
  },
  POSTGRES_PASSWORD: { all: true, secret: true, check: (v, _e, c) => (c.target === 'local' || PASSWORD.test(v) ? null : '[A-Za-z0-9_-]{16,} (inséré dans la chaîne de connexion)') },
  JWT_KEY: { all: true, secret: true, check: (v) => (Buffer.byteLength(v, 'utf8') >= 32 ? null : '32 octets au moins (HS256)') },
  JWT_ISSUER: { servers: true, secretInTemplate: true, check: (v) => (v ? null : 'requis') },
  JWT_AUDIENCE: { servers: true, secretInTemplate: true, check: (v) => (v ? null : 'requis') },
  SMTP_PORT: { check: (v) => (/^\d{2,5}$/.test(v) ? null : 'port numérique') },
  SMTP_USE_SSL: { check: (v) => (BOOL.test(v) ? null : 'true | false') },
  SMTP_USERNAME: { check: (v) => (EMAIL.test(v) ? null : 'adresse complète de la boîte') },
  SMTP_PASSWORD: { secret: true, check: (v, e) => (!e.SMTP_HOST || v ? null : 'requis dès que SMTP_HOST est renseigné') },
  SMTP_FROM_NAME: { servers: true, check: () => null },
  SMTP_FROM_ADDRESS: { servers: true, optionalValue: true, check: (v) => (!v || EMAIL.test(v) ? null : 'adresse e-mail ou vide (= SMTP_USERNAME)') },
  CONTACT_ADMIN_EMAIL: { check: (v) => (EMAIL.test(v) ? null : 'adresse e-mail') },
  STRIPE_SECRET_KEY: {
    secret: true,
    check: (v, _e, c) => {
      if (!/^sk_(test|live)_/.test(v)) return 'clé secrète Stripe (sk_test_… / sk_live_…)';
      return c.target === 'staging' && v.startsWith('sk_live_') ? 'clé LIVE interdite en staging' : null;
    },
  },
  STRIPE_WEBHOOK_SECRET: { secret: true, check: (v) => (v.startsWith('whsec_') ? null : 'secret de webhook Stripe (whsec_…)') },
  STRIPE_SUCCESS_URL: { check: (v, e, c) => sameOrigin(v, e, c) },
  STRIPE_CANCEL_URL: { check: (v, e, c) => sameOrigin(v, e, c) },
  MCP_ENABLED: { all: true, check: (v) => (BOOL.test(v) ? null : 'true | false') },
  MCP_MAX_TOKEN_LIFETIME_DAYS: { all: true, check: (v) => (/^\d+$/.test(v) && +v >= 1 && +v <= 365 ? null : 'entier de 1 à 365') },
  BACKUP_AGE_RECIPIENT: {
    prod: true,
    secretInTemplate: true,
    check: (v) => (AGE_RECIPIENT.test(v) ? null : 'clé publique age (age1…)'),
  },
  BACKUP_ROLE_PASSWORD: { prod: true, secret: true, check: (v) => (PASSWORD.test(v) ? null : '[A-Za-z0-9_-]{16,} (contrat infra-vps)') },
  BACKUP_S3_ACCESS_KEY_ID: { prod: true, secret: true, check: (v) => (v ? null : 'requis') },
  BACKUP_S3_SECRET_ACCESS_KEY: { prod: true, secret: true, check: (v) => (v ? null : 'requis') },
  BACKUP_ENABLED: { check: (v) => (BOOL.test(v) ? null : 'true | false') },
  BACKUP_NIGHTLY_DATABASE: { check: (v) => (BOOL.test(v) ? null : 'true | false') },
  BACKUP_SCHEDULE_HOUR_UTC: { check: (v) => (/^\d+$/.test(v) && +v <= 23 ? null : 'heure 0-23') },
  BACKUP_RETENTION_DAYS: { check: (v) => (/^\d+$/.test(v) && +v >= 1 ? null : 'entier >= 1') },
  BACKUP_ENVIRONMENT: { check: (v) => (/^[a-z0-9-]+$/.test(v) ? null : '[a-z0-9-]+') },
  BACKUP_JOURNAL_BASE: { check: (v) => (/^[a-z0-9]+$/.test(v) ? null : '[a-z0-9]+ (CHECK de backup_run)') },
  BACKUP_ROLE_NAME: { check: (v) => (/^[a-z_][a-z0-9_]{0,62}$/.test(v) ? null : 'identifiant Postgres simple') },
};

function sameOrigin(value, env, ctx) {
  if (ctx.target === 'local') return null;
  return value.startsWith(`${env.PUBLIC_SITE_URL}/`) ? null : 'doit être une URL de PUBLIC_SITE_URL';
}

/** Dotenv au sens de docker compose : KEY=VALUE, guillemets retirés, commentaires ignorés. */
export function parseDotenv(text) {
  const env = {};
  const duplicates = [];
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trim();
    if (!line || line.startsWith('#')) continue;
    const match = /^(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$/.exec(line);
    if (!match) continue;
    let value = match[2];
    const quoted = /^(["'])(.*)\1$/.exec(value);
    value = quoted ? quoted[2] : value.replace(/\s+#.*$/, '').trim();
    if (match[1] in env) duplicates.push(match[1]);
    env[match[1]] = value;
  }
  return { env, duplicates };
}

/** Variables interpolées par les fichiers compose d'une cible : toutes, et les `:?` (requises). */
export function composeVariables(target) {
  const all = new Set();
  const required = new Set();
  for (const file of COMPOSE_FILES[target]) {
    const text = readFileSync(join(ROOT, file), 'utf8').replace(/\$\$/g, '');
    for (const m of text.matchAll(/\$\{([A-Z0-9_]+)(:?[-?+])?[^}]*\}/g)) {
      all.add(m[1]);
      if (m[2] === ':?' || m[2] === '?') required.add(m[1]);
    }
  }
  return { all, required };
}

/** Valide un dotenv pour une cible. `template` : modèle versionné (secrets laissés vides). */
export function validate(target, text, { template = false } = {}) {
  const errors = [];
  const warnings = [];
  const { env, duplicates } = parseDotenv(text);
  const { all, required } = composeVariables(target);
  const known = new Set([...all, ...EXTRA_KEYS[target]]);
  const servers = target !== 'local';
  const ctx = { target, template };

  for (const key of duplicates) errors.push(`${key} : définie plusieurs fois (la dernière gagne en silence)`);

  for (const key of Object.keys(env)) {
    if (PIPELINE_KEYS.includes(key)) {
      (template ? errors : warnings).push(`${key} : imposée par le pipeline, ignorée du dotenv`);
    } else if (!known.has(key)) {
      errors.push(`${key} : consommée par aucun fichier compose de ${target} (faute de frappe ou clé morte ?)`);
    }
  }

  for (const key of required) {
    if (PIPELINE_KEYS.includes(key)) continue;
    if (!(key in env)) errors.push(`${key} : requise par compose (\${${key}:?}) et absente`);
    else if (!template && env[key] === '') errors.push(`${key} : requise par compose et vide`);
  }

  for (const [key, rule] of Object.entries(RULES)) {
    const mandatory = rule.all || (rule.servers && servers) || (rule.prod && target === 'prod');
    if (!(key in env)) {
      if (mandatory) errors.push(`${key} : absente (requise en ${target})`);
      continue;
    }
    const value = env[key];
    const secretBlank = template && (rule.secret || rule.secretInTemplate) && value === '';
    if (secretBlank) continue;
    if (value === '' && !mandatory) continue;
    if (value === '' && rule.optionalValue) continue;
    const problem = rule.check(value, env, ctx);
    if (problem) errors.push(`${key} : ${problem}`);
  }

  return { errors, warnings };
}

function report(label, { errors, warnings }) {
  for (const w of warnings) console.log(`  [warn] ${label} ${w}`);
  for (const e of errors) console.error(`  [FAIL] ${label} ${e}`);
  if (errors.length === 0) console.log(`  [ OK ] ${label}`);
  return errors.length;
}

function main(argv) {
  const arg = (name) => {
    const i = argv.indexOf(name);
    return i >= 0 ? argv[i + 1] : undefined;
  };
  const target = arg('--target');
  const file = arg('--file');

  let failures = 0;
  if (target || file) {
    if (!COMPOSE_FILES[target] || !file) {
      console.error('Usage : env-contract.mjs [--target local|staging|prod --file <dotenv>]');
      return 2;
    }
    failures += report(`${target}:`, validate(target, readFileSync(file, 'utf8')));
  } else {
    for (const [template, t] of Object.entries(TEMPLATES)) {
      failures += report(`${template}:`, validate(t, readFileSync(join(ROOT, template), 'utf8'), { template: true }));
    }
  }
  console.log(failures === 0 ? 'env-contract : OK' : `env-contract : ${failures} violation(s)`);
  return failures === 0 ? 0 : 1;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  process.exit(main(process.argv.slice(2)));
}
