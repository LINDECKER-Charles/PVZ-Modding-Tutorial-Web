// Prémisses des exceptions nginx de .trivyignore.yaml, vérifiées sur la configuration réelle
// de docker/nginx. Une exception ne vaut que tant que la fonctionnalité vulnérable est absente :
// si l'une de ces assertions casse, retirer l'exception correspondante (ou corriger la config).
// node --test "scripts/ci/*.test.mjs"
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const NGINX_DIR = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', 'docker', 'nginx');

/** Directives de toute la configuration (fichiers .conf), commentaires retirés. */
function directives(dir = NGINX_DIR) {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return directives(path);
    if (!name.endsWith('.conf')) return [];
    return readFileSync(path, 'utf8')
      .split('\n')
      .map((line) => line.replace(/#.*$/, '').trim())
      .filter(Boolean)
      .map((line) => ({ file: path.slice(NGINX_DIR.length + 1), line }));
  });
}

function offending(pattern) {
  return directives().filter(({ line }) => pattern.test(line));
}

test('la configuration nginx est bien lue (garde-fou du test)', () => {
  assert.ok(offending(/^proxy_pass\s+\$/).length > 0, 'proxy_pass sur variable attendu');
  assert.ok(offending(/^resolver\s/).length > 0, 'résolveur dynamique attendu');
});

// CVE-2026-123634 : use-after-free du résolveur, exploitable seulement si une sous-requête SSI ou
// mirror vise un nom résolu dynamiquement (proxy_pass sur variable, notre cas).
test('CVE-2026-123634 : ni SSI ni mirror ni sous-requête', () => {
  assert.deepEqual(offending(/^(ssi|mirror|auth_request|add_before_body|add_after_body)\s/), []);
});

test('CVE-2026-123007 / CVE-2026-123633 : HTTP/2 jamais activé', () => {
  assert.deepEqual(offending(/^http2\s+on\b|^listen\s[^;]*\bhttp2\b/), []);
});

test('CVE-2026-121810 : HTTP/3 (QUIC) jamais activé', () => {
  assert.deepEqual(offending(/^http3\s|^listen\s[^;]*\bquic\b/), []);
});

test('CVE-2026-118899 : nginx ne termine jamais TLS', () => {
  assert.deepEqual(offending(/^listen\s[^;]*\bssl\b|^ssl_certificate\s/), []);
});

test('CVE-2026-113425 : aucun proxy mail', () => {
  assert.deepEqual(offending(/^mail\s*\{|^load_module\s[^;]*mail/), []);
});
