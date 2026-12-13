// Tests du contrat des dotenv sur des dotenv SYNTHÉTIQUES (jamais les fichiers réels).
// node --test scripts/ci/
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { validate, parseDotenv } from './env-contract.mjs';

const SECRET = 'A'.repeat(24);
const AGE = `age1${'q'.repeat(58)}`;

function staging(overrides = {}) {
  return dotenv({
    COMPOSE_PROJECT_NAME: 'pvzf-modding-staging',
    REGISTRY: 'ghcr.io/owner/pvzf-modding',
    CADDY_DOMAINS: 'test.example.org',
    PUBLIC_SITE_URL: 'https://test.example.org',
    SEO_INDEXABLE: 'false',
    ASPNETCORE_ENVIRONMENT: 'Test',
    POSTGRES_PASSWORD: SECRET,
    JWT_KEY: 'k'.repeat(48),
    JWT_ISSUER: 'issuer',
    JWT_AUDIENCE: 'audience',
    SMTP_HOST: 'smtp.example.org',
    SMTP_PORT: '465',
    SMTP_USE_SSL: 'true',
    SMTP_USERNAME: 'box@example.org',
    SMTP_PASSWORD: SECRET,
    SMTP_FROM_NAME: '"Test App"',
    SMTP_FROM_ADDRESS: '',
    CONTACT_ADMIN_EMAIL: 'admin@example.org',
    MCP_ENABLED: 'false',
    MCP_MAX_TOKEN_LIFETIME_DAYS: '90',
    ...overrides,
  });
}

function prod(overrides = {}) {
  return staging({
    COMPOSE_PROJECT_NAME: 'pvzf-modding-prod',
    CADDY_DOMAINS: 'www.example.org,example.org',
    PUBLIC_SITE_URL: 'https://www.example.org',
    SEO_INDEXABLE: 'true',
    ASPNETCORE_ENVIRONMENT: 'Production',
    BACKUP_AGE_RECIPIENT: AGE,
    BACKUP_ROLE_PASSWORD: SECRET,
    BACKUP_S3_ACCESS_KEY_ID: 'id',
    BACKUP_S3_SECRET_ACCESS_KEY: 'secret',
    ...overrides,
  });
}

function dotenv(values) {
  return Object.entries(values)
    .filter(([, v]) => v !== undefined)
    .map(([k, v]) => `${k}=${v}`)
    .join('\n');
}

const errorsOf = (target, text) => validate(target, text).errors;

test('un dotenv staging et prod conformes passent', () => {
  assert.deepEqual(errorsOf('staging', staging()), []);
  assert.deepEqual(errorsOf('prod', prod()), []);
});

test('SEO_INDEXABLE : explicite, true en prod seulement', () => {
  assert.match(errorsOf('prod', prod({ SEO_INDEXABLE: undefined })).join(), /SEO_INDEXABLE : absente/);
  assert.match(errorsOf('prod', prod({ SEO_INDEXABLE: 'false' })).join(), /SEO_INDEXABLE : doit valoir true/);
  assert.match(errorsOf('staging', staging({ SEO_INDEXABLE: 'true' })).join(), /SEO_INDEXABLE : doit valoir false/);
});

test('MCP_* : présents et typés', () => {
  assert.match(errorsOf('staging', staging({ MCP_ENABLED: 'yes' })).join(), /MCP_ENABLED/);
  assert.match(errorsOf('staging', staging({ MCP_MAX_TOKEN_LIFETIME_DAYS: '0' })).join(), /MCP_MAX_TOKEN_LIFETIME_DAYS/);
  assert.match(errorsOf('prod', prod({ MCP_ENABLED: undefined })).join(), /MCP_ENABLED : absente/);
});

test('BACKUP_* : exigées en prod, refusées en staging hors dump pré-migration', () => {
  assert.match(errorsOf('prod', prod({ BACKUP_ROLE_PASSWORD: undefined })).join(), /BACKUP_ROLE_PASSWORD/);
  assert.match(errorsOf('prod', prod({ BACKUP_ROLE_PASSWORD: 'short' })).join(), /BACKUP_ROLE_PASSWORD/);
  assert.match(errorsOf('prod', prod({ BACKUP_AGE_RECIPIENT: 'not-a-key' })).join(), /BACKUP_AGE_RECIPIENT/);
  assert.match(errorsOf('prod', prod({ BACKUP_S3_SECRET_ACCESS_KEY: '' })).join(), /BACKUP_S3_SECRET_ACCESS_KEY/);
  assert.deepEqual(errorsOf('staging', staging({ BACKUP_AGE_RECIPIENT: AGE })), []);
  assert.match(errorsOf('staging', staging({ BACKUP_ROLE_PASSWORD: SECRET })).join(), /BACKUP_ROLE_PASSWORD : consommée par aucun/);
});

test('SMTP_FROM_* : nom requis sur un serveur, adresse vide ou e-mail', () => {
  assert.match(errorsOf('staging', staging({ SMTP_FROM_NAME: undefined })).join(), /SMTP_FROM_NAME : absente/);
  assert.match(errorsOf('staging', staging({ SMTP_FROM_ADDRESS: 'pas-une-adresse' })).join(), /SMTP_FROM_ADDRESS/);
  assert.deepEqual(errorsOf('staging', staging({ SMTP_FROM_ADDRESS: 'alias@example.org' })), []);
});

test('une clé inconnue (faute de frappe) échoue', () => {
  assert.match(errorsOf('prod', prod({ SEO_INDEXEABLE: 'true' })).join(), /SEO_INDEXEABLE : consommée par aucun/);
});

test('une variable :? de compose vide échoue hors modèle', () => {
  assert.match(errorsOf('staging', staging({ JWT_KEY: '' })).join(), /JWT_KEY : requise par compose et vide/);
  assert.match(errorsOf('staging', staging({ CADDY_DOMAINS: undefined })).join(), /CADDY_DOMAINS/);
});

test('cohérences : origine publique, environnement ASP.NET, projet compose, Stripe', () => {
  assert.match(errorsOf('prod', prod({ PUBLIC_SITE_URL: 'https://example.org' })).join(), /PUBLIC_SITE_URL/);
  assert.match(errorsOf('prod', prod({ ASPNETCORE_ENVIRONMENT: 'Development' })).join(), /ASPNETCORE_ENVIRONMENT/);
  assert.match(errorsOf('prod', prod({ COMPOSE_PROJECT_NAME: 'pvzf-modding-staging' })).join(), /COMPOSE_PROJECT_NAME/);
  assert.match(errorsOf('staging', staging({ STRIPE_SECRET_KEY: 'sk_live_x' })).join(), /LIVE interdite/);
  assert.match(errorsOf('staging', staging({ STRIPE_SECRET_KEY: 'rk_live_x' })).join(), /LIVE interdite/);
  assert.doesNotMatch(errorsOf('staging', staging({ STRIPE_SECRET_KEY: 'rk_test_x' })).join(), /STRIPE_SECRET_KEY/);
  assert.doesNotMatch(errorsOf('prod', prod({ STRIPE_SECRET_KEY: 'rk_live_x' })).join(), /STRIPE_SECRET_KEY/);
  assert.match(errorsOf('prod', prod({ STRIPE_SECRET_KEY: 'pk_live_x' })).join(), /clé Stripe/);
  // Retirée du compose (URL de retour dérivées de PUBLIC_SITE_URL) : clé morte à supprimer du dotenv.
  assert.match(
    errorsOf('prod', prod({ STRIPE_SUCCESS_URL: 'https://www.example.org/ok' })).join(),
    /STRIPE_SUCCESS_URL : consommée par aucun fichier compose/,
  );
});

test('COMPOSE_FILE / IMAGE_TAG : avertissement sur un hôte (le pipeline les impose)', () => {
  const { errors, warnings } = validate('staging', staging({ IMAGE_TAG: 'latest' }));
  assert.deepEqual(errors, []);
  assert.match(warnings.join(), /IMAGE_TAG/);
  assert.match(validate('prod', prod({ STACK_SUBNET: '10.0.0.0/24' })).warnings.join(), /STACK_SUBNET/);
});

test('aucune valeur n’apparaît dans les messages', () => {
  const marker = 'Zz9-unique-secret-marker-Zz9';
  const { errors } = validate('prod', prod({ BACKUP_ROLE_PASSWORD: `${marker}!`, JWT_KEY: marker.slice(0, 5) }));
  assert.ok(errors.length >= 2);
  assert.ok(errors.every((e) => !e.includes(marker) && !e.includes(marker.slice(0, 5))));
});

test('parseDotenv : guillemets, commentaires, doublons', () => {
  const { env, duplicates } = parseDotenv('# c\nA="x y"\nB=z # commentaire\nA=w\n');
  assert.equal(env.A, 'w');
  assert.equal(env.B, 'z');
  assert.deepEqual(duplicates, ['A']);
});
