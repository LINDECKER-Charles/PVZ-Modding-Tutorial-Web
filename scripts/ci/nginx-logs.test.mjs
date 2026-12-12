// Journal d'accès nginx sans jeton ni e-mail : chaque access_log utilise le format « redacted »,
// ce format ne lit aucune variable portant la chaîne de requête ou le Referer brut, et les map
// qui l'alimentent réduisent bien chemin et Referer (évaluées ici sur des requêtes types).
// node --test "scripts/ci/*.test.mjs"
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const NGINX_DIR = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', 'docker', 'nginx');
const MAIN_CONF = readFileSync(join(NGINX_DIR, 'nginx.conf'), 'utf8');

/** Lignes de configuration de tous les .conf, commentaires retirés. */
function confLines(dir = NGINX_DIR) {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return confLines(path);
    if (!name.endsWith('.conf')) return [];
    return readFileSync(path, 'utf8')
      .split('\n')
      .map((line) => line.replace(/(^|\s)#.*$/, '').trim())
      .filter(Boolean);
  });
}

/** Blocs `map $source $cible { ... }` de nginx.conf : entrées dans l'ordre de déclaration. */
function parseMaps(conf) {
  const maps = new Map();
  let current = null;
  for (const raw of conf.split('\n')) {
    const line = raw.replace(/(^|\s)#.*$/, '').trim();
    const head = /^map\s+\$(\w+)\s+\$(\w+)\s*\{$/.exec(line);
    if (head) {
      current = { source: head[1], entries: [], fallback: null };
      maps.set(head[2], current);
    } else if (current && line === '}') {
      current = null;
    } else if (current && line) {
      const fallback = /^default\s+(.+);$/.exec(line);
      const entry = /^"((?:[^"\\]|\\.)*)"\s+(.+);$/.exec(line);
      if (fallback) current.fallback = fallback[1];
      else if (entry) current.entries.push({ key: entry[1], value: entry[2] });
      else throw new Error(`Entrée de map non reconnue : ${line}`);
    }
  }
  return maps;
}

const unquote = (value) => value.replace(/^"(.*)"$/, '$1');
const interpolate = (template, vars) =>
  unquote(template).replace(/\$\{(\w+)\}|\$(\w+)/g, (_, braced, bare) => vars[braced ?? bare] ?? '');

/** Évalue la variable `name` comme nginx : première regex qui correspond, sinon `default`. */
function evaluate(maps, name, vars) {
  const map = maps.get(name);
  if (!map) return vars[name] ?? '';
  const input = evaluate(maps, map.source, vars);
  for (const { key, value } of map.entries) {
    const caseless = key.startsWith('~*');
    const match = new RegExp(key.slice(caseless ? 2 : 1), caseless ? 'i' : '').exec(input);
    if (match) return interpolate(value, { ...vars, ...match.groups });
  }
  return map.fallback === null ? '' : interpolate(map.fallback, { ...vars, [map.source]: input });
}

const maps = parseMaps(MAIN_CONF);
const logLine = (request_uri, http_referer = '') => {
  const vars = { request_uri, http_referer };
  for (const name of ['log_path', 'log_path_redacted']) vars[name] = evaluate(maps, name, vars);
  return { path: vars.log_path_redacted, referer: evaluate(maps, 'log_referer', vars) };
};

test('chaque access_log utilise le format redacted (ou off)', () => {
  const accessLogs = confLines().filter((line) => /^access_log\s/.test(line));
  assert.ok(accessLogs.length > 0, 'au moins un access_log attendu');
  for (const line of accessLogs) assert.match(line, /^access_log\s+(off|\S+\s+redacted\b[^;]*);$/, line);
});

test('le format redacted ne lit ni chaîne de requête ni Referer brut', () => {
  const format = /log_format\s+redacted\s+([\s\S]*?);/.exec(MAIN_CONF)?.[1];
  assert.ok(format, 'log_format redacted introuvable');
  const used = [...format.matchAll(/\$(\w+)/g)].map((m) => m[1]);
  const leaking = used.filter((v) =>
    /^(request|request_uri|uri|document_uri|args|query_string|is_args|http_referer|request_body)$|^arg_/.test(v));
  assert.deepEqual(leaking, []);
  assert.ok(used.includes('log_path_redacted') && used.includes('log_referer'));
});

test('chemin journalisé sans chaîne de requête, segment e-mail masqué', () => {
  assert.equal(logLine('/fr/reset?token=SECRET&email=a@b.test').path, '/fr/reset');
  assert.equal(logLine('/api/hubs/notification?id=abc&access_token=SECRET').path, '/api/hubs/notification');
  assert.equal(logLine('/api/admin/someone@example.test/role?x=1').path, '/api/admin/{email}/role');
  assert.equal(logLine('/api/admin/Someone%40Example.test').path, '/api/admin/{email}');
  assert.equal(logLine('/api/user/pdp').path, '/api/user/pdp');
});

test('Referer journalisé réduit à son chemin', () => {
  assert.equal(logLine('/', 'http://localhost:8221/fr/x?token=SECRET#frag').referer, 'http://localhost:8221/fr/x');
  assert.equal(logLine('/', 'http://localhost:8221/fr/verify#token=SECRET').referer, 'http://localhost:8221/fr/verify');
  assert.equal(logLine('/').referer, '');
});
